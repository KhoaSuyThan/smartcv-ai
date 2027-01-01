import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import vm from 'node:vm';

const FOCUS_JS_PATH = path.resolve('wwwroot/js/interview-focus-mode.js');
const VIEWS_DIR = path.resolve('Views/Interview');

function createFakeEnvironment({ initialStorage = {}, hasFullscreenSupport = true, fetchHandler = null } = {}) {
  const storageMap = new Map(Object.entries(initialStorage));
  const docListeners = new Map();
  const winListeners = new Map();
  const elementsById = new Map();
  const headChildren = [];
  const bodyChildren = [];
  let nowMs = 1_700_000_000_000;
  let nextTimerId = 1;
  const timers = new Map();
  let fullscreenCalls = 0;

  function addListener(map, type, fn) {
    if (!map.has(type)) map.set(type, []);
    map.get(type).push(fn);
  }
  function removeListener(map, type, fn) {
    if (!map.has(type)) return;
    map.set(type, map.get(type).filter((f) => f !== fn));
  }
  function emit(map, type) {
    for (const fn of (map.get(type) || []).slice()) fn();
  }

  function makeClassList() {
    const set = new Set();
    return {
      add: (...c) => c.forEach((x) => set.add(x)),
      remove: (...c) => c.forEach((x) => set.delete(x)),
      contains: (c) => set.has(c),
      toggle: (c) => (set.has(c) ? set.delete(c) : set.add(c))
    };
  }

  function registerInnerControls(el, html) {
    const ids = [...String(html).matchAll(/id="([^"]+)"/g)].map((m) => m[1]);
    for (const id of ids) {
      if (!elementsById.has(id)) {
        const child = makeElement('div');
        child.id = id;
        elementsById.set(id, child);
      }
    }
  }

  function makeElement(tag) {
    const listeners = new Map();
    const attrs = new Map();
    const el = {
      tagName: String(tag).toUpperCase(),
      id: '',
      className: '',
      textContent: '',
      disabled: false,
      value: '',
      parentNode: null,
      classList: makeClassList(),
      _innerHTML: '',
      get innerHTML() { return this._innerHTML; },
      set innerHTML(val) {
        this._innerHTML = String(val);
        registerInnerControls(this, val);
      },
      setAttribute: (k, v) => attrs.set(k, String(v)),
      getAttribute: (k) => attrs.get(k) || null,
      addEventListener: (t, fn) => addListener(listeners, t, fn),
      removeEventListener: (t, fn) => removeListener(listeners, t, fn),
      dispatchClick: async () => {
        for (const fn of (listeners.get('click') || []).slice()) await fn();
      },
      querySelector: (sel) => {
        if (sel.startsWith('#')) return elementsById.get(sel.slice(1)) || null;
        return null;
      },
      appendChild: (child) => {
        child.parentNode = el;
        if (child.id) elementsById.set(child.id, child);
        if (el === doc.head) headChildren.push(child);
        if (el === doc.body) bodyChildren.push(child);
        return child;
      },
      removeChild: (child) => {
        child.parentNode = null;
        if (child.id) elementsById.delete(child.id);
      }
    };
    return el;
  }

  const rootEl = makeElement('div');
  rootEl.id = 'scvExamRoot';
  elementsById.set('scvExamRoot', rootEl);

  const tokenEl = makeElement('input');
  tokenEl.value = 'anti-forgery-token-123';

  const doc = {
    hidden: false,
    focused: true,
    fullscreenElement: null,
    head: makeElement('head'),
    body: makeElement('body'),
    documentElement: {
      classList: makeClassList(),
      requestFullscreen: hasFullscreenSupport
        ? () => {
            fullscreenCalls++;
            doc.fullscreenElement = doc.documentElement;
            return Promise.resolve();
          }
        : undefined
    },
    hasFocus: () => doc.focused,
    createElement: (tag) => makeElement(tag),
    getElementById: (id) => elementsById.get(id) || null,
    querySelector: (sel) => {
      if (sel === 'input[name="__RequestVerificationToken"]') return tokenEl;
      if (sel.startsWith('#')) return elementsById.get(sel.slice(1)) || null;
      return null;
    },
    addEventListener: (t, fn) => addListener(docListeners, t, fn),
    removeEventListener: (t, fn) => removeListener(docListeners, t, fn)
  };

  const sessionStorage = {
    getItem: (k) => (storageMap.has(k) ? storageMap.get(k) : null),
    setItem: (k, v) => storageMap.set(k, String(v)),
    removeItem: (k) => storageMap.delete(k)
  };

  const win = {
    addEventListener: (t, fn) => addListener(winListeners, t, fn),
    removeEventListener: (t, fn) => removeListener(winListeners, t, fn)
  };

  const RealDate = Date;
  class FakeDate extends RealDate {
    constructor(...args) {
      if (args.length === 0) super(nowMs);
      else super(...args);
    }
    static now() { return nowMs; }
    static parse(str) { return RealDate.parse(str); }
  }

  const sandbox = {
    window: win,
    document: doc,
    sessionStorage,
    Date: FakeDate,
    setTimeout: (fn, ms) => {
      const id = nextTimerId++;
      timers.set(id, { fn, runAt: nowMs + (ms || 0) });
      return id;
    },
    clearTimeout: (id) => timers.delete(id),
    fetch: fetchHandler || (async () => ({
      ok: true,
      json: async () => ({
        success: true,
        alreadyStarted: false,
        startedAt: new RealDate(nowMs).toISOString(),
        deadlineAt: new RealDate(nowMs + 600_000).toISOString(),
        remainingSeconds: 600
      })
    }))
  };
  sandbox.globalThis = sandbox;
  win.document = doc;
  win.sessionStorage = sessionStorage;

  const code = fs.readFileSync(FOCUS_JS_PATH, 'utf8');
  vm.runInNewContext(code, sandbox, { filename: 'interview-focus-mode.js' });

  return {
    api: win.SmartCvFocusMode,
    doc,
    win,
    rootEl,
    sessionStorage,
    storageMap,
    getFullscreenCalls: () => fullscreenCalls,
    emitDoc: (type) => emit(docListeners, type),
    emitWin: (type) => emit(winListeners, type),
    advanceMs: (ms) => {
      nowMs += ms;
      for (const [id, t] of [...timers.entries()]) {
        if (t.runAt <= nowMs) {
          timers.delete(id);
          t.fn();
        }
      }
    }
  };
}

