import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { execFileSync } from 'node:child_process';
import { createRequire } from 'node:module';

const require = createRequire(import.meta.url);
const repoRoot = process.cwd();

function readText(relPath) {
    return fs.readFileSync(path.join(repoRoot, relPath), 'utf8');
}

// =============================================================================
// KIỂM THỬ HỒI QUY SMARTCV-83: MULTIMODAL DELIVERY COACH (FACS 52) & RADAR 5 TRỤC
// =============================================================================

test('P2-1. emotion-weights.json (v1.1.0) và interview-emotion-coach.js hợp lệ, đúng cấu trúc FACS 52 chiều', () => {
    const weights = JSON.parse(readText('wwwroot/js/emotion-weights.json'));
    assert.equal(weights.version, '1.1.0');
    assert.ok(weights.sampling.intervalMs >= 500, 'Nhịp lấy mẫu phải >= 500ms để tiết kiệm CPU');
    assert.equal(
        Number((weights.multimodalFusion.withVoice.facialWeight + weights.multimodalFusion.withVoice.voiceWeight).toFixed(2)),
        1.0,
        'Tổng trọng số Video + Voice phải bằng 1.0'
    );
    execFileSync(process.execPath, ['--check', path.join(repoRoot, 'wwwroot/js/interview-emotion-coach.js')], { stdio: 'pipe' });
    execFileSync(process.execPath, ['--check', path.join(repoRoot, 'wwwroot/js/interview-emotion-radar.js')], { stdio: 'pipe' });
    execFileSync(process.execPath, ['--check', path.join(repoRoot, 'wwwroot/js/interview-webcam.js')], { stdio: 'pipe' });
});

test('P2-2. Kiểm thử thuật toán phân tích khung hình FACS: mặt tự tin vs mặt căng thẳng vs không thấy mặt', () => {
    const coach = require(path.join(repoRoot, 'wwwroot/js/interview-emotion-coach.js'));

    // Không thấy khuôn mặt
    const noFace = coach.scoreFrameFromResult({ faceLandmarks: [] });
    assert.equal(noFace.faceDetected, false);
    assert.equal(noFace.confidence, 0);

    // Tạo landmark nằm giữa khung hình
    const centeredLandmarks = Array.from({ length: 40 }, (_, i) => ({
        x: 0.35 + (i % 5) * 0.075,
        y: 0.25 + Math.floor(i / 5) * 0.06
    }));
    const identityMatrix = [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1];

    // Kịch bản 1: Nhìn thẳng camera, cười nhẹ tự nhiên, không nhíu mày -> Tự tin & Thân thiện
    const confident = coach.scoreFrameFromResult({
        faceLandmarks: [centeredLandmarks],
        facialTransformationMatrixes: [{ data: identityMatrix }],
        faceBlendshapes: [{
            categories: [
                { categoryName: 'mouthSmileLeft', score: 0.45 },
                { categoryName: 'mouthSmileRight', score: 0.45 },
                { categoryName: 'browDownLeft', score: 0.04 },
                { categoryName: 'browDownRight', score: 0.04 }
            ]
        }]
    });
    assert.equal(confident.faceDetected, true);
    assert.ok(confident.eyeContact >= 85, `EyeContact phải cao, nhận ${confident.eyeContact}`);
    assert.ok(confident.confidence >= 80, `Confidence phải cao, nhận ${confident.confidence}`);
    assert.ok(confident.positivity >= 70, `Positivity phải cao, nhận ${confident.positivity}`);
    assert.equal(confident.tone, 'success');

    // Kịch bản 2: Nhíu mày mạnh, mím môi căng thẳng -> điểm Confidence giảm rõ rệt
    const tense = coach.scoreFrameFromResult({
        faceLandmarks: [centeredLandmarks],
        facialTransformationMatrixes: [{ data: identityMatrix }],
        faceBlendshapes: [{
            categories: [
                { categoryName: 'browDownLeft', score: 0.75 },
                { categoryName: 'browDownRight', score: 0.75 },
                { categoryName: 'mouthPressLeft', score: 0.6 },
                { categoryName: 'mouthPressRight', score: 0.6 }
            ]
        }]
    });
    assert.ok(tense.confidence < confident.confidence - 25, 'Mặt căng thẳng phải thấp điểm hơn mặt tự tin rõ rệt');
    assert.equal(tense.tone, 'warning');
});

