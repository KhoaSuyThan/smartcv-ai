/**
 * SMARTCV — Trình tạo Mã QR & Danh thiếp vCard 3.0 (Privacy-by-Default)
 * - 100% xử lý phía client (Zero-Data-Egress): không gửi PII sang dịch vụ tạo QR bên ngoài.
 * - Không mặc định nhúng Email / Số điện thoại riêng tư.
 * - Cho phép người dùng chủ động chọn trường chia sẻ & xem trước dữ liệu trước khi tải / in / lưu danh bạ.
 */
(function (window, document) {
    'use strict';

    const DEFAULT_QUIET_ZONE = 4;
    const VALID_EC_LEVELS = new Set(['L', 'M', 'Q', 'H']);
    const VALID_PRINT_SIZES = new Set([2.5, 3.5, 5]);
    const MAX_NOTE_LENGTH = 120;

    let activeContact = null;
    let activeSelection = null;
    let activePayload = null;
    let activeMatrix = null;
    let activeOptions = {};
    let modalEventsBound = false;

    function stripControlChars(input) {
        if (input === null || input === undefined) return '';
        return String(input).replace(/[\x00-\x08\x0B\x0C\x0E-\x1F\x7F]/g, '');
    }

    function normalizeHttpUrl(rawUrl) {
        if (!rawUrl || typeof rawUrl !== 'string') return '';
        const cleaned = stripControlChars(rawUrl).trim();
        if (!cleaned) return '';

        try {
            const parsed = new URL(cleaned);
            if (parsed.protocol !== 'http:' && parsed.protocol !== 'https:') {
                return '';
            }
            return parsed.toString();
        } catch (e) {
            return '';
        }
    }

    function utf8ByteLength(text) {
        if (!text) return 0;
        if (typeof TextEncoder !== 'undefined') {
            return new TextEncoder().encode(text).length;
        }
        return unescape(encodeURIComponent(text)).length;
    }

    function sanitizeSummaryNote(raw) {
        const cleaned = stripControlChars(raw || '')
            .replace(/\s+/g, ' ')
            .trim();
        if (!cleaned) return '';
        if (cleaned.length <= MAX_NOTE_LENGTH) return cleaned;
        return cleaned.slice(0, MAX_NOTE_LENGTH - 1).trimEnd() + '…';
    }

    function sanitizeSocialLinks(rawLinks) {
        if (!Array.isArray(rawLinks)) return [];
        const seen = new Set();
        const result = [];

        for (let i = 0; i < rawLinks.length; i++) {
            const item = rawLinks[i];
            if (!item) continue;
            const url = normalizeHttpUrl(typeof item === 'string' ? item : item.url);
            if (!url) continue;
            const key = url.toLowerCase();
            if (seen.has(key)) continue;
            seen.add(key);

            const title = stripControlChars(typeof item === 'object' && item.title ? item.title : '')
                .replace(/\s+/g, ' ')
                .trim() || 'Liên kết';
            result.push({ title: title, url: url });
        }
        return result;
    }

    function sanitizeContactSource(raw) {
        const src = raw && typeof raw === 'object' ? raw : {};
        const canSharePrivateContact = Boolean(src.canSharePrivateContact);

        return {
            fullName: stripControlChars(src.fullName || '').replace(/\s+/g, ' ').trim(),
            jobTitle: stripControlChars(src.jobTitle || '').replace(/\s+/g, ' ').trim(),
            portfolioUrl: normalizeHttpUrl(src.portfolioUrl || ''),
            cvUrl: normalizeHttpUrl(src.cvUrl || ''),
            location: stripControlChars(src.location || '').replace(/\s+/g, ' ').trim(),
            summary: sanitizeSummaryNote(src.summary || ''),
            email: canSharePrivateContact ? stripControlChars(src.email || '').replace(/\s+/g, '').trim() : '',
            phone: canSharePrivateContact ? normalizePhoneForVCard(src.phone || '') : '',
            socialLinks: sanitizeSocialLinks(src.socialLinks),
            slug: stripControlChars(src.slug || '').trim(),
            canSharePrivateContact: canSharePrivateContact,
            isOwner: Boolean(src.isOwner)
        };
    }

    /**
     * Trạng thái chọn mặc định: Privacy-by-Default.
     * Tuyệt đối KHÔNG tự động bật Email, Số điện thoại, Địa điểm hay Ghi chú.
     */
    function createDefaultSelection(contact) {
        const c = contact || {};
        const hasPortfolio = Boolean(c.portfolioUrl);
        return {
            mode: 'vcard',
            ecLevel: 'M',
            printSizeCm: 3.5,
            includeFullName: Boolean(c.fullName),
            includeTitle: Boolean(c.jobTitle),
            includePortfolioUrl: hasPortfolio,
            includeCvUrl: false,
            includeSocialIndices: [],
            includeLocation: false,
            includeNote: false,
            includeEmail: false,
            includePhone: false
        };
    }

    /**
     * Tách Họ / Đệm / Tên theo chuẩn tên tiếng Việt và quốc tế cho trường N: trong RFC 2426.
     */
    function splitVietnameseName(fullName) {
        const cleaned = stripControlChars(fullName || '').replace(/\s+/g, ' ').trim();
        if (!cleaned) {
            return { family: '', given: '', middle: '' };
        }
        const parts = cleaned.split(' ');
        if (parts.length === 1) {
            return { family: '', given: parts[0], middle: '' };
        }
        if (parts.length === 2) {
            return { family: parts[0], given: parts[1], middle: '' };
        }
        return {
            family: parts[0],
            given: parts[parts.length - 1],
            middle: parts.slice(1, -1).join(' ')
        };
    }

    /**
     * Escape chuẩn RFC 2426 cho vCard 3.0, ngăn CR/LF injection và ký tự phân tách.
     */
    function escapeVCardValue(value) {
        if (value === null || value === undefined) return '';
        return stripControlChars(value)
            .replace(/\r\n|\r/g, '\n')
            .replace(/\\/g, '\\\\')
            .replace(/;/g, '\\;')
            .replace(/,/g, '\\,')
            .replace(/\n/g, '\\n');
    }

    function normalizePhoneForVCard(phone) {
        if (!phone) return '';
        const cleaned = stripControlChars(phone).trim();
        if (!cleaned) return '';
        const hasLeadingPlus = cleaned.startsWith('+');
        const digits = cleaned.replace(/[^\d]/g, '');
        if (!digits) return '';
        return hasLeadingPlus ? ('+' + digits) : digits;
    }

    function buildSharePayload(rawContact, rawSelection) {
        const contact = sanitizeContactSource(rawContact);
        const sel = Object.assign(createDefaultSelection(contact), rawSelection || {});
        const mode = sel.mode === 'url' ? 'url' : 'vcard';

        if (mode === 'url') {
            const targetUrl = sel.includeCvUrl && contact.cvUrl
                ? contact.cvUrl
                : (contact.portfolioUrl || contact.cvUrl || '');
            const label = (sel.includeCvUrl && contact.cvUrl) || (!contact.portfolioUrl && contact.cvUrl)
                ? 'Link CV trực tuyến'
                : 'Link Portfolio công khai';

            if (!targetUrl) {
                return {
                    valid: false,
                    errorMessage: 'Chưa có đường dẫn công khai hợp lệ. Hãy bật chia sẻ công khai trước hoặc dùng chế độ Danh thiếp (vCard).',
                    mode: 'url',
                    payloadText: '',
                    byteLength: 0,
                    includedFields: [],
                    hasPrivatePii: false,
                    privateFieldsIncluded: []
                };
            }

            return {
                valid: true,
                errorMessage: '',
                mode: 'url',
                payloadText: targetUrl,
                byteLength: utf8ByteLength(targetUrl),
                includedFields: [{ key: 'url', label: label, value: targetUrl, isPrivate: false }],
                hasPrivatePii: false,
                privateFieldsIncluded: []
            };
        }

        const lines = ['BEGIN:VCARD', 'VERSION:3.0'];
        const includedFields = [];
        const privateFieldsIncluded = [];

        if (sel.includeFullName && contact.fullName) {
            const nameParts = splitVietnameseName(contact.fullName);
            const nField = [
                escapeVCardValue(nameParts.family),
                escapeVCardValue(nameParts.given),
                escapeVCardValue(nameParts.middle),
                '',
                ''
            ].join(';');
            lines.push('N:' + nField);
            lines.push('FN:' + escapeVCardValue(contact.fullName));
            includedFields.push({ key: 'fullName', label: 'Họ và tên', value: contact.fullName, isPrivate: false });
        }

        if (sel.includeTitle && contact.jobTitle) {
            lines.push('TITLE:' + escapeVCardValue(contact.jobTitle));
            includedFields.push({ key: 'jobTitle', label: 'Chức danh', value: contact.jobTitle, isPrivate: false });
        }

        if (sel.includePortfolioUrl && contact.portfolioUrl) {
            lines.push('URL:' + escapeVCardValue(contact.portfolioUrl));
            includedFields.push({ key: 'portfolioUrl', label: 'Link Portfolio', value: contact.portfolioUrl, isPrivate: false });
        }

        if (sel.includeCvUrl && contact.cvUrl && contact.cvUrl !== contact.portfolioUrl) {
            lines.push('URL:' + escapeVCardValue(contact.cvUrl));
            includedFields.push({ key: 'cvUrl', label: 'Link CV trực tuyến', value: contact.cvUrl, isPrivate: false });
        }

        if (Array.isArray(sel.includeSocialIndices) && contact.socialLinks.length > 0) {
            const picked = new Set(sel.includeSocialIndices);
            for (let i = 0; i < contact.socialLinks.length; i++) {
                if (!picked.has(i)) continue;
                const s = contact.socialLinks[i];
                if (!s || !s.url) continue;
                lines.push('URL:' + escapeVCardValue(s.url));
                includedFields.push({ key: 'social_' + i, label: s.title, value: s.url, isPrivate: false });
            }
        }

        if (sel.includeLocation && contact.location) {
            lines.push('ADR;TYPE=WORK:;;;' + escapeVCardValue(contact.location) + ';;;');
            includedFields.push({ key: 'location', label: 'Khu vực làm việc', value: contact.location, isPrivate: false });
        }

        if (contact.canSharePrivateContact && sel.includeEmail && contact.email) {
            lines.push('EMAIL;TYPE=INTERNET:' + escapeVCardValue(contact.email));
            includedFields.push({ key: 'email', label: 'Email liên hệ (Riêng tư)', value: contact.email, isPrivate: true });
            privateFieldsIncluded.push('Email');
        }

        if (contact.canSharePrivateContact && sel.includePhone && contact.phone) {
            lines.push('TEL;TYPE=CELL:' + escapeVCardValue(contact.phone));
            includedFields.push({ key: 'phone', label: 'Số điện thoại (Riêng tư)', value: contact.phone, isPrivate: true });
            privateFieldsIncluded.push('Số điện thoại');
        }

        if (sel.includeNote && contact.summary) {
            lines.push('NOTE:' + escapeVCardValue(contact.summary));
            includedFields.push({ key: 'summary', label: 'Ghi chú giới thiệu', value: contact.summary, isPrivate: false });
        }

        if (includedFields.length === 0) {
            return {
                valid: false,
                errorMessage: 'Vui lòng chọn ít nhất một thông tin để tạo mã QR và bản xem trước.',
                mode: 'vcard',
                payloadText: '',
                byteLength: 0,
                includedFields: [],
                hasPrivatePii: false,
                privateFieldsIncluded: []
            };
        }

        lines.push('END:VCARD');
        const payloadText = lines.join('\r\n');

        return {
            valid: true,
            errorMessage: '',
            mode: 'vcard',
            payloadText: payloadText,
            byteLength: utf8ByteLength(payloadText),
            includedFields: includedFields,
            hasPrivatePii: privateFieldsIncluded.length > 0,
            privateFieldsIncluded: privateFieldsIncluded
        };
    }

    function resolveQrFactory() {
        if (typeof window.qrcode === 'function') return window.qrcode;
        if (typeof globalThis !== 'undefined' && typeof globalThis.qrcode === 'function') return globalThis.qrcode;
        return null;
    }

    function ensureUtf8StringToBytes(qrFactory) {
        if (!qrFactory) return;
        if (typeof TextEncoder !== 'undefined') {
            qrFactory.stringToBytes = function (str) {
                return Array.from(new TextEncoder().encode(String(str || '')));
            };
        } else if (qrFactory.stringToBytesFuncs && typeof qrFactory.stringToBytesFuncs['UTF-8'] === 'function') {
            qrFactory.stringToBytes = qrFactory.stringToBytesFuncs['UTF-8'];
        }
    }

    function evaluateScanability(version) {
        if (version <= 9) {
            return {
                level: 'optimal',
                label: 'Tối ưu — quét nhanh trên iOS/Android & in từ 2.5cm',
                minPrintCm: 2.5
            };
        }
        if (version <= 13) {
            return {
                level: 'good',
                label: 'Tốt — khuyến nghị in từ 3.5cm trở lên',
                minPrintCm: 3.5
            };
        }
        return {
            level: 'dense',
            label: 'Dữ liệu dày — nên bỏ bớt trường hoặc in từ 4.5cm',
            minPrintCm: 4.5
        };
    }

    function generateQrMatrix(payloadText, ecLevel) {
        if (!payloadText || typeof payloadText !== 'string') {
            throw new Error('Dữ liệu mã QR không được để trống.');
        }
        const qrFactory = resolveQrFactory();
        if (!qrFactory) {
            throw new Error('Thư viện qrcode-generator chưa được nạp.');
        }
        ensureUtf8StringToBytes(qrFactory);

        const normalizedEc = VALID_EC_LEVELS.has(ecLevel) ? ecLevel : 'M';
        const qr = qrFactory(0, normalizedEc);
        qr.addData(payloadText, 'Byte');
        qr.make();

        const moduleCount = qr.getModuleCount();
        const version = Math.max(1, Math.round((moduleCount - 17) / 4));

        return {
            moduleCount: moduleCount,
            version: version,
            ecLevel: normalizedEc,
            quietZone: DEFAULT_QUIET_ZONE,
            scanability: evaluateScanability(version),
            isDark: function (row, col) {
                return qr.isDark(row, col);
            }
        };
    }

    /**
     * Sinh SVG vector sắc nét nền #FFFFFF và nét #000000 kèm Quiet Zone tối thiểu 4 modules.
     */
    function renderQrSvg(matrix, options) {
        if (!matrix || !matrix.moduleCount) return '';
        const opts = options || {};
        const quietZone = typeof opts.quietZone === 'number' && opts.quietZone >= DEFAULT_QUIET_ZONE
            ? opts.quietZone
            : (matrix.quietZone || DEFAULT_QUIET_ZONE);
        const totalSize = matrix.moduleCount + quietZone * 2;
        const pathParts = [];

        for (let r = 0; r < matrix.moduleCount; r++) {
            for (let c = 0; c < matrix.moduleCount; c++) {
                if (matrix.isDark(r, c)) {
                    pathParts.push('M' + (c + quietZone) + ',' + (r + quietZone) + 'h1v1h-1z');
                }
            }
        }

        const ariaLabel = escapeHtmlAttr(opts.ariaLabel || 'Mã QR thông tin liên hệ SmartCV');
        const className = opts.className ? ' class="' + escapeHtmlAttr(opts.className) + '"' : '';

        return [
            '<svg xmlns="http://www.w3.org/2000/svg"',
            ' viewBox="0 0 ' + totalSize + ' ' + totalSize + '"',
            ' shape-rendering="crispEdges"',
            ' role="img"',
            ' aria-label="' + ariaLabel + '"',
            className + '>',
            '<rect width="100%" height="100%" fill="#FFFFFF"/>',
            '<path fill="#000000" d="' + pathParts.join('') + '"/>',
            '</svg>'
        ].join('');
    }

    /**
     * Vẽ mã QR ra Canvas kích thước pixel nguyên sắc nét để tải PNG chất lượng bản in (1024px).
     */
    function renderQrToCanvas(canvas, matrix, targetSizePx) {
        if (!canvas || !matrix || !matrix.moduleCount) return null;
        const quietZone = matrix.quietZone || DEFAULT_QUIET_ZONE;
        const totalModules = matrix.moduleCount + quietZone * 2;
        const requested = Number(targetSizePx) || 1024;
        const modulePx = Math.max(4, Math.floor(requested / totalModules));
        const finalSize = totalModules * modulePx;

        canvas.width = finalSize;
        canvas.height = finalSize;
        const ctx = canvas.getContext('2d');
        if (!ctx) return null;

        ctx.imageSmoothingEnabled = false;
        ctx.fillStyle = '#FFFFFF';
        ctx.fillRect(0, 0, finalSize, finalSize);

        ctx.fillStyle = '#000000';
        for (let r = 0; r < matrix.moduleCount; r++) {
            for (let c = 0; c < matrix.moduleCount; c++) {
                if (matrix.isDark(r, c)) {
                    ctx.fillRect(
                        (c + quietZone) * modulePx,
                        (r + quietZone) * modulePx,
                        modulePx,
                        modulePx
                    );
                }
            }
        }
        return { width: finalSize, height: finalSize, modulePx: modulePx };
    }

    function toAsciiSlug(raw, fallback) {
        if (!raw) return fallback;
        const ascii = String(raw)
            .replace(/đ/g, 'd')
            .replace(/Đ/g, 'D')
            .toLowerCase()
            .normalize('NFD')
            .replace(/[\u0300-\u036f]/g, '')
            .replace(/[^a-z0-9]+/g, '-')
            .replace(/^-+|-+$/g, '');
        return ascii || fallback;
    }

    function buildVCardFileName(fullName, slug) {
        const key = toAsciiSlug(slug || fullName, 'smartcv');
        return 'danh-thiep-' + key + '.vcf';
    }

    function buildImageFileName(fullName, slug, ext) {
        const key = toAsciiSlug(slug || fullName, 'smartcv');
        return 'smartcv-qr-' + key + '.' + ext;
    }

    function escapeHtml(str) {
        if (str === null || str === undefined) return '';
        return String(str)
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/"/g, '&quot;')
            .replace(/'/g, '&#39;');
    }

    function escapeHtmlAttr(str) {
        return escapeHtml(str);
    }

    /**
     * Sinh trang HTML bản in chuẩn nền trắng tuyệt đối, kích thước vật lý cm chính xác.
     */
    function buildPrintSheetHtml(matrix, contact, payloadResult, printSizeCm) {
        const sizeCm = VALID_PRINT_SIZES.has(Number(printSizeCm)) ? Number(printSizeCm) : 3.5;
        const svgMarkup = renderQrSvg(matrix, { ariaLabel: 'Mã QR bản in SmartCV' });
        const displayName = contact && contact.fullName ? contact.fullName : 'Ứng viên SmartCV';
        const displayTitle = contact && contact.jobTitle ? contact.jobTitle : '';
        const modeLabel = payloadResult && payloadResult.mode === 'url'
            ? 'Liên kết hồ sơ trực tuyến'
            : 'Danh thiếp điện tử vCard 3.0';

        const fieldRows = (payloadResult && Array.isArray(payloadResult.includedFields) ? payloadResult.includedFields : [])
            .map(function (f) {
                return '<li><strong>' + escapeHtml(f.label) + ':</strong> <span>' + escapeHtml(f.value) + '</span></li>';
            })
            .join('');

        return [
            '<!DOCTYPE html>',
            '<html lang="vi">',
            '<head>',
            '<meta charset="utf-8">',
            '<meta name="viewport" content="width=device-width, initial-scale=1.0">',
            '<title>In thẻ QR - ' + escapeHtml(displayName) + '</title>',
            '<style>',
            '  :root { color-scheme: light; }',
            '  * { box-sizing: border-box; }',
            '  @page { size: auto; margin: 12mm; }',
            '  body {',
            '    margin: 0;',
            '    padding: 24px;',
            '    background: #ffffff;',
            '    color: #0f172a;',
            '    font-family: Inter, "Segoe UI", system-ui, -apple-system, sans-serif;',
            '    -webkit-print-color-adjust: exact;',
            '    print-color-adjust: exact;',
            '  }',
            '  .print-wrap { max-width: 560px; margin: 0 auto; }',
            '  .cut-card {',
            '    border: 1.5px dashed #94a3b8;',
            '    border-radius: 12px;',
            '    padding: 20px;',
            '    background: #ffffff;',
            '    display: flex;',
            '    align-items: center;',
            '    gap: 20px;',
            '  }',
            '  .qr-box {',
            '    width: ' + sizeCm + 'cm;',
            '    height: ' + sizeCm + 'cm;',
            '    flex-shrink: 0;',
            '    background: #ffffff;',
            '    border: 1px solid #e2e8f0;',
            '    border-radius: 8px;',
            '    padding: 2px;',
            '    display: flex;',
            '    align-items: center;',
            '    justify-content: center;',
            '  }',
            '  .qr-box svg { width: 100%; height: 100%; display: block; }',
            '  .meta-col { min-width: 0; flex: 1; }',
            '  .eyebrow { font-size: 11px; font-weight: 700; text-transform: uppercase; letter-spacing: 0.04em; color: #2563eb; margin-bottom: 4px; }',
            '  .name { font-size: 18px; font-weight: 700; margin: 0 0 2px; color: #0f172a; }',
            '  .title { font-size: 13px; color: #475569; margin: 0 0 10px; }',
            '  .fields { margin: 0; padding-left: 16px; font-size: 11.5px; line-height: 1.5; color: #334155; word-break: break-word; }',
            '  .fields li { margin-bottom: 2px; }',
            '  .scan-tip { margin-top: 10px; font-size: 11px; color: #64748b; }',
            '  @media print {',
            '    body { padding: 0; }',
            '    .no-print-actions { display: none !important; }',
            '  }',
            '</style>',
            '</head>',
            '<body>',
            '  <div class="print-wrap">',
            '    <div class="cut-card">',
            '      <div class="qr-box">' + svgMarkup + '</div>',
            '      <div class="meta-col">',
            '        <div class="eyebrow">SmartCV · ' + escapeHtml(modeLabel) + '</div>',
            '        <h1 class="name">' + escapeHtml(displayName) + '</h1>',
            (displayTitle ? '        <p class="title">' + escapeHtml(displayTitle) + '</p>' : ''),
            '        <ul class="fields">' + fieldRows + '</ul>',
            '        <div class="scan-tip">Quét bằng Camera iPhone (iOS) / Android · Cỡ mã ' + sizeCm + ' × ' + sizeCm + ' cm · ECC ' + escapeHtml(matrix.ecLevel) + '</div>',
            '      </div>',
            '    </div>',
            '  </div>',
            '</body>',
            '</html>'
        ].join('\n');
    }

    // ==================== UI CONTROLLER (MODAL) ====================

    function getEl(id) {
        return document.getElementById(id);
    }

    function showFeedback(message, type) {
        const box = getEl('qrModalFeedback');
        if (!box) return;
        if (!message) {
            box.className = 'alert d-none small rounded-3 py-2 px-3 mb-3';
            box.textContent = '';
            return;
        }
        box.className = 'alert alert-' + (type || 'info') + ' small rounded-3 py-2 px-3 mb-3';
        box.textContent = message;
    }

    function renderFieldSelectionControls() {
        const contact = activeContact;
        const sel = activeSelection;
        if (!contact || !sel) return;

        const isUrlMode = sel.mode === 'url';

        const modeVcard = getEl('qrModeVcard');
        const modeUrl = getEl('qrModeUrl');
        if (modeVcard) modeVcard.checked = !isUrlMode;
        if (modeUrl) modeUrl.checked = isUrlMode;

        const vcardOptionsWrap = getEl('qrVcardFieldsWrap');
        const urlOptionsWrap = getEl('qrUrlTargetWrap');
        if (vcardOptionsWrap) vcardOptionsWrap.classList.toggle('d-none', isUrlMode);
        if (urlOptionsWrap) urlOptionsWrap.classList.toggle('d-none', !isUrlMode);

        // Chế độ URL: chọn giữa Portfolio và CV trực tuyến
        const urlTargetPortfolio = getEl('qrUrlTargetPortfolio');
        const urlTargetCv = getEl('qrUrlTargetCv');
        if (urlTargetPortfolio) {
            urlTargetPortfolio.disabled = !contact.portfolioUrl;
            urlTargetPortfolio.checked = !sel.includeCvUrl && Boolean(contact.portfolioUrl);
        }
        if (urlTargetCv) {
            urlTargetCv.disabled = !contact.cvUrl;
            urlTargetCv.checked = Boolean(sel.includeCvUrl || (!contact.portfolioUrl && contact.cvUrl));
        }

        // Các checkbox chế độ vCard
        const bindCheck = function (id, available, checked, previewText) {
            const input = getEl(id);
            const valueEl = getEl(id + 'Value');
            if (input) {
                input.disabled = !available;
                input.checked = Boolean(available && checked);
            }
            if (valueEl) {
                valueEl.textContent = available ? previewText : 'Chưa có dữ liệu';
            }
        };

        bindCheck('qrFieldFullName', Boolean(contact.fullName), sel.includeFullName, contact.fullName);
        bindCheck('qrFieldTitle', Boolean(contact.jobTitle), sel.includeTitle, contact.jobTitle);
        bindCheck('qrFieldPortfolioUrl', Boolean(contact.portfolioUrl), sel.includePortfolioUrl, contact.portfolioUrl || 'Cần bật chia sẻ công khai');
        bindCheck('qrFieldCvUrl', Boolean(contact.cvUrl), sel.includeCvUrl, contact.cvUrl || 'Cần bật chia sẻ công khai');
        bindCheck('qrFieldLocation', Boolean(contact.location), sel.includeLocation, contact.location);
        bindCheck('qrFieldNote', Boolean(contact.summary), sel.includeNote, contact.summary);

        // Email & SĐT: TẮT MẶC ĐỊNH và khóa hẳn nếu khách không có quyền xem PII
        const emailAvailable = Boolean(contact.canSharePrivateContact && contact.email);
        const phoneAvailable = Boolean(contact.canSharePrivateContact && contact.phone);
        bindCheck(
            'qrFieldEmail',
            emailAvailable,
            sel.includeEmail,
            contact.canSharePrivateContact ? (contact.email || 'Chưa cập nhật email') : 'Ẩn theo cài đặt bảo mật (Đăng nhập/Chủ sở hữu mới chia sẻ được)'
        );
        bindCheck(
            'qrFieldPhone',
            phoneAvailable,
            sel.includePhone,
            contact.canSharePrivateContact ? (contact.phone || 'Chưa cập nhật số điện thoại') : 'Ẩn theo cài đặt bảo mật (Đăng nhập/Chủ sở hữu mới chia sẻ được)'
        );

        // Danh sách mạng xã hội động
        const socialWrap = getEl('qrSocialFieldsList');
        if (socialWrap) {
            socialWrap.innerHTML = '';
            if (!contact.socialLinks.length) {
                socialWrap.innerHTML = '<div class="small scv-qr-muted">Chưa có liên kết mạng xã hội hợp lệ.</div>';
            } else {
                const picked = new Set(sel.includeSocialIndices || []);
                contact.socialLinks.forEach(function (link, idx) {
                    const row = document.createElement('div');
                    row.className = 'form-check scv-qr-check-row';

                    const cb = document.createElement('input');
                    cb.type = 'checkbox';
                    cb.className = 'form-check-input';
                    cb.id = 'qrFieldSocial_' + idx;
                    cb.checked = picked.has(idx);
                    cb.addEventListener('change', function () {
                        const set = new Set(activeSelection.includeSocialIndices || []);
                        if (cb.checked) set.add(idx);
                        else set.delete(idx);
                        activeSelection.includeSocialIndices = Array.from(set).sort(function (a, b) { return a - b; });
                        refreshQrAndPreview();
                    });

                    const lbl = document.createElement('label');
                    lbl.className = 'form-check-label d-flex flex-column';
                    lbl.setAttribute('for', cb.id);

                    const titleSpan = document.createElement('span');
                    titleSpan.className = 'fw-semibold small';
                    titleSpan.textContent = link.title;

                    const urlSpan = document.createElement('span');
                    urlSpan.className = 'scv-qr-field-sub text-truncate';
                    urlSpan.textContent = link.url;

                    lbl.appendChild(titleSpan);
                    lbl.appendChild(urlSpan);
                    row.appendChild(cb);
                    row.appendChild(lbl);
                    socialWrap.appendChild(row);
                });
            }
        }

        const eccSelect = getEl('qrEccLevelSelect');
        if (eccSelect) eccSelect.value = sel.ecLevel;

        const printSizeSelect = getEl('qrPrintSizeSelect');
        if (printSizeSelect) printSizeSelect.value = String(sel.printSizeCm);
    }

    function refreshQrAndPreview() {
        if (!activeContact || !activeSelection) return;

        activePayload = buildSharePayload(activeContact, activeSelection);

        const stageEl = getEl('qrSvgStage');
        const specBadgeEl = getEl('qrSpecBadge');
        const scanHintEl = getEl('qrScanabilityHint');
        const piiBadgeEl = getEl('qrPrivacyStatusBadge');
        const piiWarningEl = getEl('qrPiiWarningBox');
        const previewListEl = getEl('qrPreviewFieldsList');
        const rawCodeEl = getEl('qrRawPayloadCode');

        const btnPng = getEl('btnDownloadQrPng');
        const btnSvg = getEl('btnDownloadQrSvg');
        const btnPrint = getEl('btnPrintQrCard');
        const btnVcf = getEl('btnDownloadVCard');

        // Cập nhật cảnh báo PII
        if (piiWarningEl) {
            piiWarningEl.classList.toggle('d-none', !activePayload.hasPrivatePii);
        }
        if (piiBadgeEl) {
            if (activePayload.hasPrivatePii) {
                piiBadgeEl.className = 'scv-qr-pill scv-qr-pill-warn';
                piiBadgeEl.innerHTML = '<i class="bi bi-exclamation-triangle-fill"></i> Đang nhúng: ' + escapeHtml(activePayload.privateFieldsIncluded.join(' & '));
            } else {
                piiBadgeEl.className = 'scv-qr-pill scv-qr-pill-safe';
                piiBadgeEl.innerHTML = '<i class="bi bi-shield-check"></i> An toàn: Không chứa Email / SĐT riêng tư';
            }
        }

        // Cập nhật danh sách Xem trước dữ liệu
        if (previewListEl) {
            previewListEl.innerHTML = '';
            if (!activePayload.includedFields.length) {
                previewListEl.innerHTML = '<div class="small scv-qr-muted py-2">Chưa có trường dữ liệu nào được chọn.</div>';
            } else {
                activePayload.includedFields.forEach(function (item) {
                    const row = document.createElement('div');
                    row.className = 'scv-qr-preview-row';

                    const label = document.createElement('span');
                    label.className = 'scv-qr-preview-key' + (item.isPrivate ? ' is-private' : '');
                    label.textContent = item.label;

                    const val = document.createElement('span');
                    val.className = 'scv-qr-preview-val';
                    val.textContent = item.value;

                    row.appendChild(label);
                    row.appendChild(val);
                    previewListEl.appendChild(row);
                });
            }
        }

        if (rawCodeEl) {
            rawCodeEl.textContent = activePayload.payloadText || '(Trống)';
        }

        if (!activePayload.valid) {
            activeMatrix = null;
            if (stageEl) {
                stageEl.innerHTML = '<div class="text-center p-3 small text-secondary">' + escapeHtml(activePayload.errorMessage) + '</div>';
            }
            if (specBadgeEl) specBadgeEl.textContent = 'Chưa có mã QR';
            if (scanHintEl) scanHintEl.textContent = activePayload.errorMessage;
            [btnPng, btnSvg, btnPrint, btnVcf].forEach(function (btn) {
                if (btn) btn.disabled = true;
            });
            return;
        }

        try {
            activeMatrix = generateQrMatrix(activePayload.payloadText, activeSelection.ecLevel);
            if (stageEl) {
                stageEl.innerHTML = renderQrSvg(activeMatrix, {
                    ariaLabel: 'Mã QR xem trước cho ' + (activeContact.fullName || 'SmartCV')
                });
            }
            if (specBadgeEl) {
                specBadgeEl.textContent = 'QR v' + activeMatrix.version + ' · ECC ' + activeMatrix.ecLevel + ' · ' + activePayload.byteLength + ' bytes';
            }
            if (scanHintEl) {
                scanHintEl.textContent = activeMatrix.scanability.label;
                scanHintEl.className = 'small ' + (activeMatrix.scanability.level === 'dense' ? 'text-warning-emphasis fw-semibold' : 'scv-qr-muted');
            }

            if (btnPng) btnPng.disabled = false;
            if (btnSvg) btnSvg.disabled = false;
            if (btnPrint) btnPrint.disabled = false;
            if (btnVcf) btnVcf.disabled = activePayload.mode !== 'vcard';
        } catch (err) {
            activeMatrix = null;
            if (stageEl) {
                stageEl.innerHTML = '<div class="text-center p-3 small text-danger">Dữ liệu vượt quá dung lượng mã QR ở mức sửa lỗi này. Hãy bỏ bớt trường hoặc giảm mức ECC.</div>';
            }
            if (specBadgeEl) specBadgeEl.textContent = 'Quá tải dung lượng';
            [btnPng, btnSvg, btnPrint, btnVcf].forEach(function (btn) {
                if (btn) btn.disabled = true;
            });
        }
    }

    function triggerDownloadBlob(blob, fileName) {
        const url = URL.createObjectURL(blob);
        const link = document.createElement('a');
        link.href = url;
        link.download = fileName;
        document.body.appendChild(link);
        link.click();
        document.body.removeChild(link);
        setTimeout(function () {
            URL.revokeObjectURL(url);
        }, 1500);
    }

    function handleDownloadPng() {
        if (!activeMatrix || !activePayload || !activePayload.valid) return;
        const canvas = document.createElement('canvas');
        renderQrToCanvas(canvas, activeMatrix, 1024);
        canvas.toBlob(function (blob) {
            if (!blob) return;
            triggerDownloadBlob(blob, buildImageFileName(activeContact.fullName, activeContact.slug, 'png'));
            showFeedback('Đã tải ảnh QR PNG (1024px) chứa ' + activePayload.includedFields.length + ' trường đã chọn.', 'success');
        }, 'image/png');
    }

    function handleDownloadSvg() {
        if (!activeMatrix || !activePayload || !activePayload.valid) return;
        const svgText = renderQrSvg(activeMatrix, { ariaLabel: 'SmartCV QR Code' });
        const blob = new Blob([svgText], { type: 'image/svg+xml;charset=utf-8' });
        triggerDownloadBlob(blob, buildImageFileName(activeContact.fullName, activeContact.slug, 'svg'));
        showFeedback('Đã tải tệp vector SVG sắc nét cho bản in.', 'success');
    }

    function handleDownloadVCard() {
        if (!activePayload || !activePayload.valid || activePayload.mode !== 'vcard') return;
        const blob = new Blob([activePayload.payloadText], { type: 'text/vcard;charset=utf-8' });
        const fileName = buildVCardFileName(activeContact.fullName, activeContact.slug);
        triggerDownloadBlob(blob, fileName);
        const privacyNote = activePayload.hasPrivatePii
            ? ' (có kèm thông tin riêng tư bạn đã chọn).'
            : ' (không kèm Email/SĐT riêng tư).';
        showFeedback('Đã tải danh bạ ' + fileName + ' gồm ' + activePayload.includedFields.length + ' trường' + privacyNote, 'success');
    }

    function handlePrintCard() {
        if (!activeMatrix || !activePayload || !activePayload.valid) return;
        const html = buildPrintSheetHtml(activeMatrix, activeContact, activePayload, activeSelection.printSizeCm);

        // Thử mở cửa sổ in sạch; nếu popup bị chặn thì dùng iframe ẩn in trực tiếp
        const printWin = window.open('', '_blank', 'width=760,height=640');
        if (printWin) {
            printWin.document.open();
            printWin.document.write(html);
            printWin.document.close();
            printWin.focus();
            setTimeout(function () {
                try {
                    printWin.print();
                } catch (e) { /* noop */ }
            }, 250);
            return;
        }

        const iframe = document.createElement('iframe');
        iframe.style.position = 'fixed';
        iframe.style.right = '0';
        iframe.style.bottom = '0';
        iframe.style.width = '0';
        iframe.style.height = '0';
        iframe.style.border = '0';
        document.body.appendChild(iframe);
        const doc = iframe.contentWindow && iframe.contentWindow.document;
        if (doc) {
            doc.open();
            doc.write(html);
            doc.close();
            setTimeout(function () {
                try {
                    iframe.contentWindow.focus();
                    iframe.contentWindow.print();
                } finally {
                    setTimeout(function () {
                        if (iframe.parentNode) iframe.parentNode.removeChild(iframe);
                    }, 1000);
                }
            }, 250);
        }
    }

    function bindModalEvents() {
        if (modalEventsBound) return;
        const modal = getEl('smartCvQrModal');
        if (!modal) return;
        modalEventsBound = true;

        const bindToggle = function (id, key) {
            const el = getEl(id);
            if (!el) return;
            el.addEventListener('change', function () {
                if (!activeSelection) return;
                activeSelection[key] = Boolean(el.checked);
                refreshQrAndPreview();
            });
        };

        bindToggle('qrFieldFullName', 'includeFullName');
        bindToggle('qrFieldTitle', 'includeTitle');
        bindToggle('qrFieldPortfolioUrl', 'includePortfolioUrl');
        bindToggle('qrFieldCvUrl', 'includeCvUrl');
        bindToggle('qrFieldLocation', 'includeLocation');
        bindToggle('qrFieldNote', 'includeNote');
        bindToggle('qrFieldEmail', 'includeEmail');
        bindToggle('qrFieldPhone', 'includePhone');

        const modeVcard = getEl('qrModeVcard');
        const modeUrl = getEl('qrModeUrl');
        if (modeVcard) {
            modeVcard.addEventListener('change', function () {
                if (!activeSelection || !modeVcard.checked) return;
                activeSelection.mode = 'vcard';
                renderFieldSelectionControls();
                refreshQrAndPreview();
            });
        }
        if (modeUrl) {
            modeUrl.addEventListener('change', function () {
                if (!activeSelection || !modeUrl.checked) return;
                activeSelection.mode = 'url';
                renderFieldSelectionControls();
                refreshQrAndPreview();
            });
        }

        const urlTargetPortfolio = getEl('qrUrlTargetPortfolio');
        const urlTargetCv = getEl('qrUrlTargetCv');
        if (urlTargetPortfolio) {
            urlTargetPortfolio.addEventListener('change', function () {
                if (!activeSelection || !urlTargetPortfolio.checked) return;
                activeSelection.includeCvUrl = false;
                refreshQrAndPreview();
            });
        }
        if (urlTargetCv) {
            urlTargetCv.addEventListener('change', function () {
                if (!activeSelection || !urlTargetCv.checked) return;
                activeSelection.includeCvUrl = true;
                refreshQrAndPreview();
            });
        }

        const eccSelect = getEl('qrEccLevelSelect');
        if (eccSelect) {
            eccSelect.addEventListener('change', function () {
                if (!activeSelection) return;
                activeSelection.ecLevel = VALID_EC_LEVELS.has(eccSelect.value) ? eccSelect.value : 'M';
                refreshQrAndPreview();
            });
        }

        const printSizeSelect = getEl('qrPrintSizeSelect');
        if (printSizeSelect) {
            printSizeSelect.addEventListener('change', function () {
                if (!activeSelection) return;
                const val = Number(printSizeSelect.value);
                activeSelection.printSizeCm = VALID_PRINT_SIZES.has(val) ? val : 3.5;
                refreshQrAndPreview();
            });
        }

        const btnResetPrivacy = getEl('btnQrResetPrivacy');
        if (btnResetPrivacy) {
            btnResetPrivacy.addEventListener('click', function () {
                if (!activeContact) return;
                activeSelection = createDefaultSelection(activeContact);
                renderFieldSelectionControls();
                refreshQrAndPreview();
                showFeedback('Đã khôi phục cấu hình riêng tư mặc định (ẩn Email & SĐT).', 'info');
            });
        }

        const btnPng = getEl('btnDownloadQrPng');
        const btnSvg = getEl('btnDownloadQrSvg');
        const btnPrint = getEl('btnPrintQrCard');
        const btnVcf = getEl('btnDownloadVCard');
        if (btnPng) btnPng.addEventListener('click', handleDownloadPng);
        if (btnSvg) btnSvg.addEventListener('click', handleDownloadSvg);
        if (btnPrint) btnPrint.addEventListener('click', handlePrintCard);
        if (btnVcf) btnVcf.addEventListener('click', handleDownloadVCard);

        modal.addEventListener('hidden.bs.modal', function () {
            const cb = activeOptions && activeOptions.onClose;
            activeOptions = {};
            if (typeof cb === 'function') {
                cb();
            }
        });
    }

    function open(rawContactSource, options) {
        const modal = getEl('smartCvQrModal');
        if (!modal) return;
        if (document.body && modal.parentElement !== document.body) {
            document.body.appendChild(modal);
        }

        bindModalEvents();
        activeOptions = options || {};
        activeContact = sanitizeContactSource(rawContactSource);
        activeSelection = createDefaultSelection(activeContact);

        const subtitleEl = getEl('qrModalSubtitle');
        if (subtitleEl) {
            subtitleEl.textContent = activeContact.fullName
                ? (activeContact.fullName + (activeContact.jobTitle ? ' — ' + activeContact.jobTitle : ''))
                : 'Chọn thông tin muốn nhúng vào mã QR';
        }

        showFeedback('', 'info');
        renderFieldSelectionControls();
        refreshQrAndPreview();

        if (window.bootstrap && window.bootstrap.Modal) {
            window.bootstrap.Modal.getOrCreateInstance(modal).show();
        }
    }

    window.SmartCvQrContact = {
        sanitizeContactSource: sanitizeContactSource,
        createDefaultSelection: createDefaultSelection,
        splitVietnameseName: splitVietnameseName,
        escapeVCardValue: escapeVCardValue,
        normalizePhoneForVCard: normalizePhoneForVCard,
        buildSharePayload: buildSharePayload,
        generateQrMatrix: generateQrMatrix,
        renderQrSvg: renderQrSvg,
        renderQrToCanvas: renderQrToCanvas,
        buildVCardFileName: buildVCardFileName,
        buildPrintSheetHtml: buildPrintSheetHtml,
        open: open
    };
})(window, document);
