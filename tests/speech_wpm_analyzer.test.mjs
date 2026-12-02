import test from 'node:test';
import assert from 'node:assert/strict';
import wpmAnalyzer from '../wwwroot/js/speech-wpm-analyzer.js';

const {
    DEFAULT_CONFIG,
    DEFAULT_DISCLAIMER,
    countWords,
    classifyPace,
    extractSpeechSegmentsFromPcm,
    buildErrorResult,
    computeWpmFromSegments,
    recalculateMetricsForTranscript,
    summarizeSession
} = wpmAnalyzer;

test('1. Tính WPM từ phân đoạn âm học, loại khoảng dừng dài >= 1.5s và giữ nhịp nghỉ ngắn < 1.5s', () => {
    // 25 từ: seg1 [0.8..5.8] (5.0s), short gap 0.5s [5.8..6.3] (giữ), seg2 [6.3..10.8] (4.5s),
    // long pause 3.0s [10.8..13.8] (loại), seg3 [13.8..15.8] (2.0s), trailing silence 1.2s -> total 17.0s
    // Thời lượng nói thực = 5.0 + 0.5 + 4.5 + 2.0 = 12.0s -> 25 * 60 / 12 = 125.0 WPM (Vừa)
    const transcript25 = 'Trong dự án gần đây em tối ưu hóa truy vấn SQL bằng cách tạo chỉ mục tổng hợp và tách luồng đọc ghi rõ';
    assert.equal(countWords(transcript25), 25);

    const res = computeWpmFromSegments({
        transcript: transcript25,
        totalRecordingSeconds: 17.0,
        segments: [
            { start: 0.8, end: 5.8 },
            { start: 6.3, end: 10.8 },
            { start: 13.8, end: 15.8 }
        ],
        language: 'vi',
        measurementMode: 'acoustic_vad'
    });

    assert.equal(res.status, 'ok');
    assert.equal(res.isAcousticMeasured, true);
    assert.equal(res.measurementMode, 'acoustic_vad');
    assert.equal(res.effectiveSpeakingSeconds, 12.0);
    assert.equal(res.longPauseSeconds, 3.0);
    assert.equal(res.longPauseCount, 1);
    assert.equal(res.leadingTrailingSilenceSeconds, 2.0);
    assert.equal(res.wpm, 125.0);
    assert.equal(res.paceCategory, 'optimal');
    assert.equal(res.paceLabel, 'Vừa');
});

test('2. Phân biệt rõ chế độ Đo âm học (acoustic_vad) và Ước lượng (estimated_client_vad / estimated_timer)', () => {
    const text = 'Chúng tôi xây dựng dịch vụ tìm kiếm việc làm hỗ trợ gợi ý kỹ năng chính xác hơn.';
    const acoustic = computeWpmFromSegments({
        transcript: text,
        totalRecordingSeconds: 8,
        segments: [{ start: 0.5, end: 7.5 }],
        language: 'vi',
        measurementMode: 'acoustic_vad'
    });
    assert.equal(acoustic.isAcousticMeasured, true);
    assert.match(acoustic.measurementLabel, /Đo âm học/);

    const estVad = computeWpmFromSegments({
        transcript: text,
        totalRecordingSeconds: 8,
        segments: [{ start: 0.5, end: 7.5 }],
        language: 'vi',
        measurementMode: 'estimated_client_vad'
    });
    assert.equal(estVad.isAcousticMeasured, false);
    assert.match(estVad.measurementLabel, /Ước lượng/);

    const estTimer = computeWpmFromSegments({
        transcript: text,
        totalRecordingSeconds: 8,
        segments: [],
        language: 'vi',
        measurementMode: 'estimated_timer'
    });
    assert.equal(estTimer.isAcousticMeasured, false);
    assert.equal(estTimer.measurementMode, 'estimated_timer');
    assert.match(estTimer.measurementLabel, /Ước lượng/);
});

test('3. Client RMS Energy VAD tách được khoảng dừng dài giữa 2 đoạn nói trên tín hiệu PCM', () => {
    const sampleRate = 16000;
    const totalSec = 7.0;
    const samples = new Float32Array(sampleRate * totalSec);

    // Tạo sóng 220Hz ở [0.5s..2.5s] và [4.5s..6.5s], để im lặng hoàn toàn ở [2.5s..4.5s] (2.0s dừng dài)
    for (let i = Math.floor(0.5 * sampleRate); i < Math.floor(2.5 * sampleRate); i++) {
        samples[i] = 0.25 * Math.sin((2 * Math.PI * 220 * i) / sampleRate);
    }
    for (let i = Math.floor(4.5 * sampleRate); i < Math.floor(6.5 * sampleRate); i++) {
        samples[i] = 0.25 * Math.sin((2 * Math.PI * 220 * i) / sampleRate);
    }

    const segs = extractSpeechSegmentsFromPcm(samples, sampleRate);
    assert.equal(segs.length, 2);
    assert.ok(segs[0].end - segs[0].start >= 1.8);
    assert.ok(segs[1].start - segs[0].end >= 1.7);

    const wpmRes = computeWpmFromSegments({
        transcript: 'Em thiết kế hệ thống lưu vết trạng thái phỏng vấn giúp ứng viên kiểm tra lại tốc độ nói.',
        totalRecordingSeconds: totalSec,
        segments: segs,
        language: 'vi',
        measurementMode: 'estimated_client_vad'
    });
    assert.equal(wpmRes.status, 'ok');
    assert.equal(wpmRes.longPauseCount, 1);
    assert.ok(wpmRes.longPauseSeconds >= 1.7);
});

