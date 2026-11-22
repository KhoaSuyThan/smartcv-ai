/**
 * SmartCV Canvas Studio - Module: canvas-layout-linter.js (Phase 2)
 * Chức năng: Bộ kiểm định tự động chất lượng hình học & tính toàn vẹn dữ liệu mẫu CV (Layout Linter).
 * Phát hiện:
 * 1. Tràn lề giấy chuẩn A4 (794 x 1123 px) hoặc kích thước không hợp lệ.
 * 2. Chồng đè văn bản ngoài ý muốn (Text-on-Text Bounding Box Collision).
 * 3. Biến màu/font chủ đề ($theme.*) chưa được giải mã hoặc sai tên khóa.
 * 4. Đường dẫn Data Binding không hợp lệ.
 * 5. Cỡ chữ quá nhỏ gây khó đọc khi xuất PDF/ATS (< 8px).
 */

(function (root, factory) {
  if (typeof module === 'object' && module.exports) {
    module.exports = factory();
  } else {
    root.CanvasLayoutLinter = factory();
  }
})(typeof self !== 'undefined' ? self : this, function () {
  'use strict';

  const A4_WIDTH = 794;
  const A4_HEIGHT = 1123;
  const BOUNDS_TOLERANCE_PX = 1.5;
  const OVERLAP_TOLERANCE_PX = 4;

  const VALID_THEME_KEYS = new Set([
    'primaryColor',
    'headingColor',
    'textColor',
    'mutedColor',
    'accentBgColor',
    'accentBorderColor',
    'sidebarBgColor',
    'bannerBgColor',
    'borderColor',
    'backgroundColor',
    'headingFont',
    'bodyFont'
  ]);

  function isFiniteNum(v) {
    return typeof v === 'number' && Number.isFinite(v);
  }

  function computeOverlapArea(a, b) {
    const overlapX = Math.min(a.x + a.width, b.x + b.width) - Math.max(a.x, b.x);
    const overlapY = Math.min(a.y + a.height, b.y + b.height) - Math.max(a.y, b.y);
    if (overlapX <= OVERLAP_TOLERANCE_PX || overlapY <= OVERLAP_TOLERANCE_PX) {
      return null;
    }
    return {
      overlapX: Math.round(overlapX * 10) / 10,
      overlapY: Math.round(overlapY * 10) / 10
    };
  }

  /**
   * Kiểm định một tài liệu Runtime / Compiled Scene Graph (chứa mảng pages)
   */
  function lintDocument(documentData, options) {
    options = options || {};
    const allowThemeTokens = !!options.allowThemeTokens;
    const errors = [];
    const warnings = [];

    if (!documentData || !Array.isArray(documentData.pages) || documentData.pages.length === 0) {
      errors.push({
        code: 'EMPTY_DOCUMENT',
        message: 'Tài liệu không có trang A4 nào để kiểm định.'
      });
      return { valid: false, errors, warnings, stats: { pageCount: 0, elementCount: 0 } };
    }

    let totalElements = 0;
    const globalIds = new Set();

    documentData.pages.forEach((page, pIdx) => {
      const pageLabel = `Trang ${page.pageIndex || page.pageNumber || (pIdx + 1)}`;
      const elements = Array.isArray(page.elements) ? page.elements : [];
      const visibleTextElements = [];

      elements.forEach(el => {
        totalElements++;
        const elId = el.id || `(không tên #${totalElements})`;

        if (el.id) {
          if (globalIds.has(el.id)) {
            errors.push({
              code: 'DUPLICATE_ELEMENT_ID',
              page: pageLabel,
              elementId: el.id,
              message: `${pageLabel}: Trùng lặp mã phần tử '${el.id}'.`
            });
          }
          globalIds.add(el.id);
        }

        // 1. Kiểm tra tọa độ và biên khổ giấy A4
        if (!isFiniteNum(el.x) || !isFiniteNum(el.y) || !isFiniteNum(el.width) || !isFiniteNum(el.height)) {
          errors.push({
            code: 'INVALID_GEOMETRY',
            page: pageLabel,
            elementId: elId,
            message: `${pageLabel} [${elId}]: Tọa độ hoặc kích thước không phải số thực hữu hạn.`
          });
          return;
        }

        if (el.width <= 0 || el.height <= 0) {
          errors.push({
            code: 'NON_POSITIVE_SIZE',
            page: pageLabel,
            elementId: elId,
            message: `${pageLabel} [${elId}]: Chiều rộng/cao phải lớn hơn 0 (${el.width}x${el.height}).`
          });
        }

        if (!el.isHidden) {
          const outLeft = el.x < -BOUNDS_TOLERANCE_PX;
          const outTop = el.y < -BOUNDS_TOLERANCE_PX;
          const outRight = (el.x + el.width) > (A4_WIDTH + BOUNDS_TOLERANCE_PX);
          const outBottom = (el.y + el.height) > (A4_HEIGHT + BOUNDS_TOLERANCE_PX);

          if (outLeft || outTop || outRight || outBottom) {
            errors.push({
              code: 'OUT_OF_BOUNDS',
              page: pageLabel,
              elementId: elId,
              message: `${pageLabel} [${elId}]: Phần tử tràn khỏi khổ giấy A4 (x=${el.x}, y=${el.y}, w=${el.width}, h=${el.height}).`
            });
          }
        }

        // 2. Kiểm tra Theme Tokens
        const styleProps = ['color', 'fill', 'stroke', 'backgroundColor', 'fontFamily'];
        styleProps.forEach(prop => {
          const val = el[prop] !== undefined ? el[prop] : el.style?.[prop];
          if (typeof val === 'string' && val.startsWith('$theme.')) {
            const tokenKey = val.substring(7);
            if (!VALID_THEME_KEYS.has(tokenKey)) {
              errors.push({
                code: 'UNKNOWN_THEME_TOKEN',
                page: pageLabel,
                elementId: elId,
                message: `${pageLabel} [${elId}]: Khóa chủ đề '${val}' không tồn tại trong chuẩn $theme.`
              });
            } else if (!allowThemeTokens) {
              errors.push({
                code: 'UNRESOLVED_THEME_TOKEN',
                page: pageLabel,
                elementId: elId,
                message: `${pageLabel} [${elId}]: Biến '${val}' chưa được biên dịch sang giá trị màu/font thực tế.`
              });
            }
          }
        });

        // 3. Kiểm tra Data Binding Path
        if (el.binding && el.binding.target) {
          const target = String(el.binding.target).trim();
          const validPrefix = target.startsWith('general.') || target.startsWith('sections.') || target.startsWith('sections[');
          if (!validPrefix || target.endsWith('.')) {
            errors.push({
              code: 'INVALID_BINDING_PATH',
              page: pageLabel,
              elementId: elId,
              message: `${pageLabel} [${elId}]: Đường dẫn binding '${target}' không đúng chuẩn canonical.`
            });
          }
        }

        // 4. Kiểm tra cỡ chữ tối thiểu & thu thập phần tử chữ hiển thị để xét va chạm
        if (el.type === 'text' && !el.isHidden) {
          const fs = el.fontSize || el.style?.fontSize || 12;
          if (fs < 8) {
            warnings.push({
              code: 'FONT_TOO_SMALL',
              page: pageLabel,
              elementId: elId,
              message: `${pageLabel} [${elId}]: Cỡ chữ ${fs}px quá nhỏ (< 8px), có thể gây khó đọc khi in A4.`
            });
          }
          visibleTextElements.push(el);
        }
      });

      // 5. Kiểm tra chồng đè giữa các phần tử văn bản trên cùng một trang
      for (let i = 0; i < visibleTextElements.length; i++) {
        for (let j = i + 1; j < visibleTextElements.length; j++) {
          const a = visibleTextElements[i];
          const b = visibleTextElements[j];
          const overlap = computeOverlapArea(a, b);
          if (overlap) {
            errors.push({
              code: 'TEXT_OVERLAP',
              page: pageLabel,
              elementId: `${a.id} <-> ${b.id}`,
              message: `${pageLabel}: Hai khung chữ '${a.id}' và '${b.id}' bị đè lên nhau (${overlap.overlapX}x${overlap.overlapY} px).`
            });
          }
        }
      }
    });

    return {
      valid: errors.length === 0,
      errors: errors,
      warnings: warnings,
      stats: {
        pageCount: documentData.pages.length,
        elementCount: totalElements
      }
    };
  }

  return {
    A4_WIDTH: A4_WIDTH,
    A4_HEIGHT: A4_HEIGHT,
    lintDocument: lintDocument
  };
});