test('P2-3. Kiểm thử kết hợp đa phương thức (Webcam + Micro) và cơ chế nới lỏng khi chỉ gõ phím', () => {
    const coach = require(path.join(repoRoot, 'wwwroot/js/interview-emotion-coach.js'));

    // Kịch bản A: Chỉ gõ bàn phím (nhìn xuống nhẹ eyeContact=55, không bật Micro) -> được cộng bù nhẹ typingEyeBonus (+8 = 63)
    const typingOnlySamples = [
        { faceDetected: true, isSpeaking: false, eyeContact: 55, confidence: 78, positivity: 65, framing: 85 },
        { faceDetected: true, isSpeaking: false, eyeContact: 55, confidence: 80, positivity: 65, framing: 85 }
    ];
    const typingRes = coach.summarizeQuestionSamples(typingOnlySamples, null, 1);
    assert.equal(typingRes.voiceIncluded, false);
    assert.equal(typingRes.eyeContactPct, 63, 'Khi gõ phím phải được cộng bù nhẹ góc cúi nhìn phím (+8)');

    // Kịch bản B: Kết hợp Micro (nói tự nhiên 135 WPM, 0 từ thừa, lúc nói nhìn camera tốt 88%)
    const speakingSamples = [
        { faceDetected: true, isSpeaking: false, eyeContact: 50, confidence: 70, positivity: 60, framing: 80 },
        { faceDetected: true, isSpeaking: true, eyeContact: 88, confidence: 86, positivity: 78, framing: 90 },
        { faceDetected: true, isSpeaking: true, eyeContact: 90, confidence: 88, positivity: 80, framing: 90 }
    ];
    const goodVoiceRes = coach.summarizeQuestionSamples(speakingSamples, { wpm: 135, fillerCount: 0 }, 2);
    assert.equal(goodVoiceRes.voiceIncluded, true);
    assert.ok(goodVoiceRes.eyeContactPct >= 80, 'Phải ưu tiên trọng số 80%+ các mẫu khi đang nói');
    assert.ok(goodVoiceRes.deliveryScore >= 82, `Điểm phong thái tổng hợp phải cao (>=82), nhận ${goodVoiceRes.deliveryScore}`);

    // Kịch bản C: Nói quá nhanh (195 WPM) + nhiều từ thừa (5 từ) + hơi căng thẳng -> điểm tổng hợp giảm & có gợi ý nói chậm
    const rushedSamples = [
        { faceDetected: true, isSpeaking: true, eyeContact: 72, confidence: 62, positivity: 58, framing: 80 },
        { faceDetected: true, isSpeaking: true, eyeContact: 70, confidence: 60, positivity: 58, framing: 80 }
    ];
    const rushedRes = coach.summarizeQuestionSamples(rushedSamples, { wpm: 195, fillerCount: 5 }, 3);
    assert.ok(rushedRes.deliveryScore < goodVoiceRes.deliveryScore - 15);
    assert.match(rushedRes.coachingHint, /chậm lại|130–150/i);
});

