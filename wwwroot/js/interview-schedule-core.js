(function (root, factory) {
    if (typeof module === 'object' && module.exports) {
        module.exports = factory();
    } else {
        root.SmartCvInterviewCore = factory();
    }
})(typeof globalThis !== 'undefined' ? globalThis : this, function () {
    'use strict';

    const COMMON_TIMEZONES = [
        { id: 'Asia/Ho_Chi_Minh', label: 'Asia/Ho_Chi_Minh (GMT+07:00 - Việt Nam)' },
        { id: 'Asia/Bangkok', label: 'Asia/Bangkok (GMT+07:00 - Thái Lan)' },
        { id: 'Asia/Singapore', label: 'Asia/Singapore (GMT+08:00 - Singapore)' },
        { id: 'Asia/Tokyo', label: 'Asia/Tokyo (GMT+09:00 - Nhật Bản)' },
        { id: 'Asia/Seoul', label: 'Asia/Seoul (GMT+09:00 - Hàn Quốc)' },
        { id: 'UTC', label: 'UTC (GMT+00:00 - Quốc tế)' },
        { id: 'Europe/London', label: 'Europe/London (GMT+00/+01 - Anh)' },
        { id: 'America/New_York', label: 'America/New_York (EST/EDT - Bờ Đông Mỹ)' },
        { id: 'America/Los_Angeles', label: 'America/Los_Angeles (PST/PDT - Bờ Tây Mỹ)' },
        { id: 'Australia/Sydney', label: 'Australia/Sydney (AEST/AEDT - Úc)' }
    ];

    const NOTE_CATEGORIES = [
        { key: 'General', label: 'Ghi chú chung', badgeClass: 'iv-cat-general', icon: 'fas fa-sticky-note' },
        { key: 'Preparation', label: 'Chuẩn bị kiến thức', badgeClass: 'iv-cat-prep', icon: 'fas fa-book-open' },
        { key: 'Questions', label: 'Câu hỏi cho NTD', badgeClass: 'iv-cat-questions', icon: 'fas fa-question-circle' },
        { key: 'Feedback', label: 'Đánh giá sau PV', badgeClass: 'iv-cat-feedback', icon: 'fas fa-comment-dots' },
        { key: 'Salary', label: 'Mức lương & Phúc lợi', badgeClass: 'iv-cat-salary', icon: 'fas fa-coins' }
    ];

    const REMINDER_PRESETS = [
        { minutes: 15, label: 'Trước 15 phút' },
        { minutes: 30, label: 'Trước 30 phút' },
        { minutes: 60, label: 'Trước 1 giờ' },
        { minutes: 1440, label: 'Trước 1 ngày (24 giờ)' }
    ];

    function getCategoryMeta(key) {
        return NOTE_CATEGORIES.find(function (c) { return c.key === key; }) || NOTE_CATEGORIES[0];
    }

    function escapeHtml(value) {
        if (value === null || value === undefined) return '';
        return String(value)
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/"/g, '&quot;')
            .replace(/'/g, '&#39;');
    }

    function isSafeHttpUrl(url) {
        if (typeof url !== 'string') return false;
        const trimmed = url.trim();
        if (!trimmed) return false;
        if (trimmed.startsWith('/') && !trimmed.startsWith('//')) return true;
        try {
            const parsed = new URL(trimmed);
            return parsed.protocol === 'http:' || parsed.protocol === 'https:';
        } catch (e) {
            return false;
        }
    }

    function formatUtcInTimeZone(utcIso, timeZoneId) {
        if (!utcIso) return '--';
        const d = new Date(utcIso);
        if (isNaN(d.getTime())) return '--';
        const tz = timeZoneId || 'Asia/Ho_Chi_Minh';
        try {
            const formatted = new Intl.DateTimeFormat('vi-VN', {
                timeZone: tz,
                hour: '2-digit',
                minute: '2-digit',
                day: '2-digit',
                month: '2-digit',
                year: 'numeric',
                hour12: false
            }).format(d);
            return formatted;
        } catch (e) {
            return d.toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' }) + ' ' +
                d.toLocaleDateString('vi-VN');
        }
    }

    function getCountdownLabel(utcIso, nowMs) {
        if (!utcIso) return '';
        const target = new Date(utcIso).getTime();
        if (isNaN(target)) return '';
        const ref = typeof nowMs === 'number' ? nowMs : Date.now();
        const diffMs = target - ref;
        if (diffMs < -2 * 3600 * 1000) return 'Đã qua';
        if (diffMs <= 0) return 'Đang / Sắp diễn ra';
        const totalMins = Math.floor(diffMs / 60000);
        if (totalMins < 60) return 'Còn ' + totalMins + ' phút';
        const hours = Math.floor(totalMins / 60);
        const mins = totalMins % 60;
        if (hours < 24) {
            return mins > 0 ? ('Còn ' + hours + ' giờ ' + mins + ' phút') : ('Còn ' + hours + ' giờ');
        }
        const days = Math.floor(hours / 24);
        const remHours = hours % 24;
        return remHours > 0 ? ('Còn ' + days + ' ngày ' + remHours + ' giờ') : ('Còn ' + days + ' ngày');
    }

    function partitionEvents(events, nowMs) {
        const list = Array.isArray(events) ? events : [];
        const ref = typeof nowMs === 'number' ? nowMs : Date.now();
        const upcomingCutoff = ref - 2 * 3600 * 1000;

        const upcoming = [];
        const past = [];

        list.forEach(function (ev) {
            const ts = new Date(ev.scheduledAtUtc).getTime();
            if (ev.status === 'Scheduled' && !isNaN(ts) && ts >= upcomingCutoff) {
                upcoming.push(ev);
            } else {
                past.push(ev);
            }
        });

        upcoming.sort(function (a, b) {
            return new Date(a.scheduledAtUtc).getTime() - new Date(b.scheduledAtUtc).getTime();
        });
        past.sort(function (a, b) {
            return new Date(b.scheduledAtUtc).getTime() - new Date(a.scheduledAtUtc).getTime();
        });

        return { upcoming: upcoming, past: past };
    }

    function validateExternalReminderSelection(options) {
        const opts = options || {};
        const channel = opts.channel || 'None';
        const consent = Boolean(opts.consent);
        const emailConfigured = Boolean(opts.emailConfigured);

        if (channel === 'None') {
            return { valid: true, message: '' };
        }
        if (channel !== 'Email') {
            return { valid: false, message: 'Kênh nhắc hẹn ngoài ứng dụng không hợp lệ.' };
        }
        if (!emailConfigured) {
            return {
                valid: false,
                message: 'Hệ thống chưa cấu hình Email SMTP hợp lệ, chỉ hỗ trợ nhắc hẹn trong ứng dụng.'
            };
        }
        if (!consent) {
            return {
                valid: false,
                message: 'Vui lòng đánh dấu xác nhận đồng ý (consent) trước khi bật nhắc hẹn qua Email.'
            };
        }
        return { valid: true, message: '' };
    }

    function sortRecruitmentNotes(notes) {
        if (!Array.isArray(notes)) return [];
        return notes.slice().sort(function (a, b) {
            if (Boolean(a.isPinned) !== Boolean(b.isPinned)) {
                return a.isPinned ? -1 : 1;
            }
            return new Date(b.updatedAt).getTime() - new Date(a.updatedAt).getTime();
        });
    }

    function buildPracticeInterviewUrl(jobId, resumeId) {
        const jId = Number(jobId);
        if (!jId || jId <= 0) return '/Interview/Practice';
        const rId = Number(resumeId);
        if (rId && rId > 0) {
            return '/Interview/Practice?jobId=' + encodeURIComponent(String(jId)) +
                '&resumeId=' + encodeURIComponent(String(rId));
        }
        return '/Interview/Practice?jobId=' + encodeURIComponent(String(jId));
    }

    return {
        COMMON_TIMEZONES: COMMON_TIMEZONES,
        NOTE_CATEGORIES: NOTE_CATEGORIES,
        REMINDER_PRESETS: REMINDER_PRESETS,
        getCategoryMeta: getCategoryMeta,
        escapeHtml: escapeHtml,
        isSafeHttpUrl: isSafeHttpUrl,
        formatUtcInTimeZone: formatUtcInTimeZone,
        getCountdownLabel: getCountdownLabel,
        partitionEvents: partitionEvents,
        validateExternalReminderSelection: validateExternalReminderSelection,
        sortRecruitmentNotes: sortRecruitmentNotes,
        buildPracticeInterviewUrl: buildPracticeInterviewUrl
    };
});