test('P2-14a: Màn che đề trước khi bấm bắt đầu, gọi Fullscreen + MarkStarted kèm CSRF token rồi mới chạy giờ', async () => {
  const fetchCalls = [];
  const env = createFakeEnvironment({
    fetchHandler: async (url, opts) => {
      fetchCalls.push({ url, opts });
      return {
        ok: true,
        json: async () => ({
          success: true,
          alreadyStarted: false,
          startedAt: '2026-12-22T12:00:00.000Z',
          deadlineAt: '2026-12-22T12:15:00.000Z',
          remainingSeconds: 900
        })
      };
    }
  });

  let startPayload = null;
  const guard = env.api.init({
    sessionId: 42,
    modeLabel: 'Thực hành Code',
    timeLimitSeconds: 900,
    remainingSeconds: 900,
    isStarted: false,
    contentRootSelector: '#scvExamRoot',
    onStart: (info) => { startPayload = info; }
  });

  assert.equal(env.rootEl.classList.contains('scv-exam-locked'), true, 'Nội dung đề phải bị che trước khi bấm bắt đầu');
  assert.equal(startPayload, null, 'Không được gọi onStart/chạy đồng hồ trước khi bấm bắt đầu');
  assert.ok(env.doc.getElementById('scvExamCoverOverlay'), 'Phải tạo màn che đề overlay');

  await env.doc.getElementById('scvExamStartBtn').dispatchClick();

  assert.equal(env.getFullscreenCalls(), 1, 'Phải gọi requestFullscreen ngay trong cú click');
  assert.equal(fetchCalls.length, 1);
  assert.equal(fetchCalls[0].url, '/Interview/MarkStarted/42');
  assert.equal(fetchCalls[0].opts.method, 'POST');
  assert.equal(fetchCalls[0].opts.headers.RequestVerificationToken, 'anti-forgery-token-123');
  assert.equal(env.rootEl.classList.contains('scv-exam-locked'), false, 'Phải mở khóa nội dung đề sau khi MarkStarted');
  assert.equal(env.doc.getElementById('scvExamCoverOverlay'), null, 'Phải gỡ overlay sau khi bắt đầu');
  assert.equal(startPayload.remainingSeconds, 900);
  guard.destroy();
});