test('P2-4. Đảm bảo giao diện & backend tuân thủ nguyên tắc tự luyện (không gán nhãn gian lận) và nối đủ API', () => {
    const coachJs = readText('wwwroot/js/interview-emotion-coach.js');
    const webcamJs = readText('wwwroot/js/interview-webcam.js');
    const chatView = readText('Views/Interview/PracticeChat.cshtml');
    const widgetView = readText('Views/Interview/_WebcamInterviewWidget.cshtml');
    const radarView = readText('Views/Interview/_EmotionRadarCard.cshtml');
    const ivCtrl = readText('Controllers/InterviewController.cs');
    const adminCtrl = readText('Controllers/AdminController.cs');
    const dtoCs = readText('Models/Dtos/EmotionDeliveryDtos.cs');

    assert.doesNotMatch(chatView, /gian lận/i, 'Không được gắn nhãn gian lận trong phòng tự luyện');
    assert.doesNotMatch(widgetView, /gian lận/i, 'Không được gắn nhãn gian lận trong widget Webcam');
    assert.doesNotMatch(radarView, /gian lận/i, 'Không được gắn nhãn gian lận trên báo cáo Radar');
    assert.match(chatView, /interview-emotion-coach\.js/);
    assert.match(chatView, /setSpeaking\(true\)/);
    assert.match(chatView, /consumeQuestionSummary/);
    assert.match(chatView, /startAutoWebcam/);
    assert.match(chatView, /_EmotionRadarCard/);
    assert.match(webcamJs, /ingestResult/);
    assert.match(ivCtrl, /EnableEmotionTracking/);
    assert.match(ivCtrl, /emotionMetricsJson/);
    // Công tắc Webcam được gom duy nhất về Tab 3 (SaveInterviewConfig -> InterviewConfigService)
    assert.match(adminCtrl, /SaveInterviewConfig/);
    assert.match(readText('Services/InterviewConfigService.cs'), /EnableEmotionTracking/);
    assert.match(dtoCs, /class EmotionSessionSummary/);
    assert.ok(coachJs.includes('FaceLandmarker'));
});

test('P2-13. Thuật toán Webcam FACS siết nhẹ đa chiều: bắt đọc giấy, che mặt, lắc đầu và giữ điểm cao khi nhìn thẳng tự tin', () => {
    const coach = require(path.join(repoRoot, 'wwwroot/js/interview-emotion-coach.js'));
    const weights = JSON.parse(readText('wwwroot/js/emotion-weights.json'));

    const centeredLandmarks = [
        { x: 0.36, y: 0.25 }, { x: 0.64, y: 0.25 },
        { x: 0.36, y: 0.67 }, { x: 0.64, y: 0.67 }
    ];
    const makeMatrix = (yawDeg, pitchDeg) => {
        const y = (yawDeg * Math.PI) / 180;
        const p = (pitchDeg * Math.PI) / 180;
        const arr = new Array(16).fill(0);
        arr[0] = 1; arr[5] = 1; arr[15] = 1;
        arr[8] = Math.sin(y) * Math.cos(p);
        arr[9] = -Math.sin(p);
        arr[10] = Math.cos(y) * Math.cos(p);
        return arr;
    };
    const makeRes = (cats, yawDeg = 0, pitchDeg = 0) => ({
        faceLandmarks: [centeredLandmarks],
        faceBlendshapes: [{ categories: Object.entries(cats).map(([categoryName, score]) => ({ categoryName, score })) }],
        facialTransformationMatrixes: [{ data: makeMatrix(yawDeg, pitchDeg) }]
    });

    // 1. Nhìn thẳng tự tin + cười nhẹ + nói trôi chảy
    const goodSamples = Array.from({ length: 8 }, () => ({
        ...coach.scoreFrameFromResult(makeRes({ mouthSmileLeft: 0.32, mouthSmileRight: 0.32, cheekSquintLeft: 0.15, cheekSquintRight: 0.15 }, 3, 2), weights),
        isSpeaking: true
    }));
    const goodSum = coach.summarizeQuestionSamples(goodSamples, { wpm: 138, fillerCount: 0 }, 1, weights);
    assert.ok(goodSum.deliveryScore >= 82, `Kỳ vọng tự tin >= 82đ, nhận ${goodSum.deliveryScore}`);
    assert.equal(goodSum.dominantLabel, 'Tự tin & Tự nhiên');
    assert.equal(goodSum.faceVisiblePct, 100);
    assert.equal(goodSum.readingCuePct, 0);

    // 2. Cầm giấy đọc (cúi đầu pitch 16° + mắt liếc xuống 0.55) -> KHÔNG được gán nhãn Tự tin
    const paperSamples = Array.from({ length: 8 }, () => ({
        ...coach.scoreFrameFromResult(makeRes({ eyeLookDownLeft: 0.55, eyeLookDownRight: 0.55, mouthSmileLeft: 0.08, mouthSmileRight: 0.08 }, 4, 16), weights),
        isSpeaking: true
    }));
    const paperSum = coach.summarizeQuestionSamples(paperSamples, { wpm: 140, fillerCount: 0 }, 1, weights);
    assert.ok(paperSum.deliveryScore <= 68, `Đọc giấy không được vượt 68đ, nhận ${paperSum.deliveryScore}`);
    assert.ok(paperSum.readingCuePct >= 80, `Kỳ vọng readingCuePct >= 80%, nhận ${paperSum.readingCuePct}`);
    assert.notEqual(paperSum.dominantLabel, 'Tự tin & Tự nhiên');

    // 3. Che mặt / vắng mặt 40% thời gian -> FaceVisiblePct phải ~60% và kéo điểm xuống
    const hiddenSamples = [
        ...goodSamples.slice(0, 6),
        ...Array.from({ length: 4 }, () => ({ ...coach.scoreFrameFromResult({ faceLandmarks: [] }, weights), isSpeaking: true }))
    ];
    const hiddenSum = coach.summarizeQuestionSamples(hiddenSamples, { wpm: 135, fillerCount: 0 }, 1, weights);
    assert.equal(hiddenSum.faceVisiblePct, 60);
    assert.ok(hiddenSum.deliveryScore <= 66, `Vắng mặt 40% không được vượt 66đ, nhận ${hiddenSum.deliveryScore}`);

    // 4. Lắc đầu liên tục + căng thẳng
    const swaySamples = [-20, 18, -19, 20, -16, 17].map(deg => ({
        ...coach.scoreFrameFromResult(makeRes({ browDownLeft: 0.45, browDownRight: 0.45, mouthPressLeft: 0.35, mouthPressRight: 0.35 }, deg, 4), weights),
        isSpeaking: true
    }));
    const swaySum = coach.summarizeQuestionSamples(swaySamples, { wpm: 178, fillerCount: 3 }, 1, weights);
    assert.ok(swaySum.confidenceScore < 65, `Lắc đầu + căng thẳng phải < 65đ tự tin, nhận ${swaySum.confidenceScore}`);
});

