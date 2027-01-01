/**
 * SmartCV Enterprise Strict Proctoring Engine (MediaPipe FaceLandmarker numFaces = 2)
 * - Tách riêng hoàn toàn khỏi `interview-emotion-coach.js` (không chấm cảm xúc / nụ cười).
 * - Giám sát 5 hành vi gian lận KHÁCH QUAN bằng bộ lọc thời gian liên tục & cooldown 12 giây chống bắt oan:
 *   1. multi_face (-20đ): >= 2 khuôn mặt liên tục >= 2s
 *   2. face_absent (-15đ): không thấy khuôn mặt / che camera liên tục >= 5s
 *   3. camera_lost (-25đ): ngắt luồng camera giữa chừng -> che đề & đếm ngược khóa bài
 *   4. gaze_offscreen (-8đ): quay đầu |yaw| > 26° hoặc liếc ngang mạnh liên tục >= 4s
 *   5. looking_down (-8đ): cúi đầu & mắt nhìn xuống liên tục >= 5s KHI KHÔNG GÕ PHÍM (tránh bắt oan lúc gõ code)
 * - Tự chụp ảnh JPEG nén nhỏ (320x240, quality 0.55) đúng khoảnh khắc xảy ra vi phạm để HR kiểm chứng trực quan.
 */
