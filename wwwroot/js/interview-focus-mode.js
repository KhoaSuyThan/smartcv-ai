/**
 * SmartCV ExamGuard & Focus Telemetry (Dung chung cho 4 phong thi: Quiz, Code, Case Study, Tu luan AI)
 * - Hien man hinh che de truoc khi bam "San sang & Vao lam bai" (khong chay dong ho truoc khi bam).
 * - Mo Fullscreen ngay trong cu click cua nguoi dung & goi POST /Interview/MarkStarted/{id} chot Deadline 1 lan phia server.
 * - Dem so lan thoat Fullscreen, chuyen tab, roi cua so, tong thoi gian vang man hinh (chi tham khao, KHONG tru diem).
 */
(function (root, factory) {
    'use strict';
    const api = factory();
    if (typeof module === 'object' && module.exports) {
        module.exports = api;
    }
    if (root) {
        root.SmartCvFocusMode = api;
    }
})(typeof window !== 'undefined' ? window : globalThis, function () {
    'use strict';

    const STORAGE_PREFIX = 'scv_focus_telemetry_';
    const SKIP_RESUME_PREFIX = 'scv_focus_skip_resume_';
    const STYLE_ID = 'scv-focus-mode-styles';

    const DEFAULT_LABELS = {
        badgeTitle: 'Phòng thi nghiêm túc',
        startButton: 'Sẵn sàng & Vào làm bài',
        startingButton: 'Đang mở phòng thi...',
        resumeButton: 'Tiếp tục làm bài (Toàn màn hình)',
        resumeNotice: 'Bài làm của bạn đang chạy dở — đồng hồ phía máy chủ vẫn đang tiếp tục đếm theo hạn chót đã chốt. Bấm nút bên dưới để mở lại chế độ Toàn màn hình và tiếp tục.',
        exitButton: 'Quay lại',
        resumeFullscreenButton: 'Bật lại Toàn màn hình',
        ruleStartOnce: 'Đề bài đang được che. Đồng hồ chỉ bắt đầu chạy khi bạn bấm nút bắt đầu.',
        ruleFullscreen: 'Hệ thống sẽ tự động bật chế độ Toàn màn hình để tăng sự tập trung.',
        ruleNoReset: 'Tải lại trang (F5) sẽ giữ nguyên thời hạn đã chốt và không được cộng thêm giờ.',
        ruleNoPenalty: 'Thống kê rời tab / thoát Toàn màn hình chỉ dùng để tự đánh giá, tuyệt đối không trừ điểm hay khóa bài.',
        fullscreenWarning: 'Bạn đang ở ngoài chế độ Toàn màn hình.',
        telemetryPrefix: 'Tập trung',
        tabLabel: 'rời tab',
        fsExitLabel: 'thoát FS',
        durationLabel: 'Thời lượng',
        countLabel: 'Số lượng',
        errorStartPrefix: 'Không thể khởi động đồng hồ phía máy chủ. Vui lòng thử lại.',
        closeNotice: 'Thu gọn'
    };

    function getStorageKey(sessionId) {
        return STORAGE_PREFIX + String(sessionId);
    }

    function safeGetStorage(sessionId) {
        try {
            if (typeof sessionStorage === 'undefined') return null;
            const raw = sessionStorage.getItem(getStorageKey(sessionId));
            return raw ? JSON.parse(raw) : null;
        } catch {
            return null;
        }
    }

    function safeSetStorage(sessionId, data) {
        try {
            if (typeof sessionStorage === 'undefined') return;
            sessionStorage.setItem(getStorageKey(sessionId), JSON.stringify(data));
        } catch { }
    }

    function clearSessionStorage(sessionId) {
        try {
            if (typeof sessionStorage === 'undefined') return;
            sessionStorage.removeItem(getStorageKey(sessionId));
            sessionStorage.removeItem(SKIP_RESUME_PREFIX + String(sessionId));
        } catch { }
    }

    // Đánh dấu bỏ qua màn Resume đúng 1 lần cho luồng tự reload khi chuyển câu (ví dụ: PracticeChat)
    function markSkipNextResumeGate(sessionId) {
        try {
            if (typeof sessionStorage === 'undefined') return;
            sessionStorage.setItem(SKIP_RESUME_PREFIX + String(sessionId), '1');
        } catch { }
    }

    function consumeSkipResumeFlag(sessionId) {
        try {
            if (typeof sessionStorage === 'undefined') return false;
            const key = SKIP_RESUME_PREFIX + String(sessionId);
            const flag = sessionStorage.getItem(key);
            if (flag === '1') {
                sessionStorage.removeItem(key);
                return true;
            }
            return false;
        } catch {
            return false;
        }
    }

    function formatMinutesLabel(seconds) {
        const total = Math.max(0, Math.round(Number(seconds) || 0));
        const mins = Math.floor(total / 60);
        const secs = total % 60;
        if (mins > 0 && secs === 0) return mins + ' phút';
        return String(mins).padStart(2, '0') + ':' + String(secs).padStart(2, '0');
    }

    function isEmbeddedInRunShell(win) {
        try {
            const w = win || (typeof window !== 'undefined' ? window : null);
            if (!w || !w.parent || w.parent === w) return false;
            if (w.name === 'scvRunExamFrame') return true;
            const qs = w.location && w.location.search ? String(w.location.search) : '';
            return /[?&]inShell=1\b/.test(qs);
        } catch {
            return false;
        }
    }

    function notifyRunShellStepDone(payload, win) {
        try {
            const w = win || (typeof window !== 'undefined' ? window : null);
            if (!isEmbeddedInRunShell(w)) return false;
            const qs = w.location && w.location.search ? String(w.location.search) : '';
            const isDrill = Boolean((payload && payload.isDrill) || /[?&]drill=1\b/.test(qs));
            w.parent.postMessage({
                type: 'scv-shell-step-done',
                sessionId: payload && payload.sessionId ? payload.sessionId : 0,
                overallScore: payload && payload.overallScore != null ? payload.overallScore : null,
                isDrill: isDrill
            }, w.location.origin);
            return true;
        } catch {
            return false;
        }
    }

    function isCurrentlyFullscreen(doc, win) {
        if (doc && (doc.fullscreenElement || doc.webkitFullscreenElement || doc.msFullscreenElement)) {
            return true;
        }
        try {
            const w = win || (typeof window !== 'undefined' ? window : null);
            if (isEmbeddedInRunShell(w) && w.top && w.top.document) {
                const td = w.top.document;
                if (td.fullscreenElement || td.webkitFullscreenElement || td.msFullscreenElement) {
                    return true;
                }
            }
        } catch { }
        return false;
    }

    function requestFullscreenSafe(doc, win) {
        try {
            const w = win || (typeof window !== 'undefined' ? window : null);
            if (isEmbeddedInRunShell(w)) {
                try {
                    w.parent.postMessage({ type: 'scv-shell-request-fs' }, w.location.origin);
                } catch { }
                if (w.top && w.top.document && w.top.document.documentElement) {
                    const topDoc = w.top.document;
                    if (topDoc.fullscreenElement || topDoc.webkitFullscreenElement) {
                        return Promise.resolve(true);
                    }
                    const topEl = topDoc.documentElement;
                    const topFn = topEl.requestFullscreen || topEl.webkitRequestFullscreen || topEl.msRequestFullscreen;
                    if (typeof topFn === 'function') {
                        const r = topFn.call(topEl);
                        if (r && typeof r.then === 'function') {
                            return r.then(() => true).catch(() => false);
                        }
                        return Promise.resolve(true);
                    }
                }
            }
        } catch { }

        if (!doc || !doc.documentElement) return Promise.resolve(false);
        const el = doc.documentElement;
        const fn = el.requestFullscreen || el.webkitRequestFullscreen || el.msRequestFullscreen;
        if (typeof fn !== 'function') return Promise.resolve(false);
        try {
            const res = fn.call(el);
            if (res && typeof res.then === 'function') {
                return res.then(() => true).catch(() => false);
            }
            return Promise.resolve(true);
        } catch {
            return Promise.resolve(false);
        }
    }

    function escapeHtml(str) {
        return String(str ?? '')
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/"/g, '&quot;');
    }

    function ensureStylesInjected(doc) {
        if (!doc || !doc.head || doc.getElementById(STYLE_ID)) return;
        const style = doc.createElement('style');
        style.id = STYLE_ID;
        style.textContent = `
            .scv-exam-locked {
                visibility: hidden !important;
                pointer-events: none !important;
                user-select: none !important;
            }
            /* An thanh dieu huong dau trang (navbar), footer & chatbot khi dang Fullscreen trong phong thi hoac trong Run Fullscreen Shell */
            html.scv-exam-in-fullscreen > body > header,
            html.scv-exam-in-fullscreen header > nav.navbar,
            html.scv-exam-in-fullscreen > body > footer,
            html.scv-exam-in-fullscreen #ai-chatbox,
            html.scv-exam-in-fullscreen #chatbot-widget,
            html.scv-exam-in-fullscreen .chatbot-fab,
            html.scv-in-run-shell > body > header,
            html.scv-in-run-shell header > nav.navbar,
            html.scv-in-run-shell > body > footer,
            html.scv-in-run-shell #ai-chatbox,
            html.scv-in-run-shell #chatbot-widget,
            html.scv-in-run-shell .chatbot-fab,
            html.scv-in-run-shell a[href*="/Interview/Run"],
            html.scv-in-run-shell a[href*="/Interview/Practice"] {
                display: none !important;
            }
            html.scv-exam-in-fullscreen .scv-exam-fullscreen {
                min-height: 125vh !important;
            }
            html.scv-exam-in-fullscreen .practice-chat-card {
                height: calc(125vh - 28px) !important;
            }
            .scv-exam-cover-overlay {
                position: fixed;
                inset: 0;
                z-index: 1090;
                display: flex;
                align-items: center;
                justify-content: center;
                padding: 20px;
                background: rgba(241, 245, 249, 0.94);
                backdrop-filter: blur(8px);
                -webkit-backdrop-filter: blur(8px);
                overflow-y: auto;
            }
            .scv-exam-cover-card {
                width: 100%;
                max-width: 580px;
                background: #ffffff;
                color: #0f172a;
                border: 1px solid #cbd5e1;
                border-radius: 20px;
                padding: 32px 28px;
                box-shadow: 0 24px 60px rgba(15, 23, 42, 0.16);
                text-align: center;
            }
            .scv-exam-cover-icon {
                width: 68px;
                height: 68px;
                margin: 0 auto 14px;
                border-radius: 18px;
                display: inline-flex;
                align-items: center;
                justify-content: center;
                font-size: 1.85rem;
                background: rgba(37, 99, 235, 0.12);
                color: #2563eb;
                border: 1px solid rgba(37, 99, 235, 0.25);
            }
            .scv-exam-cover-meta {
                display: flex;
                flex-wrap: wrap;
                justify-content: center;
                gap: 10px;
                margin: 16px 0 20px;
            }
            .scv-exam-cover-chip {
                display: inline-flex;
                align-items: center;
                gap: 6px;
                padding: 6px 14px;
                border-radius: 999px;
                font-size: 0.85rem;
                font-weight: 600;
                background: #f1f5f9;
                color: #1e293b;
                border: 1px solid #cbd5e1;
            }
            .scv-exam-cover-rules {
                text-align: left;
                background: #f8fafc;
                border: 1px solid #e2e8f0;
                border-radius: 14px;
                padding: 16px 18px;
                margin-bottom: 20px;
                list-style: none;
            }
            .scv-exam-cover-rules li {
                display: flex;
                align-items: flex-start;
                gap: 10px;
                font-size: 0.88rem;
                line-height: 1.5;
                color: #334155;
                margin-bottom: 9px;
            }
            .scv-exam-cover-rules li:last-child { margin-bottom: 0; }
            .scv-exam-cover-rules i {
                margin-top: 4px;
                flex-shrink: 0;
                color: #2563eb;
            }
            .scv-exam-resume-notice {
                text-align: left;
                background: #eff6ff;
                color: #1e3a8a;
                border: 1px solid #bfdbfe;
                border-radius: 12px;
                padding: 10px 14px;
                margin-bottom: 16px;
                font-size: 0.85rem;
                line-height: 1.45;
            }
            .scv-focus-fs-bar {
                position: fixed;
                left: 16px;
                bottom: 16px;
                z-index: 1055;
                display: inline-flex;
                align-items: center;
                flex-wrap: wrap;
                gap: 10px;
                padding: 8px 14px;
                border-radius: 999px;
                background: rgba(255, 255, 255, 0.96);
                color: #0f172a;
                border: 1px solid #f59e0b;
                box-shadow: 0 10px 28px rgba(15, 23, 42, 0.16);
                font-size: 0.8rem;
            }
            .scv-focus-fs-bar.is-ok {
                border-color: rgba(16, 185, 129, 0.45);
            }
            .scv-focus-fs-bar.d-none { display: none !important; }
            [data-bs-theme="dark"] .scv-exam-cover-overlay,
            [data-theme="dark"] .scv-exam-cover-overlay,
            .dark-theme .scv-exam-cover-overlay {
                background: rgba(2, 6, 23, 0.92);
            }
            [data-bs-theme="dark"] .scv-exam-cover-card,
            [data-theme="dark"] .scv-exam-cover-card,
            .dark-theme .scv-exam-cover-card {
                background: #0f172a;
                color: #f1f5f9;
                border-color: #334155;
                box-shadow: 0 24px 60px rgba(0, 0, 0, 0.55);
            }
            [data-bs-theme="dark"] .scv-exam-cover-icon,
            [data-theme="dark"] .scv-exam-cover-icon,
            .dark-theme .scv-exam-cover-icon {
                background: rgba(56, 189, 248, 0.14);
                color: #38bdf8;
                border-color: rgba(56, 189, 248, 0.3);
            }
            [data-bs-theme="dark"] .scv-exam-cover-chip,
            [data-theme="dark"] .scv-exam-cover-chip,
            .dark-theme .scv-exam-cover-chip {
                background: #1e293b;
                color: #e2e8f0;
                border-color: #334155;
            }
            [data-bs-theme="dark"] .scv-exam-cover-rules,
            [data-theme="dark"] .scv-exam-cover-rules,
            .dark-theme .scv-exam-cover-rules {
                background: #111827;
                border-color: #1f2937;
            }
            [data-bs-theme="dark"] .scv-exam-cover-rules li,
            [data-theme="dark"] .scv-exam-cover-rules li,
            .dark-theme .scv-exam-cover-rules li {
                color: #cbd5e1;
            }
            [data-bs-theme="dark"] .scv-exam-cover-rules i,
            [data-theme="dark"] .scv-exam-cover-rules i,
            .dark-theme .scv-exam-cover-rules i {
                color: #38bdf8;
            }
            [data-bs-theme="dark"] .scv-exam-resume-notice,
            [data-theme="dark"] .scv-exam-resume-notice,
            .dark-theme .scv-exam-resume-notice {
                background: rgba(30, 58, 138, 0.32);
                color: #bfdbfe;
                border-color: rgba(56, 189, 248, 0.35);
            }
            [data-bs-theme="dark"] .scv-focus-fs-bar,
            [data-theme="dark"] .scv-focus-fs-bar,
            .dark-theme .scv-focus-fs-bar {
                background: rgba(15, 23, 42, 0.96);
                color: #f1f5f9;
            }
            @media print {
                .scv-exam-cover-overlay,
                .scv-focus-fs-bar {
                    display: none !important;
                }
            }
        `;
        doc.head.appendChild(style);
    }

    function init(config) {
        const win = typeof window !== 'undefined' ? window : null;
        const doc = typeof document !== 'undefined' ? document : null;
        if (!win || !doc || !config || !config.sessionId) {
            return null;
        }

        const labels = Object.assign({}, DEFAULT_LABELS, config.labels || {});
        const sessionId = config.sessionId;
        const markStartedUrl = config.markStartedUrl || ('/Interview/MarkStarted/' + sessionId);
        const exitUrl = config.exitUrl || '/Interview/Practice';
        const contentRoot = config.contentRootSelector ? doc.querySelector(config.contentRootSelector) : null;
        const inShellMode = isEmbeddedInRunShell(win);
        if (inShellMode && doc.documentElement && doc.documentElement.classList) {
            doc.documentElement.classList.add('scv-in-run-shell');
        }

        ensureStylesInjected(doc);

        const existing = safeGetStorage(sessionId) || {};
        const initAtMs = Date.now();
        const parsedServerStart = config.startedAtIso ? Date.parse(config.startedAtIso) : NaN;
        const state = {
            started: !!config.isStarted,
            startedAtMs: !Number.isNaN(parsedServerStart)
                ? parsedServerStart
                : (typeof existing.startedAtMs === 'number' ? existing.startedAtMs : 0),
            startedAtIso: config.startedAtIso || existing.startedAtIso || null,
            deadlineAtIso: config.deadlineAtIso || existing.deadlineAtIso || null,
            enteredFullscreen: !!existing.enteredFullscreen,
            fullscreenExitCount: Math.max(0, Number(existing.fullscreenExitCount) || 0),
            tabSwitchCount: Math.max(0, Number(existing.tabSwitchCount) || 0),
            windowBlurCount: Math.max(0, Number(existing.windowBlurCount) || 0),
            totalAwayMs: Math.max(0, Number(existing.totalAwayMs) || 0),
            submitting: false,
            active: false,
            inFullscreen: isCurrentlyFullscreen(doc, win),
            awayStartMs: null,
            lastHiddenAtMs: 0,
            blurTimer: null
        };

        let overlayEl = null;
        let fsBarEl = null;
        let onStartCalled = false;

        function persist() {
            safeSetStorage(sessionId, {
                startedAtMs: state.startedAtMs,
                startedAtIso: state.startedAtIso,
                deadlineAtIso: state.deadlineAtIso,
                enteredFullscreen: state.enteredFullscreen,
                fullscreenExitCount: state.fullscreenExitCount,
                tabSwitchCount: state.tabSwitchCount,
                windowBlurCount: state.windowBlurCount,
                totalAwayMs: state.totalAwayMs
            });
        }

        function syncFullscreenBodyClass(isFs) {
            if (doc.documentElement && doc.documentElement.classList) {
                if (isFs) doc.documentElement.classList.add('scv-exam-in-fullscreen');
                else doc.documentElement.classList.remove('scv-exam-in-fullscreen');
            }
        }

        function getAntiForgeryToken() {
            const el = doc.querySelector('input[name="__RequestVerificationToken"]');
            return el && el.value ? el.value : '';
        }

        function renderFsBar() {
            if (!state.active || !fsBarEl) return;
            const totalSwitches = state.tabSwitchCount + state.windowBlurCount;
            const isFs = isCurrentlyFullscreen(doc, win);
            fsBarEl.classList.remove('d-none');
            if (isFs) {
                fsBarEl.classList.add('is-ok');
                fsBarEl.innerHTML =
                    '<i class="fas fa-shield-alt text-success"></i>' +
                    '<span>' + escapeHtml(labels.telemetryPrefix) + ': <strong>' + totalSwitches + '</strong> ' + escapeHtml(labels.tabLabel) +
                    ' · <strong>' + state.fullscreenExitCount + '</strong> ' + escapeHtml(labels.fsExitLabel) + '</span>';
            } else {
                fsBarEl.classList.remove('is-ok');
                fsBarEl.innerHTML =
                    '<i class="fas fa-expand text-warning"></i>' +
                    '<span>' + escapeHtml(labels.fullscreenWarning) + ' ' +
                    '(<strong>' + totalSwitches + '</strong> ' + escapeHtml(labels.tabLabel) +
                    ' · <strong>' + state.fullscreenExitCount + '</strong> ' + escapeHtml(labels.fsExitLabel) + ')</span>' +
                    '<button type="button" class="btn btn-warning btn-sm rounded-pill px-2 py-0 fw-bold" id="scvReenterFsBtn">' +
                    escapeHtml(labels.resumeFullscreenButton) + '</button>';
                const reBtn = fsBarEl.querySelector('#scvReenterFsBtn');
                if (reBtn) {
                    reBtn.addEventListener('click', () => {
                        requestFullscreenSafe(doc, win).then((entered) => {
                            if (entered) {
                                state.enteredFullscreen = true;
                                state.inFullscreen = true;
                                syncFullscreenBodyClass(true);
                                persist();
                                renderFsBar();
                            }
                        });
                    });
                }
            }
        }

        function flushAwayMs() {
            if (state.awayStartMs !== null) {
                const delta = Date.now() - state.awayStartMs;
                if (delta > 0 && delta < 86400000) {
                    state.totalAwayMs += delta;
                }
                state.awayStartMs = null;
                persist();
            }
        }

        function handleFullscreenChange() {
            if (!state.active) return;
            const nowFs = isCurrentlyFullscreen(doc, win);
            if (nowFs && !state.inFullscreen) {
                state.enteredFullscreen = true;
            } else if (!nowFs && state.inFullscreen && !state.submitting) {
                state.fullscreenExitCount += 1;
                persist();
            }
            state.inFullscreen = nowFs;
            syncFullscreenBodyClass(nowFs);
            renderFsBar();
            if (typeof config.onFullscreenChange === 'function') {
                config.onFullscreenChange(nowFs);
            }
        }

        function handleVisibilityChange() {
            if (!state.active) return;
            if (doc.hidden) {
                if (state.blurTimer) {
                    clearTimeout(state.blurTimer);
                    state.blurTimer = null;
                }
                if (!state.submitting) {
                    const now = Date.now();
                    state.tabSwitchCount += 1;
                    state.lastHiddenAtMs = now;
                    if (state.awayStartMs === null) {
                        state.awayStartMs = now;
                    }
                    persist();
                    renderFsBar();
                }
            } else {
                flushAwayMs();
                renderFsBar();
            }
        }

        function handleWindowBlur() {
            if (!state.active || state.submitting) return;
            if (state.blurTimer) clearTimeout(state.blurTimer);
            const blurAtMs = Date.now();
            state.blurTimer = setTimeout(() => {
                state.blurTimer = null;
                if (!state.active || state.submitting || doc.hidden) return;
                if (Date.now() - state.lastHiddenAtMs <= 350) return;
                if (typeof doc.hasFocus === 'function' && doc.hasFocus()) return;
                state.windowBlurCount += 1;
                if (state.awayStartMs === null) {
                    state.awayStartMs = blurAtMs;
                }
                persist();
                renderFsBar();
            }, 150);
        }

        function handleWindowFocus() {
            if (state.blurTimer) {
                clearTimeout(state.blurTimer);
                state.blurTimer = null;
            }
            if (!state.active) return;
            if (!doc.hidden) {
                flushAwayMs();
                renderFsBar();
            }
        }

        function attachTelemetryListeners() {
            if (state.active) return;
            state.active = true;
            state.inFullscreen = isCurrentlyFullscreen(doc, win);
            syncFullscreenBodyClass(state.inFullscreen);
            if (state.inFullscreen && !state.enteredFullscreen) {
                state.enteredFullscreen = true;
                persist();
            }

            if (!fsBarEl) {
                fsBarEl = doc.createElement('div');
                fsBarEl.id = 'scvFocusFsBar';
                fsBarEl.className = 'scv-focus-fs-bar d-none';
                doc.body.appendChild(fsBarEl);
            }

            doc.addEventListener('fullscreenchange', handleFullscreenChange);
            doc.addEventListener('webkitfullscreenchange', handleFullscreenChange);
            if (inShellMode) {
                try {
                    if (win.top && win.top.document && win.top.document !== doc) {
                        win.top.document.addEventListener('fullscreenchange', handleFullscreenChange);
                    }
                } catch { }
            }
            doc.addEventListener('visibilitychange', handleVisibilityChange);
            win.addEventListener('blur', handleWindowBlur);
            win.addEventListener('focus', handleWindowFocus);
            renderFsBar();
        }

        function notifyStart(info) {
            if (onStartCalled) return;
            onStartCalled = true;
            if (typeof config.onStart === 'function') {
                config.onStart(info);
            }
        }

        function unlockAndActivate(startInfo) {
            if (contentRoot) {
                contentRoot.classList.remove('scv-exam-locked');
            }
            if (overlayEl && overlayEl.parentNode) {
                overlayEl.parentNode.removeChild(overlayEl);
                overlayEl = null;
            }
            attachTelemetryListeners();
            notifyStart(startInfo);
        }

        function computeLiveRemainingSeconds() {
            const parsedDeadline = state.deadlineAtIso ? Date.parse(state.deadlineAtIso) : NaN;
            if (!Number.isNaN(parsedDeadline)) {
                return Math.max(0, Math.ceil((parsedDeadline - Date.now()) / 1000));
            }
            const baseRem = Math.max(0, Number(config.remainingSeconds) || 0);
            const waitedSec = Math.max(0, Math.floor((Date.now() - initAtMs) / 1000));
            return Math.max(0, baseRem - waitedSec);
        }

        function mountCoverOverlay(isResume) {
            if (contentRoot) {
                contentRoot.classList.add('scv-exam-locked');
            }

            overlayEl = doc.createElement('div');
            overlayEl.id = 'scvExamCoverOverlay';
            overlayEl.className = 'scv-exam-cover-overlay';
            overlayEl.setAttribute('role', 'dialog');
            overlayEl.setAttribute('aria-modal', 'true');

            const durationChip = config.timeLimitSeconds > 0
                ? '<span class="scv-exam-cover-chip"><i class="fas fa-clock text-warning"></i>' +
                  escapeHtml(labels.durationLabel) + ': ' + escapeHtml(formatMinutesLabel(config.timeLimitSeconds)) + '</span>'
                : '';
            const countChip = config.questionCountLabel
                ? '<span class="scv-exam-cover-chip"><i class="fas fa-list-ol text-primary"></i>' +
                  escapeHtml(config.questionCountLabel) + '</span>'
                : '';
            const resumeNoticeHtml = isResume
                ? '<div class="scv-exam-resume-notice"><i class="fas fa-info-circle me-1"></i>' +
                  escapeHtml(labels.resumeNotice) + '</div>'
                : '';
            const actionButtonText = isResume ? labels.resumeButton : labels.startButton;

            overlayEl.innerHTML =
                '<div class="scv-exam-cover-card">' +
                    '<div class="scv-exam-cover-icon"><i class="fas fa-shield-alt"></i></div>' +
                    '<div class="text-uppercase fw-bold small opacity-75 mb-1" style="letter-spacing:0.08em;">' +
                        escapeHtml(labels.badgeTitle) +
                    '</div>' +
                    '<h3 class="fw-bold mb-1">' + escapeHtml(config.modeLabel || '') + '</h3>' +
                    (config.subtitle ? '<div class="small opacity-75">' + escapeHtml(config.subtitle) + '</div>' : '') +
                    '<div class="scv-exam-cover-meta">' + countChip + durationChip + '</div>' +
                    resumeNoticeHtml +
                    '<ul class="scv-exam-cover-rules">' +
                        '<li><i class="fas fa-eye-slash"></i><span>' + escapeHtml(labels.ruleStartOnce) + '</span></li>' +
                        '<li><i class="fas fa-expand"></i><span>' + escapeHtml(labels.ruleFullscreen) + '</span></li>' +
                        '<li><i class="fas fa-lock"></i><span>' + escapeHtml(labels.ruleNoReset) + '</span></li>' +
                        '<li><i class="fas fa-chart-line"></i><span>' + escapeHtml(labels.ruleNoPenalty) + '</span></li>' +
                    '</ul>' +
                    '<div id="scvExamStartError" class="alert alert-danger py-2 px-3 small mb-3 d-none"></div>' +
                    '<div class="d-flex flex-column gap-2">' +
                        '<button type="button" id="scvExamStartBtn" class="btn btn-primary btn-lg rounded-pill fw-bold py-2 shadow-sm">' +
                            '<i class="fas fa-play-circle me-2"></i>' + escapeHtml(actionButtonText) +
                        '</button>' +
                        (inShellMode ? '' : (
                            '<a href="' + escapeHtml(exitUrl) + '" class="btn btn-outline-secondary rounded-pill py-2 fw-semibold">' +
                                '<i class="fas fa-arrow-left me-1"></i>' + escapeHtml(labels.exitButton) +
                            '</a>'
                        )) +
                    '</div>' +
                '</div>';

            doc.body.appendChild(overlayEl);

            const startBtn = overlayEl.querySelector('#scvExamStartBtn');
            const errBox = overlayEl.querySelector('#scvExamStartError');

            if (startBtn) {
                startBtn.addEventListener('click', async () => {
                    if (startBtn.disabled) return;
                    startBtn.disabled = true;
                    startBtn.innerHTML = '<span class="spinner-border spinner-border-sm me-2"></span>' + escapeHtml(labels.startingButton);
                    if (errBox) errBox.classList.add('d-none');

                    // Mo Fullscreen ngay trong user gesture click (khong chan neu trinh duyet tu choi)
                    const fsPromise = requestFullscreenSafe(doc, win);

                    // Neu phien da chot gio (sau khi F5): KHONG goi lai MarkStarted, chi mo Fullscreen & tiep tuc dong ho thuc te
                    if (isResume) {
                        const fsEntered = await fsPromise;
                        state.enteredFullscreen = !!(state.enteredFullscreen || fsEntered || isCurrentlyFullscreen(doc, win));
                        state.inFullscreen = isCurrentlyFullscreen(doc, win);
                        persist();

                        unlockAndActivate({
                            remainingSeconds: computeLiveRemainingSeconds(),
                            deadlineAt: state.deadlineAtIso,
                            startedAt: state.startedAtIso,
                            alreadyStarted: true
                        });
                        return;
                    }

                    try {
                        const token = getAntiForgeryToken();
                        const resp = await fetch(markStartedUrl, {
                            method: 'POST',
                            headers: {
                                'RequestVerificationToken': token,
                                'X-Requested-With': 'XMLHttpRequest'
                            }
                        });
                        const data = await resp.json();
                        const fsEntered = await fsPromise;

                        if (!resp.ok || !data || !data.success) {
                            throw new Error((data && data.message) || labels.errorStartPrefix);
                        }

                        state.started = true;
                        state.startedAtIso = data.startedAt || new Date().toISOString();
                        const parsedStart = Date.parse(state.startedAtIso);
                        state.startedAtMs = !Number.isNaN(parsedStart) ? parsedStart : Date.now();
                        state.deadlineAtIso = data.deadlineAt || null;
                        state.enteredFullscreen = !!(fsEntered || isCurrentlyFullscreen(doc, win));
                        state.inFullscreen = isCurrentlyFullscreen(doc, win);
                        persist();

                        const rem = typeof data.remainingSeconds === 'number'
                            ? Math.max(0, data.remainingSeconds)
                            : Math.max(0, Number(config.remainingSeconds) || Number(config.timeLimitSeconds) || 0);

                        unlockAndActivate({
                            remainingSeconds: rem,
                            deadlineAt: state.deadlineAtIso,
                            startedAt: state.startedAtIso,
                            alreadyStarted: !!data.alreadyStarted
                        });
                    } catch (err) {
                        await fsPromise;
                        startBtn.disabled = false;
                        startBtn.innerHTML = '<i class="fas fa-play-circle me-2"></i>' + escapeHtml(actionButtonText);
                        if (errBox) {
                            errBox.textContent = (err && err.message) || labels.errorStartPrefix;
                            errBox.classList.remove('d-none');
                        }
                    }
                });
            }
        }

        function getPayload() {
            const now = Date.now();
            const liveAwayMs = state.awayStartMs !== null ? Math.max(0, now - state.awayStartMs) : 0;
            const durationSec = state.startedAtMs > 0 ? Math.max(0, Math.round((now - state.startedAtMs) / 1000)) : 0;
            return {
                fullscreenExitCount: state.fullscreenExitCount,
                tabSwitchCount: state.tabSwitchCount,
                windowBlurCount: state.windowBlurCount,
                totalAwaySeconds: Math.max(0, Math.round((state.totalAwayMs + liveAwayMs) / 1000)),
                actualDurationSeconds: durationSec,
                enteredFullscreen: state.enteredFullscreen,
                startedAtIso: state.startedAtIso || (state.startedAtMs > 0 ? new Date(state.startedAtMs).toISOString() : null),
                endedAtIso: new Date(now).toISOString()
            };
        }

        function markSubmitting() {
            state.submitting = true;
            if (state.blurTimer) {
                clearTimeout(state.blurTimer);
                state.blurTimer = null;
            }
            flushAwayMs();
        }

        function unmarkSubmitting() {
            state.submitting = false;
        }

        function destroy() {
            state.active = false;
            if (state.blurTimer) {
                clearTimeout(state.blurTimer);
                state.blurTimer = null;
            }
            doc.removeEventListener('fullscreenchange', handleFullscreenChange);
            doc.removeEventListener('webkitfullscreenchange', handleFullscreenChange);
            if (inShellMode) {
                try {
                    if (win.top && win.top.document && win.top.document !== doc) {
                        win.top.document.removeEventListener('fullscreenchange', handleFullscreenChange);
                    }
                } catch { }
            }
            doc.removeEventListener('visibilitychange', handleVisibilityChange);
            win.removeEventListener('blur', handleWindowBlur);
            win.removeEventListener('focus', handleWindowFocus);
            if (overlayEl && overlayEl.parentNode) {
                overlayEl.parentNode.removeChild(overlayEl);
                overlayEl = null;
            }
            if (fsBarEl && fsBarEl.parentNode) {
                fsBarEl.parentNode.removeChild(fsBarEl);
                fsBarEl = null;
            }
            if (contentRoot) {
                contentRoot.classList.remove('scv-exam-locked');
            }
            syncFullscreenBodyClass(false);
        }

        if (state.started) {
            if (!state.startedAtMs) {
                state.startedAtMs = Date.now();
                persist();
            }
            const skipResume = consumeSkipResumeFlag(sessionId) || config.showResumeGateOnReload === false;
            if (skipResume) {
                attachTelemetryListeners();
                notifyStart({
                    remainingSeconds: Math.max(0, Number(config.remainingSeconds) || 0),
                    deadlineAt: state.deadlineAtIso,
                    startedAt: state.startedAtIso,
                    alreadyStarted: true
                });
            } else {
                mountCoverOverlay(true);
            }
        } else {
            mountCoverOverlay(false);
        }

        return {
            getPayload,
            markSubmitting,
            unmarkSubmitting,
            clearStorage: () => clearSessionStorage(sessionId),
            enterFullscreen: () => requestFullscreenSafe(doc, win),
            destroy
        };
    }

    return {
        init,
        clearSessionStorage,
        markSkipNextResumeGate,
        formatMinutesLabel,
        isEmbeddedInRunShell,
        notifyRunShellStepDone
    };
});