test('P2-14b: Đo thoát Fullscreen, chuyển tab và blur cửa sổ chính xác, không đếm đúp blur khi chuyển tab, bỏ qua khi markSubmitting()', async () => {
  const env = createFakeEnvironment();
  const guard = env.api.init({
    sessionId: 99,
    timeLimitSeconds: 600,
    remainingSeconds: 600,
    isStarted: false,
    contentRootSelector: '#scvExamRoot',
    onStart: () => {}
  });

  await env.doc.getElementById('scvExamStartBtn').dispatchClick();

  assert.equal(env.doc.documentElement.classList.contains('scv-exam-in-fullscreen'), true, 'Phải gắn class ẩn navbar khi đang Fullscreen');

  // Thoát fullscreen
  env.doc.fullscreenElement = null;
  env.emitDoc('fullscreenchange');

  assert.equal(env.doc.documentElement.classList.contains('scv-exam-in-fullscreen'), false, 'Phải gỡ class ẩn navbar khi thoát Fullscreen');

  // Chuyển tab (hidden -> blur ngay sau đó KHÔNG được đếm đúp)
  env.doc.hidden = true;
  env.doc.focused = false;
  env.emitDoc('visibilitychange');
  env.emitWin('blur');
  env.advanceMs(1200);
  env.doc.hidden = false;
  env.doc.focused = true;
  env.emitDoc('visibilitychange');
  env.emitWin('focus');

  // Rời cửa sổ (không hidden) -> chờ > 150ms -> quay lại sau 1000ms
  env.doc.focused = false;
  env.emitWin('blur');
  env.advanceMs(1000);
  env.doc.focused = true;
  env.emitWin('focus');

  // Khi đang submit -> mọi thoát FS / rời tab đều KHÔNG bị cộng
  guard.markSubmitting();
  env.doc.hidden = true;
  env.emitDoc('visibilitychange');

  const p = guard.getPayload();
  assert.equal(p.enteredFullscreen, true);
  assert.equal(p.fullscreenExitCount, 1);
  assert.equal(p.tabSwitchCount, 1);
  assert.equal(p.windowBlurCount, 1);
  assert.ok(p.totalAwaySeconds >= 2, `Kỳ vọng totalAwaySeconds >= 2, nhận được ${p.totalAwaySeconds}`);
  guard.destroy();
});

test('P2-14c: F5 khi đã chốt giờ (isStarted = true) dựng modal Tiếp tục toàn màn hình, không gọi lại MarkStarted và không cộng thêm giờ', async () => {
  const existing = {
    startedAtMs: 1_700_000_000_000 - 30_000,
    enteredFullscreen: true,
    fullscreenExitCount: 2,
    tabSwitchCount: 3,
    windowBlurCount: 1,
    totalAwayMs: 15_000
  };
  let fetchCalls = 0;
  const deadlineIso = new Date(1_700_000_000_000 + 570_000).toISOString();
  const env = createFakeEnvironment({
    initialStorage: { scv_focus_telemetry_77: JSON.stringify(existing) },
    fetchHandler: async () => {
      fetchCalls++;
      return { ok: true, json: async () => ({ success: true }) };
    }
  });

  let startPayload = null;
  const guard = env.api.init({
    sessionId: 77,
    timeLimitSeconds: 600,
    remainingSeconds: 570,
    isStarted: true,
    deadlineAtIso: deadlineIso,
    contentRootSelector: '#scvExamRoot',
    onStart: (info) => { startPayload = info; }
  });

  const overlay = env.doc.getElementById('scvExamCoverOverlay');
  assert.ok(overlay, 'Phải dựng lại modal Tiếp tục làm bài (Toàn màn hình) sau F5');
  assert.ok(overlay.innerHTML.includes('Tiếp tục làm bài (Toàn màn hình)'), 'Nút hành động phải hiển thị đúng nhãn Tiếp tục');
  assert.equal(env.rootEl.classList.contains('scv-exam-locked'), true, 'Nội dung đề phải tạm che cho tới khi bấm Tiếp tục');
  assert.equal(startPayload, null, 'Chưa được gọi onStart trước khi bấm Tiếp tục');

  // Giả lập người dùng đứng chờ 10s trên modal Resume -> đồng hồ không được đóng băng
  env.advanceMs(10_000);
  await env.doc.getElementById('scvExamStartBtn').dispatchClick();

  assert.equal(fetchCalls, 0, 'Không được gọi lại POST /Interview/MarkStarted khi resume');
  assert.equal(env.getFullscreenCalls(), 1, 'Phải gọi requestFullscreen() ngay trong cú click Tiếp tục');
  assert.equal(env.doc.getElementById('scvExamCoverOverlay'), null, 'Phải gỡ overlay sau khi bấm Tiếp tục');
  assert.equal(env.rootEl.classList.contains('scv-exam-locked'), false, 'Phải mở khóa nội dung đề sau khi bấm Tiếp tục');
  assert.equal(startPayload.remainingSeconds, 560, 'Phải trừ đúng 10s chờ trên modal, không cộng thêm giờ');
  assert.equal(startPayload.alreadyStarted, true);
  const p = guard.getPayload();
  assert.equal(p.fullscreenExitCount, 2);
  assert.equal(p.tabSwitchCount, 3);
  assert.equal(p.windowBlurCount, 1);
  assert.equal(p.totalAwaySeconds, 15);
  guard.destroy();
});