(function (global) {
  'use strict';

  const SAMPLE_MS = 500;       // 2 FPS nhẹ CPU
  const COOLDOWN_MS = 12000;   // 12 giây giãn cách giữa 2 lần phạt cùng loại
  const MODEL_PATH = '/lib/mediapipe/models/face_landmarker.task';

  function extractAngles(matrixData) {
    if (!matrixData || matrixData.length < 16) return { yaw: 0, signedPitch: 0 };
    const r02 = matrixData[8] ?? 0;
    const r12 = matrixData[9] ?? 0;
    const r22 = matrixData[10] ?? 1;
    const signedYaw = Math.atan2(r02, Math.max(0.0001, Math.abs(r22))) * (180 / Math.PI);
    const signedPitch = Math.atan2(-r12, Math.max(0.0001, Math.hypot(r02, r22))) * (180 / Math.PI);
    return { yaw: Math.abs(signedYaw), signedPitch };
  }

  function playAlertBeep() {
    try {
      const Ctx = global.AudioContext || global.webkitAudioContext;
      if (!Ctx) return;
      const ctx = new Ctx();
      const osc = ctx.createOscillator();
      const gain = ctx.createGain();
      osc.type = 'sine';
      osc.frequency.value = 880;
      gain.gain.value = 0.08;
      osc.connect(gain);
      gain.connect(ctx.destination);
      osc.start();
      setTimeout(() => { osc.stop(); ctx.close(); }, 180);
    } catch {}
  }

  function captureCompressedSnapshot(videoEl) {
    try {
      if (!videoEl || videoEl.readyState < 2 || !videoEl.videoWidth) return null;
      const canvas = document.createElement('canvas');
      canvas.width = 320;
      canvas.height = 240;
      const ctx = canvas.getContext('2d');
      ctx.drawImage(videoEl, 0, 0, canvas.width, canvas.height);
      return canvas.toDataURL('image/jpeg', 0.55);
    } catch {
      return null;
    }
  }

  function createEnterpriseProctor(opts) {
    let videoEl = opts.videoEl;
    const onViolation = opts.onViolation || function () {};
    const onStatusUpdate = opts.onStatusUpdate || function () {};
    const onCameraLost = opts.onCameraLost || function () {};

    function setVideoElement(el) {
      if (el) videoEl = el;
    }

    let stream = null;
    let landmarker = null;
    let timer = null;
    let running = false;
    let lastKeypressMs = 0;

    // Bộ đếm khung hình liên tiếp cho từng loại hành vi (mỗi khung = 500ms)
    const streaks = { multi_face: 0, face_absent: 0, gaze_offscreen: 0, looking_down: 0 };
    const lastFiredAt = { multi_face: 0, face_absent: 0, gaze_offscreen: 0, looking_down: 0 };

    function markTypingActivity() {
      lastKeypressMs = Date.now();
    }

    function canFire(key) {
      return (Date.now() - (lastFiredAt[key] || 0)) >= COOLDOWN_MS;
    }

    function fire(key, severity, penalty, detail, beep) {
      if (!canFire(key)) return;
      lastFiredAt[key] = Date.now();
      if (beep) playAlertBeep();
      const snap = captureCompressedSnapshot(videoEl);
      onViolation({ type: key, severity, penalty, detail, snapshotDataUrl: snap });
    }

    async function initCameraAndModel() {
      stream = await navigator.mediaDevices.getUserMedia({
        video: { width: { ideal: 480 }, height: { ideal: 360 }, facingMode: 'user' },
        audio: false
      });
      if (videoEl) {
        videoEl.srcObject = stream;
        await videoEl.play();
      }

      // Giám sát tắt/ngắt camera đột ngột giữa bài thi
      const vTrack = stream.getVideoTracks()[0];
      if (vTrack) {
        vTrack.onended = () => { if (running) onCameraLost('Luồng camera bị ngắt giữa bài thi.'); };
        vTrack.onmute = () => { if (running) onCameraLost('Camera bị tạm dừng hoặc che ngắt tín hiệu.'); };
      }

      // Nạp MediaPipe FaceLandmarker tự host 100% offline với numFaces = 2
      try {
        const visionMod = await import('/lib/mediapipe/vision_bundle.mjs');
        const fileset = await visionMod.FilesetResolver.forVisionTasks('/lib/mediapipe/wasm');
        landmarker = await visionMod.FaceLandmarker.createFromOptions(fileset, {
          baseOptions: { modelAssetPath: MODEL_PATH, delegate: 'GPU' },
          runningMode: 'VIDEO',
          numFaces: 2,
          outputFaceBlendshapes: true,
          outputFacialTransformationMatrixes: true
        });
      } catch {
        // Fallback CPU nếu máy không hỗ trợ WebGL GPU delegate
        try {
          const visionMod = await import('/lib/mediapipe/vision_bundle.mjs');
          const fileset = await visionMod.FilesetResolver.forVisionTasks('/lib/mediapipe/wasm');
          landmarker = await visionMod.FaceLandmarker.createFromOptions(fileset, {
            baseOptions: { modelAssetPath: MODEL_PATH, delegate: 'CPU' },
            runningMode: 'VIDEO',
            numFaces: 2,
            outputFaceBlendshapes: true,
            outputFacialTransformationMatrixes: true
          });
        } catch {
          landmarker = null;
        }
      }
      return true;
    }

    function tick() {
      if (!running || !videoEl || videoEl.readyState < 2) return;
      const track = stream && stream.getVideoTracks()[0];
      if (!track || track.readyState !== 'live' || !track.enabled) {
        onCameraLost('Camera không còn hoạt động trong lúc làm bài.');
        return;
      }
      if (!landmarker) {
        onStatusUpdate({ tone: 'ok', text: 'Camera đang giám sát' });
        return;
      }

      let res = null;
      try {
        res = landmarker.detectForVideo(videoEl, performance.now());
      } catch {
        return;
      }

      const faces = (res && res.faceLandmarks) ? res.faceLandmarks.length : 0;

      // 1. Xuất hiện >= 2 khuôn mặt liên tục >= 2.0 giây (4 khung)
      if (faces >= 2) {
        streaks.multi_face++;
        streaks.face_absent = 0;
        onStatusUpdate({ tone: 'danger', text: `Cảnh báo: phát hiện ${faces} khuôn mặt!` });
        if (streaks.multi_face >= 4) {
          fire('multi_face', 'critical', 20, `Phát hiện ${faces} khuôn mặt cùng lúc trong khung hình (nghi vấn có người hỗ trợ).`, true);
          streaks.multi_face = 0;
        }
        return;
      }
      streaks.multi_face = 0;

      // 2. Rời khung hình / che camera liên tục >= 5.0 giây (10 khung)
      if (faces === 0) {
        streaks.face_absent++;
        streaks.gaze_offscreen = 0;
        streaks.looking_down = 0;
        onStatusUpdate({ tone: 'danger', text: 'Không thấy khuôn mặt trong khung hình!' });
        if (streaks.face_absent >= 10) {
          fire('face_absent', 'critical', 15, 'Không nhận diện được khuôn mặt trong khung hình quá 5 giây liên tiếp.', true);
          streaks.face_absent = 0;
        }
        return;
      }
      streaks.face_absent = 0;

      // Đọc góc quay đầu & hướng mắt từ khuôn mặt chính
      const { yaw, signedPitch } = extractAngles(res.facialTransformationMatrixes?.[0]?.data);
      const bsMap = {};
      for (const c of (res.faceBlendshapes?.[0]?.categories || [])) {
        bsMap[c.categoryName] = c.score || 0;
      }
      const eyeSide = ((bsMap.eyeLookOutLeft || 0) + (bsMap.eyeLookOutRight || 0) + (bsMap.eyeLookInLeft || 0) + (bsMap.eyeLookInRight || 0)) / 2;
      const eyeDown = ((bsMap.eyeLookDownLeft || 0) + (bsMap.eyeLookDownRight || 0)) / 2;

      // 3. Quay đầu / liếc màn hình phụ liên tục >= 4.0 giây (8 khung)
      if (yaw > 26 || eyeSide > 0.45) {
        streaks.gaze_offscreen++;
        onStatusUpdate({ tone: 'warning', text: 'Vui lòng nhìn thẳng vào màn hình làm bài' });
        if (streaks.gaze_offscreen >= 8) {
          fire('gaze_offscreen', 'warning', 8, `Phát hiện quay đầu / liếc lệch khỏi màn hình kéo dài (yaw=${Math.round(yaw)}°).`, false);
          streaks.gaze_offscreen = 0;
        }
      } else {
        streaks.gaze_offscreen = 0;
      }

      // 4. Cúi nhìn điện thoại / tài liệu kéo dài >= 5.0 giây (10 khung) KHI KHÔNG GÕ PHÍM
      const isActivelyTyping = (Date.now() - lastKeypressMs) <= 3000;
      if (!isActivelyTyping && signedPitch > 16 && eyeDown > 0.42) {
        streaks.looking_down++;
        onStatusUpdate({ tone: 'warning', text: 'Phát hiện cúi nhìn xuống dưới kéo dài' });
        if (streaks.looking_down >= 10) {
          fire('looking_down', 'warning', 8, 'Phát hiện cúi đầu & nhìn xuống dưới kéo dài khi không thao tác gõ phím.', false);
          streaks.looking_down = 0;
        }
      } else {
        streaks.looking_down = 0;
      }

      if (streaks.gaze_offscreen === 0 && streaks.looking_down === 0) {
        onStatusUpdate({ tone: 'ok', text: 'Giám sát bình thường · 1 khuôn mặt' });
      }
    }

    function isFrameDarkOrBlocked(el) {
      try {
        if (!el || el.readyState < 2 || !el.videoWidth) return true;
        const c = document.createElement('canvas');
        c.width = 48;
        c.height = 36;
        const ctx = c.getContext('2d');
        ctx.drawImage(el, 0, 0, 48, 36);
        const data = ctx.getImageData(0, 0, 48, 36).data;
        let sum = 0, sumSq = 0;
        const n = data.length / 4;
        for (let i = 0; i < data.length; i += 4) {
          const lum = 0.299 * data[i] + 0.587 * data[i + 1] + 0.114 * data[i + 2];
          sum += lum;
          sumSq += lum * lum;
        }
        const mean = sum / n;
        const std = Math.sqrt(Math.max(0, sumSq / n - mean * mean));
        return mean < 18 || std < 6;
      } catch {
        return false;
      }
    }

    function probePreviewFace() {
      if (!videoEl || videoEl.readyState < 2 || !videoEl.videoWidth) {
        return { ready: false, faceCount: 0, blocked: true, hasModel: !!landmarker };
      }
      const blocked = isFrameDarkOrBlocked(videoEl);
      if (!landmarker) {
        return { ready: true, faceCount: blocked ? 0 : 1, blocked, hasModel: false };
      }
      try {
        const res = landmarker.detectForVideo(videoEl, performance.now());
        const faces = (res && res.faceLandmarks) ? res.faceLandmarks.length : 0;
        return { ready: true, faceCount: faces, blocked, hasModel: true };
      } catch {
        return { ready: true, faceCount: 0, blocked, hasModel: true };
      }
    }

    function start() {
      if (running) return;
      running = true;
      timer = setInterval(tick, SAMPLE_MS);
    }

    function stop() {
      running = false;
      if (timer) { clearInterval(timer); timer = null; }
      if (stream) {
        stream.getTracks().forEach(t => t.stop());
        stream = null;
      }
    }

    return {
      initCameraAndModel,
      setVideoElement,
      probePreviewFace,
      isFrameDarkOrBlocked,
      start,
      stop,
      markTypingActivity,
      captureNow: () => captureCompressedSnapshot(videoEl)
    };
  }

  global.createEnterpriseProctor = createEnterpriseProctor;
})(window);
