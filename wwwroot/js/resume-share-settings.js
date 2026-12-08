/**
 * Quản lý Cài đặt Chia sẻ Portfolio & CV Công Khai (Slug, Bật/Tắt, Passcode, Thu hồi link, Robots/NoIndex)
 */
(function (window, document) {
    'use strict';

    const RESERVED_SLUGS = new Set([
        'admin', 'account', 'api', 'auth', 'cv', 'home', 'interview', 'jobs',
        'login', 'logout', 'portfolio', 'preview', 'profile', 'register', 'resume',
        'resumes', 'robots', 'settings', 'share', 'sitemap', 'support', 'talent',
        'uploads', 'p', 'assets', 'css', 'js', 'lib', 'avt', 'data', 'images'
    ]);

    const els = {};
    let currentState = {
        resumeId: 0,
        hasPasscode: false,
        dirtyChanged: false,
        switchingToQr: false,
        qrContact: null
    };

    function normalizeSlugClient(raw) {
        if (!raw) return '';
        let str = String(raw).trim()
            .replace(/đ/g, 'd')
            .replace(/Đ/g, 'D')
            .toLowerCase()
            .normalize('NFD')
            .replace(/[\u0300-\u036f]/g, '');
        str = str.replace(/[^a-z0-9\s-]/g, '');
        str = str.replace(/[\s-]+/g, '-').replace(/^-+|-+$/g, '');
        return str;
    }

    function validateSlugClient(raw) {
        if (!raw || !String(raw).trim()) {
            return { valid: true, normalized: '', message: 'Để trống để hệ thống tự sinh đường dẫn ngẫu nhiên an toàn.' };
        }
        const normalized = normalizeSlugClient(raw);
        if (normalized.length < 4 || normalized.length > 60) {
            return { valid: false, normalized, message: 'Slug phải dài từ 4 đến 60 ký tự (chữ thường không dấu, số, gạch ngang).' };
        }
        if (/^\d+$/.test(normalized)) {
            return { valid: false, normalized, message: 'Slug không được chỉ gồm chữ số.' };
        }
        if (RESERVED_SLUGS.has(normalized)) {
            return { valid: false, normalized, message: 'Slug trùng với từ khóa hệ thống, vui lòng chọn tên khác.' };
        }
        return { valid: true, normalized, message: 'Đường dẫn hợp lệ: /p/' + normalized };
    }

    function shouldDisableSearchIndexing(hasEffectivePasscode) {
        return Boolean(hasEffectivePasscode);
    }

    function cacheElements() {
        els.modal = document.getElementById('resumeShareSettingsModal');
        els.resumeId = document.getElementById('shareResumeId');
        els.cvTitle = document.getElementById('shareModalCvTitle');
        els.feedback = document.getElementById('shareModalFeedback');
        els.isPublicSwitch = document.getElementById('shareIsPublicSwitch');
        els.slugInput = document.getElementById('shareSlugInput');
        els.slugMsg = document.getElementById('shareSlugValidationMsg');
        els.previewBox = document.getElementById('shareLinksPreviewBox');
        els.portfolioPreviewUrl = document.getElementById('sharePortfolioPreviewUrl');
        els.cvPreviewUrl = document.getElementById('shareCvPreviewUrl');
        els.btnCopyPortfolio = document.getElementById('btnCopyPortfolioShareUrl');
        els.btnOpenPortfolio = document.getElementById('btnOpenPortfolioShareUrl');
        els.btnCopyCv = document.getElementById('btnCopyCvShareUrl');
        els.btnOpenCv = document.getElementById('btnOpenCvShareUrl');

        els.passcodeBadge = document.getElementById('sharePasscodeStatusBadge');
        els.passcodeActionKeep = document.getElementById('passcodeActionKeep');
        els.passcodeActionSet = document.getElementById('passcodeActionSet');
        els.passcodeActionRemove = document.getElementById('passcodeActionRemove');
        els.passcodeInputWrap = document.getElementById('sharePasscodeInputWrap');
        els.passcodeNewInput = document.getElementById('sharePasscodeNewInput');
        els.btnToggleNewPasscode = document.getElementById('btnToggleNewPasscode');

        els.allowIndexingSwitch = document.getElementById('shareAllowIndexingSwitch');
        els.indexingHint = document.getElementById('shareIndexingHint');
        els.allowAnalyticsSwitch = document.getElementById('shareAllowAnalyticsSwitch');
        els.allowRegionSwitch = document.getElementById('shareAllowRegionSwitch');
        els.analyticsLink = document.getElementById('btnOpenResumeAnalyticsLink');

        els.btnRevokeRotate = document.getElementById('btnRevokeRotateSlug');
        els.btnRevokeDisable = document.getElementById('btnRevokeDisablePublic');
        els.btnOpenQr = document.getElementById('btnOpenQrFromShareModal');
        els.btnSave = document.getElementById('btnSaveShareSettings');
    }

    function showFeedback(message, type) {
        if (!els.feedback) return;
        if (!message) {
            els.feedback.className = 'alert d-none small rounded-3 py-2 px-3 mb-3';
            els.feedback.textContent = '';
            return;
        }
        els.feedback.className = 'alert alert-' + (type || 'info') + ' small rounded-3 py-2 px-3 mb-3';
        els.feedback.textContent = message;
    }

    function getSelectedPasscodeAction() {
        if (els.passcodeActionSet && els.passcodeActionSet.checked) return 'set';
        if (els.passcodeActionRemove && els.passcodeActionRemove.checked) return 'remove';
        return 'keep';
    }

    function syncIndexingToggleState() {
        if (!els.allowIndexingSwitch) return;
        const action = getSelectedPasscodeAction();
        const effectiveHasPasscode = action === 'set' || (action === 'keep' && currentState.hasPasscode);

        if (shouldDisableSearchIndexing(effectiveHasPasscode)) {
            els.allowIndexingSwitch.checked = false;
            els.allowIndexingSwitch.disabled = true;
            if (els.indexingHint) {
                els.indexingHint.innerHTML = 'Đang có <strong>Passcode</strong> nên hệ thống tự động ép <code>noindex, nofollow, noarchive</code>.';
            }
        } else {
            els.allowIndexingSwitch.disabled = false;
            if (els.indexingHint) {
                els.indexingHint.innerHTML = 'Mặc định <strong>TẮT (<code>noindex, nofollow</code>)</strong>. Lưu ý: <code>robots/noindex</code> chỉ là tín hiệu cho công cụ tìm kiếm, không thay thế phân quyền hay Passcode.';
            }
        }
    }

    function syncPasscodeInputs() {
        const action = getSelectedPasscodeAction();
        if (els.passcodeInputWrap) {
            if (action === 'set') {
                els.passcodeInputWrap.classList.remove('d-none');
            } else {
                els.passcodeInputWrap.classList.add('d-none');
                if (els.passcodeNewInput) els.passcodeNewInput.value = '';
            }
        }
        syncIndexingToggleState();
    }

    function updatePreviewUrls(slug, isPublic) {
        if (!els.previewBox) return;
        const origin = window.location ? window.location.origin : '';
        if (slug && isPublic) {
            const pUrl = origin + '/p/' + slug;
            const cUrl = origin + '/cv/p/' + slug;
            els.previewBox.classList.remove('d-none');
            if (els.portfolioPreviewUrl) els.portfolioPreviewUrl.textContent = pUrl;
            if (els.cvPreviewUrl) els.cvPreviewUrl.textContent = cUrl;
            if (els.btnOpenPortfolio) els.btnOpenPortfolio.href = '/p/' + slug;
            if (els.btnOpenCv) els.btnOpenCv.href = '/cv/p/' + slug;
        } else {
            els.previewBox.classList.add('d-none');
        }
    }

    function applyServerPayload(data) {
        if (!data) return;
        currentState.resumeId = data.resumeId || 0;
        currentState.hasPasscode = Boolean(data.hasPasscode);
        currentState.qrContact = data.qrContact || null;

        if (els.resumeId) els.resumeId.value = currentState.resumeId;
        if (els.cvTitle) els.cvTitle.textContent = data.title || 'Hồ sơ CV';
        if (els.isPublicSwitch) els.isPublicSwitch.checked = Boolean(data.isPublic);
        if (els.slugInput) els.slugInput.value = data.slug || '';

        if (els.passcodeBadge) {
            if (currentState.hasPasscode) {
                els.passcodeBadge.className = 'badge bg-warning-subtle text-warning-emphasis border border-warning-subtle rounded-pill px-2.5 py-1';
                els.passcodeBadge.textContent = 'Đang bảo vệ bằng Passcode';
            } else {
                els.passcodeBadge.className = 'badge bg-secondary-subtle text-secondary rounded-pill px-2.5 py-1';
                els.passcodeBadge.textContent = 'Không đặt mật khẩu';
            }
        }

        if (els.passcodeActionKeep) els.passcodeActionKeep.checked = true;
        if (els.passcodeActionRemove) els.passcodeActionRemove.disabled = !currentState.hasPasscode;
        if (els.allowIndexingSwitch) els.allowIndexingSwitch.checked = Boolean(data.allowSearchIndexing);

        if (els.allowAnalyticsSwitch) {
            els.allowAnalyticsSwitch.checked = data.allowViewAnalytics !== false;
        }
        if (els.allowRegionSwitch) {
            const analyticsOn = data.allowViewAnalytics !== false;
            els.allowRegionSwitch.checked = analyticsOn && Boolean(data.allowRegionAggregation);
            els.allowRegionSwitch.disabled = !analyticsOn;
        }
        if (els.analyticsLink) {
            els.analyticsLink.href = currentState.resumeId ? '/Resume/Analytics/' + currentState.resumeId : '/Resume/Analytics';
        }

        syncPasscodeInputs();
        updatePreviewUrls(data.slug, Boolean(data.isPublic));

        const check = validateSlugClient(data.slug || '');
        if (els.slugMsg) {
            els.slugMsg.className = 'form-text small text-muted';
            els.slugMsg.textContent = check.message;
        }
    }

    function copyText(text, label) {
        if (!text) return;
        if (navigator.clipboard && window.isSecureContext) {
            navigator.clipboard.writeText(text).then(function () {
                showFeedback('Đã sao chép ' + label + ': ' + text, 'success');
            }).catch(function () {
                window.prompt('Sao chép liên kết:', text);
            });
        } else {
            window.prompt('Sao chép liên kết:', text);
        }
    }

    function getCsrfToken() {
        if (typeof window.getSmartCvCsrfToken === 'function') {
            return window.getSmartCvCsrfToken();
        }
        const meta = document.querySelector('meta[name="csrf-token"]');
        if (meta && meta.content) return meta.content;
        const inp = document.querySelector('input[name="__RequestVerificationToken"]');
        return inp ? inp.value : '';
    }

    async function openModalForResume(resumeId) {
        cacheElements();
        if (!els.modal) return;
        if (document.body && els.modal.parentElement !== document.body) {
            document.body.appendChild(els.modal);
        }

        currentState.dirtyChanged = false;
        showFeedback('', 'info');

        if (window.bootstrap && window.bootstrap.Modal) {
            window.bootstrap.Modal.getOrCreateInstance(els.modal).show();
        }

        try {
            const res = await fetch('/Resume/GetShareSettings/' + encodeURIComponent(resumeId), {
                method: 'GET',
                headers: { 'Accept': 'application/json' }
            });
            const data = await res.json();
            if (!res.ok || !data.success) {
                showFeedback(data.message || 'Không thể tải cài đặt chia sẻ.', 'danger');
                return;
            }
            applyServerPayload(data);
        } catch (e) {
            showFeedback('Lỗi kết nối khi tải cài đặt chia sẻ.', 'danger');
        }
    }

    async function saveSettings() {
        const resumeId = parseInt(els.resumeId ? els.resumeId.value : '0', 10);
        if (!resumeId) return;

        const rawSlug = els.slugInput ? els.slugInput.value : '';
        const slugCheck = validateSlugClient(rawSlug);
        if (!slugCheck.valid) {
            showFeedback(slugCheck.message, 'warning');
            return;
        }

        const passcodeAction = getSelectedPasscodeAction();
        const newPasscode = els.passcodeNewInput ? els.passcodeNewInput.value : '';
        if (passcodeAction === 'set') {
            if (!newPasscode || newPasscode !== newPasscode.trim() || newPasscode.length < 4 || newPasscode.length > 32) {
                showFeedback('Passcode phải từ 4–32 ký tự và không chứa khoảng trắng ở đầu/cuối.', 'warning');
                return;
            }
        }

        if (els.btnSave) els.btnSave.disabled = true;
        try {
            const res = await fetch('/Resume/UpdateShareSettings', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'RequestVerificationToken': getCsrfToken()
                },
                body: JSON.stringify({
                    resumeId: resumeId,
                    isPublic: Boolean(els.isPublicSwitch && els.isPublicSwitch.checked),
                    customSlug: slugCheck.normalized || null,
                    allowSearchIndexing: Boolean(els.allowIndexingSwitch && els.allowIndexingSwitch.checked),
                    allowViewAnalytics: els.allowAnalyticsSwitch ? Boolean(els.allowAnalyticsSwitch.checked) : true,
                    allowRegionAggregation: els.allowAnalyticsSwitch && !els.allowAnalyticsSwitch.checked
                        ? false
                        : Boolean(els.allowRegionSwitch && els.allowRegionSwitch.checked),
                    passcodeAction: passcodeAction,
                    passcode: passcodeAction === 'set' ? newPasscode : null
                })
            });
            const data = await res.json();
            if (!res.ok || !data.success) {
                showFeedback(data.message || 'Không thể lưu cài đặt chia sẻ.', 'danger');
                return;
            }

            currentState.dirtyChanged = true;
            applyServerPayload(data);
            showFeedback(data.message || 'Đã lưu cài đặt chia sẻ thành công.', 'success');
        } catch (e) {
            showFeedback('Lỗi kết nối khi lưu cài đặt chia sẻ.', 'danger');
        } finally {
            if (els.btnSave) els.btnSave.disabled = false;
        }
    }

    async function revokeLink(mode) {
        const resumeId = parseInt(els.resumeId ? els.resumeId.value : '0', 10);
        if (!resumeId) return;

        const confirmMsg = mode === 'private'
            ? 'Thu hồi liên kết hiện tại và chuyển CV sang chế độ riêng tư? Đường dẫn cũ sẽ không còn truy cập được.'
            : 'Thu hồi liên kết hiện tại và tạo đường dẫn ngẫu nhiên mới? Mọi đường dẫn cũ và phiên mở khóa trước đó sẽ bị vô hiệu hóa.';
        if (!window.confirm(confirmMsg)) return;

        try {
            const res = await fetch('/Resume/RevokeShareLink', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'RequestVerificationToken': getCsrfToken()
                },
                body: JSON.stringify({ resumeId: resumeId, mode: mode })
            });
            const data = await res.json();
            if (!res.ok || !data.success) {
                showFeedback(data.message || 'Không thể thu hồi liên kết.', 'danger');
                return;
            }

            currentState.dirtyChanged = true;
            applyServerPayload(data);
            showFeedback(data.message || 'Đã thu hồi liên kết thành công.', 'warning');
        } catch (e) {
            showFeedback('Lỗi kết nối khi thu hồi liên kết.', 'danger');
        }
    }

    function bindEvents() {
        cacheElements();
        if (!els.modal) return;

        if (els.slugInput) {
            els.slugInput.addEventListener('input', function () {
                const check = validateSlugClient(els.slugInput.value);
                if (els.slugMsg) {
                    els.slugMsg.className = 'form-text small ' + (check.valid ? 'text-success' : 'text-danger');
                    els.slugMsg.textContent = check.message;
                }
            });
        }

        [els.passcodeActionKeep, els.passcodeActionSet, els.passcodeActionRemove].forEach(function (radio) {
            if (radio) radio.addEventListener('change', syncPasscodeInputs);
        });

        if (els.btnToggleNewPasscode && els.passcodeNewInput) {
            els.btnToggleNewPasscode.addEventListener('click', function () {
                const isPwd = els.passcodeNewInput.type === 'password';
                els.passcodeNewInput.type = isPwd ? 'text' : 'password';
                els.btnToggleNewPasscode.innerHTML = isPwd ? '<i class="bi bi-eye-slash"></i>' : '<i class="bi bi-eye"></i>';
            });
        }

        if (els.allowAnalyticsSwitch && els.allowRegionSwitch) {
            els.allowAnalyticsSwitch.addEventListener('change', function () {
                const enabled = Boolean(els.allowAnalyticsSwitch.checked);
                els.allowRegionSwitch.disabled = !enabled;
                if (!enabled) els.allowRegionSwitch.checked = false;
            });
        }

        if (els.btnCopyPortfolio) {
            els.btnCopyPortfolio.addEventListener('click', function () {
                copyText(els.portfolioPreviewUrl ? els.portfolioPreviewUrl.textContent : '', 'Link Portfolio');
            });
        }

        if (els.btnCopyCv) {
            els.btnCopyCv.addEventListener('click', function () {
                copyText(els.cvPreviewUrl ? els.cvPreviewUrl.textContent : '', 'Link CV');
            });
        }

        if (els.btnSave) {
            els.btnSave.addEventListener('click', saveSettings);
        }

        if (els.btnRevokeRotate) {
            els.btnRevokeRotate.addEventListener('click', function () { revokeLink('rotate'); });
        }

        if (els.btnRevokeDisable) {
            els.btnRevokeDisable.addEventListener('click', function () { revokeLink('private'); });
        }

        if (els.btnOpenQr) {
            els.btnOpenQr.addEventListener('click', function () {
                if (!window.SmartCvQrContact) {
                    showFeedback('Mô-đun tạo mã QR chưa sẵn sàng. Vui lòng tải lại trang.', 'warning');
                    return;
                }
                const origin = window.location ? window.location.origin : '';
                const baseContact = Object.assign({}, currentState.qrContact || {});
                if (els.isPublicSwitch && els.isPublicSwitch.checked) {
                    const slugText = (els.slugInput && els.slugInput.value) ? normalizeSlugClient(els.slugInput.value) : (baseContact.slug || '');
                    if (slugText && !baseContact.portfolioUrl) baseContact.portfolioUrl = origin + '/p/' + slugText;
                    if (slugText && !baseContact.cvUrl) baseContact.cvUrl = origin + '/cv/p/' + slugText;
                } else {
                    baseContact.portfolioUrl = '';
                    baseContact.cvUrl = '';
                }

                currentState.switchingToQr = true;
                if (window.bootstrap && window.bootstrap.Modal && els.modal) {
                    window.bootstrap.Modal.getOrCreateInstance(els.modal).hide();
                }

                window.SmartCvQrContact.open(baseContact, {
                    onClose: function () {
                        if (currentState.dirtyChanged) {
                            window.location.reload();
                        }
                    }
                });
            });
        }

        els.modal.addEventListener('hidden.bs.modal', function () {
            if (currentState.switchingToQr) {
                currentState.switchingToQr = false;
                return;
            }
            if (currentState.dirtyChanged) {
                window.location.reload();
            }
        });
    }

    window.SmartCvShareManager = {
        openModal: openModalForResume,
        normalizeSlugClient: normalizeSlugClient,
        validateSlugClient: validateSlugClient,
        shouldDisableSearchIndexing: shouldDisableSearchIndexing
    };

    document.addEventListener('DOMContentLoaded', bindEvents);
})(window, document);