test('P2-16. Tài nguyên MediaPipe + Chart.js tự host offline đầy đủ và nối biểu đồ Radar 5 trục', () => {
    const requiredAssets = [
        'wwwroot/lib/mediapipe/vision_bundle.mjs',
        'wwwroot/lib/mediapipe/models/face_landmarker.task',
        'wwwroot/lib/mediapipe/wasm/vision_wasm_internal.js',
        'wwwroot/lib/mediapipe/wasm/vision_wasm_internal.wasm',
        'wwwroot/lib/chartjs/chart.umd.min.js',
        'wwwroot/js/emotion-weights.json',
        'wwwroot/js/interview-emotion-coach.js',
        'wwwroot/js/interview-emotion-radar.js'
    ];
    for (const rel of requiredAssets) {
        const full = path.join(repoRoot, rel);
        assert.ok(fs.existsSync(full), `Thiếu tệp tài nguyên offline: ${rel}`);
        assert.ok(fs.statSync(full).size > 1024, `Tệp tài nguyên rỗng/hỏng: ${rel}`);
    }

    const programCs = readText('Program.cs');
    const coachJs = readText('wwwroot/js/interview-emotion-coach.js');
    const chatHtml = readText('Views/Interview/PracticeChat.cshtml');
    const radarHtml = readText('Views/Interview/_EmotionRadarCard.cshtml');

    assert.match(programCs, /\[".wasm"\]\s*=\s*"application\/wasm"/);
    assert.match(programCs, /\[".task"\]\s*=\s*"application\/octet-stream"/);
    assert.match(coachJs, /\/lib\/mediapipe\/models\/face_landmarker\.task/);
    assert.match(chatHtml, /emotionTimelineChart/);
    assert.match(chatHtml, /\/lib\/chartjs\/chart\.umd\.min\.js/);
    assert.match(radarHtml, /"Giao tiếp mắt",\s*"Tự tin",\s*"Thân thiện",\s*"Khung hình",\s*"Nhịp nói"/);
    assert.match(radarHtml, /\[data-bs-theme="dark"\]/);
});