test('4. Ngưỡng chậm/vừa/nhanh cấu hình được và ghi rõ chỉ là gợi ý luyện tập', () => {
    const defaultEn = classifyPace(112, 'en', DEFAULT_CONFIG);
    assert.equal(defaultEn.paceCategory, 'slow'); // 112 < 115

    const relaxedConfig = { ...DEFAULT_CONFIG, englishSlowMaxWpm: 100, englishFastMinWpm: 180 };
    const customEn = classifyPace(112, 'en', relaxedConfig);
    assert.equal(customEn.paceCategory, 'optimal');
    assert.match(customEn.practiceGuidance, /Gợi ý luyện tập/);
    assert.match(DEFAULT_DISCLAIMER, /không phải đánh giá năng lực tuyệt đối/);
});

test('5. Xử lý an toàn transcript rỗng, quá ngắn hoặc lỗi STT (không trả 0 WPM giả)', () => {
    const emptyRes = computeWpmFromSegments({
        transcript: '   ...  ',
        totalRecordingSeconds: 5.0,
        segments: [],
        language: 'vi'
    });
    assert.equal(emptyRes.status, 'empty_transcript');
    assert.equal(emptyRes.wpm, null);

    const tooShortWords = computeWpmFromSegments({
        transcript: 'Xin chào anh',
        totalRecordingSeconds: 4.0,
        segments: [{ start: 0.2, end: 3.5 }],
        language: 'vi'
    });
    assert.equal(tooShortWords.status, 'insufficient_data');
    assert.equal(tooShortWords.wpm, null);

    const tooShortDuration = computeWpmFromSegments({
        transcript: 'Đây là câu trả lời thử nghiệm đủ năm từ',
        totalRecordingSeconds: 1.5,
        segments: [{ start: 0.1, end: 1.4 }],
        language: 'vi'
    });
    assert.equal(tooShortDuration.status, 'insufficient_data');
    assert.equal(tooShortDuration.wpm, null);

    const errRes = buildErrorResult('stt_error', 'Timeout kết nối FastAPI', 'vi', DEFAULT_CONFIG);
    assert.equal(errRes.status, 'stt_error');
    assert.equal(errRes.wpm, null);
    assert.match(errRes.paceLabel, /Lỗi/);
});

test('6. Tính lại WPM khi người dùng chỉnh sửa transcript nhưng giữ nguyên thời lượng nói thực', () => {
    const initial = computeWpmFromSegments({
        transcript: 'Em làm backend ASP NET Core và SQL Server khoảng hai năm kinh nghiệm.',
        totalRecordingSeconds: 10.0,
        segments: [{ start: 0.5, end: 7.5 }], // 7.0s
        language: 'vi',
        measurementMode: 'acoustic_vad'
    });
    assert.equal(initial.wordCount, 14);
    assert.ok(initial.effectiveSpeakingSeconds === 7.0);

    const editedText = 'Em phát triển backend bằng ASP NET Core 8 kết hợp SQL Server tối ưu truy vấn trong hai năm vừa qua.';
    const expectedWords = countWords(editedText);
    const edited = recalculateMetricsForTranscript(
        initial,
        editedText,
        DEFAULT_CONFIG
    );
    assert.equal(edited.wordCount, expectedWords);
    assert.equal(edited.effectiveSpeakingSeconds, 7.0);
    assert.equal(edited.wpm, Math.round((expectedWords * 60 / 7.0) * 10) / 10);
    assert.equal(edited.isAcousticMeasured, true);
});

test('7. Tổng hợp WPM theo phiên dùng trung bình có trọng số theo tổng thời lượng nói thực', () => {
    const a1 = computeWpmFromSegments({
        transcript: 'Một hai ba bốn năm sáu bảy tám chín mười', // 10 từ / 5s = 120 WPM
        totalRecordingSeconds: 5.0,
        segments: [{ start: 0.0, end: 5.0 }],
        language: 'vi',
        measurementMode: 'acoustic_vad'
    });
    const a2 = computeWpmFromSegments({
        transcript: 'Mười một mười hai mười ba mười bốn mười lăm mười sáu mười bảy mười tám mười chín hai mươi hai mốt hai hai hai ba hai bốn hai lăm hai sáu hai bảy hai tám hai chín ba mươi', // 39 từ / 15s = 156 WPM
        totalRecordingSeconds: 15.0,
        segments: [{ start: 0.0, end: 15.0 }],
        language: 'vi',
        measurementMode: 'estimated_client_vad'
    });
    const a3Err = buildErrorResult('stt_error', 'STT fail', 'vi', DEFAULT_CONFIG);

    const summary = summarizeSession([a1, a2, a3Err], DEFAULT_CONFIG);
    assert.equal(summary.totalVoiceAnswers, 3);
    assert.equal(summary.acousticAnswersCount, 1);
    assert.equal(summary.estimatedAnswersCount, 1);
    assert.equal(summary.totalEffectiveSpeakingSeconds, 20.0);
    const expectedAvg = Math.round(((a1.wordCount + a2.wordCount) * 60 / 20.0) * 10) / 10;
    assert.equal(summary.averageWpm, expectedAvg);
});
