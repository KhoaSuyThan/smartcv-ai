(function () {
    'use strict';

    const core = window.SmartCvKanbanCore;
    if (!core) return;

    const VIEW_STORAGE_KEY = 'smartcv_applications_view_mode';

    function resolveInitialViewMode() {
        const params = new URLSearchParams(window.location.search);
        const qView = params.get('view');
        if (qView === 'calendar' || qView === 'list' || qView === 'kanban') {
            return qView;
        }
        const saved = localStorage.getItem(VIEW_STORAGE_KEY);
        if (saved === 'calendar' || saved === 'list' || saved === 'kanban') {
            return saved;
        }
        return 'kanban';
    }

    const state = {
        cards: [],
        resumes: [],
        jobs: [],
        filters: {
            resumeId: '',
            jobId: '',
            searchText: '',
            officialFilter: ''
        },
        recentAutoMovedIds: new Set(),
        activeDetailTrackerId: null,
        viewMode: resolveInitialViewMode(),
        signalRHooked: false
    };

    const OFFICIAL_STATUS_META = {
        Pending: { label: 'Chờ phản hồi', pillClass: 'kanban-pill-amber' },
        Reviewing: { label: 'Đang xem xét', pillClass: 'kanban-pill-sky' },
        Interviewing: { label: 'Đã hẹn phỏng vấn', pillClass: 'kanban-pill-purple' },
        Offered: { label: 'Đã nhận Offer', pillClass: 'kanban-pill-orange' },
        Accepted: { label: 'Đã nhận việc', pillClass: 'kanban-pill-emerald' },
        Rejected: { label: 'NTD từ chối', pillClass: 'kanban-pill-rose' },
        'Từ chối': { label: 'NTD từ chối', pillClass: 'kanban-pill-rose' },
        DeclinedOffer: { label: 'Đã từ chối Offer', pillClass: 'kanban-pill-slate' }
    };

    const SOURCE_LABEL_MAP = {
        SystemSync: 'Hệ thống tự đồng bộ',
        OfficialUpdate: 'Tự động cập nhật từ tiến trình tuyển dụng',
        KanbanDrag: 'Đồng bộ trạng thái',
        KeyboardMove: 'Đồng bộ trạng thái',
        DropdownMove: 'Đồng bộ trạng thái',
        UndoRollback: 'Hoàn tác'
    };

    function getAntiForgeryToken() {
        const input = document.querySelector('#kanbanAntiForgeryForm input[name="__RequestVerificationToken"]');
        return input ? input.value : '';
    }

    function announceA11y(text) {
        const el = document.getElementById('kanban-a11y-announcer');
        if (!el) return;
        el.textContent = '';
        window.setTimeout(function () {
            el.textContent = text;
        }, 40);
    }

    function showToast(type, message) {
        const container = document.getElementById('kanbanToastContainer');
        if (!container || typeof bootstrap === 'undefined') return;

        const bgClass = type === 'error'
            ? 'text-bg-danger'
            : (type === 'info' ? 'text-bg-primary' : 'text-bg-success');

        const toastEl = document.createElement('div');
        toastEl.className = 'toast align-items-center border-0 shadow ' + bgClass;
        toastEl.setAttribute('role', 'status');
        toastEl.setAttribute('aria-live', 'polite');

        toastEl.innerHTML =
            '<div class="d-flex align-items-center p-2">' +
            '<div class="toast-body fw-semibold small flex-grow-1">' + core.escapeHtml(message) + '</div>' +
            '<button type="button" class="btn-close btn-close-white ms-2 me-1" data-bs-dismiss="toast" aria-label="Đóng"></button>' +
            '</div>';

        container.appendChild(toastEl);
        const bsToast = new bootstrap.Toast(toastEl, { delay: 4500 });
        toastEl.addEventListener('hidden.bs.toast', function () {
            toastEl.remove();
        });
        bsToast.show();
    }

    function switchViewMode(mode) {
        state.viewMode = (mode === 'list' || mode === 'calendar') ? mode : 'kanban';
        localStorage.setItem(VIEW_STORAGE_KEY, state.viewMode);

        const kanbanSection = document.getElementById('kanbanBoardView');
        const calendarSection = document.getElementById('interviewCalendarView');
        const listSection = document.getElementById('tableListView');
        const btnKanban = document.getElementById('btnViewKanban');
        const btnCalendar = document.getElementById('btnViewCalendar');
        const btnList = document.getElementById('btnViewList');

        if (kanbanSection) kanbanSection.classList.toggle('d-none', state.viewMode !== 'kanban');
        if (calendarSection) calendarSection.classList.toggle('d-none', state.viewMode !== 'calendar');
        if (listSection) listSection.classList.toggle('d-none', state.viewMode !== 'list');

        if (btnKanban) {
            btnKanban.classList.toggle('active', state.viewMode === 'kanban');
            btnKanban.setAttribute('aria-pressed', state.viewMode === 'kanban' ? 'true' : 'false');
        }
        if (btnCalendar) {
            btnCalendar.classList.toggle('active', state.viewMode === 'calendar');
            btnCalendar.setAttribute('aria-pressed', state.viewMode === 'calendar' ? 'true' : 'false');
        }
        if (btnList) {
            btnList.classList.toggle('active', state.viewMode === 'list');
            btnList.setAttribute('aria-pressed', state.viewMode === 'list' ? 'true' : 'false');
        }

        if (state.viewMode === 'calendar' && typeof window.reloadInterviewCalendar === 'function') {
            window.reloadInterviewCalendar();
        }
    }

    function formatDateTime(val) {
        if (!val) return '--';
        const d = new Date(val);
        if (isNaN(d.getTime())) return '--';
        return d.toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' }) + ' · ' +
            d.toLocaleDateString('vi-VN');
    }

    function renderFilterDropdowns() {
        const resumeSelect = document.getElementById('kanbanFilterResume');
        if (resumeSelect) {
            const currentVal = state.filters.resumeId;
            let html = '<option value="">Tất cả CV (' + state.resumes.length + ')</option>';
            html += '<option value="unlinked">Chưa gắn CV</option>';
            state.resumes.forEach(function (r) {
                html += '<option value="' + r.id + '">' + core.escapeHtml(r.label) + '</option>';
            });
            resumeSelect.innerHTML = html;
            resumeSelect.value = currentVal;
        }

        const jobSelect = document.getElementById('kanbanFilterJob');
        if (jobSelect) {
            const currentVal = state.filters.jobId;
            let html = '<option value="">Tất cả vị trí (' + state.jobs.length + ')</option>';
            state.jobs.forEach(function (j) {
                const sub = j.subLabel ? ' — ' + j.subLabel : '';
                html += '<option value="' + j.id + '">' + core.escapeHtml(j.label + sub) + '</option>';
            });
            jobSelect.innerHTML = html;
            jobSelect.value = currentVal;
        }
    }

    function buildStageHighlightHtml(card) {
        if (card.kanbanStatus === 'Interview' && card.interviewSchedule) {
            const timeText = formatDateTime(card.interviewSchedule.interviewTime);
            const modeText = card.interviewSchedule.locationType === 'Online' ? 'Phỏng vấn Online' : 'Phỏng vấn Offline';
            const testBadge = card.assignedInterviewSessionId
                ? ('<div class="mt-1 small fw-semibold">' + (card.assignedInterviewStatus === 0
                    ? '<i class="fas fa-edit me-1 text-warning"></i>Có bài test sơ loại chưa làm'
                    : (card.assignedInterviewScore != null
                        ? '<i class="fas fa-check-circle me-1 text-success"></i>Bài test: ' + card.assignedInterviewScore + '/100'
                        : '<i class="fas fa-check-circle me-1 text-info"></i>Đã nộp bài test (chờ chấm)')) + '</div>')
                : '';
            return (
                '<div class="kanban-stage-box kanban-stage-interview">' +
                '  <div class="fw-bold"><i class="fas fa-video me-1"></i>' + core.escapeHtml(modeText) + '</div>' +
                '  <div class="mt-1">' + core.escapeHtml(timeText) + '</div>' +
                   testBadge +
                '</div>'
            );
        }

        if (card.kanbanStatus === 'Interview' && card.assignedInterviewSessionId) {
            const testStatusText = card.assignedInterviewStatus === 0
                ? 'Chưa làm bài • Bấm để làm ngay'
                : (card.assignedInterviewScore != null
                    ? 'Đã chấm điểm: ' + card.assignedInterviewScore + '/100'
                    : 'Đã nộp bài • Đang chờ NTD chấm');
            return (
                '<div class="kanban-stage-box kanban-stage-interview">' +
                '  <div class="fw-bold"><i class="fas fa-robot me-1"></i>Bài test từ Nhà tuyển dụng</div>' +
                '  <div class="mt-1">' + core.escapeHtml(testStatusText) + '</div>' +
                '</div>'
            );
        }

        if (card.kanbanStatus === 'Offer' && card.jobOffer) {
            const offerStateText = card.jobOffer.status === 'Accepted'
                ? 'Bạn đã đồng ý nhận việc'
                : (card.jobOffer.status === 'Declined' ? 'Đã từ chối Offer' : 'Đang chờ bạn phản hồi');
            return (
                '<div class="kanban-stage-box kanban-stage-offer">' +
                '  <div class="fw-bold"><i class="fas fa-gift me-1"></i>Offer: ' + core.escapeHtml(card.jobOffer.salary || 'Thỏa thuận') + '</div>' +
                '  <div class="mt-1">' + core.escapeHtml(offerStateText) + '</div>' +
                '</div>'
            );
        }

        // Cột Đã nộp (Pending) không cần hiện badge "Chờ phản hồi" để thẻ gọn hơn
        if (card.kanbanStatus === 'Applied' && (!card.officialStatus || card.officialStatus === 'Pending')) {
            return '';
        }

        if (card.officialStatus) {
            const meta = OFFICIAL_STATUS_META[card.officialStatus];
            if (meta) {
                return '<div class="mt-2"><span class="kanban-pill ' + meta.pillClass + '"><span class="kanban-pill-dot"></span>' +
                    core.escapeHtml(meta.label) + '</span></div>';
            }
        }

        return '<div class="mt-2"><span class="kanban-pill kanban-pill-neutral"><span class="kanban-pill-dot"></span>Đã lưu quan tâm</span></div>';
    }

    function buildCardFooterHtml(card, safeJobUrl) {
        let primaryAction = '';
        if (card.kanbanStatus === 'Interested') {
            primaryAction =
                '<div class="d-flex align-items-center gap-1">' +
                '  <a href="' + safeJobUrl + '" class="kanban-btn kanban-btn-primary"><i class="fas fa-paper-plane"></i>Nộp CV</a>' +
                '  <button type="button" class="kanban-btn kanban-btn-danger-ghost js-btn-unsave-job" data-job-id="' + card.jobId + '" title="Bỏ khỏi danh sách quan tâm">' +
                '    <i class="fas fa-bookmark"></i>Bỏ lưu' +
                '  </button>' +
                '</div>';
        } else if (card.kanbanStatus === 'Interview' && card.interviewSchedule) {
            const practiceHref = card.resumeId
                ? ('/Interview/Practice?jobId=' + encodeURIComponent(String(card.jobId)) + '&resumeId=' + encodeURIComponent(String(card.resumeId)))
                : ('/Interview/Practice?jobId=' + encodeURIComponent(String(card.jobId)));
            const assignedBtn = card.assignedInterviewSessionId
                ? ('  <a href="/Interview/AssignedInterview?sessionId=' + encodeURIComponent(String(card.assignedInterviewSessionId)) +
                   '" class="kanban-btn kanban-btn-primary" title="Mở bài test do NTD giao"><i class="fas fa-edit"></i>' +
                   (card.assignedInterviewStatus === 0 ? 'Làm test' : 'Xem test') + '</a>')
                : ('  <a href="' + practiceHref + '" class="kanban-btn kanban-btn-primary" title="Luyện phỏng vấn đúng Job và CV"><i class="fas fa-robot"></i>Luyện PV</a>');
            primaryAction =
                '<div class="d-flex align-items-center gap-1">' +
                '  <button type="button" class="kanban-btn kanban-btn-purple js-btn-view-interview" data-tracker-id="' + card.trackerId + '"><i class="fas fa-calendar-alt"></i>Xem lịch PV</button>' +
                   assignedBtn +
                '</div>';
        } else if (card.kanbanStatus === 'Interview' && card.assignedInterviewSessionId) {
            const assignedHref = '/Interview/AssignedInterview?sessionId=' + encodeURIComponent(String(card.assignedInterviewSessionId));
            primaryAction =
                '<a href="' + assignedHref + '" class="kanban-btn kanban-btn-purple" title="Làm bài test đánh giá năng lực do NTD giao">' +
                '  <i class="fas ' + (card.assignedInterviewStatus === 0 ? 'fa-edit' : 'fa-eye') + '"></i>' +
                   (card.assignedInterviewStatus === 0 ? 'Làm bài test' : 'Xem bài test') +
                '</a>';
        } else if (card.kanbanStatus === 'Offer' && card.jobOffer) {
            primaryAction = '<button type="button" class="kanban-btn kanban-btn-orange js-btn-view-offer" data-tracker-id="' +
                card.trackerId + '"><i class="fas fa-file-signature"></i>Xem Offer</button>';
        } else if (card.applicationId && (card.officialStatus === 'Pending' || card.officialStatus === 'Reviewing')) {
            primaryAction = '<button type="button" class="kanban-btn kanban-btn-danger-ghost js-btn-withdraw-app" data-app-id="' +
                card.applicationId + '"><i class="fas fa-ban"></i>Hủy đơn</button>';
        } else {
            primaryAction = '<a href="' + safeJobUrl + '" class="kanban-btn kanban-btn-ghost"><i class="fas fa-external-link-alt"></i>Xem tin</a>';
        }

        // Ở cột Đã nộp, nút Chi tiết đẩy thẳng tới trang chi tiết công việc
        const detailAction = card.kanbanStatus === 'Applied'
            ? '<a href="' + safeJobUrl + '" class="kanban-btn kanban-btn-ghost ms-auto" title="Xem chi tiết công việc">' +
              '  <i class="fas fa-external-link-alt"></i>Chi tiết' +
              '</a>'
            : '<button type="button" class="kanban-btn kanban-btn-ghost ms-auto js-btn-card-detail" data-tracker-id="' +
              card.trackerId + '" title="Xem lịch sử tự động & ghi chú">' +
              '  <i class="fas fa-history"></i>Chi tiết' +
              '</button>';

        return (
            '<div class="kanban-card-footer">' +
               primaryAction +
               detailAction +
            '</div>'
        );
    }

    function buildCardHtml(card) {
        const safeJobUrl = '/Home/Details/' + encodeURIComponent(String(card.jobId));
        const logoHtml = core.isSafeHttpUrl(card.companyLogoUrl)
            ? '<img src="' + core.escapeHtml(card.companyLogoUrl) + '" alt="Logo" class="kanban-card-logo">'
            : '<div class="kanban-card-monogram">' + core.escapeHtml(core.getCompanyInitials(card.companyName)) + '</div>';

        const resumeLine = '<div class="kanban-card-meta-item"><i class="far fa-file-alt"></i><span class="text-truncate">' +
            core.escapeHtml(card.resumeTitle || 'Chưa gắn CV') + '</span></div>';

        const stageHighlightHtml = buildStageHighlightHtml(card);
        const noteHtml = card.notes
            ? '<div class="kanban-card-note-preview" title="' + core.escapeHtml(card.notes) + '">' + core.escapeHtml(card.notes) + '</div>'
            : '';
        const footerHtml = buildCardFooterHtml(card, safeJobUrl);
        const highlightClass = state.recentAutoMovedIds.has(card.trackerId) ? ' kanban-card-auto-moved' : '';

        const ariaLabel = card.jobTitle + ' tại ' + card.companyName + ', đang ở cột ' +
            core.getColumnLabel(card.kanbanStatus) + '. Nhấn Enter để xem chi tiết và lịch sử.';

        return (
            '<article class="kanban-card' + highlightClass + '" tabindex="0" role="listitem" ' +
            'data-tracker-id="' + card.trackerId + '" data-status="' + core.escapeHtml(card.kanbanStatus) + '" ' +
            'aria-label="' + core.escapeHtml(ariaLabel) + '">' +
            '  <div class="d-flex align-items-start gap-2">' +
                 logoHtml +
            '    <div class="flex-grow-1 min-w-0">' +
            '      <a href="' + safeJobUrl + '" class="kanban-card-job-title">' + core.escapeHtml(card.jobTitle) + '</a>' +
            '      <div class="kanban-card-company text-truncate">' + core.escapeHtml(card.companyName) + '</div>' +
            '    </div>' +
            '  </div>' +
               stageHighlightHtml +
            '  <div class="kanban-card-meta">' + resumeLine + '</div>' +
               noteHtml +
               footerHtml +
            '</article>'
        );
    }

    function renderBoard() {
        const root = document.getElementById('kanbanBoardRoot');
        if (!root) return;

        const filteredCards = core.filterKanbanCards(state.cards, state.filters);
        const summaryEl = document.getElementById('kanbanFilterSummary');
        if (summaryEl) {
            summaryEl.textContent = filteredCards.length === state.cards.length
                ? (state.cards.length + ' việc làm')
                : ('Hiển thị ' + filteredCards.length + ' / ' + state.cards.length);
        }

        let columnsHtml = '';
        core.KANBAN_COLUMNS.forEach(function (col) {
            const colCards = filteredCards
                .filter(function (c) { return c.kanbanStatus === col.key; })
                .sort(function (a, b) {
                    return new Date(b.updatedAt) - new Date(a.updatedAt);
                });

            const totalInCol = state.cards.filter(function (c) { return c.kanbanStatus === col.key; }).length;
            const countLabel = colCards.length === totalInCol
                ? String(totalInCol)
                : (colCards.length + '/' + totalInCol);

            const cardsHtml = colCards.length > 0
                ? colCards.map(buildCardHtml).join('')
                : '<div class="kanban-empty-col"><i class="fas fa-inbox d-block fs-5 mb-1 opacity-50"></i>Chưa có thẻ nào</div>';

            columnsHtml += (
                '<section class="kanban-column" data-status="' + col.key + '" ' +
                'role="region" aria-label="Cột ' + core.escapeHtml(col.label) + '">' +
                '  <header class="kanban-column-header ' + col.headerClass + '" title="' + core.escapeHtml(col.description) + '">' +
                '    <h3 class="kanban-column-title"><i class="' + col.icon + '"></i><span>' + core.escapeHtml(col.label) + '</span></h3>' +
                '    <span class="kanban-column-count">' + core.escapeHtml(countLabel) + '</span>' +
                '  </header>' +
                '  <div class="kanban-column-list" role="list" data-status="' + col.key + '">' +
                     cardsHtml +
                '  </div>' +
                '</section>'
            );
        });

        root.innerHTML = columnsHtml;
        bindBoardEvents(root);
    }

    function bindBoardEvents(root) {
        root.querySelectorAll('.kanban-card').forEach(function (cardEl) {
            const trackerId = Number(cardEl.getAttribute('data-tracker-id'));
            cardEl.addEventListener('keydown', function (e) {
                if (e.target !== cardEl) return;
                if (e.key === 'Enter' || e.key === ' ') {
                    e.preventDefault();
                    openCardDetailModal(trackerId);
                }
            });
        });

        root.querySelectorAll('.js-btn-card-detail').forEach(function (btn) {
            btn.addEventListener('click', function () {
                openCardDetailModal(Number(btn.getAttribute('data-tracker-id')));
            });
        });

        root.querySelectorAll('.js-btn-view-interview').forEach(function (btn) {
            btn.addEventListener('click', function () {
                const card = state.cards.find(function (c) { return c.trackerId === Number(btn.getAttribute('data-tracker-id')); });
                if (card && card.interviewSchedule && typeof window.openCandidateInterviewModal === 'function') {
                    window.openCandidateInterviewModal(
                        card.interviewSchedule.interviewTime,
                        card.interviewSchedule.locationType,
                        card.interviewSchedule.location,
                        card.interviewSchedule.notes || ''
                    );
                }
            });
        });

        root.querySelectorAll('.js-btn-view-offer').forEach(function (btn) {
            btn.addEventListener('click', function () {
                const card = state.cards.find(function (c) { return c.trackerId === Number(btn.getAttribute('data-tracker-id')); });
                if (card && card.jobOffer && card.applicationId && typeof window.openCandidateOfferModal === 'function') {
                    window.openCandidateOfferModal(
                        card.applicationId,
                        card.jobOffer.salary,
                        card.jobOffer.startDate,
                        card.jobOffer.notes || '',
                        card.jobOffer.status,
                        card.jobOffer.workLocation || ''
                    );
                }
            });
        });

        root.querySelectorAll('.js-btn-unsave-job').forEach(function (btn) {
            btn.addEventListener('click', async function () {
                const jobId = Number(btn.getAttribute('data-job-id'));
                if (!jobId) return;
                btn.disabled = true;
                try {
                    const res = await fetch('/Home/ToggleSaveJob', {
                        method: 'POST',
                        headers: {
                            'Content-Type': 'application/x-www-form-urlencoded',
                            'RequestVerificationToken': getAntiForgeryToken()
                        },
                        body: 'jobId=' + encodeURIComponent(String(jobId))
                    });
                    const result = await res.json();
                    if (result.success && !result.isSaved) {
                        state.cards = state.cards.filter(function (c) { return !(c.jobId === jobId && !c.applicationId); });
                        renderBoard();
                        showToast('success', 'Đã bỏ lưu việc làm khỏi cột Đang quan tâm.');
                    } else {
                        showToast('error', (result && result.message) || 'Không thể bỏ lưu việc làm.');
                    }
                } catch (err) {
                    showToast('error', 'Lỗi kết nối khi bỏ lưu việc làm.');
                } finally {
                    btn.disabled = false;
                }
            });
        });

        root.querySelectorAll('.js-btn-withdraw-app').forEach(function (btn) {
            btn.addEventListener('click', async function () {
                const appId = Number(btn.getAttribute('data-app-id'));
                if (!appId) return;
                if (!window.confirm('Bạn có chắc chắn muốn hủy đơn ứng tuyển này? Thẻ sẽ tự động chuyển sang cột Từ chối / Đã đóng.')) {
                    return;
                }
                btn.disabled = true;
                try {
                    const res = await fetch('/Jobs/WithdrawApplication', {
                        method: 'POST',
                        headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
                        body: 'applicationId=' + encodeURIComponent(String(appId))
                    });
                    const result = await res.json();
                    if (result.success) {
                        showToast('success', result.message || 'Đã hủy đơn ứng tuyển.');
                        await loadBoard({ silent: true, highlightChanged: true });
                    } else {
                        showToast('error', result.message || 'Không thể hủy đơn.');
                    }
                } catch (err) {
                    showToast('error', 'Lỗi kết nối khi hủy đơn ứng tuyển.');
                } finally {
                    btn.disabled = false;
                }
            });
        });
    }

    async function loadBoard(options) {
        const opts = options || {};
        const loadingEl = document.getElementById('kanbanLoadingState');
        const root = document.getElementById('kanbanBoardRoot');
        if (!opts.silent && loadingEl) loadingEl.classList.remove('d-none');

        const previousCards = state.cards.slice();

        try {
            const response = await fetch('/api/application-tracker/board', { method: 'GET' });
            if (!response.ok) throw new Error('HTTP ' + response.status);

            const data = await response.json();
            const nextCards = Array.isArray(data.cards) ? data.cards : [];
            state.resumes = Array.isArray(data.resumes) ? data.resumes : [];
            state.jobs = Array.isArray(data.jobs) ? data.jobs : [];

            const autoMoved = opts.highlightChanged
                ? core.detectAutoMovedCards(previousCards, nextCards)
                : [];

            state.recentAutoMovedIds = new Set(autoMoved.map(function (m) { return m.trackerId; }));
            state.cards = nextCards;

            renderFilterDropdowns();
            renderBoard();

            if (autoMoved.length > 0) {
                const first = autoMoved[0];
                const msg = autoMoved.length === 1
                    ? ('"' + first.jobTitle + '" đã tự động chuyển sang cột "' + core.getColumnLabel(first.toStatus) + '".')
                    : (autoMoved.length + ' thẻ vừa được tự động cập nhật cột mới.');
                showToast('info', msg);
                announceA11y(msg);
                window.setTimeout(function () {
                    state.recentAutoMovedIds.clear();
                }, 2600);
            }
        } catch (err) {
            if (!opts.silent && root) {
                root.innerHTML =
                    '<div class="alert alert-danger rounded-4 p-4 text-center">' +
                    '  <i class="fas fa-exclamation-triangle fs-3 mb-2 d-block"></i>' +
                    '  <div class="fw-bold mb-2">Không thể tải dữ liệu Bảng Kanban</div>' +
                    '  <button type="button" class="btn btn-sm btn-danger rounded-pill px-3" id="btnRetryLoadBoard">Thử tải lại</button>' +
                    '</div>';
                const retryBtn = document.getElementById('btnRetryLoadBoard');
                if (retryBtn) retryBtn.addEventListener('click', function () { loadBoard(); });
            }
        } finally {
            if (loadingEl) loadingEl.classList.add('d-none');
        }
    }

    function hookSignalRAutoSync() {
        if (state.signalRHooked) return;
        let attempts = 0;
        const timer = window.setInterval(function () {
            attempts++;
            if (window._userSessionConnection && typeof window._userSessionConnection.on === 'function') {
                state.signalRHooked = true;
                window._userSessionConnection.on('ReceiveNotification', function (notification) {
                    if (notification && (notification.type === 'Application' || notification.type === 'Interview')) {
                        loadBoard({ silent: true, highlightChanged: true });
                    }
                });
                window.clearInterval(timer);
            } else if (attempts >= 20) {
                window.clearInterval(timer);
            }
        }, 800);
    }

    function populateDetailModalHeader(card) {
        if (!card) return;
        document.getElementById('detailJobTitle').textContent = card.jobTitle || '--';
        document.getElementById('detailCompanyName').textContent = card.companyName || '--';
        document.getElementById('detailKanbanStatus').textContent = core.getColumnLabel(card.kanbanStatus);

        const officialSpan = document.getElementById('detailOfficialStatus');
        const officialMeta = card.officialStatus ? OFFICIAL_STATUS_META[card.officialStatus] : null;
        if (officialMeta) {
            officialSpan.className = 'kanban-pill ' + officialMeta.pillClass;
            officialSpan.innerHTML = '<span class="kanban-pill-dot"></span>' + core.escapeHtml(officialMeta.label);
        } else {
            officialSpan.className = 'kanban-pill kanban-pill-neutral';
            officialSpan.innerHTML = '<span class="kanban-pill-dot"></span>Đã lưu quan tâm (chưa nộp)';
        }

        const resumeSelect = document.getElementById('detailResumeSelect');
        const resumeLockHint = document.getElementById('detailResumeLockHint');
        let optsHtml = '<option value="">-- Chưa gắn CV --</option>';
        state.resumes.forEach(function (r) {
            optsHtml += '<option value="' + r.id + '">' + core.escapeHtml(r.label) + '</option>';
        });
        resumeSelect.innerHTML = optsHtml;
        resumeSelect.value = card.resumeId ? String(card.resumeId) : '';
        resumeSelect.disabled = Boolean(card.applicationId);
        if (resumeLockHint) {
            resumeLockHint.classList.toggle('d-none', !card.applicationId);
        }

        document.getElementById('detailNotesInput').value = card.notes || '';

        const jobLink = document.getElementById('detailJobExternalLink');
        if (jobLink) {
            jobLink.href = '/Home/Details/' + encodeURIComponent(String(card.jobId));
        }

        const practiceLink = document.getElementById('detailPracticeLink');
        if (practiceLink) {
            practiceLink.href = card.resumeId
                ? ('/Interview/Practice?jobId=' + encodeURIComponent(String(card.jobId)) + '&resumeId=' + encodeURIComponent(String(card.resumeId)))
                : ('/Interview/Practice?jobId=' + encodeURIComponent(String(card.jobId)));
        }
    }

    async function loadCardHistory(trackerId) {
        const timelineEl = document.getElementById('detailHistoryTimeline');
        if (!timelineEl) return;
        timelineEl.innerHTML = '<div class="text-muted small"><span class="spinner-border spinner-border-sm me-2"></span>Đang tải lịch sử...</div>';

        try {
            const response = await fetch('/api/application-tracker/' + trackerId + '/history');
            const result = await response.json();
            if (!response.ok || !result.success) {
                timelineEl.innerHTML = '<div class="text-danger small">' + core.escapeHtml(result.message || 'Không tải được lịch sử.') + '</div>';
                return;
            }

            const items = Array.isArray(result.data) ? result.data : [];
            if (items.length === 0) {
                timelineEl.innerHTML = '<div class="text-muted small">Chưa có lịch sử cập nhật trạng thái.</div>';
                return;
            }

            timelineEl.innerHTML = items.map(function (h) {
                const fromText = h.fromStatus
                    ? '<span class="badge bg-secondary-subtle text-secondary-emphasis">' + core.escapeHtml(core.getColumnLabel(h.fromStatus)) + '</span> <i class="fas fa-arrow-right mx-1 text-muted small"></i> '
                    : '';
                const toText = '<span class="badge bg-primary-subtle text-primary-emphasis">' + core.escapeHtml(core.getColumnLabel(h.toStatus)) + '</span>';
                const sourceText = SOURCE_LABEL_MAP[h.changeSource] || h.changeSource;
                const noteText = h.note ? '<div class="text-muted small mt-1">' + core.escapeHtml(h.note) + '</div>' : '';

                return (
                    '<div class="kanban-timeline-item">' +
                    '  <span class="kanban-timeline-dot"></span>' +
                    '  <div class="d-flex justify-content-between align-items-center flex-wrap gap-1">' +
                    '    <div>' + fromText + toText + '</div>' +
                    '    <small class="text-muted">' + core.escapeHtml(formatDateTime(h.changedAt)) + '</small>' +
                    '  </div>' +
                    '  <div class="small fw-semibold text-secondary mt-1">' + core.escapeHtml(sourceText) + '</div>' +
                       noteText +
                    '</div>'
                );
            }).join('');
        } catch (err) {
            timelineEl.innerHTML = '<div class="text-danger small">Lỗi kết nối khi tải lịch sử.</div>';
        }
    }

    function openCardDetailModal(trackerId, initialTab) {
        const card = state.cards.find(function (c) { return c.trackerId === trackerId; });
        if (!card || typeof bootstrap === 'undefined') return;
        state.activeDetailTrackerId = trackerId;
        populateDetailModalHeader(card);
        loadCardHistory(trackerId);

        document.dispatchEvent(new CustomEvent('smartcv:kanbanDetailOpened', {
            detail: { card: card, initialTab: initialTab || 'overview' }
        }));

        const modalEl = document.getElementById('kanbanDetailModal');
        bootstrap.Modal.getOrCreateInstance(modalEl).show();
    }

    function bindStaticControls() {
        const btnKanban = document.getElementById('btnViewKanban');
        const btnCalendar = document.getElementById('btnViewCalendar');
        const btnList = document.getElementById('btnViewList');
        if (btnKanban) btnKanban.addEventListener('click', function () { switchViewMode('kanban'); });
        if (btnCalendar) btnCalendar.addEventListener('click', function () { switchViewMode('calendar'); });
        if (btnList) btnList.addEventListener('click', function () { switchViewMode('list'); });

        const resumeSelect = document.getElementById('kanbanFilterResume');
        const jobSelect = document.getElementById('kanbanFilterJob');
        const officialSelect = document.getElementById('kanbanFilterOfficial');
        const searchInput = document.getElementById('kanbanFilterSearch');
        const clearBtn = document.getElementById('btnClearKanbanFilters');

        if (resumeSelect) {
            resumeSelect.addEventListener('change', function () {
                state.filters.resumeId = resumeSelect.value;
                renderBoard();
            });
        }
        if (jobSelect) {
            jobSelect.addEventListener('change', function () {
                state.filters.jobId = jobSelect.value;
                renderBoard();
            });
        }
        if (officialSelect) {
            officialSelect.addEventListener('change', function () {
                state.filters.officialFilter = officialSelect.value;
                renderBoard();
            });
        }
        if (searchInput) {
            searchInput.addEventListener('input', function () {
                state.filters.searchText = searchInput.value;
                renderBoard();
            });
        }
        if (clearBtn) {
            clearBtn.addEventListener('click', function () {
                state.filters = { resumeId: '', jobId: '', searchText: '', officialFilter: '' };
                if (resumeSelect) resumeSelect.value = '';
                if (jobSelect) jobSelect.value = '';
                if (officialSelect) officialSelect.value = '';
                if (searchInput) searchInput.value = '';
                renderBoard();
            });
        }

        const btnSaveNote = document.getElementById('btnDetailSaveNote');
        if (btnSaveNote) {
            btnSaveNote.addEventListener('click', async function () {
                if (!state.activeDetailTrackerId) return;
                const notes = document.getElementById('detailNotesInput').value;
                try {
                    const res = await fetch('/api/application-tracker/note', {
                        method: 'POST',
                        headers: {
                            'Content-Type': 'application/json',
                            'RequestVerificationToken': getAntiForgeryToken()
                        },
                        body: JSON.stringify({ trackerId: state.activeDetailTrackerId, notes: notes })
                    });
                    const result = await res.json();
                    if (!res.ok || !result.success) {
                        showToast('error', (result && result.message) || 'Không thể lưu ghi chú.');
                        return;
                    }
                    state.cards = state.cards.map(function (c) {
                        return c.trackerId === state.activeDetailTrackerId ? result.data : c;
                    });
                    renderBoard();
                    showToast('success', 'Đã lưu ghi chú.');
                } catch (err) {
                    showToast('error', 'Lỗi kết nối khi lưu ghi chú.');
                }
            });
        }

        const detailResumeSelect = document.getElementById('detailResumeSelect');
        if (detailResumeSelect) {
            detailResumeSelect.addEventListener('change', async function () {
                if (!state.activeDetailTrackerId) return;
                const val = detailResumeSelect.value;
                const resumeId = val ? Number(val) : null;
                try {
                    const res = await fetch('/api/application-tracker/link-resume', {
                        method: 'POST',
                        headers: {
                            'Content-Type': 'application/json',
                            'RequestVerificationToken': getAntiForgeryToken()
                        },
                        body: JSON.stringify({ trackerId: state.activeDetailTrackerId, resumeId: resumeId })
                    });
                    const result = await res.json();
                    if (!res.ok || !result.success) {
                        showToast('error', (result && result.message) || 'Không thể cập nhật CV.');
                        return;
                    }
                    state.cards = state.cards.map(function (c) {
                        return c.trackerId === state.activeDetailTrackerId ? result.data : c;
                    });
                    renderBoard();
                    showToast('success', result.message || 'Đã cập nhật CV liên kết.');
                } catch (err) {
                    showToast('error', 'Lỗi kết nối khi cập nhật CV.');
                }
            });
        }

        document.addEventListener('visibilitychange', function () {
            if (document.visibilityState === 'visible') {
                loadBoard({ silent: true, highlightChanged: true });
            }
        });
    }

    document.addEventListener('DOMContentLoaded', function () {
        if (!document.getElementById('kanbanBoardRoot')) return;
        switchViewMode(state.viewMode);
        bindStaticControls();
        hookSignalRAutoSync();
        loadBoard();
    });

    window.showKanbanToast = showToast;
    window.reloadKanbanBoard = loadBoard;
    window.openKanbanDetailModalByTracker = openCardDetailModal;
})();
