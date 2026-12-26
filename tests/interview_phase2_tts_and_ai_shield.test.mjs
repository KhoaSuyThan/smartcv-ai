import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import vm from 'node:vm';

const repoRoot = process.cwd();
const readText = (relPath) => fs.readFileSync(path.join(repoRoot, relPath), 'utf8');

function loadTtsSandbox({ fetchImpl, voices = [] }) {
    let spokenUtterances = [];
    let playedAudios = [];
    let blobSeq = 0;

    class MockAudio {
        constructor(url) {
            this.src = url;
            this.playbackRate = 1.0;
            this.currentTime = 0;
            this.paused = false;
        }
        pause() { this.paused = true; }
        async play() {
            playedAudios.push(this);
            if (this.onplay) this.onplay();
            if (this.onended) this.onended();
        }
    }

    class MockUtterance {
        constructor(text) {
            this.text = text;
            this.lang = '';
            this.rate = 1.0;
            this.voice = null;
        }
    }

    const sandbox = {
        window: {},
        URL: {
            createObjectURL: () => `blob:mock-${++blobSeq}`,
            revokeObjectURL: () => {}
        },
        Audio: MockAudio,
        AbortController,
        setTimeout,
        clearTimeout,
        fetch: fetchImpl,
        SpeechSynthesisUtterance: MockUtterance,
        speechSynthesis: {
            getVoices: () => voices,
            cancel: () => {},
            speak: (u) => {
                spokenUtterances.push(u);
                if (u.onstart) u.onstart();
                if (u.onend) u.onend();
            }
        }
    };
    sandbox.window = sandbox;
    sandbox.globalThis = sandbox;
    const code = readText('wwwroot/js/tts-reader.js');
    vm.runInNewContext(code, sandbox);
    return {
        tts: sandbox.SmartCvTts,
        spokenUtterances,
        playedAudios
    };
}

test('PHẦN II (2C). SmartCvTts.cleanText làm sạch markdown, code fence và mã commit (@sha)', () => {
    const { tts } = loadTtsSandbox({ fetchImpl: async () => ({ ok: false }) });
    const cleaned = tts.cleanText('Giải thích (@a080d44) ```cs\nvar x = 1;\n``` trong **OrderService** https://github.com/u/r');
    assert.ok(!cleaned.includes('@a080d44'));
    assert.ok(!cleaned.includes('var x = 1'));
    assert.ok(!cleaned.includes('https://'));
    assert.ok(cleaned.includes('OrderService'));
});

test('PHẦN II (2C). SmartCvTts.preload 2 luồng + audioBlobCache phát 0ms không gọi lại fetch và áp playbackRate', async () => {
    let fetchCalls = 0;
    const { tts, playedAudios } = loadTtsSandbox({
        fetchImpl: async () => {
            fetchCalls++;
            return {
                ok: true,
                blob: async () => ({ size: 1024 })
            };
        }
    });

    const q1 = 'Hãy trình bày một dự án ASP.NET Core bạn từng triển khai.';
    const q2 = 'Bạn xử lý truy vấn SQL chậm như thế nào?';
    await tts.preload([q1, q2], { endpoint: '/Interview/SpeakQuestion', csrfToken: 'tok123', gender: 'female' });
    assert.equal(fetchCalls, 2);
    assert.equal(tts.hasCached(q1, 'female'), true);

    let loadingTriggered = false;
    let startedEngine = '';
    await tts.speak(q1, {
        endpoint: '/Interview/SpeakQuestion',
        csrfToken: 'tok123',
        gender: 'female',
        rate: '+15%',
        onLoading: () => { loadingTriggered = true; },
        onStart: (eng) => { startedEngine = eng; }
    });

    assert.equal(fetchCalls, 2, 'Bấm Nghe sau khi preload phải HIT cache 0ms không gọi thêm fetch');
    assert.equal(loadingTriggered, false, 'HIT cache không hiện spinner Đang tải');
    assert.equal(startedEngine, 'neural');
    assert.equal(playedAudios.length, 1);
    assert.equal(playedAudios[0].playbackRate, 1.15);
});

test('PHẦN II (2C). Cấm tuyệt đối ép giọng tiếng Anh đọc chữ tiếng Việt khi thiếu gói giọng vi-*', async () => {
    const { tts, spokenUtterances } = loadTtsSandbox({
        fetchImpl: async () => ({ ok: false, status: 502 }),
        voices: [{ name: 'Microsoft David', lang: 'en-US' }]
    });

    let unavailableReason = '';
    await tts.speak('Hãy chia sẻ kinh nghiệm tối ưu cơ sở dữ liệu SQL Server.', {
        onUnavailable: (r) => { unavailableReason = r; }
    });

    assert.equal(spokenUtterances.length, 0, 'Không được ép giọng en-US đọc câu hỏi tiếng Việt');
    assert.equal(unavailableReason, 'no_vi_voice');
});

test('PHẦN II (2A/2B/2C). Wiring đồng bộ giữa AiMatchService, InterviewController và PracticeChat', () => {
    const pyMain = readText('AiMatchService/main.py');
    const pyPii = readText('AiMatchService/pii_extractor.py');
    const ivCtrl = readText('Controllers/InterviewController.cs');
    const chatHtml = readText('Views/Interview/PracticeChat.cshtml');
    const reqTxt = readText('AiMatchService/requirements.txt');

    assert.match(pyPii, /def extract_text_and_audit_pdf\(/);
    assert.match(pyPii, /def sanitize_cv_prompt_injection_text\(/);
    assert.match(pyPii, /_collect_dark_fill_rects/);

    assert.match(pyMain, /@app\.post\("\/api\/git\/analyze-code-evidence"\)/);
    assert.match(pyMain, /@app\.post\("\/api\/tts\/speak"\)/);
    assert.match(pyMain, /"cv_integrity":\s*cv_integrity/);
    assert.match(pyMain, /socket\.AF_INET/);
    assert.match(pyMain, /translate\.google\.com\/translate_tts/);

    assert.match(reqTxt, /aiohttp/i);
    assert.match(reqTxt, /httpx/i);

    assert.match(ivCtrl, /\[HttpPost\("\/Interview\/SpeakQuestion"\)\]/);
    assert.match(ivCtrl, /\[HttpPost\("\/Interview\/SpeakText"\)\]/);
    assert.match(ivCtrl, /\/api\/tts\/speak/);
    assert.match(ivCtrl, /X-TTS-Engine/);

    assert.match(chatHtml, /tts-reader\.js/);
    assert.match(chatHtml, /SmartCvTts\.preload/);
    assert.match(chatHtml, /SmartCvTts\.speak/);
    assert.match(chatHtml, /id="ttsRateSelect"/);
});