test('Zoom 80% & Dark Mode: Chuẩn hóa tọa độ hover/tooltip Radar 5 trục và bảng màu tương phản', () => {
    const radar = require(path.join(repoRoot, 'wwwroot/js/interview-emotion-radar.js'));

    // Giả lập canvas logic 400x300 bị co 80% xuống bounding rect 320x240 tại offset (100, 80)
    const fakeCanvas = {
        getBoundingClientRect: () => ({ left: 100, top: 80, width: 320, height: 240 })
    };
    const pos = radar.normalizePointerForZoom({ clientX: 260, clientY: 200 }, fakeCanvas, 400, 300);
    assert.deepEqual(pos, { x: 200, y: 150 }, 'Tâm canvas dưới zoom 80% phải ánh xạ chuẩn xác về (200, 150)');

    // Kiểm tra plugin smartcvZoomCoordFixPlugin cập nhật đồng thời event.x/y và args.inChartArea
    const fakeChart = {
        canvas: fakeCanvas,
        width: 400,
        height: 300,
        isPointInArea: (ev) => ev.x >= 20 && ev.x <= 380 && ev.y >= 20 && ev.y <= 280
    };
    const args = {
        event: { type: 'mousemove', x: 999, y: 999, native: { clientX: 260, clientY: 200 } },
        inChartArea: false
    };
    radar.smartcvZoomCoordFixPlugin.beforeEvent(fakeChart, args);
    assert.equal(args.event.x, 200);
    assert.equal(args.event.y, 150);
    assert.equal(args.inChartArea, true, 'Plugin phải tính lại args.inChartArea sau khi sửa tọa độ');

    // Kiểm tra bảng màu Light vs Dark Mode
    const light = radar.buildRadarTheme(false);
    const dark = radar.buildRadarTheme(true);
    assert.notEqual(light.pointLabels, dark.pointLabels);
    assert.equal(dark.pointLabels, '#e2e8f0');
    assert.equal(dark.ticks, '#94a3b8');
});

test('InterviewEmotionCoach ingestResult tiết chế đúng nhịp 800ms và tự dừng khi ẩn tab', async () => {
    const { InterviewEmotionCoach } = require(path.join(repoRoot, 'wwwroot/js/interview-emotion-coach.js'));
    const origDoc = globalThis.document;
    globalThis.document = { hidden: false, addEventListener() {}, removeEventListener() {} };

    try {
        const updates = [];
        const coach = new InterviewEmotionCoach({
            externalDriver: true,
            onUpdate: (u) => updates.push(u)
        });
        await coach.start();
        coach.setSpeaking(true);

        const res = {
            faceLandmarks: [[{ x: 0.35, y: 0.25 }, { x: 0.65, y: 0.65 }]],
            facialTransformationMatrixes: [{ data: [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1] }],
            faceBlendshapes: [{ categories: [{ categoryName: 'mouthSmileLeft', score: 0.35 }, { categoryName: 'mouthSmileRight', score: 0.35 }] }]
        };

        assert.ok(coach.ingestResult(res, 1000), 'Mẫu đầu tiên phải được ghi nhận');
        assert.equal(coach.ingestResult(res, 1300), null, 'Mẫu cách 300ms (< 800ms) phải bị bỏ qua');
        assert.ok(coach.ingestResult(res, 1850), 'Mẫu cách 850ms (>= 800ms) phải được ghi nhận');

        globalThis.document.hidden = true;
        assert.equal(coach.ingestResult(res, 3000), null, 'Khi ẩn tab phải tự động dừng lấy mẫu');

        const summary = coach.consumeQuestionSummary({ wpm: 138, fillerCount: 0 }, 1);
        assert.equal(summary.totalSamples, 2);
        assert.equal(summary.speakingSamples, 2);
        assert.ok(summary.deliveryScore >= 80);
    } finally {
        globalThis.document = origDoc;
    }
});
