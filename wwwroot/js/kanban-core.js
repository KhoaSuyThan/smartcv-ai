(function (root, factory) {
    if (typeof module === 'object' && module.exports) {
        module.exports = factory();
    } else {
        root.SmartCvKanbanCore = factory();
    }
})(typeof globalThis !== 'undefined' ? globalThis : this, function () {
    'use strict';

    const KANBAN_COLUMNS = [
        {
            key: 'Interested',
            label: 'Đang quan tâm',
            shortLabel: 'Quan tâm',
            icon: 'fas fa-bookmark',
            headerClass: 'kanban-col-interested',
            description: 'Việc làm bạn đã lưu quan tâm'
        },
        {
            key: 'Applied',
            label: 'Đã nộp',
            shortLabel: 'Đã nộp',
            icon: 'fas fa-paper-plane',
            headerClass: 'kanban-col-applied',
            description: 'Đã nộp CV hoặc đang chờ nhà tuyển dụng xem xét'
        },
        {
            key: 'Interview',
            label: 'Phỏng vấn',
            shortLabel: 'Phỏng vấn',
            icon: 'fas fa-calendar-check',
            headerClass: 'kanban-col-interview',
            description: 'Đã có lịch hẹn phỏng vấn từ nhà tuyển dụng'
        },
        {
            key: 'Offer',
            label: 'Offer / Đã nhận',
            shortLabel: 'Offer',
            icon: 'fas fa-award',
            headerClass: 'kanban-col-offer',
            description: 'Đã nhận thư mời làm việc hoặc đã đồng ý nhận việc'
        },
        {
            key: 'Closed',
            label: 'Từ chối / Đã đóng',
            shortLabel: 'Đã đóng',
            icon: 'fas fa-archive',
            headerClass: 'kanban-col-closed',
            description: 'Hồ sơ bị từ chối, từ chối offer hoặc đã hủy đơn'
        }
    ];

    const COLUMN_KEYS = KANBAN_COLUMNS.map(function (c) { return c.key; });

    const COLUMN_LABEL_MAP = KANBAN_COLUMNS.reduce(function (acc, col) {
        acc[col.key] = col.label;
        return acc;
    }, {});

    function getColumnLabel(key) {
        return COLUMN_LABEL_MAP[key] || key || '';
    }

    function mapOfficialStatusToKanban(officialStatus) {
        switch (officialStatus) {
            case 'Pending':
            case 'Reviewing':
                return 'Applied';
            case 'Interviewing':
                return 'Interview';
            case 'Offered':
            case 'Accepted':
                return 'Offer';
            case 'Rejected':
            case 'Từ chối':
            case 'DeclinedOffer':
                return 'Closed';
            default:
                return 'Applied';
        }
    }

    function detectAutoMovedCards(previousCards, nextCards) {
        if (!Array.isArray(previousCards) || !Array.isArray(nextCards) || previousCards.length === 0) {
            return [];
        }
        const prevMap = new Map();
        previousCards.forEach(function (c) {
            prevMap.set(c.trackerId, c.kanbanStatus);
        });

        const moved = [];
        nextCards.forEach(function (c) {
            const oldStatus = prevMap.get(c.trackerId);
            if (oldStatus && oldStatus !== c.kanbanStatus) {
                moved.push({
                    trackerId: c.trackerId,
                    jobTitle: c.jobTitle || '',
                    fromStatus: oldStatus,
                    toStatus: c.kanbanStatus
                });
            }
        });
        return moved;
    }

    function filterKanbanCards(cards, filters) {
        if (!Array.isArray(cards)) return [];
        const f = filters || {};
        const resumeFilter = f.resumeId !== undefined && f.resumeId !== null ? String(f.resumeId).trim() : '';
        const jobFilter = f.jobId !== undefined && f.jobId !== null ? String(f.jobId).trim() : '';
        const searchText = typeof f.searchText === 'string' ? f.searchText.trim().toLowerCase() : '';
        const officialFilter = typeof f.officialFilter === 'string' ? f.officialFilter.trim() : '';

        return cards.filter(function (card) {
            if (resumeFilter === 'unlinked') {
                if (card.resumeId !== null && card.resumeId !== undefined) return false;
            } else if (resumeFilter !== '') {
                if (String(card.resumeId || '') !== resumeFilter) return false;
            }

            if (jobFilter !== '') {
                if (String(card.jobId || '') !== jobFilter) return false;
            }

            if (officialFilter === 'official_only' && !card.applicationId) return false;
            if (officialFilter === 'personal_only' && card.applicationId) return false;
            if (officialFilter === 'has_interview' && !card.interviewSchedule) return false;
            if (officialFilter === 'has_offer' && !card.jobOffer) return false;

            if (searchText !== '') {
                const haystack = [
                    card.jobTitle || '',
                    card.companyName || '',
                    card.resumeTitle || '',
                    card.location || '',
                    card.notes || ''
                ].join(' ').toLowerCase();

                if (!haystack.includes(searchText)) return false;
            }

            return true;
        });
    }

    function getCompanyInitials(companyName) {
        if (typeof companyName !== 'string' || !companyName.trim()) return 'CV';
        const words = companyName.trim().split(/\s+/).filter(Boolean);
        if (words.length === 1) {
            return words[0].slice(0, 2).toUpperCase();
        }
        return (words[0][0] + words[words.length - 1][0]).toUpperCase();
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

    return {
        KANBAN_COLUMNS: KANBAN_COLUMNS,
        COLUMN_KEYS: COLUMN_KEYS,
        getColumnLabel: getColumnLabel,
        mapOfficialStatusToKanban: mapOfficialStatusToKanban,
        detectAutoMovedCards: detectAutoMovedCards,
        filterKanbanCards: filterKanbanCards,
        getCompanyInitials: getCompanyInitials,
        escapeHtml: escapeHtml,
        isSafeHttpUrl: isSafeHttpUrl
    };
});