test('P2-14e: markSkipNextResumeGate bỏ qua modal Resume đúng 1 lần (cho luồng reload chuyển câu ở Chat)', () => {
  const env = createFakeEnvironment();
  env.api.markSkipNextResumeGate(88);

  let startPayload1 = null;
  const g1 = env.api.init({
    sessionId: 88,
    timeLimitSeconds: 600,
    remainingSeconds: 500,
    isStarted: true,
    contentRootSelector: '#scvExamRoot',
    onStart: (info) => { startPayload1 = info; }
  });
  assert.equal(env.doc.getElementById('scvExamCoverOverlay'), null, 'Lần reload có cờ skip phải vào thẳng bài');
  assert.equal(startPayload1.remainingSeconds, 500);
  g1.destroy();

  // Lần tải tiếp theo (người dùng tự bấm F5) phải dựng lại modal Resume bình thường
  let startPayload2 = null;
  const g2 = env.api.init({
    sessionId: 88,
    timeLimitSeconds: 600,
    remainingSeconds: 490,
    isStarted: true,
    contentRootSelector: '#scvExamRoot',
    onStart: (info) => { startPayload2 = info; }
  });
  assert.ok(env.doc.getElementById('scvExamCoverOverlay'), 'Cờ skip phải tự xóa sau 1 lần, F5 kế tiếp phải hiện modal Resume');
  assert.equal(startPayload2, null);
  g2.destroy();
});

test('P2-14d: Kiểm định tích hợp 4 phòng thi (Code, Quiz, CaseStudy, Chat), CodeMirror 5 modes & điều hướng 3 màu', () => {
  for (const file of ['PracticeCode.cshtml', 'PracticeQuiz.cshtml', 'PracticeCaseStudy.cshtml', 'PracticeChat.cshtml']) {
    const src = fs.readFileSync(path.join(VIEWS_DIR, file), 'utf8');
    assert.ok(src.includes('interview-focus-mode.js'), `${file} phải nhúng interview-focus-mode.js`);
    assert.ok(src.includes('JsonConvert.SerializeObject'), `${file} phải dùng JsonConvert.SerializeObject cho nhãn tiếng Việt`);
    assert.ok(src.includes('_FocusTelemetryCard'), `${file} phải hiển thị partial _FocusTelemetryCard`);
  }

  const codeView = fs.readFileSync(path.join(VIEWS_DIR, 'PracticeCode.cshtml'), 'utf8');
  for (const mode of ['javascript', 'python', 'sql', 'clike', 'dockerfile']) {
    assert.ok(codeView.includes(`/mode/${mode}/`), `PracticeCode.cshtml thiếu CodeMirror 5 mode ${mode}`);
  }
  assert.ok(codeView.includes('btnToggleCodeList'), 'PracticeCode.cshtml thiếu nút Danh sách X/N');
  assert.ok(codeView.includes('is-done') && codeView.includes('is-partial'), 'PracticeCode.cshtml thiếu trạng thái 3 màu');
  assert.ok(codeView.includes('focusTelemetry'), 'PracticeCode.cshtml phải gửi focusTelemetry khi nộp bài');

  const caseView = fs.readFileSync(path.join(VIEWS_DIR, 'PracticeCaseStudy.cshtml'), 'utf8');
  assert.ok(caseView.includes('btnToggleCaseList'), 'PracticeCaseStudy.cshtml thiếu bảng điều hướng Danh sách X/N');
  assert.ok(caseView.includes('0/3') && caseView.includes('1-2/3') && caseView.includes('3/3'), 'PracticeCaseStudy.cshtml thiếu legend 3 màu');

  const quizView = fs.readFileSync(path.join(VIEWS_DIR, 'PracticeQuiz.cshtml'), 'utf8');
  assert.ok(quizView.includes('scv-palette-current-pending'), 'PracticeQuiz.cshtml thiếu trạng thái màu vàng đang làm/xem');
  assert.ok(quizView.includes('scv-palette-tick'), 'PracticeQuiz.cshtml thiếu dấu tick hoàn thành');
  assert.ok(quizView.includes('focusTelemetryJson'), 'PracticeQuiz.cshtml phải gửi focusTelemetryJson');
  const focusCardRefs = (quizView.match(/_FocusTelemetryCard/g) || []).length;
  assert.ok(focusCardRefs >= 2, `PracticeQuiz.cshtml phải nhúng _FocusTelemetryCard ở cả trang kết quả lẫn #quizReportModal (thấy ${focusCardRefs})`);
  for (const cls of ['qcode-fn', 'qcode-const', 'qcode-lit', 'qcode-err', 'qcode-ident']) {
    assert.ok(quizView.includes(cls), `PracticeQuiz.cshtml thiếu phân màu inline code ${cls}`);
  }

  const chatView = fs.readFileSync(path.join(VIEWS_DIR, 'PracticeChat.cshtml'), 'utf8');
  assert.ok(chatView.includes('markSkipNextResumeGate'), 'PracticeChat.cshtml phải gọi markSkipNextResumeGate khi reload chuyển câu');
});
