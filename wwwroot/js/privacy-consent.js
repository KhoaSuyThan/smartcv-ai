/**
 * Quản lý lựa chọn quyền riêng tư (Consent) cho thống kê lượt xem CV
 */
(function (window, document) {
    'use strict';

    const VALID_LEVELS = new Set(['essential', 'analytics_region', 'opt_out']);

    function getCsrfToken() {
        if (typeof window.getSmartCvCsrfToken === 'function') {
            return window.getSmartCvCsrfToken();
        }
        const meta = document.querySelector('meta[name="csrf-token"]');
        if (meta && meta.content) return meta.content;
        const inp = document.querySelector('input[name="__RequestVerificationToken"]');
        return inp ? inp.value : '';
    }

    function getStatusLabel(level) {
        if (level === 'analytics_region') return 'Đồng ý thống kê vùng tổng hợp';
        if (level === 'opt_out') return 'Từ chối ghi nhận thống kê';
        return 'Chỉ dùng cookie thiết yếu (không thống kê vùng)';
    }

    async function submitConsent(consentLevel) {
        const level = VALID_LEVELS.has(consentLevel) ? consentLevel : 'essential';
        const res = await fetch('/Privacy/Consent', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
                'RequestVerificationToken': getCsrfToken()
            },
            body: JSON.stringify({ consentLevel: level })
        });
        const data = await res.json();
        if (!res.ok || !data || !data.success) {
            throw new Error((data && data.message) || 'Không thể lưu lựa chọn quyền riêng tư.');
        }

        const banner = document.getElementById('scvPrivacyConsentBanner');
        if (banner) {
            banner.style.display = 'none';
        }

        const statusEl = document.getElementById('privacyPageCurrentStatus');
        if (statusEl) {
            statusEl.textContent = getStatusLabel(data.consentLevel || level);
        }

        const feedbackEl = document.getElementById('privacyPageFeedback');
        if (feedbackEl) {
            feedbackEl.className = 'small mt-2 text-success fw-semibold';
            feedbackEl.textContent = data.message || 'Đã lưu lựa chọn quyền riêng tư.';
        }

        return data;
    }

    function bindConsentButtons() {
        document.querySelectorAll('.js-privacy-consent-btn').forEach(function (btn) {
            btn.addEventListener('click', async function () {
                const level = btn.getAttribute('data-consent') || 'essential';
                btn.disabled = true;
                try {
                    await submitConsent(level);
                } catch (err) {
                    const feedbackEl = document.getElementById('privacyPageFeedback');
                    if (feedbackEl) {
                        feedbackEl.className = 'small mt-2 text-danger';
                        feedbackEl.textContent = err.message || 'Lỗi kết nối.';
                    }
                } finally {
                    btn.disabled = false;
                }
            });
        });
    }

    window.SmartCvPrivacyConsent = {
        submitConsent: submitConsent,
        getStatusLabel: getStatusLabel
    };

    document.addEventListener('DOMContentLoaded', bindConsentButtons);
})(window, document);
