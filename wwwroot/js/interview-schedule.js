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
        editingNoteId: null,
        dateTimePicker: null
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
            // Windows thường ánh xạ giờ Việt Nam thành Asia/Bangkok; luôn ưu tiên Việt Nam mặc định
            if (tz && tz.toLowerCase() === 'asia/bangkok') {
                return 'Asia/Ho_Chi_Minh';
            }
            if (tz && core.COMMON_TIMEZONES.some(function (t) { return t.id === tz; })) {
                return tz;
            }
        } catch (e) { }
        return 'Asia/Ho_Chi_Minh';
    }

    function parseReminderDaysInput(raw) {
        const match = String(raw || '').match(/\d+/);
        if (!match) return 1;
        const days = parseInt(match[0], 10);
        if (isNaN(days) || days < 1) return 1;
        return Math.min(30, days);
    }

    function formatReminderDaysValue(mins) {
        const m = Number(mins) || 1440;
        return String(Math.min(30, Math.max(1, Math.round(m / 1440))));
    }

    function formatReminderMinutesLabel(mins) {
        return 'Trước ' + formatReminderDaysValue(mins) + ' ngày';
    }

    function formatGoogleUtcTimestamp(dateObj) {
        const pad = function (n) { return String(n).padStart(2, '0'); };
        return dateObj.getUTCFullYear() +
            pad(dateObj.getUTCMonth() + 1) +
            pad(dateObj.getUTCDate()) + 'T' +
            pad(dateObj.getUTCHours()) +
            pad(dateObj.getUTCMinutes()) +
            pad(dateObj.getUTCSeconds()) + 'Z';
    }

    function buildGoogleCalendarUrl(ev) {
        const start = new Date(ev.scheduledAtUtc);
        const duration = Math.min(480, Math.max(15, Number(ev.durationMinutes) || 60));
        const end = new Date(start.getTime() + duration * 60 * 1000);
        const title = (ev.title || 'Phỏng vấn') + ' (' + (ev.companyName || 'Doanh nghiệp') + ' - ' + (ev.jobTitle || '') + ')';
        const details = [
            'Vị trí: ' + (ev.jobTitle || ''),
            'Doanh nghiệp: ' + (ev.companyName || ''),
            'Hình thức: ' + (ev.locationType || 'Online'),
            ev.contactPhone ? ('SĐT liên hệ: ' + ev.contactPhone) : '',
            ev.interviewerName ? ('Người phỏng vấn / HR: ' + ev.interviewerName) : '',
            ev.preparationNotes ? ('Ghi chú: ' + ev.preparationNotes) : ''
        ].filter(Boolean).join('\n');

        const params = new URLSearchParams({
            action: 'TEMPLATE',
            text: title,
            dates: formatGoogleUtcTimestamp(start) + '/' + formatGoogleUtcTimestamp(end),
            details: details,
            location: ev.location || ''
        });
        return 'https://calendar.google.com/calendar/render?' + params.toString();
    }

    function resizePrepNotesTextarea(el) {
        if (!el) return;
        const baseHeight = 58;
        const maxHeight = baseHeight * 3; // Tối đa gấp 3 lần chiều cao ban đầu
        el.style.height = 'auto';
        if (!el.value) {
            el.style.height = baseHeight + 'px';
            return;
        }
        const nextHeight = Math.min(maxHeight, Math.max(baseHeight, el.scrollHeight));
        el.style.height = nextHeight + 'px';
    }

    function populateTimeZoneSelect() {
        const select = document.getElementById('ivEventTimeZone');
        if (!select || select.options.length > 0) return;
        select.innerHTML = core.COMMON_TIMEZONES.map(function (tz) {
            return '<option value="' + core.escapeHtml(tz.id) + '">' + core.escapeHtml(tz.label) + '</option>';
        }).join('');
    }

    function populateTrackerSelect(selectedTrackerId) {
        const menu = document.getElementById('ivTrackerJobDropdownMenu');
        const trackerHidden = document.getElementById('ivEventTrackerId');
        const jobInput = document.getElementById('ivEventJobTitle');
        const companyInput = document.getElementById('ivEventCompanyName');
        if (!menu) return;

        if (!state.trackers || state.trackers.length === 0) {
            menu.innerHTML = '<li><span class="dropdown-item-text small text-muted">Chưa có việc làm trong danh sách theo dõi</span></li>';
        } else {
            menu.innerHTML = state.trackers.map(function (t) {
                return '<li><button type="button" class="dropdown-item small" data-tracker-id="' + t.trackerId + '">' +
                    '<div class="fw-semibold text-truncate">' + core.escapeHtml(t.jobTitle) + '</div>' +
                    '<div class="text-muted" style="font-size:0.75rem;">' + core.escapeHtml(t.companyName) + '</div>' +
                    '</button></li>';
            }).join('');
        }

        if (selectedTrackerId && state.trackers) {
            const matched = state.trackers.find(function (t) { return t.trackerId === Number(selectedTrackerId); });
            if (matched) {
                if (trackerHidden) trackerHidden.value = String(matched.trackerId);
                if (jobInput) jobInput.value = matched.jobTitle || '';
                if (companyInput) companyInput.value = matched.companyName || '';
            }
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
            ? formatReminderMinutesLabel(ev.reminderMinutesBefore)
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
            '    <div class="iv-detail-label">Vị trí &amp; Doanh nghiệp</div>' +
            '    <div>' + (ev.jobId > 0 ? '<a href="/Home/Details/' + encodeURIComponent(String(ev.jobId)) + '" class="fw-bold text-decoration-none">' + core.escapeHtml(ev.jobTitle) + '</a>' : '<span class="fw-bold">' + core.escapeHtml(ev.jobTitle) + '</span>') + '</div>' +
            '    <div class="small text-muted mt-1">' + core.escapeHtml(ev.companyName) + (ev.resumeTitle ? (' · <i class="far fa-file-alt me-1"></i>' + core.escapeHtml(ev.resumeTitle)) : '') + '</div>' +
            '  </div>' +
            '  <div class="iv-detail-box">' +
            '    <div class="iv-detail-label">Hình thức, Địa điểm &amp; SĐT</div>' +
            '    <div class="fw-semibold small mb-1">' + core.escapeHtml(ev.locationType) + (ev.contactPhone ? (' · <i class="fas fa-phone-alt me-1 text-primary"></i>' + core.escapeHtml(ev.contactPhone)) : '') + '</div>' +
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

        const googleCalUrl = buildGoogleCalendarUrl(ev);
        const footerEl = document.getElementById('ivDetailModalFooter');
        footerEl.innerHTML =
            '<div class="d-flex flex-wrap align-items-center gap-2">' +
            '  <a href="' + core.escapeHtml(practiceUrl) + '" class="btn btn-sm btn-primary rounded-pill px-3 fw-semibold"><i class="fas fa-robot me-1"></i>Luyện PV' + (ev.practiceSessionCount > 0 ? ' (' + ev.practiceSessionCount + ')' : '') + '</a>' +
            '  <a href="' + core.escapeHtml(googleCalUrl) + '" target="_blank" rel="noopener noreferrer" class="btn btn-sm btn-outline-success rounded-pill px-3 fw-semibold"><i class="fab fa-google me-1"></i>Google Calendar</a>' +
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

        // Ẩn nút Thêm ở thanh tìm kiếm khi đang hiện empty-state (tránh dư 2 nút giống nhau)
        const topAddBtn = document.getElementById('btnAddInterviewEvent');
        if (topAddBtn) {
            topAddBtn.classList.toggle('d-none', filtered.length === 0);
        }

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
        const emailOpt = document.getElementById('ivOptEmail');
        const gcalOpt = document.getElementById('ivOptGoogleCal');
        const icsOpt = document.getElementById('ivOptIcs');
        const summaryBtn = document.getElementById('btnExternalOptionsDropdown');
        const consentWrap = document.getElementById('ivExternalConsentWrap');
        const consentCheck = document.getElementById('ivEventExternalConsent');
        const smtpWarn = document.getElementById('ivSmtpWarning');

        if (!emailOpt || !consentWrap || !consentCheck) return;
        const emailOk = Boolean(state.channelStatus && state.channelStatus.emailConfigured);

        emailOpt.disabled = !emailOk;
        if (!emailOk && emailOpt.checked) {
            emailOpt.checked = false;
        }
        if (smtpWarn) {
            smtpWarn.classList.toggle('d-none', emailOk);
        }

        if (emailOpt.checked && emailOk) {
            consentWrap.classList.remove('d-none');
            consentCheck.disabled = false;
        } else {
            consentWrap.classList.add('d-none');
            consentCheck.checked = false;
        }

        if (summaryBtn) {
            const labels = [];
            if (emailOpt.checked) labels.push('Email');
            if (gcalOpt && gcalOpt.checked) labels.push('Google Calendar');
            if (icsOpt && icsOpt.checked) labels.push('Tải .ics');
            summaryBtn.textContent = labels.length > 0 ? labels.join(', ') : 'Chỉ lưu trên SmartCV';
        }
    }

    // Khởi tạo Flatpickr dark-theme 24h nhưng vẫn giữ format YYYY-MM-DDTHH:mm cho backend
    function ensureDateTimePicker() {
        const dtInput = document.getElementById('ivEventDateTime');
        if (!dtInput || typeof window.flatpickr !== 'function') return null;
        if (state.dateTimePicker) return state.dateTimePicker;

        const hasVnLocale = Boolean(window.flatpickr.l10ns && window.flatpickr.l10ns.vn);
        const modalEl = document.getElementById('interviewEventModal');
        state.dateTimePicker = window.flatpickr(dtInput, {
            enableTime: true,
            time_24hr: true,
            dateFormat: 'Y-m-d\\TH:i',
            altInput: true,
            altFormat: 'd/m/Y H:i',
            altInputClass: 'form-control form-control-sm',
            minuteIncrement: 5,
            disableMobile: true,
            appendTo: modalEl || undefined,
            locale: hasVnLocale ? 'vn' : 'default'
        });
        return state.dateTimePicker;
    }

    function setEventDateTimeValue(isoLocalValue, isReadOnly, allowPast) {
        const dtInput = document.getElementById('ivEventDateTime');
        if (!dtInput) return;
        const fp = ensureDateTimePicker();
        if (fp) {
            fp.set('minDate', allowPast ? null : 'today');
            fp.set('clickOpens', !isReadOnly);
            if (fp.altInput) {
                fp.altInput.readOnly = Boolean(isReadOnly);
                fp.altInput.disabled = Boolean(isReadOnly);
                fp.altInput.placeholder = 'Chọn ngày & giờ...';
            }
            fp.setDate(isoLocalValue || '', false, 'Y-m-d\\TH:i');
        } else {
            dtInput.readOnly = Boolean(isReadOnly);
            dtInput.value = isoLocalValue || '';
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

        const trackerHidden = document.getElementById('ivEventTrackerId');
        const jobInput = document.getElementById('ivEventJobTitle');
        const companyInput = document.getElementById('ivEventCompanyName');
        const titleInput = document.getElementById('ivEventTitle');
        const roundInput = document.getElementById('ivEventRound');
        const dtInput = document.getElementById('ivEventDateTime');
        const tzSelect = document.getElementById('ivEventTimeZone');
        const durationInput = document.getElementById('ivEventDuration');
        const locTypeSelect = document.getElementById('ivEventLocationType');
        const locInput = document.getElementById('ivEventLocation');
        const phoneInput = document.getElementById('ivEventContactPhone');
        const interviewerInput = document.getElementById('ivEventInterviewer');
        const prepInput = document.getElementById('ivEventPrepNotes');
        const statusWrap = document.getElementById('ivEventStatusWrap');
        const statusSelect = document.getElementById('ivEventStatus');
        const reminderCheck = document.getElementById('ivEventReminderEnabled');
        const reminderDaysInput = document.getElementById('ivEventReminderDays');
        const emailOpt = document.getElementById('ivOptEmail');
        const gcalOpt = document.getElementById('ivOptGoogleCal');
        const icsOpt = document.getElementById('ivOptIcs');
        const extConsent = document.getElementById('ivEventExternalConsent');
        const recruiterHint = document.getElementById('ivRecruiterSourceHint');

        if (jobInput) jobInput.readOnly = Boolean(isRecruiter);
        if (companyInput) companyInput.readOnly = Boolean(isRecruiter);
        titleInput.readOnly = Boolean(isRecruiter);
        roundInput.readOnly = Boolean(isRecruiter);
        locTypeSelect.disabled = Boolean(isRecruiter);
        locInput.readOnly = Boolean(isRecruiter);
        if (recruiterHint) recruiterHint.classList.toggle('d-none', !isRecruiter);

        if (ev) {
            if (trackerHidden) trackerHidden.value = ev.trackerId ? String(ev.trackerId) : '';
            if (jobInput) jobInput.value = ev.jobTitle || ev.customJobTitle || '';
            if (companyInput) companyInput.value = ev.companyName || ev.customCompanyName || '';
            titleInput.value = ev.title || '';
            roundInput.value = ev.roundNumber || 1;
            setEventDateTimeValue(ev.localDateTimeIso || '', isRecruiter, true);
            tzSelect.value = ev.timeZoneId || 'Asia/Ho_Chi_Minh';
            durationInput.value = ev.durationMinutes || 60;
            locTypeSelect.value = ev.locationType || 'Online';
            locInput.value = ev.location || '';
            if (phoneInput) phoneInput.value = ev.contactPhone || '';
            interviewerInput.value = ev.interviewerName || '';
            prepInput.value = ev.preparationNotes || '';
            statusWrap.classList.remove('d-none');
            statusSelect.value = ev.status || 'Scheduled';
            const cancelOpt = statusSelect.querySelector('option[value="Cancelled"]');
            if (cancelOpt) cancelOpt.disabled = Boolean(isRecruiter);
            reminderCheck.checked = Boolean(ev.reminderEnabled);
            if (reminderDaysInput) {
                reminderDaysInput.value = formatReminderDaysValue(ev.reminderMinutesBefore || 1440);
            }
            if (emailOpt) emailOpt.checked = (ev.externalReminderChannel === 'Email');
            if (gcalOpt) gcalOpt.checked = false;
            if (icsOpt) icsOpt.checked = false;
            extConsent.checked = Boolean(ev.externalReminderConsent);
        } else {
            const nowPlus1Day = new Date(Date.now() + 24 * 3600 * 1000);
            nowPlus1Day.setMinutes(0, 0, 0);
            const pad = function (n) { return String(n).padStart(2, '0'); };
            const defaultDt = nowPlus1Day.getFullYear() + '-' + pad(nowPlus1Day.getMonth() + 1) + '-' +
                pad(nowPlus1Day.getDate()) + 'T' + pad(nowPlus1Day.getHours()) + ':00';

            if (!defaultTrackerId) {
                if (trackerHidden) trackerHidden.value = '';
                if (jobInput) jobInput.value = '';
                if (companyInput) companyInput.value = '';
            }
            titleInput.value = 'Phỏng vấn Vòng 1';
            roundInput.value = '1';
            setEventDateTimeValue(defaultDt, false, false);
            tzSelect.value = detectBrowserTimeZone();
            durationInput.value = '60';
            locTypeSelect.value = 'Online';
            locInput.value = '';
            if (phoneInput) phoneInput.value = '';
            interviewerInput.value = '';
            prepInput.value = '';
            statusWrap.classList.add('d-none');
            statusSelect.value = 'Scheduled';
            reminderCheck.checked = true;
            if (reminderDaysInput) reminderDaysInput.value = '1';
            if (emailOpt) emailOpt.checked = false;
            if (gcalOpt) gcalOpt.checked = false;
            if (icsOpt) icsOpt.checked = false;
            extConsent.checked = false;
        }

        resizePrepNotesTextarea(prepInput);
        syncExternalConsentUi();
        bootstrap.Modal.getOrCreateInstance(document.getElementById('interviewEventModal')).show();
    }

    async function submitEventForm(e) {
        e.preventDefault();
        const trackerRaw = document.getElementById('ivEventTrackerId').value;
        const trackerId = trackerRaw ? Number(trackerRaw) : null;
        const customJobTitle = document.getElementById('ivEventJobTitle').value.trim();
        const customCompanyName = document.getElementById('ivEventCompanyName').value.trim();
        const contactPhone = document.getElementById('ivEventContactPhone').value.trim();

        if (!customJobTitle || !customCompanyName) {
            notify('error', 'Vui lòng chọn hoặc nhập đầy đủ Vị trí ứng tuyển và Tên doanh nghiệp.');
            return;
        }
        const phoneDigits = contactPhone.replace(/\D+/g, '');
        if (!contactPhone || phoneDigits.length < 8 || phoneDigits.length > 15 || !/^[0-9+\-\s().]{8,30}$/.test(contactPhone)) {
            notify('error', 'Số điện thoại liên hệ không hợp lệ (cần 8–15 chữ số).');
            return;
        }

        const localDtVal = document.getElementById('ivEventDateTime').value;
        if (!state.editingEventId && localDtVal) {
            const parsedDt = new Date(localDtVal);
            if (!isNaN(parsedDt.getTime()) && parsedDt.getTime() < Date.now() - 5 * 60 * 1000) {
                notify('error', 'Thời gian phỏng vấn mới không được nằm trong quá khứ.');
                return;
            }
        }

        const channel = document.getElementById('ivOptEmail')?.checked ? 'Email' : 'None';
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
            customJobTitle: customJobTitle,
            customCompanyName: customCompanyName,
            title: document.getElementById('ivEventTitle').value.trim(),
            roundNumber: Number(document.getElementById('ivEventRound').value) || 1,
            localDateTime: document.getElementById('ivEventDateTime').value,
            timeZoneId: document.getElementById('ivEventTimeZone').value,
            durationMinutes: Number(document.getElementById('ivEventDuration').value) || 60,
            locationType: document.getElementById('ivEventLocationType').value,
            location: document.getElementById('ivEventLocation').value.trim(),
            contactPhone: contactPhone,
            interviewerName: document.getElementById('ivEventInterviewer').value.trim(),
            preparationNotes: document.getElementById('ivEventPrepNotes').value.trim(),
            status: document.getElementById('ivEventStatus').value,
            reminderEnabled: document.getElementById('ivEventReminderEnabled').checked,
            reminderMinutesBefore: parseReminderDaysInput(document.getElementById('ivEventReminderDays').value) * 1440,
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

            // Tự động mở Google Calendar hoặc tải file .ics ngay sau khi lưu theo checkbox đã tích
            const savedEvent = result.data;
            if (savedEvent && savedEvent.eventId) {
                if (document.getElementById('ivOptGoogleCal')?.checked) {
                    window.open(buildGoogleCalendarUrl(savedEvent), '_blank', 'noopener,noreferrer');
                }
                if (document.getElementById('ivOptIcs')?.checked) {
                    const dlLink = document.createElement('a');
                    dlLink.href = '/api/interview-schedule/' + encodeURIComponent(String(savedEvent.eventId)) + '/ics';
                    dlLink.setAttribute('download', '');
                    document.body.appendChild(dlLink);
                    dlLink.click();
                    dlLink.remove();
                }
            }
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

        ['ivOptEmail', 'ivOptGoogleCal', 'ivOptIcs'].forEach(function (id) {
            const cb = document.getElementById(id);
            if (cb) cb.addEventListener('change', syncExternalConsentUi);
        });

        // Tự động lật dropdown lên trên (dropup) nếu khoảng trống phía dưới trong modal không đủ
        const extDropBtn = document.getElementById('btnExternalOptionsDropdown');
        if (extDropBtn) {
            extDropBtn.addEventListener('show.bs.dropdown', function () {
                const container = extDropBtn.closest('.dropdown');
                const modalBody = extDropBtn.closest('.modal-body');
                if (!container || !modalBody) return;
                const btnRect = extDropBtn.getBoundingClientRect();
                const bodyRect = modalBody.getBoundingClientRect();
                const spaceBelow = Math.min(bodyRect.bottom, window.innerHeight) - btnRect.bottom;
                container.classList.toggle('dropup', spaceBelow < 140);
            });
        }

        // Mở/đóng combobox liền mạch khi click/focus (y hệt form-select nhưng cho nhập tự do)
        const trackerMenu = document.getElementById('ivTrackerJobDropdownMenu');
        const jobTitleInput = document.getElementById('ivEventJobTitle');
        const reminderDaysMenu = document.getElementById('ivReminderDaysMenu');
        const reminderDaysInput = document.getElementById('ivEventReminderDays');

        function closeComboMenus() {
            if (trackerMenu) trackerMenu.classList.remove('show');
            if (reminderDaysMenu) reminderDaysMenu.classList.remove('show');
        }

        if (jobTitleInput && trackerMenu) {
            const openJobMenu = function () {
                if (jobTitleInput.readOnly) return;
                if (reminderDaysMenu) reminderDaysMenu.classList.remove('show');
                trackerMenu.classList.add('show');
            };
            jobTitleInput.addEventListener('focus', openJobMenu);
            jobTitleInput.addEventListener('click', function (evt) {
                evt.stopPropagation();
                openJobMenu();
            });
            jobTitleInput.addEventListener('input', function () {
                const raw = jobTitleInput.value.trim();
                const trackerHidden = document.getElementById('ivEventTrackerId');
                const companyInput = document.getElementById('ivEventCompanyName');
                const matched = (state.trackers || []).find(function (t) {
                    return t.jobTitle === raw;
                });
                if (matched) {
                    if (trackerHidden) trackerHidden.value = String(matched.trackerId);
                    if (companyInput) companyInput.value = matched.companyName || '';
                } else {
                    if (trackerHidden) trackerHidden.value = '';
                }
                openJobMenu();
            });
            trackerMenu.addEventListener('click', function (evt) {
                const btn = evt.target.closest('button[data-tracker-id]');
                if (!btn) return;
                const tid = Number(btn.getAttribute('data-tracker-id'));
                const matched = (state.trackers || []).find(function (t) { return t.trackerId === tid; });
                if (!matched) return;
                const trackerHidden = document.getElementById('ivEventTrackerId');
                const companyInput = document.getElementById('ivEventCompanyName');
                if (trackerHidden) trackerHidden.value = String(matched.trackerId);
                jobTitleInput.value = matched.jobTitle || '';
                if (companyInput) companyInput.value = matched.companyName || '';
                trackerMenu.classList.remove('show');
            });
        }

        if (reminderDaysInput && reminderDaysMenu) {
            const openDaysMenu = function () {
                if (trackerMenu) trackerMenu.classList.remove('show');
                reminderDaysMenu.classList.add('show');
            };
            reminderDaysInput.addEventListener('focus', openDaysMenu);
            reminderDaysInput.addEventListener('click', function (evt) {
                evt.stopPropagation();
                openDaysMenu();
            });
            attachCharFilter(reminderDaysInput, /^\d$/, /\D+/g, false);
            reminderDaysInput.addEventListener('blur', function () {
                reminderDaysInput.value = String(parseReminderDaysInput(reminderDaysInput.value));
            });
            reminderDaysMenu.addEventListener('click', function (evt) {
                const btn = evt.target.closest('button[data-days]');
                if (!btn) return;
                reminderDaysInput.value = btn.getAttribute('data-days') || '1';
                reminderDaysMenu.classList.remove('show');
            });
        }

        document.addEventListener('click', function (evt) {
            if (!evt.target.closest('.iv-combo-wrap')) {
                closeComboMenus();
            }
        });

        // Chặn ký tự không hợp lệ ở keydown (kể cả khi bật Unikey/IME qua evt.code), beforeinput, input và compositionend
        function attachCharFilter(el, allowedCharRegex, stripDisallowedRegex, allowPhoneSymbols) {
            if (!el) return;
            let lastValid = el.value || '';
            const disallowedCodeRegex = allowPhoneSymbols
                ? /^(Key[A-Z]|BracketLeft|BracketRight|Backslash|Semicolon|Quote|Backquote|Comma|Period|Slash|NumpadDecimal|NumpadMultiply|NumpadDivide)$/
                : /^(Key[A-Z]|Minus|Equal|BracketLeft|BracketRight|Backslash|Semicolon|Quote|Backquote|Comma|Period|Slash|Space|NumpadDecimal|NumpadAdd|NumpadSubtract|NumpadMultiply|NumpadDivide)$/;

            function sanitize(evt) {
                const clean = el.value.replace(stripDisallowedRegex, '');
                if (el.value !== clean) {
                    const isDelete = evt && evt.inputType && evt.inputType.indexOf('delete') === 0;
                    if (clean === '' && lastValid !== '' && !isDelete) {
                        el.value = lastValid;
                    } else {
                        el.value = clean;
                    }
                }
                lastValid = el.value;
            }

            el.addEventListener('focus', function () {
                lastValid = el.value || '';
            });
            el.addEventListener('keydown', function (evt) {
                if (evt.ctrlKey || evt.metaKey || evt.altKey) return;
                if (evt.code && disallowedCodeRegex.test(evt.code)) {
                    evt.preventDefault();
                    return;
                }
                if (evt.key && evt.key.length === 1 && !allowedCharRegex.test(evt.key)) {
                    evt.preventDefault();
                }
            });
            el.addEventListener('beforeinput', function (evt) {
                if (evt.data && evt.inputType && evt.inputType.indexOf('insert') === 0) {
                    const filteredData = evt.data.replace(stripDisallowedRegex, '');
                    if (filteredData !== evt.data) {
                        evt.preventDefault();
                    }
                }
            });
            el.addEventListener('input', sanitize);
            el.addEventListener('compositionend', sanitize);
        }

        function bindNumericOnlyInput(id, minVal, maxVal, fallbackVal) {
            const el = document.getElementById(id);
            if (!el) return;
            attachCharFilter(el, /^\d$/, /\D+/g, false);
            el.addEventListener('blur', function () {
                const n = parseInt(el.value, 10);
                if (isNaN(n)) {
                    el.value = String(fallbackVal);
                } else {
                    el.value = String(Math.min(maxVal, Math.max(minVal, n)));
                }
            });
        }
        bindNumericOnlyInput('ivEventRound', 1, 20, 1);
        bindNumericOnlyInput('ivEventDuration', 15, 480, 60);

        attachCharFilter(document.getElementById('ivEventContactPhone'), /^[0-9+\-\s().]$/, /[^0-9+\-\s().]/g, true);
        ensureDateTimePicker();

        // Giãn chiều cao ô ghi chú tối đa 3 lần khi nhập nội dung dài
        const prepNotesEl = document.getElementById('ivEventPrepNotes');
        if (prepNotesEl) {
            prepNotesEl.addEventListener('input', function () {
                resizePrepNotesTextarea(prepNotesEl);
            });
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
