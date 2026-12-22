/**
 * SmartCV Interview — Multimodal Emotion & Delivery Self-Coach (Client-side MediaPipe FaceLandmarker)
 * - Chạy 100% trên trình duyệt (WebGL/WASM), không gửi hình ảnh webcam lên máy chủ.
 * - Lấy mẫu tiết kiệm ~800ms/khung hình, tự dừng khi ẩn tab hoặc tắt webcam.
 * - Siết nhẹ đa chiều:
 *   + Bắt đọc giấy / nhìn xuống bàn / liếc màn hình phụ (góc pitch cúi xuống + eyeLookDown + eyeSide).
 *   + Tính cả tỷ lệ vắng mặt / che mặt (faceVisiblePct) thay vì bỏ qua khung hình mất mặt.
 *   + Chấm thêm độ ổn định đầu (yaw/pitch stdDev) và độ tự nhiên cơ mặt (tránh đơ mặt vẫn điểm cao).
 *   + Kết hợp kênh Giọng nói (WPM, từ thừa) phục vụ tự luyện phong thái, không đánh giá gian lận.
 */
(function (global) {
  'use strict';

  const DEFAULT_WEIGHTS = {
    sampling: { intervalMs: 800, speakingSampleWeight: 0.85, typingSampleWeight: 0.15, typingEyeBonus: 8 },
    headPose: { idealYawDeg: 12, maxYawDeg: 32, idealPitchDeg: 10, maxPitchDeg: 26, readingDownPitchDeg: 10.5 },
    blendshapeWeights: {
      tension: { browDownLeft: 0.30, browDownRight: 0.30, mouthPressLeft: 0.15, mouthPressRight: 0.15, mouthFrownLeft: 0.05, mouthFrownRight: 0.05 },
      positivity: { mouthSmileLeft: 0.42, mouthSmileRight: 0.42, cheekSquintLeft: 0.08, cheekSquintRight: 0.08 },
      eyeDeviation: { eyeLookOutLeft: 0.18, eyeLookOutRight: 0.18, eyeLookInLeft: 0.14, eyeLookInRight: 0.14, eyeLookDownLeft: 0.18, eyeLookDownRight: 0.18 },
      eyeDown: { eyeLookDownLeft: 0.50, eyeLookDownRight: 0.50 },
      eyeSide: { eyeLookOutLeft: 0.30, eyeLookOutRight: 0.30, eyeLookInLeft: 0.20, eyeLookInRight: 0.20 }
    },
    multimodalFusion: {
      facialSubWeights: { eyeContact: 0.38, confidence: 0.34, positivity: 0.16, framing: 0.12 },
      withVoice: { facialWeight: 0.68, voiceWeight: 0.32 },
      voiceIdealWpmMin: 100,
      voiceIdealWpmMax: 165,
      fillerPenaltyPerWord: 6,
      confidenceBase: 86,
      positivityBase: 48,
      minFaceVisibleRatio: 0.85,
      readingCueThreshold: 0.25
    }
  };

  const clamp = (val, min, max) => Math.max(min, Math.min(max, val));

  function stdDev(values) {
    if (!values || values.length < 2) return 0;
    const mean = values.reduce((a, b) => a + b, 0) / values.length;
    const variance = values.reduce((sum, v) => sum + (v - mean) * (v - mean), 0) / values.length;
    return Math.sqrt(variance);
  }

  function extractHeadAnglesDeg(matrixData) {
    if (!matrixData || matrixData.length < 16) return { yaw: 0, pitch: 0, signedYaw: 0, signedPitch: 0 };
    // MediaPipe trả ma trận 4x4 column-major (r02 = [8], r12 = [9], r22 = [10])
    const r02 = matrixData[8] ?? 0;
    const r12 = matrixData[9] ?? 0;
    const r22 = matrixData[10] ?? 1;
    const signedYaw = Math.atan2(r02, Math.max(0.0001, Math.abs(r22))) * (180 / Math.PI);
    const signedPitch = Math.atan2(-r12, Math.max(0.0001, Math.hypot(r02, r22))) * (180 / Math.PI);
    return {
      yaw: Math.abs(signedYaw),
      pitch: Math.abs(signedPitch),
      signedYaw,
      signedPitch
    };
  }

  function computeFramingScore(landmarks) {
    if (!landmarks || landmarks.length === 0) return 0;
    let minX = 1, maxX = 0, minY = 1, maxY = 0;
    for (let i = 0; i < landmarks.length; i += 4) {
      const p = landmarks[i];
      if (p.x < minX) minX = p.x;
      if (p.x > maxX) maxX = p.x;
      if (p.y < minY) minY = p.y;
      if (p.y > maxY) maxY = p.y;
    }
    const cx = (minX + maxX) / 2;
    const cy = (minY + maxY) / 2;
    const h = maxY - minY;
    // Khuôn mặt lý tưởng nằm gần tâm ngang (0.5), hơi cao nhẹ (0.45) và chiếm 25%-62% chiều cao khung
    const centerPenalty = Math.hypot(cx - 0.5, cy - 0.46) * 165;
    const sizePenalty = (h < 0.23) ? (0.23 - h) * 200 : (h > 0.68 ? (h - 0.68) * 165 : 0);
    // Phạt nhẹ khi mặt bị cắt sát mép trái/phải/trên/dưới khung hình
    const edgeClip = (minX < 0.04 || maxX > 0.96 || minY < 0.03 || maxY > 0.97) ? 14 : 0;
    return Math.round(clamp(100 - centerPenalty - sizePenalty - edgeClip, 20, 100));
  }

  function scoreFrameFromResult(result, weights) {
    const W = weights || DEFAULT_WEIGHTS;
    const hasFace = result && result.faceLandmarks && result.faceLandmarks.length > 0;
    if (!hasFace) {
      return {
        faceDetected: false,
        eyeContact: 0,
        confidence: 0,
        positivity: 0,
        framing: 0,
        yaw: 0,
        pitch: 0,
        eyeDown: 0,
        eyeSide: 0,
        smileRaw: 0,
        readingCue: false,
        label: 'Chưa thấy khuôn mặt',
        tone: 'muted'
      };
    }

    const bsMap = {};
    const cats = result.faceBlendshapes?.[0]?.categories || [];
    for (const c of cats) bsMap[c.categoryName] = c.score || 0;

    const dot = (mapSpec) => {
      let s = 0;
      for (const [k, wt] of Object.entries(mapSpec || {})) s += (bsMap[k] || 0) * wt;
      return s;
    };

    const { yaw, pitch, signedYaw, signedPitch } = extractHeadAnglesDeg(result.facialTransformationMatrixes?.[0]?.data);
    const hp = W.headPose || DEFAULT_WEIGHTS.headPose;
    const bw = W.blendshapeWeights || DEFAULT_WEIGHTS.blendshapeWeights;
    const fusion = W.multimodalFusion || DEFAULT_WEIGHTS.multimodalFusion;

    const eyeDown = dot(bw.eyeDown || DEFAULT_WEIGHTS.blendshapeWeights.eyeDown);
    const eyeSide = dot(bw.eyeSide || DEFAULT_WEIGHTS.blendshapeWeights.eyeSide);
    const eyeDev = dot(bw.eyeDeviation || DEFAULT_WEIGHTS.blendshapeWeights.eyeDeviation);

    const yawPenalty = yaw <= hp.idealYawDeg ? 0 : ((yaw - hp.idealYawDeg) / Math.max(1, hp.maxYawDeg - hp.idealYawDeg)) * 58;
    const pitchPenalty = pitch <= hp.idealPitchDeg ? 0 : ((pitch - hp.idealPitchDeg) / Math.max(1, hp.maxPitchDeg - hp.idealPitchDeg)) * 56;
    const downGazePenalty = Math.max(0, eyeDown - 0.16) * 85;
    const sideGazePenalty = Math.max(0, eyeSide - 0.18) * 65;

    // Dấu hiệu đọc giấy / nhìn xuống bàn / liếc màn hình phụ
    const downPitchThreshold = hp.readingDownPitchDeg || 10.5;
    const isLookingDown = eyeDown >= 0.30 || pitch >= downPitchThreshold;
    const isLookingAside = eyeSide >= 0.34 || yaw >= (hp.idealYawDeg + 6);
    const readingCue = isLookingDown || isLookingAside;

    const eyeContactRaw = 100 - yawPenalty - pitchPenalty - downGazePenalty - sideGazePenalty - eyeDev * 26;
    const eyeContact = Math.round(clamp(readingCue ? Math.min(eyeContactRaw, 62) : eyeContactRaw, 15, 100));

    const tension = dot(bw.tension || DEFAULT_WEIGHTS.blendshapeWeights.tension);
    const headPenalty = (yawPenalty + pitchPenalty) * 0.28 + (readingCue ? 10 : 0);
    const confBase = fusion.confidenceBase ?? 86;
    const confidence = Math.round(clamp(confBase - tension * 95 - headPenalty, 22, 100));

    const smileRaw = dot(bw.positivity || DEFAULT_WEIGHTS.blendshapeWeights.positivity);
    const posBase = fusion.positivityBase ?? 48;
    // Cười nhẹ tự nhiên (0.18-0.65) được điểm cao; mặt trung tính/đơ chỉ ở mức ~48-55đ
    const positivity = Math.round(clamp(posBase + Math.min(0.65, smileRaw) * 76 - tension * 24 - (readingCue ? 6 : 0), 22, 100));

    const framing = computeFramingScore(result.faceLandmarks[0]);

    let label = 'Tập trung & Bình tĩnh';
    let tone = 'info';
    if (isLookingDown) {
      label = 'Hạn chế nhìn xuống đọc ghi chú';
      tone = 'warning';
    } else if (isLookingAside) {
      label = 'Hướng mắt thêm về camera';
      tone = 'warning';
    } else if (tension >= 0.30) {
      label = 'Hơi căng thẳng — thả lỏng nhẹ';
      tone = 'warning';
    } else if (framing < 60) {
      label = 'Căn lại mặt vào giữa khung';
      tone = 'warning';
    } else if (confidence >= 76 && eyeContact >= 74 && positivity >= 64) {
      label = 'Tự tin & Thân thiện';
      tone = 'success';
    } else if (confidence >= 72 && eyeContact >= 72) {
      label = 'Tự tin & Tập trung';
      tone = 'success';
    }

    return {
      faceDetected: true,
      eyeContact,
      confidence,
      positivity,
      framing,
      yaw: Math.round(signedYaw * 10) / 10,
      pitch: Math.round(signedPitch * 10) / 10,
      eyeDown: Math.round(eyeDown * 100) / 100,
      eyeSide: Math.round(eyeSide * 100) / 100,
      smileRaw: Math.round(smileRaw * 100) / 100,
      readingCue,
      label,
      tone
    };
  }

  function computeVoiceDeliveryScore(voiceMetrics, fusionCfg) {
    if (!voiceMetrics || !voiceMetrics.wpm || voiceMetrics.wpm <= 0) return null;
    const wpm = Number(voiceMetrics.wpm);
    const fillers = Number(voiceMetrics.fillerCount || 0);
    let score = 92;
    if (wpm < fusionCfg.voiceIdealWpmMin) {
      score -= Math.min(35, (fusionCfg.voiceIdealWpmMin - wpm) * 0.65);
    } else if (wpm > fusionCfg.voiceIdealWpmMax) {
      score -= Math.min(35, (wpm - fusionCfg.voiceIdealWpmMax) * 0.55);
    }
    score -= Math.min(30, fillers * (fusionCfg.fillerPenaltyPerWord || 6));
    return Math.round(clamp(score, 30, 100));
  }

  function summarizeQuestionSamples(samples, voiceMetrics, questionIndex, weights) {
    const W = weights || DEFAULT_WEIGHTS;
    const allSamples = (samples || []).filter(Boolean);
    const detected = allSamples.filter(s => s.faceDetected);
    if (detected.length === 0) return null;

    const fusion = W.multimodalFusion || DEFAULT_WEIGHTS.multimodalFusion;
    const faceVisibleRatio = allSamples.length > 0 ? (detected.length / allSamples.length) : 1;
    const faceVisiblePct = Math.round(clamp(faceVisibleRatio * 100, 0, 100));

    const speaking = detected.filter(s => s.isSpeaking);
    const typing = detected.filter(s => !s.isSpeaking);
    const voiceIncluded = Boolean(voiceMetrics && Number(voiceMetrics.wpm || 0) > 0) || speaking.length >= 2;

    const avgOf = (arr, field) => arr.length > 0 ? arr.reduce((sum, x) => sum + Number(x[field] || 0), 0) / arr.length : 0;
    const blendField = (field) => {
      if (speaking.length >= 2 && typing.length > 0) {
        return avgOf(speaking, field) * W.sampling.speakingSampleWeight + avgOf(typing, field) * W.sampling.typingSampleWeight;
      }
      if (speaking.length >= 1) return avgOf(speaking, field);
      return avgOf(typing, field);
    };

    // Tính tỷ lệ khung hình mang dấu hiệu đọc giấy / liếc lệch (ưu tiên mẫu lúc đang nói)
    const cuePool = speaking.length >= 2 ? speaking : detected;
    const readingCueRatio = cuePool.length > 0
      ? cuePool.filter(s => s.readingCue).length / cuePool.length
      : 0;
    const readingCuePct = Math.round(clamp(readingCueRatio * 100, 0, 100));

    // Độ ổn định đầu (lắc đầu / xoay liên tục -> trừ nhẹ confidence)
    const yawStd = stdDev(cuePool.map(s => Number(s.yaw || 0)));
    const pitchStd = stdDev(cuePool.map(s => Number(s.pitch || 0)));
    const swayPenalty = (yawStd > 7 || pitchStd > 6)
      ? Math.min(12, Math.round((Math.max(0, yawStd - 7) + Math.max(0, pitchStd - 6)) * 1.1))
      : 0;

    // Độ tự nhiên biểu cảm khi nói (cười nhẹ/biểu cảm tự nhiên cộng nhẹ, đơ mặt hoàn toàn giảm nhẹ)
    const smileVals = cuePool.map(s => Number(s.smileRaw || 0));
    const smileMean = smileVals.length > 0 ? smileVals.reduce((a, b) => a + b, 0) / smileVals.length : 0;
    const smileStd = stdDev(smileVals);
    const flatAffectPenalty = (cuePool.length >= 4 && smileMean < 0.05 && smileStd < 0.02) ? 5 : 0;
    const naturalExpressBonus = (smileMean >= 0.14 && readingCueRatio <= 0.25) ? 4 : 0;

    // Khi sinh viên chỉ gõ bàn phím (không bật Micro), cộng bù nhẹ hơn trước (8đ) cho góc cúi nhìn phím
    const rawEye = blendField('eyeContact');
    let eyeContactPct = Math.round(clamp(voiceIncluded ? rawEye : (rawEye + (W.sampling.typingEyeBonus ?? 8)), 0, 100));
    let confidenceScore = Math.round(clamp(blendField('confidence') - swayPenalty - flatAffectPenalty + naturalExpressBonus, 20, 100));
    const positivityScore = Math.round(clamp(blendField('positivity') - flatAffectPenalty, 20, 100));
    let framingPct = Math.round(clamp(blendField('framing'), 20, 100));

    // Phạt nhẹ khi phát hiện đọc giấy/liếc màn hình phụ kéo dài trong lúc đang trình bày
    const readingThreshold = fusion.readingCueThreshold ?? 0.25;
    if (readingCueRatio > readingThreshold && (voiceIncluded || readingCueRatio >= 0.45)) {
      const excess = readingCueRatio - readingThreshold;
      const readingPenalty = Math.min(22, Math.round(excess * 38));
      eyeContactPct = Math.max(20, Math.min(eyeContactPct - Math.round(readingPenalty * 0.7), 66));
      confidenceScore = Math.max(25, Math.min(confidenceScore - Math.round(readingPenalty * 0.6), 70));
    }

    // Phạt tỷ lệ thuận khi khuôn mặt bị che / vắng khỏi khung hình đáng kể (< 85%)
    const minFaceVis = fusion.minFaceVisibleRatio ?? 0.85;
    if (faceVisibleRatio < minFaceVis) {
      const missScale = clamp(faceVisibleRatio / minFaceVis, 0.45, 1);
      framingPct = Math.round(framingPct * missScale);
      eyeContactPct = Math.round(eyeContactPct * (0.65 + 0.35 * missScale));
    }

    const fw = fusion.facialSubWeights;
    let facialScore = eyeContactPct * fw.eyeContact
      + confidenceScore * fw.confidence
      + positivityScore * fw.positivity
      + framingPct * fw.framing;

    if (faceVisibleRatio < minFaceVis) {
      facialScore = facialScore * (0.7 + 0.3 * (faceVisibleRatio / minFaceVis));
    }

    const voiceScore = computeVoiceDeliveryScore(voiceMetrics, fusion);
    let deliveryScore = voiceScore !== null
      ? Math.round(clamp(facialScore * fusion.withVoice.facialWeight + voiceScore * fusion.withVoice.voiceWeight, 0, 100))
      : Math.round(clamp(facialScore, 0, 100));

    // Giới hạn trần mềm khi đọc ghi chú quá nhiều hoặc vắng mặt nhiều để không bao giờ chấm oan thành "Tự tin"
    if (readingCueRatio >= 0.40) {
      deliveryScore = Math.min(deliveryScore, 68);
    }
    if (faceVisibleRatio < 0.70) {
      deliveryScore = Math.min(deliveryScore, 66);
    }

    // Chọn nhãn chủ đạo & nhận xét chéo thông minh Video + Audio
    let dominantLabel = 'Ổn định & Tập trung';
    let coachingHint = '';
    const meetsConfidentBar = deliveryScore >= 82 && eyeContactPct >= 72 && confidenceScore >= 72 && faceVisiblePct >= 85 && readingCuePct <= 25;

    if (faceVisiblePct < 75) {
      dominantLabel = 'Khuôn mặt chưa ổn định trong khung';
      coachingHint = `Khuôn mặt chỉ hiện rõ ${faceVisiblePct}% thời gian — hãy giữ thẳng đầu trước camera và tránh che mặt.`;
    } else if (readingCuePct >= 35) {
      dominantLabel = 'Hạn chế nhìn xuống đọc ghi chú';
      coachingHint = `Khoảng ${readingCuePct}% thời gian ánh mắt hướng xuống hoặc liếc ngang. Hãy tập trình bày theo ý chính và nhìn thẳng camera nhiều hơn.`;
    } else if (meetsConfidentBar) {
      dominantLabel = 'Tự tin & Tự nhiên';
      coachingHint = voiceScore !== null
        ? 'Nhịp nói và biểu cảm khuôn mặt phối hợp rất hài hòa.'
        : 'Biểu cảm bình tĩnh và tự nhiên. Thử bật Micro ở câu sau để luyện thêm giọng nói.';
    } else if (voiceMetrics && voiceMetrics.wpm > fusion.voiceIdealWpmMax && confidenceScore < 70) {
      dominantLabel = 'Hơi vội & Căng thẳng nhẹ';
      coachingHint = `Tốc độ nói (${voiceMetrics.wpm} từ/phút) hơi nhanh kèm cơ mặt căng — hít thở nhẹ và nói chậm lại khoảng 130–150 từ/phút.`;
    } else if (swayPenalty >= 6) {
      dominantLabel = 'Tư thế đầu chưa ổn định';
      coachingHint = 'Đầu di chuyển/lắc khá nhiều trong lúc trả lời; giữ tư thế vai và đầu ổn định sẽ tạo cảm giác chững chạc hơn.';
    } else if (eyeContactPct < 62 && voiceIncluded) {
      dominantLabel = 'Ít nhìn về camera';
      coachingHint = 'Khi trình bày bằng giọng nói, hãy hướng ánh mắt nhiều hơn về phía webcam.';
    } else if (positivityScore < 52) {
      dominantLabel = 'Biểu cảm hơi cứng / nghiêm túc';
      coachingHint = 'Gương mặt khá nghiêm túc; thả lỏng và mỉm cười nhẹ sẽ tạo thiện cảm tốt hơn.';
    } else {
      dominantLabel = 'Khá tự tin';
      coachingHint = 'Phong thái ổn định, tiếp tục giữ nhịp trình bày đều đặn.';
    }

    return {
      questionIndex: Number(questionIndex || 1),
      eyeContactPct,
      confidenceScore,
      positivityScore,
      framingPct,
      deliveryScore,
      faceVisiblePct,
      readingCuePct,
      speakingSamples: speaking.length,
      totalSamples: allSamples.length,
      voiceIncluded,
      wpm: voiceMetrics?.wpm || null,
      fillerCount: voiceMetrics?.fillerCount ?? null,
      dominantLabel,
      coachingHint
    };
  }

  class InterviewEmotionCoach {
    constructor(options = {}) {
      this.videoEl = options.videoEl || null;
      this.onUpdate = typeof options.onUpdate === 'function' ? options.onUpdate : () => {};
      this.weightsUrl = options.weightsUrl || '/js/emotion-weights.json';
      this.weights = DEFAULT_WEIGHTS;
      this.externalDriver = Boolean(options.externalDriver);
      this.landmarker = null;
      this.initializing = false;
      this.running = false;
      this.isSpeaking = false;
      this.timerId = null;
      this.samples = [];
      this.lastVideoTime = -1;
      this.lastIngestTs = 0;
      this._onVisChange = () => {
        if (!this.running || this.externalDriver) return;
        if (document.hidden) {
          if (this.timerId) { clearTimeout(this.timerId); this.timerId = null; }
        } else {
          this._scheduleNext();
        }
      };
    }

    async loadWeights() {
      if (typeof fetch !== 'function') return;
      try {
        const resp = await fetch(this.weightsUrl, { cache: 'no-cache' });
        if (resp.ok) {
          const json = await resp.json();
          if (json && json.blendshapeWeights && json.multimodalFusion) {
            this.weights = json;
          }
        }
      } catch {
        // Giữ DEFAULT_WEIGHTS nếu không tải được JSON
      }
    }

    async ensureModel() {
      if (this.landmarker) return true;
      if (this.initializing) return false;
      this.initializing = true;
      this.onUpdate({ ready: false, label: 'Đang nạp AI nhận diện biểu cảm...', tone: 'info' });

      await this.loadWeights();

      // Ưu tiên tuyệt đối tài nguyên tự host cục bộ (chạy 100% offline không cần Internet), dự phòng CDN
      const sources = [
        {
          base: '/lib/mediapipe',
          modelAssetPath: '/lib/mediapipe/models/face_landmarker.task'
        },
        {
          base: '/lib/mediapipe',
          modelAssetPath: '/lib/mediapipe/face_landmarker.task'
        },
        {
          base: 'https://cdn.jsdelivr.net/npm/@mediapipe/tasks-vision@0.10.18',
          modelAssetPath: 'https://storage.googleapis.com/mediapipe-models/face_landmarker/face_landmarker/float16/1/face_landmarker.task'
        },
        {
          base: 'https://unpkg.com/@mediapipe/tasks-vision@0.10.18',
          modelAssetPath: 'https://storage.googleapis.com/mediapipe-models/face_landmarker/face_landmarker/float16/1/face_landmarker.task'
        }
      ];

      for (const src of sources) {
        try {
          // Dùng Function wrapper để giữ an toàn cú pháp khi chạy unit test Node/vm
          const dynamicImport = new Function('u', 'return import(u);');
          const visionMod = await dynamicImport(`${src.base}/vision_bundle.mjs`);
          const FilesetResolver = visionMod.FilesetResolver || visionMod.default?.FilesetResolver;
          const FaceLandmarker = visionMod.FaceLandmarker || visionMod.default?.FaceLandmarker;
          if (!FilesetResolver || !FaceLandmarker) continue;

          const fileset = await FilesetResolver.forVisionTasks(`${src.base}/wasm`);
          const modelAssetPath = src.modelAssetPath;

          try {
            this.landmarker = await FaceLandmarker.createFromOptions(fileset, {
              baseOptions: { modelAssetPath, delegate: 'GPU' },
              runningMode: 'VIDEO',
              numFaces: 1,
              outputFaceBlendshapes: true,
              outputFacialTransformationMatrixes: true
            });
          } catch {
            // Fallback sang CPU nếu trình duyệt/laptop không hỗ trợ WebGL2 GPU delegate
            this.landmarker = await FaceLandmarker.createFromOptions(fileset, {
              baseOptions: { modelAssetPath, delegate: 'CPU' },
              runningMode: 'VIDEO',
              numFaces: 1,
              outputFaceBlendshapes: true,
              outputFacialTransformationMatrixes: true
            });
          }

          this.initializing = false;
          this.onUpdate({ ready: true, label: 'Sẵn sàng phân tích phong thái', tone: 'info' });
          return true;
        } catch {
          // Thử nguồn tiếp theo
        }
      }

      this.initializing = false;
      this.onUpdate({ ready: false, label: 'WebCam đang bật (chế độ gương)', tone: 'muted' });
      return false;
    }

    async start() {
      if (this.running) return;
      this.running = true;
      await this.loadWeights();
      if (this.externalDriver) {
        this.onUpdate({ ready: true, label: 'Sẵn sàng phân tích phong thái', tone: 'info' });
        return;
      }
      if (!this.videoEl) {
        this.running = false;
        return;
      }
      if (typeof document !== 'undefined') {
        document.addEventListener('visibilitychange', this._onVisChange);
      }
      const ok = await this.ensureModel();
      if (ok && this.running) {
        this._scheduleNext(300);
      }
    }

    stop() {
      this.running = false;
      this.isSpeaking = false;
      this.lastIngestTs = 0;
      if (typeof document !== 'undefined') {
        document.removeEventListener('visibilitychange', this._onVisChange);
      }
      if (this.timerId) {
        clearTimeout(this.timerId);
        this.timerId = null;
      }
    }

    setSpeaking(speaking) {
      this.isSpeaking = Boolean(speaking);
    }

    /**
     * Tiếp nhận kết quả MediaPipe FaceLandmarker từ trình điều khiển dùng chung (ví dụ interview-webcam.js)
     * để tránh nạp 2 lần mô hình WASM 3.6MB mà vẫn giữ đúng nhịp lấy mẫu ~800ms và tự dừng khi ẩn tab.
     */
    ingestResult(result, nowMs) {
      if (!this.running) return null;
      if (typeof document !== 'undefined' && document.hidden) return null;
      const now = typeof nowMs === 'number' ? nowMs : Date.now();
      const interval = this.weights.sampling?.intervalMs || 800;
      if (this.lastIngestTs > 0 && (now - this.lastIngestTs) < interval) {
        return null;
      }
      this.lastIngestTs = now;

      const frame = scoreFrameFromResult(result, this.weights);
      frame.isSpeaking = this.isSpeaking;
      frame.ts = now;
      if (this.samples.length < 250) {
        this.samples.push(frame);
      }
      const payload = {
        ready: true,
        isSpeaking: this.isSpeaking,
        ...frame
      };
      this.onUpdate(payload);
      return payload;
    }

    _scheduleNext(delayMs) {
      if (!this.running || (typeof document !== 'undefined' && document.hidden)) return;
      const wait = typeof delayMs === 'number' ? delayMs : (this.weights.sampling?.intervalMs || 800);
      this.timerId = setTimeout(() => this._tick(), wait);
    }

    _tick() {
      if (!this.running || (typeof document !== 'undefined' && document.hidden) || !this.landmarker || !this.videoEl) return;
      try {
        if (this.videoEl.readyState >= 2 && this.videoEl.videoWidth > 0 && this.videoEl.currentTime !== this.lastVideoTime) {
          this.lastVideoTime = this.videoEl.currentTime;
          const res = this.landmarker.detectForVideo(this.videoEl, performance.now());
          const frame = scoreFrameFromResult(res, this.weights);
          frame.isSpeaking = this.isSpeaking;
          frame.ts = Date.now();
          // Giới hạn tối đa 250 mẫu mỗi câu (~3.3 phút) để tối ưu RAM
          if (this.samples.length < 250) {
            this.samples.push(frame);
          }
          this.onUpdate({
            ready: true,
            isSpeaking: this.isSpeaking,
            ...frame
          });
        }
      } catch {
        // Bỏ qua lỗi từng khung hình lẻ để không làm gián đoạn phỏng vấn
      }
      this._scheduleNext();
    }

    consumeQuestionSummary(voiceMetrics, questionIndex) {
      const summary = summarizeQuestionSamples(this.samples, voiceMetrics, questionIndex, this.weights);
      this.samples = [];
      return summary;
    }

    clearSamples() {
      this.samples = [];
      this.lastIngestTs = 0;
    }
  }

  // Xuất API cho trình duyệt và cho Node test kiểm thử độc lập
  const exported = {
    InterviewEmotionCoach,
    scoreFrameFromResult,
    computeVoiceDeliveryScore,
    summarizeQuestionSamples,
    extractHeadAnglesDeg,
    computeFramingScore,
    DEFAULT_WEIGHTS
  };
  if (typeof module !== 'undefined' && module.exports) {
    module.exports = exported;
  } else {
    global.SmartCvEmotionCoach = exported;
  }
})(typeof window !== 'undefined' ? window : globalThis);
