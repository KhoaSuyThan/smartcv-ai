(function () {
    'use strict';

    const core = window.SmartCvInterviewCore;
    if (!core) return;

    const state = {
        events: [],
        trackers: [],
        notes: [],
        channelStatus: { emailConfigured: false, allowedChannels: ['None'], notice: '' },
        filters: {
            search: '',
            status: 'all'
        },
        activeDetailTrackerId: null,
        editingEventId: null,
        editingNoteId: null
    };

    function getAntiForgeryToken() {
        const input = document.querySelector('#kanbanAntiForgeryForm input[name="__RequestVerificationToken"]');
        return input ? input.value : '';
    }

    function notify(type, message) {
        if (typeof window.showKanbanToast === 'function') {
            window.showKanbanToast(type, message);
            return;
        }
        window.alert(message);
    }

    function detectBrowserTimeZone() {
        try {
            const tz = Intl.DateTimeFormat().resolvedOptions().timeZone;
            if (tz && core.COMMON_TIMEZONES.some(function (t) { return t.id === tz; })) {
                return tz;
            }
        } catch (e) { }
        return 'Asia/Ho_Chi_Minh';
    }

    function populateTimeZoneSelect() {
        const select = document.getElementById('ivEventTimeZone');
        if (!select || select.options.length > 0) return;
        select.innerHTML = core.COMMON_TIMEZONES.map(function (tz) {
            return '<option value="' + core.escapeHtml(tz.id) + '">' + core.escapeHtml(tz.label) + '</option>';
        }).join('');
    }

    function populateTrackerSelect(selectedTrackerId) {
        const select = document.getElementById('ivEventTrackerId');
        if (!select) return;
        if (!state.trackers || state.trackers.length === 0) {
            select.innerHTML = '<option value="">-- Bạn chưa có tin tuyển dụng nào trong Kanban --</option>';
            return;
        }
        select.innerHTML = state.trackers.map(function (t) {
            return '<option value="' + t.trackerId + '">' +
                core.escapeHtml(t.jobTitle + ' — ' + t.companyName) +
                '</option>';
        }).join('');
        if (selectedTrackerId) {
            select.value = String(selectedTrackerId);
        }
    }

    function updateUpcomingBadge() {
        const badge = document.getElementById('calendarUpcomingBadge');
        if (!badge) return;
        const { upcoming } = core.partitionEvents(state.events);
        if (upcoming.length > 0) {
            badge.textContent = String(upcoming.length);
            badge.classList.remove('d-none');
        } else {
            badge.classList.add('d-none');
        }
    }

    async function fetchOverview() {
        try {
            const res = await fetch('/api/interview-schedule', { method: 'GET' });
            if (!res.ok) throw new Error('HTTP ' + res.status);
            const data = await res.json();
            state.events = Array.isArray(data.events) ? data.events : [];
            state.trackers = Array.isArray(data.trackers) ? data.trackers : [];
            state.channelStatus = data.channelStatus || { emailConfigured: false, allowedChannels: ['None'], notice: '' };
            updateUpcomingBadge();
            renderCalendarView();
            return data;
        } catch (err) {
            const root = document.getElementById('interviewCalendarRoot');
            if (root) {
                root.innerHTML = '<div class="alert alert-danger rounded-4 p-4 text-center">Không thể tải lịch phỏng vấn. Vui lòng thử lại.</div>';
            }
            return null;
        }
    }

    function filterEvents(events) {
        const q = (state.filters.search || '').trim().toLowerCase();
        const statusFilter = state.filters.status || 'all';

        return events.filter(function (ev) {
            if (statusFilter !== 'all' && ev.status !== statusFilter) return false;
            if (q) {
                const hay = [
                    ev.title || '',
                    ev.jobTitle || '',
                    ev.companyName || '',
                    ev.interviewerName || '',
                    ev.location || '',
                    ev.preparationNotes || ''
                ].join(' ').toLowerCase();
                if (!hay.includes(q)) return false;
            }
            return true;
        });
    }

    function buildEventCardHtml(ev) {
        const isRecruiter = ev.sourceType === 'Recruiter';
        const sourceBadge = isRecruiter
            ? '<span class="iv-badge iv-badge-recruiter"><i class="fas fa-building me-1"></i>Từ NTD</span>'
            : '<span class="iv-badge iv-badge-personal"><i class="fas fa-user-clock me-1"></i>Cá nhân</span>';

        let extraStatusBadge = '';
        if (ev.status === 'Completed') {
            extraStatusBadge = '<span class="iv-badge iv-badge-completed">Đã hoàn thành</span>';
        } else if (ev.status === 'Cancelled') {
            extraStatusBadge = '<span class="iv-badge iv-badge-cancelled">Đã hủy</span>';
        }

        const formattedTime = core.formatUtcInTimeZone(ev.scheduledAtUtc, ev.timeZoneId);
        const countdown = ev.status === 'Scheduled' ? core.getCountdownLabel(ev.scheduledAtUtc) : '';
        const practiceUrl = ev.practiceUrl || core.buildPracticeInterviewUrl(ev.jobId, ev.resumeId);

        const locIcon = ev.locationType === 'Online'
            ? 'fas fa-video'
            : (ev.locationType === 'Phone' ? 'fas fa-phone-alt' : 'fas fa-map-marker-alt');

        const reminderShort = ev.reminderEnabled
            ? ('Nhắc ' + (ev.reminderMinutesBefore === 1440 ? '1d' : (ev.reminderMinutesBefore + 'p')))
            : 'Tắt nhắc';
        const reminderChip = ev.reminderEnabled
            ? '<span class="iv-reminder-chip iv-reminder-on" title="Đang bật nhắc hẹn"><i class="fas fa-bell"></i>' + core.escapeHtml(reminderShort) + '</span>'
            : '<span class="iv-reminder-chip iv-reminder-off" title="Đã tắt nhắc hẹn"><i class="fas fa-bell-slash"></i>Tắt nhắc</span>';

        return (
            '<article class="iv-event-card" data-event-id="' + ev.eventId + '" tabindex="0" role="button" aria-label="Xem chi tiết lịch ' + core.escapeHtml(ev.title) + '">' +
            '  <div>' +
            '    <div class="d-flex justify-content-between align-items-center gap-2 mb-2">' +
            '      <div class="d-flex align-items-center gap-1">' + sourceBadge + extraStatusBadge + '</div>' +
            (countdown ? '<span class="iv-countdown-pill">' + core.escapeHtml(countdown) + '</span>' : '') +
            '    </div>' +
            '    <h6 class="fw-bold mb-1 text-truncate" title="' + core.escapeHtml(ev.title) + '">' + core.escapeHtml(ev.title) + '</h6>' +
            '    <div class="small text-muted text-truncate">' +
                   core.escapeHtml(ev.jobTitle) + ' · ' + core.escapeHtml(ev.companyName) +
            '    </div>' +
            '  </div>' +
            '  <div class="iv-time-strip">' +
            '    <div class="iv-time-main"><i class="far fa-clock me-1"></i>' + core.escapeHtml(formattedTime) + '</div>' +
            '    <div class="iv-tz-sub text-end">' +
            '      <span><i class="' + locIcon + ' me-1"></i>' + core.escapeHtml(ev.locationType) + '</span>' +
            '      <span> · ' + core.escapeHtml(ev.timeZoneOffsetLabel) + '</span>' +
            '    </div>' +
            '  </div>' +
            '  <div class="d-flex justify-content-between align-items-center gap-2 pt-1 border-top">' +
            '    <div class="d-flex align-items-center gap-2">' +
            '      <a href="' + core.escapeHtml(practiceUrl) + '" class="kanban-btn kanban-btn-primary js-stop-card-click" title="Luyện phỏng vấn đúng Job và CV">' +
            '        <i class="fas fa-robot"></i>Luyện PV' + (ev.practiceSessionCount > 0 ? ' (' + ev.practiceSessionCount + ')' : '') +
            '      </a>' +
                   reminderChip +
            '    </div>' +
            '    <button type="button" class="kanban-btn kanban-btn-ghost js-iv-detail" data-event-id="' + ev.eventId + '">' +
            '      <i class="fas fa-info-circle"></i>Chi tiết' +
            '    </button>' +
            '  </div>' +
            '</article>'
        );
    }

    function openEventDetailModal(eventId) {
        const ev = state.events.find(function (e) { return e.eventId === eventId; });
        if (!ev || typeof bootstrap === 'undefined') return;

        const isRecruiter = ev.sourceType === 'Recruiter';
        const sourceBadge = isRecruiter
            ? '<span class="iv-badge iv-badge-recruiter"><i class="fas fa-building me-1"></i>Từ Nhà tuyển dụng</span>'
            : '<span class="iv-badge iv-badge-personal"><i class="fas fa-user-clock me-1"></i>Lịch cá nhân</span>';

        const statusBadgeMap = {
            Scheduled: '<span class="iv-badge iv-badge-scheduled">Đã lên lịch</span>',
            Completed: '<span class="iv-badge iv-badge-completed">Đã hoàn thành</span>',
            Cancelled: '<span class="iv-badge iv-badge-cancelled">Đã hủy</span>'
        };
        const statusBadge = statusBadgeMap[ev.status] || statusBadgeMap.Scheduled;
        const countdown = ev.status === 'Scheduled' ? core.getCountdownLabel(ev.scheduledAtUtc) : '';
        const formattedTime = core.formatUtcInTimeZone(ev.scheduledAtUtc, ev.timeZoneId);
        const practiceUrl = ev.practiceUrl || core.buildPracticeInterviewUrl(ev.jobId, ev.resumeId);

        let locationHtml = '<span class="text-muted">Chưa cập nhật địa điểm</span>';
        if (ev.location) {
            if (ev.locationType === 'Online' && core.isSafeHttpUrl(ev.location)) {
                locationHtml = '<a href="' + core.escapeHtml(ev.location) + '" target="_blank" rel="noopener noreferrer" class="text-primary text-decoration-underline text-break">' +
                    core.escapeHtml(ev.location) + ' <i class="fas fa-external-link-alt small"></i></a>';
            } else {
                locationHtml = '<span class="text-break">' + core.escapeHtml(ev.location) + '</span>';
            }
        }

        const externalBadge = (ev.externalReminderChannel === 'Email' && ev.externalReminderConsent)
            ? '<span class="iv-channel-pill iv-channel-email"><i class="fas fa-envelope-open-text me-1"></i>In-App + Email (đã đồng ý)</span>'
            : '<span class="iv-channel-pill iv-channel-inapp"><i class="fas fa-bell me-1"></i>Trong ứng dụng</span>';

        const reminderText = ev.reminderEnabled
            ? ('Nhắc trước ' + (ev.reminderMinutesBefore === 1440 ? '1 ngày' : (ev.reminderMinutesBefore + ' phút')))
            : 'Đã tắt nhắc hẹn';

        document.getElementById('interviewEventDetailModalLabel').textContent = ev.title || 'Chi tiết lịch phỏng vấn';
        document.getElementById('ivDetailSubtitle').textContent = (ev.jobTitle || '') + ' · ' + (ev.companyName || '');

        const bodyEl = document.getElementById('ivDetailModalBody');
        bodyEl.innerHTML =
            '<div class="d-flex flex-wrap align-items-center gap-2 mb-3">' +
                 sourceBadge + statusBadge +
            '  <span class="iv-badge iv-badge-round">Vòng ' + (ev.roundNumber || 1) + '</span>' +
            (countdown ? '<span class="iv-countdown-pill">' + core.escapeHtml(countdown) + '</span>' : '') +
            '</div>' +
            '<div class="iv-detail-grid mb-3">' +
            '  <div class="iv-detail-box">' +
            '    <div class="iv-detail-label">Thời gian &amp; Múi giờ</div>' +
            '    <div class="fw-bold text-primary">' + core.escapeHtml(formattedTime) + '</div>' +
            '    <div class="small text-muted mt-1">' + core.escapeHtml(ev.timeZoneId) + ' (' + core.escapeHtml(ev.timeZoneOffsetLabel) + ') · ' + ev.durationMinutes + ' phút</div>' +
            '  </div>' +
            '  <div class="iv-detail-box">' +
            '    <div class="iv-detail-label">Vị trí &amp; CV liên kết</div>' +
            '    <div><a href="/Home/Details/' + encodeURIComponent(String(ev.jobId)) + '" class="fw-bold text-decoration-none">' + core.escapeHtml(ev.jobTitle) + '</a></div>' +
            '    <div class="small text-muted mt-1">' + core.escapeHtml(ev.companyName) + (ev.resumeTitle ? (' · <i class="far fa-file-alt me-1"></i>' + core.escapeHtml(ev.resumeTitle)) : '') + '</div>' +
            '  </div>' +
            '  <div class="iv-detail-box">' +
            '    <div class="iv-detail-label">Hình thức &amp; Địa điểm</div>' +
            '    <div class="fw-semibold small mb-1">' + core.escapeHtml(ev.locationType) + '</div>' +
            '    <div class="small">' + locationHtml + '</div>' +
            '  </div>' +
            '  <div class="iv-detail-box">' +
            '    <div class="iv-detail-label">Người phỏng vấn / HR</div>' +
            '    <div class="fw-semibold small">' + (ev.interviewerName ? core.escapeHtml(ev.interviewerName) : '<span class="text-muted fw-normal">Chưa cập nhật</span>') + '</div>' +
            '  </div>' +
            '</div>' +
            (ev.preparationNotes
                ? '<div class="iv-detail-box mb-3"><div class="iv-detail-label">Ghi chú chuẩn bị</div><div class="small" style="white-space: pre-wrap;">' + core.escapeHtml(ev.preparationNotes) + '</div></div>'
                : '') +
            '<div class="iv-detail-box d-flex flex-wrap justify-content-between align-items-center gap-2">' +
            '  <div class="form-check form-switch mb-0">' +
            '    <input class="form-check-input js-iv-toggle-reminder" type="checkbox" id="ivDetailRem_' + ev.eventId + '" data-event-id="' + ev.eventId + '"' + (ev.reminderEnabled ? ' checked' : '') + '>' +
            '    <label class="form-check-label small fw-bold" for="ivDetailRem_' + ev.eventId + '">' + core.escapeHtml(reminderText) + '</label>' +
            '  </div>' +
               externalBadge +
            '</div>';

        const deleteBtnHtml = !isRecruiter
            ? '<button type="button" class="btn btn-sm btn-outline-danger rounded-pill px-3 fw-semibold js-iv-delete" data-event-id="' + ev.eventId + '"><i class="fas fa-trash-alt me-1"></i>Xóa</button>'
            : '';

        const footerEl = document.getElementById('ivDetailModalFooter');
        footerEl.innerHTML =
            '<div class="d-flex flex-wrap align-items-center gap-2">' +
            '  <a href="' + core.escapeHtml(practiceUrl) + '" class="btn btn-sm btn-primary rounded-pill px-3 fw-semibold"><i class="fas fa-robot me-1"></i>Luyện PV' + (ev.practiceSessionCount > 0 ? ' (' + ev.practiceSessionCount + ')' : '') + '</a>' +
            '  <a href="/api/interview-schedule/' + ev.eventId + '/ics" class="btn btn-sm btn-outline-secondary rounded-pill px-3 fw-semibold"><i class="fas fa-calendar-plus me-1"></i>Tải .ics</a>' +
            '  <button type="button" class="btn btn-sm btn-outline-primary rounded-pill px-3 fw-semibold js-iv-open-notes" data-tracker-id="' + ev.trackerId + '"><i class="fas fa-sticky-note me-1"></i>Ghi chú' + (ev.noteCount > 0 ? ' (' + ev.noteCount + ')' : '') + '</button>' +
            '</div>' +
            '<div class="d-flex flex-wrap align-items-center gap-2">' +
                 deleteBtnHtml +
            '  <button type="button" class="btn btn-sm btn-outline-dark rounded-pill px-3 fw-semibold js-iv-edit" data-event-id="' + ev.eventId + '"><i class="fas fa-pen me-1"></i>Sửa</button>' +
            '  <button type="button" class="btn btn-sm btn-secondary rounded-pill px-3" data-bs-dismiss="modal">Đóng</button>' +
            '</div>';

        const detailModalEl = document.getElementById('interviewEventDetailModal');
        bindEventCardActions(detailModalEl);
        bootstrap.Modal.getOrCreateInstance(detailModalEl).show();
    }

    function renderCalendarView() {
        const root = document.getElementById('interviewCalendarRoot');
        if (!root) return;

        const filtered = filterEvents(state.events);
        const partitioned = core.partitionEvents(filtered);

        if (filtered.length === 0) {
            root.innerHTML =
                '<div class="iv-empty-state">' +
                '  <i class="fas fa-calendar-day fs-1 text-primary opacity-50 mb-2"></i>' +
                '  <h6 class="fw-bold mb-1">Chưa có lịch phỏng vấn nào</h6>' +
                '  <p class="text-muted small mb-3">Bạn có thể thêm lịch phỏng vấn cá nhân cho từng vị trí đang theo dõi, hoặc hệ thống sẽ tự đồng bộ khi nhà tuyển dụng đặt lịch.</p>' +
                '  <button type="button" class="btn btn-primary btn-sm rounded-pill px-3 fw-semibold" id="btnEmptyAddInterview"><i class="fas fa-plus me-1"></i>Thêm lịch phỏng vấn</button>' +
                '</div>';
            const emptyBtn = document.getElementById('btnEmptyAddInterview');
            if (emptyBtn) {
                emptyBtn.addEventListener('click', function () { openEventModal(null); });
            }
            return;
        }

        let html = '';
        if (partitioned.upcoming.length > 0) {
            html += '<div class="iv-section-header"><i class="fas fa-hourglass-half text-primary me-2"></i>Sắp diễn ra (' + partitioned.upcoming.length + ')</div>';
            html += '<div class="iv-events-grid mb-4">' + partitioned.upcoming.map(buildEventCardHtml).join('') + '</div>';
        }
        if (partitioned.past.length > 0) {
            html += '<div class="iv-section-header"><i class="fas fa-history text-secondary me-2"></i>Đã hoàn thành / Đã qua (' + partitioned.past.length + ')</div>';
            html += '<div class="iv-events-grid">' + partitioned.past.map(buildEventCardHtml).join('') + '</div>';
        }

        root.innerHTML = html;
        bindEventCardActions(root);
    }

    function bindEventCardActions(container) {
        container.querySelectorAll('.js-stop-card-click').forEach(function (el) {
            el.addEventListener('click', function (e) { e.stopPropagation(); });
        });

        container.querySelectorAll('.iv-event-card').forEach(function (cardEl) {
            const eventId = Number(cardEl.getAttribute('data-event-id'));
            cardEl.addEventListener('click', function (e) {
                if (e.target.closest('a, button, input')) return;
                openEventDetailModal(eventId);
            });
            cardEl.addEventListener('keydown', function (e) {
                if (e.target !== cardEl) return;
                if (e.key === 'Enter' || e.key === ' ') {
                    e.preventDefault();
                    openEventDetailModal(eventId);
                }
            });
        });

        container.querySelectorAll('.js-iv-detail').forEach(function (btn) {
            btn.addEventListener('click', function (e) {
                e.stopPropagation();
                openEventDetailModal(Number(btn.getAttribute('data-event-id')));
            });
        });

        container.querySelectorAll('.js-iv-toggle-reminder').forEach(function (sw) {
            sw.addEventListener('change', async function () {
                const eventId = Number(sw.getAttribute('data-event-id'));
                const enabled = sw.checked;
                sw.disabled = true;
                try {
                    const res = await fetch('/api/interview-schedule/' + eventId + '/toggle-reminder', {
                        method: 'POST',
                        headers: {
                            'Content-Type': 'application/json',
                            'RequestVerificationToken': getAntiForgeryToken()
                        },
                        body: JSON.stringify({ reminderEnabled: enabled })
                    });
                    const result = await res.json();
                    if (!res.ok || !result.success) {
                        sw.checked = !enabled;
                        notify('error', (result && result.message) || 'Không thể đổi trạng thái nhắc hẹn.');
                        return;
                    }
                    state.events = state.events.map(function (e) { return e.eventId === eventId ? result.data : e; });
                    renderCalendarView();
                    if (state.activeDetailTrackerId) renderDetailInterviewsTab(state.activeDetailTrackerId);
                    const detailModalEl = document.getElementById('interviewEventDetailModal');
                    if (detailModalEl && detailModalEl.classList.contains('show')) {
                        openEventDetailModal(eventId);
                    }
                    notify('success', result.message || 'Đã cập nhật nhắc hẹn.');
                } catch (err) {
                    sw.checked = !enabled;
                    notify('error', 'Lỗi kết nối khi cập nhật nhắc hẹn.');
                } finally {
                    sw.disabled = false;
                }
            });
        });

        container.querySelectorAll('.js-iv-edit').forEach(function (btn) {
            btn.addEventListener('click', function () {
                const eventId = Number(btn.getAttribute('data-event-id'));
                const ev = state.events.find(function (e) { return e.eventId === eventId; });
                if (!ev) return;
                const detailModalEl = document.getElementById('interviewEventDetailModal');
                if (detailModalEl && typeof bootstrap !== 'undefined') {
                    const inst = bootstrap.Modal.getInstance(detailModalEl);
                    if (inst) inst.hide();
                }
                openEventModal(ev);
            });
        });

        container.querySelectorAll('.js-iv-delete').forEach(function (btn) {
            btn.addEventListener('click', async function () {
                const eventId = Number(btn.getAttribute('data-event-id'));
                if (!window.confirm('Bạn có chắc chắn muốn xóa lịch phỏng vấn này? Các ghi chú liên quan vẫn được giữ lại.')) return;
                btn.disabled = true;
                try {
                    const res = await fetch('/api/interview-schedule/' + eventId, {
                        method: 'DELETE',
                        headers: { 'RequestVerificationToken': getAntiForgeryToken() }
                    });
                    const result = await res.json();
                    if (!res.ok || !result.success) {
                        notify('error', (result && result.message) || 'Không thể xóa lịch phỏng vấn.');
                        return;
                    }
                    state.events = state.events.filter(function (e) { return e.eventId !== eventId; });
                    updateUpcomingBadge();
                    renderCalendarView();
                    if (state.activeDetailTrackerId) renderDetailInterviewsTab(state.activeDetailTrackerId);
                    if (typeof window.reloadKanbanBoard === 'function') window.reloadKanbanBoard({ silent: true });
                    const detailModalEl = document.getElementById('interviewEventDetailModal');
                    if (detailModalEl && typeof bootstrap !== 'undefined') {
                        const inst = bootstrap.Modal.getInstance(detailModalEl);
                        if (inst) inst.hide();
                    }
                    notify('success', 'Đã xóa lịch phỏng vấn.');
                } catch (err) {
                    notify('error', 'Lỗi kết nối khi xóa lịch phỏng vấn.');
                } finally {
                    btn.disabled = false;
                }
            });
        });

        container.querySelectorAll('.js-iv-open-notes').forEach(function (btn) {
            btn.addEventListener('click', function () {
                const trackerId = Number(btn.getAttribute('data-tracker-id'));
                const detailModalEl = document.getElementById('interviewEventDetailModal');
                if (detailModalEl && typeof bootstrap !== 'undefined') {
                    const inst = bootstrap.Modal.getInstance(detailModalEl);
                    if (inst) inst.hide();
                }
                if (typeof window.openKanbanDetailModalByTracker === 'function') {
                    window.openKanbanDetailModalByTracker(trackerId, 'notes');
                }
            });
        });
    }

    function syncExternalConsentUi() {
        const channelSelect = document.getElementById('ivEventExternalChannel');
        const consentWrap = document.getElementById('ivExternalConsentWrap');
        const consentCheck = document.getElementById('ivEventExternalConsent');
        const smtpWarn = document.getElementById('ivSmtpWarning');

        if (!channelSelect || !consentWrap || !consentCheck) return;
        const emailOk = Boolean(state.channelStatus && state.channelStatus.emailConfigured);

        const emailOption = channelSelect.querySelector('option[value="Email"]');
        if (emailOption) {
            emailOption.disabled = !emailOk;
        }
        if (smtpWarn) {
            smtpWarn.classList.toggle('d-none', emailOk);
        }

        if (channelSelect.value === 'Email') {
            consentWrap.classList.remove('d-none');
            consentCheck.disabled = !emailOk;
            if (!emailOk) {
                channelSelect.value = 'None';
                consentCheck.checked = false;
                consentWrap.classList.add('d-none');
            }
        } else {
            consentWrap.classList.add('d-none');
            consentCheck.checked = false;
        }
    }

    function openEventModal(ev, defaultTrackerId) {
        if (typeof bootstrap === 'undefined') return;
        populateTimeZoneSelect();
        populateTrackerSelect(ev ? ev.trackerId : (defaultTrackerId || state.activeDetailTrackerId));

        state.editingEventId = ev ? ev.eventId : null;
        const isRecruiter = ev && ev.sourceType === 'Recruiter';

        document.getElementById('interviewEventModalLabel').textContent = ev
            ? (isRecruiter ? 'Cấu hình nhắc hẹn & múi giờ (Lịch NTD)' : 'Chỉnh sửa lịch phỏng vấn')
            : 'Thêm lịch phỏng vấn mới';

        const trackerSelect = document.getElementById('ivEventTrackerId');
        const titleInput = document.getElementById('ivEventTitle');
        const roundInput = document.getElementById('ivEventRound');
        const dtInput = document.getElementById('ivEventDateTime');
        const tzSelect = document.getElementById('ivEventTimeZone');
        const durationInput = document.getElementById('ivEventDuration');
        const locTypeSelect = document.getElementById('ivEventLocationType');
        const locInput = document.getElementById('ivEventLocation');
        const interviewerInput = document.getElementById('ivEventInterviewer');
        const prepInput = document.getElementById('ivEventPrepNotes');
        const statusWrap = document.getElementById('ivEventStatusWrap');
        const statusSelect = document.getElementById('ivEventStatus');
        const reminderCheck = document.getElementById('ivEventReminderEnabled');
        const reminderMins = document.getElementById('ivEventReminderMinutes');
        const extChannel = document.getElementById('ivEventExternalChannel');
        const extConsent = document.getElementById('ivEventExternalConsent');
        const recruiterHint = document.getElementById('ivRecruiterSourceHint');

        trackerSelect.disabled = Boolean(ev);
        titleInput.readOnly = Boolean(isRecruiter);
        roundInput.readOnly = Boolean(isRecruiter);
        dtInput.readOnly = Boolean(isRecruiter);
        locTypeSelect.disabled = Boolean(isRecruiter);
        locInput.readOnly = Boolean(isRecruiter);
        if (recruiterHint) recruiterHint.classList.toggle('d-none', !isRecruiter);

        if (ev) {
            titleInput.value = ev.title || '';
            roundInput.value = ev.roundNumber || 1;
            dtInput.value = ev.localDateTimeIso || '';
            tzSelect.value = ev.timeZoneId || 'Asia/Ho_Chi_Minh';
            durationInput.value = ev.durationMinutes || 60;
            locTypeSelect.value = ev.locationType || 'Online';
            locInput.value = ev.location || '';
            interviewerInput.value = ev.interviewerName || '';
            prepInput.value = ev.preparationNotes || '';
            statusWrap.classList.remove('d-none');
            statusSelect.value = ev.status || 'Scheduled';
            const cancelOpt = statusSelect.querySelector('option[value="Cancelled"]');
            if (cancelOpt) cancelOpt.disabled = Boolean(isRecruiter);
            reminderCheck.checked = Boolean(ev.reminderEnabled);
            reminderMins.value = String(ev.reminderMinutesBefore || 60);
            extChannel.value = ev.externalReminderChannel || 'None';
            extConsent.checked = Boolean(ev.externalReminderConsent);
        } else {
            const nowPlus1Day = new Date(Date.now() + 24 * 3600 * 1000);
            nowPlus1Day.setMinutes(0, 0, 0);
            const pad = function (n) { return String(n).padStart(2, '0'); };
            const defaultDt = nowPlus1Day.getFullYear() + '-' + pad(nowPlus1Day.getMonth() + 1) + '-' +
                pad(nowPlus1Day.getDate()) + 'T' + pad(nowPlus1Day.getHours()) + ':00';

            titleInput.value = 'Phỏng vấn Vòng 1';
            roundInput.value = '1';
            dtInput.value = defaultDt;
            tzSelect.value = detectBrowserTimeZone();
            durationInput.value = '60';
            locTypeSelect.value = 'Online';
            locInput.value = '';
            interviewerInput.value = '';
            prepInput.value = '';
            statusWrap.classList.add('d-none');
            statusSelect.value = 'Scheduled';
            reminderCheck.checked = true;
            reminderMins.value = '60';
            extChannel.value = 'None';
            extConsent.checked = false;
        }

        syncExternalConsentUi();
        bootstrap.Modal.getOrCreateInstance(document.getElementById('interviewEventModal')).show();
    }

    async function submitEventForm(e) {
        e.preventDefault();
        const trackerId = Number(document.getElementById('ivEventTrackerId').value);
        if (!trackerId) {
            notify('error', 'Vui lòng chọn tin tuyển dụng để gắn lịch phỏng vấn.');
            return;
        }

        const channel = document.getElementById('ivEventExternalChannel').value;
        const consent = document.getElementById('ivEventExternalConsent').checked;
        const check = core.validateExternalReminderSelection({
            channel: channel,
            consent: consent,
            emailConfigured: state.channelStatus && state.channelStatus.emailConfigured
        });
        if (!check.valid) {
            notify('error', check.message);
            return;
        }

        const payload = {
            trackerId: trackerId,
            title: document.getElementById('ivEventTitle').value.trim(),
            roundNumber: Number(document.getElementById('ivEventRound').value) || 1,
            localDateTime: document.getElementById('ivEventDateTime').value,
            timeZoneId: document.getElementById('ivEventTimeZone').value,
            durationMinutes: Number(document.getElementById('ivEventDuration').value) || 60,
            locationType: document.getElementById('ivEventLocationType').value,
            location: document.getElementById('ivEventLocation').value.trim(),
            interviewerName: document.getElementById('ivEventInterviewer').value.trim(),
            preparationNotes: document.getElementById('ivEventPrepNotes').value.trim(),
            status: document.getElementById('ivEventStatus').value,
            reminderEnabled: document.getElementById('ivEventReminderEnabled').checked,
            reminderMinutesBefore: Number(document.getElementById('ivEventReminderMinutes').value) || 60,
            externalReminderChannel: channel,
            externalReminderConsent: consent
        };

        const btn = document.getElementById('btnSaveInterviewEvent');
        btn.disabled = true;

        try {
            const isEdit = Boolean(state.editingEventId);
            const url = isEdit ? ('/api/interview-schedule/' + state.editingEventId) : '/api/interview-schedule';
            const res = await fetch(url, {
                method: isEdit ? 'PUT' : 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'RequestVerificationToken': getAntiForgeryToken()
                },
                body: JSON.stringify(payload)
            });
            const result = await res.json();
            if (!res.ok || !result.success) {
                notify('error', (result && result.message) || 'Không thể lưu lịch phỏng vấn.');
                return;
            }

            await fetchOverview();
            if (state.activeDetailTrackerId) {
                await renderDetailInterviewsTab(state.activeDetailTrackerId);
            }
            if (typeof window.reloadKanbanBoard === 'function') {
                window.reloadKanbanBoard({ silent: true });
            }

            bootstrap.Modal.getOrCreateInstance(document.getElementById('interviewEventModal')).hide();
            notify('success', result.message || 'Đã lưu lịch phỏng vấn.');
        } catch (err) {
            notify('error', 'Lỗi kết nối khi lưu lịch phỏng vấn.');
        } finally {
            btn.disabled = false;
        }
    }

    async function renderDetailInterviewsTab(trackerId) {
        const container = document.getElementById('detailInterviewsList');
        if (!container) return;
        container.innerHTML = '<div class="text-muted small"><span class="spinner-border spinner-border-sm me-2"></span>Đang tải lịch phỏng vấn...</div>';

        try {
            const res = await fetch('/api/interview-schedule/tracker/' + trackerId);
            const result = await res.json();
            if (!res.ok || !result.success) {
                container.innerHTML = '<div class="text-danger small">' + core.escapeHtml(result.message || 'Không thể tải lịch phỏng vấn.') + '</div>';
                return;
            }

            const list = Array.isArray(result.data) ? result.data : [];
            if (list.length === 0) {
                container.innerHTML = '<div class="text-muted small py-3 text-center border rounded-3">Chưa có buổi phỏng vấn nào cho vị trí này.</div>';
                return;
            }

            container.innerHTML = '<div class="d-flex flex-column gap-2">' + list.map(buildEventCardHtml).join('') + '</div>';
            bindEventCardActions(container);
        } catch (err) {
            container.innerHTML = '<div class="text-danger small">Lỗi kết nối khi tải lịch phỏng vấn.</div>';
        }
    }

    async function loadDetailNotes(trackerId) {
        const listEl = document.getElementById('detailRecruitmentNotesList');
        if (!listEl) return;
        listEl.innerHTML = '<div class="text-muted small"><span class="spinner-border spinner-border-sm me-2"></span>Đang tải ghi chú...</div>';

        // Cập nhật danh sách buổi PV có thể gắn trong form ghi chú
        const noteEventSelect = document.getElementById('rnNoteEventId');
        if (noteEventSelect) {
            const trackerEvents = state.events.filter(function (e) { return e.trackerId === trackerId; });
            noteEventSelect.innerHTML = '<option value="">-- Chung cho vị trí này --</option>' +
                trackerEvents.map(function (e) {
                    return '<option value="' + e.eventId + '">Vòng ' + e.roundNumber + ': ' + core.escapeHtml(e.title) + '</option>';
                }).join('');
        }

        try {
            const res = await fetch('/api/recruitment-notes?trackerId=' + encodeURIComponent(String(trackerId)));
            const result = await res.json();
            if (!res.ok || !result.success) {
                listEl.innerHTML = '<div class="text-danger small">' + core.escapeHtml(result.message || 'Không tải được ghi chú.') + '</div>';
                return;
            }
            state.notes = core.sortRecruitmentNotes(result.data || []);
            renderDetailNotesList();
        } catch (err) {
            listEl.innerHTML = '<div class="text-danger small">Lỗi kết nối khi tải ghi chú.</div>';
        }
    }

    function renderDetailNotesList() {
        const listEl = document.getElementById('detailRecruitmentNotesList');
        if (!listEl) return;

        if (!state.notes.length) {
            listEl.innerHTML = '<div class="text-muted small py-3 text-center border rounded-3">Chưa có ghi chú tuyển dụng nào. Hãy thêm câu hỏi chuẩn bị, phản hồi sau phỏng vấn hoặc mức lương kỳ vọng.</div>';
            return;
        }

        listEl.innerHTML = state.notes.map(function (n) {
            const cat = core.getCategoryMeta(n.category);
            const pinBadge = n.isPinned ? '<span class="badge bg-warning-subtle text-warning-emphasis rounded-pill"><i class="fas fa-thumbtack me-1"></i>Đã ghim</span>' : '';
            const eventTag = n.eventTitle ? '<span class="badge bg-light text-secondary border rounded-pill"><i class="fas fa-calendar-alt me-1"></i>' + core.escapeHtml(n.eventTitle) + '</span>' : '';

            return (
                '<div class="iv-note-item" data-note-id="' + n.noteId + '">' +
                '  <div class="d-flex justify-content-between align-items-start gap-2 mb-1">' +
                '    <div class="d-flex flex-wrap align-items-center gap-1">' +
                '      <span class="iv-badge ' + cat.badgeClass + '"><i class="' + cat.icon + ' me-1"></i>' + core.escapeHtml(cat.label) + '</span>' +
                       pinBadge + eventTag +
                '      <span class="iv-private-tag" title="Chỉ mình bạn xem được ghi chú này"><i class="fas fa-lock me-1"></i>Riêng tư</span>' +
                '    </div>' +
                '    <div class="d-flex align-items-center gap-1">' +
                '      <button type="button" class="btn btn-sm btn-link text-secondary p-1 js-rn-edit" data-note-id="' + n.noteId + '" title="Sửa ghi chú"><i class="fas fa-pen"></i></button>' +
                '      <button type="button" class="btn btn-sm btn-link text-danger p-1 js-rn-delete" data-note-id="' + n.noteId + '" title="Xóa ghi chú"><i class="fas fa-trash-alt"></i></button>' +
                '    </div>' +
                '  </div>' +
                '  <div class="fw-bold small mb-1">' + core.escapeHtml(n.title) + '</div>' +
                '  <div class="small text-secondary iv-note-content">' + core.escapeHtml(n.content) + '</div>' +
                '  <div class="text-muted mt-1" style="font-size: 0.7rem;">Cập nhật: ' + core.escapeHtml(core.formatUtcInTimeZone(n.updatedAt, detectBrowserTimeZone())) + '</div>' +
                '</div>'
            );
        }).join('');

        listEl.querySelectorAll('.js-rn-edit').forEach(function (btn) {
            btn.addEventListener('click', function () {
                const noteId = Number(btn.getAttribute('data-note-id'));
                const note = state.notes.find(function (x) { return x.noteId === noteId; });
                if (!note) return;
                state.editingNoteId = note.noteId;
                document.getElementById('rnNoteCategory').value = note.category;
                document.getElementById('rnNoteEventId').value = note.eventId ? String(note.eventId) : '';
                document.getElementById('rnNoteTitle').value = note.title;
                document.getElementById('rnNoteContent').value = note.content;
                document.getElementById('rnNotePinned').checked = Boolean(note.isPinned);
                document.getElementById('btnSaveRecruitmentNote').innerHTML = '<i class="fas fa-save me-1"></i>Cập nhật ghi chú';
                document.getElementById('btnCancelEditNote').classList.remove('d-none');
            });
        });

        listEl.querySelectorAll('.js-rn-delete').forEach(function (btn) {
            btn.addEventListener('click', async function () {
                const noteId = Number(btn.getAttribute('data-note-id'));
                if (!window.confirm('Xóa ghi chú tuyển dụng này?')) return;
                try {
                    const res = await fetch('/api/recruitment-notes/' + noteId, {
                        method: 'DELETE',
                        headers: { 'RequestVerificationToken': getAntiForgeryToken() }
                    });
                    const result = await res.json();
                    if (!res.ok || !result.success) {
                        notify('error', (result && result.message) || 'Không thể xóa ghi chú.');
                        return;
                    }
                    state.notes = state.notes.filter(function (x) { return x.noteId !== noteId; });
                    renderDetailNotesList();
                    if (typeof window.reloadKanbanBoard === 'function') window.reloadKanbanBoard({ silent: true });
                    notify('success', 'Đã xóa ghi chú.');
                } catch (err) {
                    notify('error', 'Lỗi kết nối khi xóa ghi chú.');
                }
            });
        });
    }

    function resetNoteForm() {
        state.editingNoteId = null;
        document.getElementById('rnNoteCategory').value = 'General';
        document.getElementById('rnNoteEventId').value = '';
        document.getElementById('rnNoteTitle').value = '';
        document.getElementById('rnNoteContent').value = '';
        document.getElementById('rnNotePinned').checked = false;
        document.getElementById('btnSaveRecruitmentNote').innerHTML = '<i class="fas fa-plus me-1"></i>Thêm ghi chú';
        document.getElementById('btnCancelEditNote').classList.add('d-none');
    }

    async function submitNoteForm(e) {
        e.preventDefault();
        if (!state.activeDetailTrackerId) return;

        const title = document.getElementById('rnNoteTitle').value.trim();
        const content = document.getElementById('rnNoteContent').value.trim();
        if (!title || !content) {
            notify('error', 'Vui lòng nhập đầy đủ tiêu đề và nội dung ghi chú.');
            return;
        }

        const eventIdVal = document.getElementById('rnNoteEventId').value;
        const payload = {
            trackerId: state.activeDetailTrackerId,
            eventId: eventIdVal ? Number(eventIdVal) : null,
            category: document.getElementById('rnNoteCategory').value,
            title: title,
            content: content,
            isPinned: document.getElementById('rnNotePinned').checked,
            isPrivate: true
        };

        const btn = document.getElementById('btnSaveRecruitmentNote');
        btn.disabled = true;

        try {
            const isEdit = Boolean(state.editingNoteId);
            const url = isEdit ? ('/api/recruitment-notes/' + state.editingNoteId) : '/api/recruitment-notes';
            const res = await fetch(url, {
                method: isEdit ? 'PUT' : 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'RequestVerificationToken': getAntiForgeryToken()
                },
                body: JSON.stringify(payload)
            });
            const result = await res.json();
            if (!res.ok || !result.success) {
                notify('error', (result && result.message) || 'Không thể lưu ghi chú.');
                return;
            }
            resetNoteForm();
            await loadDetailNotes(state.activeDetailTrackerId);
            await fetchOverview();
            if (typeof window.reloadKanbanBoard === 'function') window.reloadKanbanBoard({ silent: true });
            notify('success', result.message || 'Đã lưu ghi chú tuyển dụng.');
        } catch (err) {
            notify('error', 'Lỗi kết nối khi lưu ghi chú.');
        } finally {
            btn.disabled = false;
        }
    }

    function bindStaticControls() {
        const btnAdd = document.getElementById('btnAddInterviewEvent');
        if (btnAdd) {
            btnAdd.addEventListener('click', function () { openEventModal(null); });
        }

        const btnDetailAdd = document.getElementById('btnDetailAddInterview');
        if (btnDetailAdd) {
            btnDetailAdd.addEventListener('click', function () { openEventModal(null, state.activeDetailTrackerId); });
        }

        const searchInput = document.getElementById('ivFilterSearch');
        if (searchInput) {
            searchInput.addEventListener('input', function () {
                state.filters.search = searchInput.value;
                renderCalendarView();
            });
        }

        const statusSelect = document.getElementById('ivFilterStatus');
        if (statusSelect) {
            statusSelect.addEventListener('change', function () {
                state.filters.status = statusSelect.value;
                renderCalendarView();
            });
        }

        const extChannel = document.getElementById('ivEventExternalChannel');
        if (extChannel) {
            extChannel.addEventListener('change', syncExternalConsentUi);
        }

        const eventForm = document.getElementById('interviewEventForm');
        if (eventForm) {
            eventForm.addEventListener('submit', submitEventForm);
        }

        const noteForm = document.getElementById('recruitmentNoteForm');
        if (noteForm) {
            noteForm.addEventListener('submit', submitNoteForm);
        }

        const cancelNoteBtn = document.getElementById('btnCancelEditNote');
        if (cancelNoteBtn) {
            cancelNoteBtn.addEventListener('click', resetNoteForm);
        }

        document.addEventListener('smartcv:kanbanDetailOpened', async function (evt) {
            const detail = evt.detail || {};
            if (!detail.card) return;
            state.activeDetailTrackerId = detail.card.trackerId;
            resetNoteForm();
            await fetchOverview();
            await renderDetailInterviewsTab(detail.card.trackerId);
            await loadDetailNotes(detail.card.trackerId);

            const targetTab = detail.initialTab || 'overview';
            const tabBtnMap = {
                overview: document.getElementById('tabBtnOverview'),
                interviews: document.getElementById('tabBtnInterviews'),
                notes: document.getElementById('tabBtnNotes')
            };
            const tabEl = tabBtnMap[targetTab] || tabBtnMap.overview;
            if (tabEl && typeof bootstrap !== 'undefined') {
                bootstrap.Tab.getOrCreateInstance(tabEl).show();
            }
        });
    }

    document.addEventListener('DOMContentLoaded', function () {
        if (!document.getElementById('interviewCalendarView')) return;
        populateTimeZoneSelect();
        bindStaticControls();
        fetchOverview();
    });

    window.reloadInterviewCalendar = fetchOverview;
})();
