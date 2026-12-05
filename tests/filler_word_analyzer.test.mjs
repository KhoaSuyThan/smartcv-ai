import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import analyzer from '../wwwroot/js/filler-word-analyzer.js';

const { analyzeText, analyzeSession, highlightTranscriptHtml, applyRulesConfig, DEFAULT_DISCLAIMER } = analyzer;

test('1. Nhận diện từ đệm tiếng Việt và biến thể kéo dài', () => {
    const res = analyzeText('Ừmmm, nói chung là kiểu như em tối ưu truy vấn SQL, ààà, giảm độ trễ 40%.');
    assert.equal(res.fillerCount, 4);
    assert.equal(res.vietnameseCount, 4);
    assert.equal(res.englishCount, 0);
    const canonicals = res.matches.filter(m => !m.isSttDuplicate).map(m => m.canonical);
    assert.deepEqual(canonicals, ['ừm', 'nói chung là', 'kiểu như', 'à']);
});

test('2. Nhận diện từ đệm tiếng Anh và biến thể kéo dài', () => {
    const res = analyzeText('Ummm, I mean we basically refactored the cache layer, you know, uhhh to cut latency.');
    assert.equal(res.fillerCount, 5);
    assert.equal(res.englishCount, 5);
    const canonicals = res.matches.filter(m => !m.isSttDuplicate).map(m => m.canonical);
    assert.deepEqual(canonicals, ['um', 'i mean', 'basically', 'you know', 'uh']);
});

test('3. Không đếm nhầm từ đệm nằm trong từ khác (VN & EN) và ER diagram', () => {
    const res = analyzeText('Các bạn cần làm bàn giao tài liệu từ người phụ trách server error summary umbrella better human ER diagram.');
    assert.equal(res.fillerCount, 0);
    assert.equal(res.rawMatchCount, 0);
    assert.ok(res.totalWords >= 18);
});

test('4. Phân biệt ngữ cảnh kỹ thuật cho "kiểu" và động từ/giới từ cho "like"', () => {
    const technical = analyzeText('Em thiết kế kiểu dữ liệu chuẩn theo kiểu Clean Architecture và users like fast response.');
    assert.equal(technical.fillerCount, 0);

    const fillerUse = analyzeText('Hôm đó API chậm rồi kiểu em phải trace lại hết, was like super stressful.');
    assert.equal(fillerUse.fillerCount, 2);
    assert.deepEqual(fillerUse.matches.map(m => m.canonical), ['kiểu', 'like']);
});

test('5. Gộp lặp liên tiếp và lặp cụm do STT restart (SttDuplicatesCollapsed)', () => {
    const resConsecutive = analyzeText('Ừm ừm ừm em thiết kế hệ thống microservices.');
    assert.equal(resConsecutive.rawMatchCount, 3);
    assert.equal(resConsecutive.fillerCount, 1);
    assert.equal(resConsecutive.sttDuplicatesCollapsed, 2);

    const resPhraseRepeat = analyzeText('Ừm tôi làm ừm tôi làm backend bằng ASP.NET Core.');
    assert.equal(resPhraseRepeat.rawMatchCount, 2);
    assert.equal(resPhraseRepeat.fillerCount, 1);
    assert.equal(resPhraseRepeat.sttDuplicatesCollapsed, 1);
});

test('6. Ưu tiên khớp cụm dài nhất (Longest-Match)', () => {
    const res = analyzeText('Về cơ bản thì dự án chạy ổn, còn thực ra thì cần thêm unit test.');
    assert.equal(res.fillerCount, 2);
    assert.deepEqual(res.matches.map(m => m.canonical), ['về cơ bản thì', 'thực ra thì']);
});

test('7. Tổng hợp chính xác theo phiên phỏng vấn và giữ disclaimer sai số STT', () => {
    const session = analyzeSession([
        { messageId: 10, questionIndex: 1, content: 'Ừm, tôi làm backend ở công ty cũ.' },
        { messageId: 11, questionIndex: 2, content: 'Um um we basically deployed Docker containers.' }
    ]);
    assert.equal(session.totalAnswers, 2);
    assert.equal(session.totalFillerCount, 3);
    assert.equal(session.sttDuplicatesCollapsed, 1);
    assert.equal(session.vietnameseCount, 1);
    assert.equal(session.englishCount, 2);
    assert.equal(session.answers.length, 2);
    assert.equal(session.disclaimer, DEFAULT_DISCLAIMER);
    assert.match(session.disclaimer, /sai số|nhận dạng/i);
});

test('8. Highlight HTML thoát XSS an toàn và gắn đúng class STT duplicate', () => {
    const html = highlightTranscriptHtml('<script>alert(1)</script> Ừm ừm test');
    assert.doesNotMatch(html, /<script>/i);
    assert.match(html, /&lt;script&gt;alert\(1\)&lt;\/script&gt;/);
    assert.match(html, /class="filler-mark filler-mark-vi"/);
    assert.match(html, /class="filler-mark filler-mark-stt-dup"/);
});

test('9. Không bắt nhầm "like" trong ngữ cảnh IT tiếng Anh và nạp được bộ luật Single Source JSON', () => {
    const rulesJson = JSON.parse(fs.readFileSync(path.resolve('wwwroot/data/filler-word-rules.json'), 'utf8'));
    assert.equal(applyRulesConfig(rulesJson), true);

    const itSentences = analyzeText('We use tools like Docker and Redis, and React is like a library for building modern UI.');
    assert.equal(itSentences.fillerCount, 0);
});

test('10. Gắn cờ Ngập ngừng âm học (Acoustic Hesitation) dựa trên word_timestamps của Whisper', () => {
    const transcript = 'Em triển khai ừm hệ thống microservices';
    const wordTimings = [
        { word: 'Em', start: 0.0, end: 0.3, probability: 0.98 },
        { word: 'triển', start: 0.35, end: 0.7, probability: 0.96 },
        { word: 'khai', start: 0.75, end: 1.0, probability: 0.95 },
        { word: 'ừm', start: 1.65, end: 1.95, probability: 0.85 }, // pauseBefore = 0.65s >= 0.4s -> acoustic hesitation
        { word: 'hệ', start: 2.0, end: 2.25, probability: 0.97 },
        { word: 'thống', start: 2.3, end: 2.6, probability: 0.97 },
        { word: 'microservices', start: 2.65, end: 3.3, probability: 0.94 }
    ];
    const res = analyzeText(transcript, wordTimings);
    assert.equal(res.fillerCount, 1);
    assert.equal(res.acousticHesitationCount, 1);
    assert.equal(res.matches[0].isAcousticHesitation, true);
    assert.ok(res.matches[0].pauseBeforeSeconds >= 0.6);

    const html = highlightTranscriptHtml(transcript, res);
    assert.match(html, /filler-mark-acoustic/);
});
