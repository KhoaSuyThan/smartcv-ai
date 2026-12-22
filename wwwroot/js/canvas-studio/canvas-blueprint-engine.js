/**
 * SmartCV Canvas Studio - Module: canvas-blueprint-engine.js (Phase 2)
 * Chức năng:
 * 1. Trình biên dịch Declarative JSON Blueprint (staticElements + flows repeaters + pages) sang Scene Graph A4 (794x1123px).
 * 2. Hệ thống Theme Tokens ($theme.*) cho phép đổi bảng màu chủ đề và cặp Font toàn cục chỉ với 1 cú nhấp chuột.
 * 3. Đồng bộ danh mục mẫu từ API /api/canvas-studio/templates (bảng SQL CanvasTemplates) kèm bộ mẫu JSON nội bộ dự phòng.
 * 4. Hỗ trợ đóng gói ngược bố cục Canvas sang JSON Blueprint chuẩn cho Admin Authoring.
 */

(function (root, factory) {
  if (typeof module === 'object' && module.exports) {
    module.exports = factory();
  } else {
    root.CanvasTemplatesRegistry = factory();
  }
})(typeof self !== 'undefined' ? self : this, function () {
  'use strict';

  const A4_WIDTH = 794;
  const A4_HEIGHT = 1123;

  const DEFAULT_THEME = {
    primaryColor: '#2563eb',
    headingColor: '#0f172a',
    textColor: '#334155',
    mutedColor: '#64748b',
    accentBgColor: '#eff6ff',
    sidebarBgColor: '#f8fafc',
    bannerBgColor: '#1e293b',
    borderColor: '#e2e8f0',
    backgroundColor: '#ffffff',
    headingFont: 'Inter, sans-serif',
    bodyFont: 'Inter, sans-serif'
  };

  // =========================================================================
  // 1. HỆ THỐNG MÀU CHỦ ĐỀ & GIẢI MÃ THEME TOKENS ($theme.*)
  // =========================================================================
  function parseHexToRgb(hex) {
    if (!hex || typeof hex !== 'string') return null;
    let clean = hex.trim().replace(/^#/, '');
    if (clean.length === 3) {
      clean = clean.split('').map(c => c + c).join('');
    }
    if (!/^[0-9a-fA-F]{6}$/.test(clean)) return null;
    return {
      r: parseInt(clean.substring(0, 2), 16),
      g: parseInt(clean.substring(2, 4), 16),
      b: parseInt(clean.substring(4, 6), 16)
    };
  }

  function mixWithWhite(hex, whiteRatio) {
    const rgb = parseHexToRgb(hex);
    if (!rgb) return '#eff6ff';
    const clamp = (v) => Math.max(0, Math.min(255, Math.round(v)));
    const r = clamp(rgb.r * (1 - whiteRatio) + 255 * whiteRatio);
    const g = clamp(rgb.g * (1 - whiteRatio) + 255 * whiteRatio);
    const b = clamp(rgb.b * (1 - whiteRatio) + 255 * whiteRatio);
    const toHex = (n) => n.toString(16).padStart(2, '0');
    return `#${toHex(r)}${toHex(g)}${toHex(b)}`;
  }

  /**
   * Từ 1 màu chủ đạo (primaryColor), tự động suy diễn màu nền nhạt (accentBgColor) và viền hài hòa
   */
  function deriveThemePalette(primaryColor, currentTheme) {
    const base = Object.assign({}, DEFAULT_THEME, currentTheme || {});
    if (primaryColor && typeof primaryColor === 'string') {
      base.primaryColor = primaryColor;
      base.accentBgColor = mixWithWhite(primaryColor, 0.91);
      base.accentBorderColor = mixWithWhite(primaryColor, 0.72);
    }
    return base;
  }

  function normalizeTheme(theme) {
    const merged = Object.assign({}, DEFAULT_THEME, theme || {});
    if (!merged.accentBorderColor) {
      merged.accentBorderColor = mixWithWhite(merged.primaryColor, 0.72);
    }
    return merged;
  }

  function resolveTokenValue(val, themeObj) {
    if (typeof val !== 'string' || !val.startsWith('$theme.')) return val;
    const key = val.substring(7);
    const resolved = themeObj[key];
    return resolved !== undefined ? resolved : val;
  }

  function resolveElementTokens(rawEl, themeObj) {
    const el = JSON.parse(JSON.stringify(rawEl));
    const tokenFields = ['color', 'fill', 'stroke', 'backgroundColor', 'fontFamily'];
    tokenFields.forEach(field => {
      if (typeof el[field] === 'string' && el[field].startsWith('$theme.')) {
        const tokenName = el[field].substring(7);
        // Tự động gắn role nếu chưa khai báo tường minh
        if (field === 'color' && !el.themeRole) {
          if (tokenName === 'primaryColor') el.themeRole = 'primary';
          else if (tokenName === 'headingColor') el.themeRole = 'heading';
          else if (tokenName === 'mutedColor') el.themeRole = 'muted';
          else if (tokenName === 'textColor') el.themeRole = 'body';
        } else if (field === 'fill' && !el.fillRole) {
          if (tokenName === 'primaryColor') el.fillRole = 'primary';
          else if (tokenName === 'accentBgColor') el.fillRole = 'accentBg';
          else if (tokenName === 'sidebarBgColor') el.fillRole = 'sidebarBg';
          else if (tokenName === 'bannerBgColor') el.fillRole = 'bannerBg';
        } else if (field === 'stroke' && !el.strokeRole) {
          if (tokenName === 'primaryColor') el.strokeRole = 'primary';
          else if (tokenName === 'borderColor') el.strokeRole = 'border';
        } else if (field === 'fontFamily' && !el.fontRole) {
          el.fontRole = tokenName === 'headingFont' ? 'heading' : 'body';
        }
        el[field] = resolveTokenValue(el[field], themeObj);
      }
    });

    if (el.style && typeof el.style === 'object') {
      tokenFields.forEach(field => {
        if (typeof el.style[field] === 'string' && el.style[field].startsWith('$theme.')) {
          el.style[field] = resolveTokenValue(el.style[field], themeObj);
        }
      });
    }
    return el;
  }

  /**
   * Áp dụng bảng màu hoặc cặp Font mới lên toàn bộ tài liệu đang mở (1-click Global Theme Update)
   */
  function applyDocumentTheme(documentData, currentTheme, partialUpdate) {
    if (!documentData || !Array.isArray(documentData.pages)) return normalizeTheme(currentTheme);

    const prevTheme = normalizeTheme(currentTheme);
    let nextTheme = Object.assign({}, prevTheme, partialUpdate || {});
    if (partialUpdate && partialUpdate.primaryColor) {
      nextTheme = Object.assign(nextTheme, deriveThemePalette(partialUpdate.primaryColor, nextTheme));
    }
    nextTheme = normalizeTheme(nextTheme);

    const oldPrimaryLower = (prevTheme.primaryColor || '').toLowerCase();

    documentData.pages.forEach(page => {
      if (partialUpdate && partialUpdate.backgroundColor) {
        page.background = nextTheme.backgroundColor;
      }

      (page.elements || []).forEach(el => {
        // 1. Cập nhật Màu chữ theo themeRole (hoặc fallback khớp màu chủ đạo cũ cho CV di chuyển từ bản cũ)
        if (partialUpdate && partialUpdate.primaryColor) {
          if (el.themeRole === 'primary' || (!el.themeRole && typeof el.color === 'string' && el.color.toLowerCase() === oldPrimaryLower)) {
            el.themeRole = 'primary';
            el.color = nextTheme.primaryColor;
          }
          if (el.fillRole === 'primary' || (!el.fillRole && typeof el.fill === 'string' && el.fill.toLowerCase() === oldPrimaryLower)) {
            el.fillRole = 'primary';
            el.fill = nextTheme.primaryColor;
          } else if (el.fillRole === 'accentBg') {
            el.fill = nextTheme.accentBgColor;
          }

          if (el.strokeRole === 'primary' || (!el.strokeRole && typeof el.stroke === 'string' && el.stroke.toLowerCase() === oldPrimaryLower)) {
            el.strokeRole = 'primary';
            el.stroke = nextTheme.primaryColor;
          } else if (el.strokeRole === 'accentBorder') {
            el.stroke = nextTheme.accentBorderColor;
          }
        }

        if (partialUpdate && partialUpdate.headingColor && el.themeRole === 'heading') {
          el.color = nextTheme.headingColor;
        }
        if (partialUpdate && partialUpdate.textColor && el.themeRole === 'body') {
          el.color = nextTheme.textColor;
        }

        // 2. Cập nhật Font chữ theo fontRole
        if (el.type === 'text') {
          if (partialUpdate && partialUpdate.headingFont && (el.fontRole === 'heading' || el.fontWeight === 'bold' || (el.fontSize && el.fontSize >= 13))) {
            el.fontFamily = nextTheme.headingFont;
          }
          if (partialUpdate && partialUpdate.bodyFont && (el.fontRole === 'body' || (!el.fontRole && (!el.fontSize || el.fontSize < 13)))) {
            el.fontFamily = nextTheme.bodyFont;
          }
        }
      });
    });

    return nextTheme;
  }

  // =========================================================================
  // 2. CHUẨN HÓA DỮ LIỆU SECTIONS & TRÌNH BIÊN DỊCH DECLARATIVE BLUEPRINT
  // =========================================================================
  function normalizeSectionsList(sections) {
    if (Array.isArray(sections)) return sections;
    if (sections && typeof sections === 'object') {
      return Object.keys(sections).map(key => {
        const val = sections[key] || {};
        return {
          id: key.toLowerCase(),
          type: (val.type || key).toLowerCase(),
          title: val.title || key,
          isVisible: val.isVisible !== false,
          items: Array.isArray(val.items) ? val.items : []
        };
      });
    }
    return [];
  }

  function getSectionRecord(sectionsList, secKey) {
    const cleanKey = (secKey || '').toLowerCase();
    return sectionsList.find(s => s && (
      (s.id && s.id.toLowerCase() === cleanKey) ||
      (s.type && s.type.toLowerCase() === cleanKey)
    )) || null;
  }

  function getSectionItems(sections, secKey) {
    const list = normalizeSectionsList(sections);
    const sec = getSectionRecord(list, secKey);
    if (!sec || sec.isVisible === false || !Array.isArray(sec.items)) return [];
    return sec.items;
  }

  function interpolateTemplateTokens(str, itemIdx, pageNum) {
    if (typeof str !== 'string') return str;
    return str
      .replace(/\{i\}/g, String(itemIdx))
      .replace(/\{p\}/g, String(pageNum));
  }

  function instantiateElementSpec(spec, baseCoords, itemIdx, pageNum, groupId, themeObj) {
    const cloned = JSON.parse(JSON.stringify(spec));
    cloned.id = interpolateTemplateTokens(cloned.id || `el-${pageNum}-${itemIdx}`, itemIdx, pageNum);

    if (cloned.xOffset !== undefined) {
      cloned.x = (baseCoords.x || 0) + cloned.xOffset;
      delete cloned.xOffset;
    }
    if (cloned.yOffset !== undefined) {
      cloned.y = (baseCoords.y || 0) + cloned.yOffset;
      delete cloned.yOffset;
    }

    if (groupId && !cloned.groupId) {
      cloned.groupId = groupId;
    }
    if (cloned.autoFlow === undefined) {
      cloned.autoFlow = !cloned.isLocked;
    }

    if (cloned.binding && cloned.binding.target) {
      cloned.binding.target = interpolateTemplateTokens(cloned.binding.target, itemIdx, pageNum);
    }

    return resolveElementTokens(cloned, themeObj);
  }

  function formatCleanItLink(raw) {
    return String(raw || '').trim().replace(/^https?:\/\/(www\.)?/i, '').replace(/\/+$/, '');
  }

  /**
   * Tự động chèn các dòng Liên kết IT (GitHub, Portfolio, LinkedIn) vào đúng khối Liên hệ Trang 1
   * cho cả 20 mẫu CV (nhận diện bố cục Ngang 6 mẫu & Dọc 14 mẫu), tự ẩn trường bỏ trống và tự dời
   * phần tử/flow bên dưới để chống chồng chữ 100%.
   */
  function injectItContactLinksOnPage1(page1, bp, general, themeObj) {
    const emptyShift = () => 0;
    if (!page1 || !Array.isArray(page1.elements)) return emptyShift;

    const alreadyHasIt = page1.elements.some(e =>
      e.type === 'text' && ['general.github', 'general.portfolio', 'general.linkedin'].includes(e.binding?.target)
    );
    if (alreadyHasIt) return emptyShift;

    const contactTargets = ['general.phone', 'general.email', 'general.address'];
    const contactEls = page1.elements.filter(e => e.type === 'text' && contactTargets.includes(e.binding?.target));
    if (contactEls.length === 0) return emptyShift;

    const g = general || {};
    const gh = formatCleanItLink(g.github);
    const pf = formatCleanItLink(g.portfolio);
    const li = formatCleanItLink(g.linkedin);

    const linksToPlace = [];
    if (gh) linksToPlace.push({ id: 'el-contact-github', target: 'general.github', text: gh, placeholder: 'github.com/username', iconClass: 'fa-brands fa-github' });
    if (pf) linksToPlace.push({ id: 'el-contact-portfolio', target: 'general.portfolio', text: pf, placeholder: 'portfolio.dev', iconClass: 'fa-solid fa-globe' });
    if (li) linksToPlace.push({ id: 'el-contact-linkedin', target: 'general.linkedin', text: li, placeholder: 'linkedin.com/in/username', iconClass: 'fa-brands fa-linkedin' });

    // Nếu là dữ liệu mẫu mới (chưa điền link riêng) -> hiện sẵn 1 dòng mẫu GitHub cho sinh viên IT dễ thấy
    const isSampleEmail = !g.email || /example\.com$/i.test(String(g.email || ''));
    if (linksToPlace.length === 0 && isSampleEmail) {
      linksToPlace.push({ id: 'el-contact-github', target: 'general.github', text: 'github.com/nguyenvana', placeholder: 'github.com/username', iconClass: 'fa-brands fa-github' });
    }
    if (linksToPlace.length === 0) return emptyShift;

    const sortedByY = [...contactEls].sort((a, b) => (a.y || 0) - (b.y || 0));
    const minY = sortedByY[0].y || 0;
    const maxY = sortedByY[sortedByY.length - 1].y || 0;
    const isHorizontal = (maxY - minY) <= 12 && contactEls.length >= 2;

    // Nhận diện phần tử ảnh đại diện / khung avatar để không bao giờ bị nới méo thành hình elip
    const isAvatarLike = (el) => {
      if (!el) return false;
      if (el.type === 'image') return true;
      const idL = String(el.id || '').toLowerCase();
      const grpL = String(el.groupId || '').toLowerCase();
      return idL.includes('avatar') || grpL.includes('avatar') || idL.includes('photo');
    };
    // Nhận diện phần tử trang trí cố định / sát mép trang A4 để không bị đẩy vượt mép in (> 1123px)
    const isFixedPageDecor = (el) => {
      if (!el) return true;
      if (el.isLocked === true || el.autoFlow === false) return true;
      if (el.type === 'shape') {
        const ey = el.y || 0;
        const eh = el.height || 0;
        const idL = String(el.id || '').toLowerCase();
        if (eh > 400 || (ey + eh) >= A4_HEIGHT - 20) return true;
        if (/(accent|decor|corner|footer|sidebar|bg|border-page)/i.test(idL)) return true;
      }
      return false;
    };

    if (isHorizontal) {
      // Kiểu Ngang (6 mẫu): đặt hàng liên kết IT ngay dưới hàng liên hệ chính
      const sortedByX = [...contactEls].sort((a, b) => (a.x || 0) - (b.x || 0));
      const leftX = sortedByX[0].x || 50;
      const rightEdge = Math.max(...sortedByX.map(e => (e.x || 0) + (e.width || 160)));
      const totalSpan = Math.max(220, rightEdge - leftX);
      const refEl = sortedByX[0];
      const rowY = maxY + 20;
      const deltaY = 20;

      // Chỉ nới chiều cao thanh nền banner header tràn ngang (>= 400px), tuyệt đối không đụng khung avatar
      page1.elements.forEach(el => {
        if (
          el.type === 'shape' && el.shapeType === 'rectangle' &&
          !isAvatarLike(el) && (el.width || 0) >= 400 && (el.borderRadius || 0) < 30 &&
          (el.y || 0) <= minY && ((el.y || 0) + (el.height || 0)) >= maxY && (el.height || 0) <= 220
        ) {
          if ((el.y || 0) + (el.height || 0) < rowY + 24) {
            el.height = (el.height || 0) + deltaY;
          }
        }
      });

      // Dời phần tử tĩnh nằm phía dưới hàng liên hệ xuống +20px (bỏ qua phần tử khóa / viền góc mép in)
      page1.elements.forEach(el => {
        if ((el.y || 0) > maxY + 8 && !isFixedPageDecor(el)) {
          el.y = (el.y || 0) + deltaY;
        }
      });

      const slotW = Math.floor((totalSpan - (linksToPlace.length - 1) * 12) / linksToPlace.length);
      linksToPlace.forEach((lk, idx) => {
        page1.elements.push(resolveElementTokens({
          id: lk.id,
          type: 'text',
          x: leftX + idx * (slotW + 12),
          y: rowY,
          width: Math.max(150, slotW),
          height: 20,
          zIndex: refEl.zIndex || 3,
          rotation: 0,
          isLocked: false,
          isHidden: false,
          opacity: 100,
          groupId: refEl.groupId || 'grp-header',
          autoFlow: true,
          fontFamily: refEl.fontFamily || '$theme.bodyFont',
          fontRole: refEl.fontRole || 'body',
          fontSize: refEl.fontSize || 10.5,
          fontWeight: 'normal',
          textAlign: linksToPlace.length === 1 ? 'left' : (idx === linksToPlace.length - 1 ? 'right' : 'left'),
          color: refEl.color || '$theme.mutedColor',
          themeRole: refEl.themeRole || 'muted',
          text: lk.text,
          placeholder: lk.placeholder,
          binding: { target: lk.target, mode: 'two-way' }
        }, themeObj));
      });

      return () => deltaY;
    }

    // Kiểu Dọc (14 mẫu): nối tiếp ngay dưới mục liên hệ cuối cùng trong đúng cột
    const anchor = sortedByY[sortedByY.length - 1];
    const diffs = [];
    for (let i = 1; i < sortedByY.length; i++) {
      const d = (sortedByY[i].y || 0) - (sortedByY[i - 1].y || 0);
      if (d >= 16 && d <= 48) diffs.push(d);
    }
    const stepY = diffs.length > 0 ? Math.min(28, Math.max(20, Math.round(diffs.reduce((a, b) => a + b, 0) / diffs.length))) : 23;
    const anchorLeft = anchor.x || 24;
    const anchorW = Math.max(170, anchor.width || 200);
    const anchorRight = anchorLeft + anchorW;
    const anchorY = anchor.y || 260;
    // Bù khoảng hở nếu dòng liên hệ cuối (vd: Địa chỉ 2 dòng) cao hơn stepY để tránh chồng khung hộp
    const linkItemH = Math.min(stepY, Math.max(18, Math.min(22, anchor.height || 20)));
    const firstGapOffset = Math.max(0, (anchor.height || 0) - stepY);
    const addedH = firstGapOffset + linksToPlace.length * stepY;

    // Kiểm tra xem mẫu có dùng phần tử icon đứng sát bên trái dòng liên hệ không
    const refIcon = page1.elements.find(e =>
      e.type === 'icon' && Math.abs((e.y || 0) - anchorY) <= 10 && (e.x || 0) < anchorLeft && (anchorLeft - (e.x || 0)) <= 40
    );
    const colLeftBound = refIcon ? Math.min(anchorLeft, refIcon.x || 0) - 8 : anchorLeft - 12;
    const colRightBound = anchorRight + 12;

    // Chỉ nới chiều cao banner nền header tràn ngang (>= 400px) ôm khối liên hệ dọc, không đụng khung avatar
    page1.elements.forEach(el => {
      if (
        el.type === 'shape' && el.shapeType === 'rectangle' &&
        !isAvatarLike(el) && (el.width || 0) >= 400 && (el.borderRadius || 0) < 30 &&
        (el.y || 0) <= minY && ((el.y || 0) + (el.height || 0)) >= anchorY && (el.height || 0) <= 230
      ) {
        if ((el.y || 0) + (el.height || 0) < anchorY + addedH + 22) {
          el.height = (el.height || 0) + addedH;
        }
      }
    });

    // Dời các phần tử tĩnh cùng cột bên dưới xuống +addedH (tuyệt đối bỏ qua phần tử khóa / viền góc mép in)
    page1.elements.forEach(el => {
      if (isFixedPageDecor(el)) return;
      const ex = el.x || 0;
      const ew = el.width || 0;
      const ey = el.y || 0;
      const isTopBannerShape = el.type === 'shape' && ew > 500 && ey <= minY;
      const overlapsCol = ex < colRightBound && (ex + ew) > colLeftBound;
      if (!isTopBannerShape && overlapsCol && ey > anchorY + 8) {
        el.y = ey + addedH;
      }
    });

    linksToPlace.forEach((lk, idx) => {
      const itemY = anchorY + firstGapOffset + stepY * (idx + 1);
      if (refIcon) {
        page1.elements.push(resolveElementTokens({
          id: `${lk.id}-icon`,
          type: 'icon',
          x: refIcon.x,
          y: itemY + ((refIcon.y || 0) - anchorY),
          width: refIcon.width || 14,
          height: refIcon.height || 14,
          zIndex: refIcon.zIndex || 3,
          iconClass: lk.iconClass,
          color: refIcon.color || anchor.color || '$theme.primaryColor',
          themeRole: refIcon.themeRole || 'primary',
          groupId: anchor.groupId || null,
          autoFlow: true
        }, themeObj));
      }
      page1.elements.push(resolveElementTokens({
        id: lk.id,
        type: 'text',
        x: anchorLeft,
        y: itemY,
        width: anchorW,
        height: linkItemH,
        zIndex: anchor.zIndex || 3,
        rotation: 0,
        isLocked: false,
        isHidden: false,
        opacity: 100,
        groupId: anchor.groupId || null,
        autoFlow: true,
        fontFamily: anchor.fontFamily || '$theme.bodyFont',
        fontRole: anchor.fontRole || 'body',
        fontSize: anchor.fontSize || 10.5,
        fontWeight: 'normal',
        textAlign: anchor.textAlign || 'left',
        color: anchor.color || '$theme.textColor',
        themeRole: anchor.themeRole || 'body',
        text: lk.text,
        placeholder: lk.placeholder,
        binding: { target: lk.target, mode: 'two-way' }
      }, themeObj));
    });

    // Dời startY cho các flow nằm cùng cột phía dưới khối liên hệ
    return (flow) => {
      const fStartY = flow.startY || 0;
      if (fStartY <= anchorY) return 0;
      const firstHeaderX = flow.sections?.[0]?.headerElements?.[0]?.x;
      const firstItemX = flow.sections?.[0]?.itemElements?.[0]?.x;
      const flowX = (typeof firstHeaderX === 'number') ? firstHeaderX : ((typeof firstItemX === 'number') ? firstItemX : 0);
      const flowW = flow.sections?.[0]?.headerElements?.[0]?.width || flow.sections?.[0]?.itemElements?.[0]?.width || 220;
      const overlaps = flowX < colRightBound && (flowX + flowW) > colLeftBound;
      // Nếu khối liên hệ nằm trong header tràn ngang (y <= 180) thì đẩy cả các flow phía dưới
      return (overlaps || anchorY <= 180) ? addedH : 0;
    };
  }

  /**
   * Biên dịch Declarative JSON Blueprint + dữ liệu ứng viên thành danh sách trang A4 và unplacedItems
   */
  function compileBlueprint(templateEntry, general, sections, maxPages, themeOverride) {
    maxPages = maxPages || 3;
    const sectionsList = normalizeSectionsList(sections);
    const themeObj = normalizeTheme(Object.assign({}, templateEntry.theme || {}, themeOverride || {}));
    const bp = templateEntry.blueprint || {};
    const pageBg = resolveTokenValue(bp.pageBackground || '#ffffff', themeObj);

    // Trường hợp 1: Blueprint chứa mảng pages dựng sẵn (do Admin thiết kế trực tiếp và xuất ra)
    if (Array.isArray(bp.pages) && bp.pages.length > 0 && (!Array.isArray(bp.flows) || bp.flows.length === 0)) {
      const compiledPages = bp.pages.slice(0, maxPages).map((p, idx) => ({
        id: p.id || `page-${idx + 1}`,
        pageIndex: p.pageIndex || p.pageNumber || (idx + 1),
        background: typeof p.background === 'string'
          ? resolveTokenValue(p.background, themeObj)
          : (p.background?.color ? resolveTokenValue(p.background.color, themeObj) : pageBg),
        isLocked: !!p.isLocked,
        elements: (p.elements || []).map(el => resolveElementTokens(el, themeObj))
      }));
      return {
        pages: compiledPages,
        theme: themeObj,
        unplacedItems: []
      };
    }

    // Trường hợp 2: Biên dịch Declarative Blueprint (staticElements + flows)
    const pagesMap = new Map();
    function ensurePage(pageNum) {
      if (!pagesMap.has(pageNum)) {
        const elems = [];
        if (pageNum > 1 && Array.isArray(bp.continuationDecorations)) {
          bp.continuationDecorations.forEach(dec => {
            elems.push(instantiateElementSpec(dec, { x: dec.x || 0, y: dec.y || 0 }, 0, pageNum, null, themeObj));
          });
        }
        pagesMap.set(pageNum, {
          id: `page-${pageNum}`,
          pageIndex: pageNum,
          background: pageBg,
          isLocked: false,
          elements: elems
        });
      }
      return pagesMap.get(pageNum);
    }

    // Khởi tạo Trang 1 cùng các phần tử tĩnh (Header, Avatar, Banner, Summary)
    const page1 = ensurePage(1);
    (bp.staticElements || []).forEach(st => {
      page1.elements.push(instantiateElementSpec(st, { x: st.x || 0, y: st.y || 0 }, 0, 1, st.groupId || null, themeObj));
    });

    // Tự động chèn Liên kết IT (GitHub / Portfolio / LinkedIn) đúng bố cục ngang/dọc & dời phần tử tránh đè chữ
    const getFlowShiftY = injectItContactLinksOnPage1(page1, bp, general, themeObj);

    // Theo dõi số lượng mục đã đặt thành công của từng section
    const placedCountsBySection = {};

    (bp.flows || []).forEach(flow => {
      let currentPage = 1;
      let currY = (flow.startY || 250) + getFlowShiftY(flow);
      const contStartY = flow.continuationStartY || 50;
      const maxY = flow.maxY || 1045;
      const canPaginate = flow.allowPagination !== false;

      (flow.sections || []).forEach(secBp => {
        const secKey = (secBp.sectionKey || '').toLowerCase();
        const items = getSectionItems(sectionsList, secKey);
        if (placedCountsBySection[secKey] === undefined) {
          placedCountsBySection[secKey] = 0;
        }
        if (items.length === 0) return;

        const maxTotal = secBp.maxItemsTotal || items.length;
        const targetCount = Math.min(items.length, maxTotal);

        if (secBp.itemLayout === 'grid') {
          // Bố cục lưới thẻ (Skill pills)
          const minNeededH = (secBp.headerHeight || 36) + (secBp.rowStepY || 36);
          if (currY + minNeededH > maxY) {
            if (canPaginate && currentPage < maxPages) {
              currentPage++;
              currY = contStartY;
            } else {
              return;
            }
          }

          const targetPage = ensurePage(currentPage);
          const hdrGroup = secBp.headerGroup ? `${secBp.headerGroup}-p${currentPage}` : null;
          (secBp.headerElements || []).forEach(hEl => {
            targetPage.elements.push(instantiateElementSpec(hEl, { x: hEl.x || 0, y: currY }, 0, currentPage, hdrGroup, themeObj));
          });
          currY += (secBp.headerHeight || 36);

          const startX = secBp.gridStartX || 50;
          const maxX = secBp.gridMaxX || 744;
          const stepX = secBp.colStepX || 150;
          const stepY = secBp.rowStepY || 36;
          let curX = startX;

          for (let idx = 0; idx < targetCount; idx++) {
            const firstItemWidth = (secBp.itemElements && secBp.itemElements[0]?.width) || 120;
            if (curX + firstItemWidth > maxX && curX > startX) {
              curX = startX;
              currY += stepY;
            }
            if (currY + stepY > maxY) {
              break;
            }

            const grpId = secBp.groupPrefix ? `${secBp.groupPrefix}-${idx}` : null;
            (secBp.itemElements || []).forEach(itSpec => {
              targetPage.elements.push(instantiateElementSpec(itSpec, { x: curX, y: currY }, idx, currentPage, grpId, themeObj));
            });
            placedCountsBySection[secKey] = idx + 1;
            curX += stepX;
          }
          currY += stepY + (secBp.sectionGap || 12);
        } else {
          // Bố cục danh sách xếp chồng dọc (Experience, Education, Projects...)
          let idx = 0;
          let itemsOnCurrentPage = 0;
          let sectionHeaderRenderedOnPage = -1;
          let axisTrackInfo = null;

          while (idx < targetCount) {
            const pageLimit = (currentPage === 1 && secBp.maxItemsPage1)
              ? secBp.maxItemsPage1
              : (secBp.maxItemsPerPage || 99);

            const needHeader = sectionHeaderRenderedOnPage !== currentPage;
            const headerH = needHeader ? (secBp.headerHeight || 38) : 0;
            const itemH = secBp.itemHeight || 110;

            if (itemsOnCurrentPage >= pageLimit || (currY + headerH + itemH > maxY)) {
              // Đóng đường trục timeline của trang cũ nếu có
              if (axisTrackInfo && axisTrackInfo.itemCount > 0) {
                axisTrackInfo.element.height = Math.max(24, currY - axisTrackInfo.startY - 12);
                axisTrackInfo = null;
              }

              if (canPaginate && currentPage < maxPages) {
                currentPage++;
                currY = contStartY;
                itemsOnCurrentPage = 0;
                continue;
              } else {
                break;
              }
            }

            const targetPage = ensurePage(currentPage);

            if (needHeader) {
              const hdrGroup = secBp.headerGroup ? `${secBp.headerGroup}-p${currentPage}` : null;
              (secBp.headerElements || []).forEach(hSpec => {
                const copySpec = JSON.parse(JSON.stringify(hSpec));
                copySpec.id = `${copySpec.id}-p${currentPage}`;
                if (currentPage > 1 && copySpec.type === 'text' && secBp.continuationTitle) {
                  copySpec.text = secBp.continuationTitle;
                }
                targetPage.elements.push(instantiateElementSpec(copySpec, { x: copySpec.x || 0, y: currY }, idx, currentPage, hdrGroup, themeObj));
              });
              currY += headerH;
              sectionHeaderRenderedOnPage = currentPage;

              // Nếu section có khai báo trục dọc Timeline (timelineAxis)
              if (secBp.timelineAxis) {
                const axisEl = resolveElementTokens({
                  id: `el-timeline-axis-${secKey}-p${currentPage}`,
                  type: 'shape',
                  shapeType: 'line',
                  x: secBp.timelineAxis.x || 75,
                  y: currY + 4,
                  width: 2,
                  height: itemH,
                  zIndex: 1,
                  isLocked: true,
                  autoFlow: false,
                  stroke: secBp.timelineAxis.stroke || '$theme.borderColor',
                  strokeRole: secBp.timelineAxis.strokeRole || 'accentBorder',
                  strokeWidth: secBp.timelineAxis.strokeWidth || 2
                }, themeObj);
                targetPage.elements.push(axisEl);
                axisTrackInfo = { element: axisEl, startY: currY + 4, itemCount: 0 };
              }
            }

            const grpId = secBp.groupPrefix ? `${secBp.groupPrefix}-${idx}` : null;
            (secBp.itemElements || []).forEach(itSpec => {
              targetPage.elements.push(instantiateElementSpec(itSpec, { x: itSpec.x || 0, y: currY }, idx, currentPage, grpId, themeObj));
            });

            currY += itemH;
            idx++;
            itemsOnCurrentPage++;
            placedCountsBySection[secKey] = idx;
            if (axisTrackInfo) {
              axisTrackInfo.itemCount++;
              axisTrackInfo.element.height = Math.max(24, currY - axisTrackInfo.startY - 14);
            }
          }

          currY += (secBp.sectionGap || 14);
        }
      });
    });

    // Sắp xếp danh sách trang theo thứ tự tăng dần
    const sortedPages = Array.from(pagesMap.keys())
      .sort((a, b) => a - b)
      .map(num => pagesMap.get(num));

    // Thu thập các mục còn dư chưa vẽ lên trang (Unplaced Items)
    const unplacedItems = [];
    sectionsList.forEach(sec => {
      if (!sec || sec.isVisible === false || !Array.isArray(sec.items)) return;
      const secKey = (sec.type || sec.id || '').toLowerCase();
      const placedCount = placedCountsBySection[secKey] || 0;
      for (let k = placedCount; k < sec.items.length; k++) {
        unplacedItems.push({
          section: sec.type || sec.id || 'custom',
          index: k,
          item: sec.items[k],
          title: sec.title || sec.type || sec.id
        });
      }
    });

    return {
      pages: sortedPages,
      theme: themeObj,
      unplacedItems: unplacedItems
    };
  }

  /**
   * Đóng gói ngược tài liệu đang thiết kế trên Canvas sang cấu trúc Blueprint JSON cho Admin lưu mẫu
   */
  function serializeCanvasToBlueprint(documentData, activeTheme) {
    const themeObj = normalizeTheme(activeTheme);
    const pages = (documentData?.pages || []).map((p, idx) => {
      const elements = (p.elements || []).map(el => {
        const style = {};
        if (el.fontFamily) style.fontFamily = el.fontRole === 'heading' ? '$theme.headingFont' : (el.fontRole === 'body' ? '$theme.bodyFont' : el.fontFamily);
        if (el.fontSize) style.fontSize = el.fontSize;
        if (el.fontWeight) style.fontWeight = el.fontWeight;
        if (el.fontStyle) style.fontStyle = el.fontStyle;
        if (el.color) {
          style.color = el.themeRole === 'primary' ? '$theme.primaryColor'
            : (el.themeRole === 'heading' ? '$theme.headingColor'
              : (el.themeRole === 'muted' ? '$theme.mutedColor'
                : (el.themeRole === 'body' ? '$theme.textColor' : el.color)));
        }
        if (el.backgroundColor) style.backgroundColor = el.backgroundColor;
        if (el.fill) {
          style.fill = el.fillRole === 'primary' ? '$theme.primaryColor'
            : (el.fillRole === 'accentBg' ? '$theme.accentBgColor'
              : (el.fillRole === 'sidebarBg' ? '$theme.sidebarBgColor'
                : (el.fillRole === 'bannerBg' ? '$theme.bannerBgColor' : el.fill)));
        }
        if (el.stroke) {
          style.stroke = el.strokeRole === 'primary' ? '$theme.primaryColor'
            : (el.strokeRole === 'border' ? '$theme.borderColor' : el.stroke);
        }
        if (el.strokeWidth !== undefined) style.strokeWidth = el.strokeWidth;
        if (el.borderRadius !== undefined) style.borderRadius = el.borderRadius;
        if (el.textAlign) style.textAlign = el.textAlign;
        if (el.lineHeight) style.lineHeight = el.lineHeight;
        if (el.letterSpacing !== undefined) style.letterSpacing = el.letterSpacing;
        if (el.textDecoration) style.textDecoration = el.textDecoration;
        if (el.objectFit) style.objectFit = el.objectFit;

        const outEl = {
          id: el.id,
          type: el.type,
          x: Math.round(el.x || 0),
          y: Math.round(el.y || 0),
          width: Math.max(1, Math.round(el.width || 100)),
          height: Math.max(1, Math.round(el.height || 24)),
          zIndex: el.zIndex || 1,
          rotation: el.rotation || 0,
          isLocked: !!el.isLocked,
          isHidden: !!el.isHidden,
          opacity: el.opacity !== undefined ? el.opacity : 100,
          style: style
        };

        if (el.shapeType) outEl.shapeType = el.shapeType;
        if (el.iconClass) outEl.iconClass = el.iconClass;
        if (el.src) outEl.src = el.src;
        if (el.text !== undefined) outEl.text = el.text;
        if (el.placeholder) outEl.placeholder = el.placeholder;
        if (el.groupId) outEl.groupId = el.groupId;
        if (el.autoFlow !== undefined) outEl.autoFlow = !!el.autoFlow;
        if (el.themeRole) outEl.themeRole = el.themeRole;
        if (el.fillRole) outEl.fillRole = el.fillRole;
        if (el.strokeRole) outEl.strokeRole = el.strokeRole;
        if (el.fontRole) outEl.fontRole = el.fontRole;
        if (el.binding) outEl.binding = JSON.parse(JSON.stringify(el.binding));

        return outEl;
      });

      return {
        id: p.id || `page-${idx + 1}`,
        pageNumber: p.pageIndex || (idx + 1),
        background: { color: p.background || themeObj.backgroundColor || '#ffffff' },
        isLocked: !!p.isLocked,
        elements: elements
      };
    });

    return {
      pageSize: 'A4',
      width: A4_WIDTH,
      height: A4_HEIGHT,
      unit: 'px',
      pages: pages
    };
  }

  // =========================================================================
  // 3. DANH MỤC 3 MẪU DECLARATIVE JSON MẶC ĐỊNH (DỰ PHÒNG OFFLINE / TEST)
  // =========================================================================
  const BUILTIN_BLUEPRINTS = [
    {
      key: 'modern-minimalist',
      name: 'Modern Minimalist',
      category: 'IT / Kỹ sư Phần mềm',
      layoutType: 'single-column',
      description: 'Bố cục 1 cột thoáng đãng, phân cấp typography font Inter sắc nét, tối ưu cho bộ quét ATS và phong cách hiện đại.',
      thumbnailSvg: `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 120 170" width="120" height="170" style="background:#ffffff;border:1px solid #e2e8f0;border-radius:4px;"><rect x="10" y="12" width="65" height="7" rx="1.5" fill="#0f172a"/><rect x="10" y="22" width="45" height="4" rx="1" fill="#2563eb"/><rect x="10" y="29" width="100" height="3" rx="0.5" fill="#94a3b8"/><line x1="10" y1="36" x2="110" y2="36" stroke="#e2e8f0" stroke-width="1"/><rect x="10" y="42" width="40" height="4" rx="1" fill="#0f172a"/><rect x="10" y="49" width="100" height="10" rx="1" fill="#f1f5f9"/><line x1="10" y1="64" x2="110" y2="64" stroke="#e2e8f0" stroke-width="1"/><rect x="10" y="70" width="45" height="4" rx="1" fill="#0f172a"/><rect x="10" y="77" width="55" height="3" rx="0.5" fill="#334155"/><rect x="80" y="77" width="30" height="3" rx="0.5" fill="#94a3b8"/><rect x="10" y="83" width="100" height="14" rx="1" fill="#f8fafc"/><line x1="10" y1="129" x2="110" y2="129" stroke="#e2e8f0" stroke-width="1"/><rect x="10" y="135" width="35" height="4" rx="1" fill="#0f172a"/><rect x="10" y="142" width="22" height="6" rx="2" fill="#eff6ff"/><rect x="36" y="142" width="26" height="6" rx="2" fill="#eff6ff"/><rect x="66" y="142" width="20" height="6" rx="2" fill="#eff6ff"/></svg>`,
      theme: {
        primaryColor: '#2563eb',
        headingColor: '#0f172a',
        textColor: '#334155',
        mutedColor: '#64748b',
        accentBgColor: '#eff6ff',
        borderColor: '#e2e8f0',
        backgroundColor: '#ffffff',
        headingFont: 'Inter, sans-serif',
        bodyFont: 'Inter, sans-serif'
      },
      sampleData: {
        general: {
          fullName: 'Nguyễn Anh Tuấn',
          jobTitle: 'Kỹ Sư Phần Mềm Backend (.NET)',
          email: 'anhtuan.dev@smartcv.vn',
          phone: '0912 345 678',
          address: 'TP. Hồ Chí Minh',
          summary: 'Kỹ sư phần mềm với nền tảng vững chắc về kiến trúc hệ thống web trên ASP.NET Core và SQL Server, tập trung tối ưu hóa hiệu năng truy vấn và độ tin cậy của dịch vụ.'
        },
        sections: {
          experience: {
            title: 'Kinh nghiệm làm việc',
            isVisible: true,
            items: [{ role: 'Backend Software Engineer', company: 'Công ty Công nghệ VietMind', time: '01/2024 - Hiện tại', desc: '• Xây dựng và tối ưu hệ thống RESTful API phục vụ quản lý hồ sơ và tuyển dụng trực tuyến.\n• Tái cấu trúc truy vấn SQL Server và bổ sung chỉ mục giúp giảm thời gian phản hồi.' }]
          },
          education: {
            title: 'Học vấn & Bằng cấp',
            isVisible: true,
            items: [{ school: 'Đại học Công nghệ Thông tin', major: 'Kỹ thuật Phần mềm', time: '2020 - 2024', desc: 'Tốt nghiệp loại Giỏi • GPA: 3.52 / 4.0' }]
          },
          skills: {
            title: 'Kỹ năng chuyên môn',
            isVisible: true,
            items: [{ name: 'C# / ASP.NET Core' }, { name: 'SQL Server' }, { name: 'RESTful API' }, { name: 'Docker' }]
          }
        }
      },
      blueprint: {
        pageSize: { widthPx: 794, heightPx: 1123 },
        pageBackground: '$theme.backgroundColor',
        continuationDecorations: [],
        staticElements: [
          { id: 'el-fullname', type: 'text', x: 50, y: 44, width: 694, height: 38, zIndex: 3, groupId: 'grp-header', autoFlow: true, fontFamily: '$theme.headingFont', fontRole: 'heading', fontSize: 24, fontWeight: 'bold', color: '$theme.headingColor', themeRole: 'heading', placeholder: 'HỌ VÀ TÊN ỨNG VIÊN', binding: { target: 'general.fullName', mode: 'two-way' } },
          { id: 'el-jobtitle', type: 'text', x: 50, y: 86, width: 694, height: 24, zIndex: 3, groupId: 'grp-header', autoFlow: true, fontFamily: '$theme.headingFont', fontRole: 'heading', fontSize: 14, fontWeight: '600', color: '$theme.primaryColor', themeRole: 'primary', placeholder: 'Chức danh / Vị trí ứng tuyển', binding: { target: 'general.jobTitle', mode: 'two-way' } },
          { id: 'el-contact-email', type: 'text', x: 50, y: 116, width: 240, height: 20, zIndex: 3, groupId: 'grp-header', autoFlow: true, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 11, fontWeight: 'normal', color: '$theme.mutedColor', themeRole: 'muted', placeholder: 'email@smartcv.vn', binding: { target: 'general.email', mode: 'two-way' } },
          { id: 'el-contact-phone', type: 'text', x: 300, y: 116, width: 170, height: 20, zIndex: 3, groupId: 'grp-header', autoFlow: true, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 11, fontWeight: 'normal', color: '$theme.mutedColor', themeRole: 'muted', placeholder: '0912 345 678', binding: { target: 'general.phone', mode: 'two-way' } },
          { id: 'el-contact-address', type: 'text', x: 480, y: 116, width: 264, height: 20, zIndex: 3, groupId: 'grp-header', autoFlow: true, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 11, fontWeight: 'normal', textAlign: 'right', color: '$theme.mutedColor', themeRole: 'muted', placeholder: 'TP. Hồ Chí Minh', binding: { target: 'general.address', mode: 'two-way' } },
          { id: 'el-divider-header', type: 'shape', shapeType: 'line', x: 50, y: 146, width: 694, height: 2, zIndex: 1, groupId: 'grp-header', autoFlow: true, stroke: '$theme.primaryColor', strokeRole: 'primary', strokeWidth: 1.5 },
          { id: 'el-sec-summary-title', type: 'text', x: 50, y: 162, width: 694, height: 22, zIndex: 3, groupId: 'grp-summary', autoFlow: true, fontFamily: '$theme.headingFont', fontRole: 'heading', fontSize: 13, fontWeight: 'bold', color: '$theme.headingColor', themeRole: 'heading', text: 'TÓM TẮT MỤC TIÊU NGHỀ NGHIỆP' },
          { id: 'el-summary-body', type: 'text', x: 50, y: 188, width: 694, height: 54, zIndex: 3, groupId: 'grp-summary', autoFlow: true, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 11, fontWeight: 'normal', lineHeight: 1.55, color: '$theme.textColor', themeRole: 'body', placeholder: 'Tóm tắt mục tiêu nghề nghiệp, thế mạnh chuyên môn và định hướng đóng góp giá trị...', binding: { target: 'general.summary', mode: 'two-way' } }
        ],
        flows: [
          {
            id: 'main-flow',
            startY: 256,
            continuationStartY: 50,
            maxY: 1045,
            allowPagination: true,
            sections: [
              {
                sectionKey: 'experience',
                headerHeight: 42,
                sectionGap: 14,
                maxItemsPage1: 3,
                maxItemsPerPage: 4,
                continuationTitle: 'KINH NGHIỆM LÀM VIỆC (TIẾP THEO)',
                headerGroup: 'grp-exp-sec',
                headerElements: [
                  { id: 'el-divider-exp', type: 'shape', shapeType: 'line', x: 50, yOffset: 0, width: 694, height: 1, zIndex: 1, stroke: '$theme.borderColor', strokeRole: 'border', strokeWidth: 1 },
                  { id: 'el-sec-exp-title', type: 'text', x: 50, yOffset: 14, width: 694, height: 22, zIndex: 3, fontFamily: '$theme.headingFont', fontRole: 'heading', fontSize: 13, fontWeight: 'bold', color: '$theme.headingColor', themeRole: 'heading', text: 'KINH NGHIỆM LÀM VIỆC' }
                ],
                itemLayout: 'stack',
                itemHeight: 112,
                groupPrefix: 'grp-exp',
                itemElements: [
                  { id: 'el-exp-{i}-role', type: 'text', x: 50, yOffset: 0, width: 480, height: 22, zIndex: 3, fontFamily: '$theme.headingFont', fontRole: 'heading', fontSize: 12, fontWeight: 'bold', color: '$theme.headingColor', themeRole: 'heading', placeholder: 'Vị trí công việc', binding: { target: 'sections.experience.items.{i}.role', mode: 'two-way' } },
                  { id: 'el-exp-{i}-time', type: 'text', x: 540, yOffset: 0, width: 204, height: 22, zIndex: 3, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 11, fontWeight: '600', textAlign: 'right', color: '$theme.mutedColor', themeRole: 'muted', placeholder: 'MM/YYYY - Hiện tại', binding: { target: 'sections.experience.items.{i}.time', mode: 'two-way' } },
                  { id: 'el-exp-{i}-company', type: 'text', x: 50, yOffset: 24, width: 694, height: 20, zIndex: 3, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 11, fontWeight: '600', color: '$theme.primaryColor', themeRole: 'primary', placeholder: 'Tên công ty / Tổ chức', binding: { target: 'sections.experience.items.{i}.company', mode: 'two-way' } },
                  { id: 'el-exp-{i}-desc', type: 'text', x: 50, yOffset: 46, width: 694, height: 56, zIndex: 3, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 11, fontWeight: 'normal', lineHeight: 1.5, color: '$theme.textColor', themeRole: 'body', placeholder: '• Mô tả trách nhiệm chính và kết quả công việc đạt được...', binding: { target: 'sections.experience.items.{i}.desc', mode: 'two-way' } }
                ]
              },
              {
                sectionKey: 'education',
                headerHeight: 42,
                sectionGap: 14,
                maxItemsPerPage: 3,
                continuationTitle: 'HỌC VẤN & BẰNG CẤP (TIẾP THEO)',
                headerGroup: 'grp-edu-sec',
                headerElements: [
                  { id: 'el-divider-edu', type: 'shape', shapeType: 'line', x: 50, yOffset: 0, width: 694, height: 1, zIndex: 1, stroke: '$theme.borderColor', strokeRole: 'border', strokeWidth: 1 },
                  { id: 'el-sec-edu-title', type: 'text', x: 50, yOffset: 14, width: 694, height: 22, zIndex: 3, fontFamily: '$theme.headingFont', fontRole: 'heading', fontSize: 13, fontWeight: 'bold', color: '$theme.headingColor', themeRole: 'heading', text: 'HỌC VẤN & BẰNG CẤP' }
                ],
                itemLayout: 'stack',
                itemHeight: 74,
                groupPrefix: 'grp-edu',
                itemElements: [
                  { id: 'el-edu-{i}-school', type: 'text', x: 50, yOffset: 0, width: 480, height: 22, zIndex: 3, fontFamily: '$theme.headingFont', fontRole: 'heading', fontSize: 12, fontWeight: 'bold', color: '$theme.headingColor', themeRole: 'heading', placeholder: 'Tên trường Đại học / Cơ sở đào tạo', binding: { target: 'sections.education.items.{i}.school', mode: 'two-way' } },
                  { id: 'el-edu-{i}-time', type: 'text', x: 540, yOffset: 0, width: 204, height: 22, zIndex: 3, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 11, fontWeight: '600', textAlign: 'right', color: '$theme.mutedColor', themeRole: 'muted', placeholder: '2020 - 2024', binding: { target: 'sections.education.items.{i}.time', mode: 'two-way' } },
                  { id: 'el-edu-{i}-major', type: 'text', x: 50, yOffset: 24, width: 694, height: 20, zIndex: 3, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 11, fontWeight: '600', color: '$theme.primaryColor', themeRole: 'primary', placeholder: 'Chuyên ngành / Bằng cấp', binding: { target: 'sections.education.items.{i}.major', mode: 'two-way' } },
                  { id: 'el-edu-{i}-desc', type: 'text', x: 50, yOffset: 46, width: 694, height: 20, zIndex: 3, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 11, fontWeight: 'normal', color: '$theme.textColor', themeRole: 'body', placeholder: 'Xếp loại tốt nghiệp • GPA', binding: { target: 'sections.education.items.{i}.desc', mode: 'two-way' } }
                ]
              },
              {
                sectionKey: 'skills',
                headerHeight: 42,
                sectionGap: 12,
                maxItemsTotal: 12,
                headerGroup: 'grp-skills-sec',
                headerElements: [
                  { id: 'el-divider-skills', type: 'shape', shapeType: 'line', x: 50, yOffset: 0, width: 694, height: 1, zIndex: 1, stroke: '$theme.borderColor', strokeRole: 'border', strokeWidth: 1 },
                  { id: 'el-sec-skills-title', type: 'text', x: 50, yOffset: 14, width: 694, height: 22, zIndex: 3, fontFamily: '$theme.headingFont', fontRole: 'heading', fontSize: 13, fontWeight: 'bold', color: '$theme.headingColor', themeRole: 'heading', text: 'KỸ NĂNG CHUYÊN MÔN' }
                ],
                itemLayout: 'grid',
                gridStartX: 50,
                gridMaxX: 744,
                colStepX: 174,
                rowStepY: 36,
                groupPrefix: 'grp-skill',
                itemElements: [
                  { id: 'el-skill-badge-{i}', type: 'shape', shapeType: 'rectangle', xOffset: 0, yOffset: 0, width: 164, height: 28, zIndex: 2, fill: '$theme.accentBgColor', fillRole: 'accentBg', stroke: '$theme.borderColor', strokeRole: 'accentBorder', strokeWidth: 1, borderRadius: 5 },
                  { id: 'el-skill-text-{i}', type: 'text', xOffset: 8, yOffset: 5, width: 148, height: 18, zIndex: 3, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 11, fontWeight: '600', textAlign: 'center', color: '$theme.primaryColor', themeRole: 'primary', placeholder: 'Kỹ năng', binding: { target: 'sections.skills.items.{i}.name', mode: 'two-way' } }
                ]
              }
            ]
          }
        ]
      }
    },
    {
      key: 'professional-two-column',
      name: 'Professional Two-Column',
      category: 'Kinh doanh / Doanh nghiệp',
      layoutType: 'two-column',
      description: 'Bố cục hai cột cân đối: Sidebar trái thanh lịch chứa ảnh, liên hệ và kỹ năng; Cột phải rộng rãi cho kinh nghiệm và học vấn.',
      thumbnailSvg: `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 120 170" width="120" height="170" style="background:#ffffff;border:1px solid #e2e8f0;border-radius:4px;"><rect x="0" y="0" width="38" height="170" fill="#f8fafc"/><line x1="38" y1="0" x2="38" y2="170" stroke="#e2e8f0" stroke-width="1"/><circle cx="19" cy="22" r="11" fill="#e2e8f0"/><rect x="6" y="40" width="26" height="3" rx="1" fill="#0f172a"/><rect x="6" y="46" width="26" height="2" rx="0.5" fill="#64748b"/><line x1="6" y1="58" x2="32" y2="58" stroke="#cbd5e1" stroke-width="0.8"/><rect x="6" y="63" width="20" height="3" rx="1" fill="#0f172a"/><rect x="6" y="69" width="26" height="4" rx="1" fill="#eff6ff"/><rect x="46" y="15" width="60" height="7" rx="1.5" fill="#0f172a"/><rect x="46" y="25" width="40" height="4" rx="1" fill="#1e3a8a"/><line x1="46" y1="34" x2="114" y2="34" stroke="#1e3a8a" stroke-width="1"/><rect x="46" y="40" width="68" height="14" rx="1" fill="#f1f5f9"/><rect x="46" y="60" width="40" height="4" rx="1" fill="#0f172a"/><rect x="46" y="67" width="68" height="25" rx="1" fill="#f8fafc"/></svg>`,
      theme: {
        primaryColor: '#1e3a8a',
        headingColor: '#0f172a',
        textColor: '#1e293b',
        mutedColor: '#64748b',
        accentBgColor: '#eff6ff',
        sidebarBgColor: '#f8fafc',
        borderColor: '#cbd5e1',
        backgroundColor: '#ffffff',
        headingFont: 'Inter, sans-serif',
        bodyFont: 'Inter, sans-serif'
      },
      sampleData: {
        general: {
          fullName: 'Trần Minh Phương',
          jobTitle: 'Chuyên Viên Phát Triển Kinh Doanh',
          email: 'minhphuong.biz@smartcv.vn',
          phone: '0909 123 456',
          address: 'Quận 1, TP. Hồ Chí Minh',
          summary: 'Chuyên viên phát triển kinh doanh B2B với kinh nghiệm xây dựng mạng lưới đối tác doanh nghiệp, tư vấn giải pháp và quản lý quy trình chăm sóc khách hàng trọng điểm.'
        },
        sections: {
          experience: {
            title: 'Kinh nghiệm làm việc',
            isVisible: true,
            items: [{ role: 'Senior Business Development Executive', company: 'Tập đoàn Giải pháp Số NovaCorp', time: '03/2023 - Hiện tại', desc: '• Tìm kiếm, đàm phán và ký kết hợp đồng cung cấp giải pháp phần mềm cho nhóm khách hàng doanh nghiệp vừa và lớn.\n• Phối hợp chặt chẽ cùng bộ phận kỹ thuật theo dõi tiến độ triển khai và duy trì tỷ lệ gia hạn dịch vụ.' }]
          },
          education: {
            title: 'Học vấn & Bằng cấp',
            isVisible: true,
            items: [{ school: 'Đại học Kinh tế TP. Hồ Chí Minh (UEH)', major: 'Quản trị Kinh doanh', time: '2019 - 2023', desc: 'Cử nhân Quản trị Kinh doanh • GPA: 3.45 / 4.0' }]
          },
          skills: {
            title: 'Kỹ năng chuyên môn',
            isVisible: true,
            items: [{ name: 'Đàm phán thương mại' }, { name: 'Quản trị CRM' }, { name: 'Phân tích thị trường' }, { name: 'Tiếng Anh thương mại' }]
          }
        }
      },
      blueprint: {
        pageSize: { widthPx: 794, heightPx: 1123 },
        pageBackground: '$theme.backgroundColor',
        continuationDecorations: [
          { id: 'el-p{p}-sidebar-bg', type: 'shape', shapeType: 'rectangle', x: 0, y: 0, width: 240, height: 1123, zIndex: 1, isLocked: true, autoFlow: false, fill: '$theme.sidebarBgColor', fillRole: 'sidebarBg', stroke: '$theme.borderColor', strokeRole: 'border', strokeWidth: 1 }
        ],
        staticElements: [
          { id: 'el-sidebar-bg', type: 'shape', shapeType: 'rectangle', x: 0, y: 0, width: 240, height: 1123, zIndex: 1, isLocked: true, autoFlow: false, fill: '$theme.sidebarBgColor', fillRole: 'sidebarBg', stroke: '$theme.borderColor', strokeRole: 'border', strokeWidth: 1 },
          { id: 'el-avatar', type: 'shape', shapeType: 'rectangle', x: 60, y: 40, width: 120, height: 120, zIndex: 2, groupId: 'grp-side-avatar', autoFlow: true, fill: '$theme.accentBgColor', fillRole: 'accentBg', stroke: '$theme.primaryColor', strokeRole: 'primary', strokeWidth: 2, borderRadius: 60 },
          { id: 'el-side-contact-title', type: 'text', x: 25, y: 180, width: 190, height: 22, zIndex: 2, groupId: 'grp-side-contact', autoFlow: true, fontFamily: '$theme.headingFont', fontRole: 'heading', fontSize: 12, fontWeight: 'bold', color: '$theme.primaryColor', themeRole: 'primary', text: 'THÔNG TIN LIÊN HỆ' },
          { id: 'el-side-divider-1', type: 'shape', shapeType: 'line', x: 25, y: 206, width: 190, height: 1, zIndex: 2, groupId: 'grp-side-contact', autoFlow: true, stroke: '$theme.borderColor', strokeRole: 'border', strokeWidth: 1 },
          { id: 'el-contact-email', type: 'text', x: 25, y: 218, width: 190, height: 22, zIndex: 2, groupId: 'grp-side-contact', autoFlow: true, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 10, fontWeight: 'normal', color: '$theme.textColor', themeRole: 'body', placeholder: 'email@smartcv.vn', binding: { target: 'general.email', mode: 'two-way' } },
          { id: 'el-contact-phone', type: 'text', x: 25, y: 246, width: 190, height: 22, zIndex: 2, groupId: 'grp-side-contact', autoFlow: true, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 10, fontWeight: 'normal', color: '$theme.textColor', themeRole: 'body', placeholder: '0909 123 456', binding: { target: 'general.phone', mode: 'two-way' } },
          { id: 'el-contact-address', type: 'text', x: 25, y: 274, width: 190, height: 34, zIndex: 2, groupId: 'grp-side-contact', autoFlow: true, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 10, fontWeight: 'normal', color: '$theme.textColor', themeRole: 'body', placeholder: 'Quận 1, TP. Hồ Chí Minh', binding: { target: 'general.address', mode: 'two-way' } },
          { id: 'el-fullname', type: 'text', x: 275, y: 40, width: 470, height: 38, zIndex: 3, groupId: 'grp-main-header', autoFlow: true, fontFamily: '$theme.headingFont', fontRole: 'heading', fontSize: 25, fontWeight: 'bold', color: '$theme.headingColor', themeRole: 'heading', placeholder: 'HỌ VÀ TÊN ỨNG VIÊN', binding: { target: 'general.fullName', mode: 'two-way' } },
          { id: 'el-jobtitle', type: 'text', x: 275, y: 82, width: 470, height: 26, zIndex: 3, groupId: 'grp-main-header', autoFlow: true, fontFamily: '$theme.headingFont', fontRole: 'heading', fontSize: 14, fontWeight: '600', color: '$theme.primaryColor', themeRole: 'primary', placeholder: 'Chức danh / Vị trí ứng tuyển', binding: { target: 'general.jobTitle', mode: 'two-way' } },
          { id: 'el-main-divider-top', type: 'shape', shapeType: 'line', x: 275, y: 116, width: 470, height: 2, zIndex: 2, groupId: 'grp-main-header', autoFlow: true, stroke: '$theme.primaryColor', strokeRole: 'primary', strokeWidth: 2 },
          { id: 'el-sec-summary-title', type: 'text', x: 275, y: 132, width: 470, height: 22, zIndex: 3, groupId: 'grp-main-summary', autoFlow: true, fontFamily: '$theme.headingFont', fontRole: 'heading', fontSize: 13, fontWeight: 'bold', color: '$theme.primaryColor', themeRole: 'primary', text: 'MỤC TIÊU NGHỀ NGHIỆP' },
          { id: 'el-summary-body', type: 'text', x: 275, y: 158, width: 470, height: 58, zIndex: 3, groupId: 'grp-main-summary', autoFlow: true, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 11, fontWeight: 'normal', lineHeight: 1.55, color: '$theme.textColor', themeRole: 'body', placeholder: 'Tóm tắt kinh nghiệm phát triển kinh doanh, đối tác và định hướng nghề nghiệp...', binding: { target: 'general.summary', mode: 'two-way' } }
        ],
        flows: [
          {
            id: 'sidebar-flow',
            startY: 330,
            continuationStartY: 40,
            maxY: 1050,
            allowPagination: false,
            sections: [
              {
                sectionKey: 'skills',
                headerHeight: 38,
                sectionGap: 12,
                maxItemsTotal: 8,
                headerGroup: 'grp-side-skills-sec',
                headerElements: [
                  { id: 'el-side-skills-title', type: 'text', x: 25, yOffset: 0, width: 190, height: 22, zIndex: 2, fontFamily: '$theme.headingFont', fontRole: 'heading', fontSize: 12, fontWeight: 'bold', color: '$theme.primaryColor', themeRole: 'primary', text: 'KỸ NĂNG CHUYÊN MÔN' },
                  { id: 'el-side-divider-2', type: 'shape', shapeType: 'line', x: 25, yOffset: 26, width: 190, height: 1, zIndex: 2, stroke: '$theme.borderColor', strokeRole: 'border', strokeWidth: 1 }
                ],
                itemLayout: 'stack',
                itemHeight: 32,
                groupPrefix: 'grp-side-skill',
                itemElements: [
                  { id: 'el-side-skill-bg-{i}', type: 'shape', shapeType: 'rectangle', x: 25, yOffset: 0, width: 190, height: 26, zIndex: 2, fill: '$theme.accentBgColor', fillRole: 'accentBg', stroke: '$theme.borderColor', strokeRole: 'accentBorder', strokeWidth: 1, borderRadius: 4 },
                  { id: 'el-side-skill-{i}', type: 'text', x: 33, yOffset: 4, width: 174, height: 18, zIndex: 3, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 10.5, fontWeight: '600', color: '$theme.primaryColor', themeRole: 'primary', placeholder: 'Kỹ năng chuyên môn', binding: { target: 'sections.skills.items.{i}.name', mode: 'two-way' } }
                ]
              }
            ]
          },
          {
            id: 'main-flow',
            startY: 232,
            continuationStartY: 44,
            maxY: 1045,
            allowPagination: true,
            sections: [
              {
                sectionKey: 'experience',
                headerHeight: 38,
                sectionGap: 14,
                maxItemsPage1: 3,
                maxItemsPerPage: 4,
                continuationTitle: 'KINH NGHIỆM LÀM VIỆC (TIẾP THEO)',
                headerGroup: 'grp-main-exp-sec',
                headerElements: [
                  { id: 'el-sec-exp-title', type: 'text', x: 275, yOffset: 0, width: 470, height: 22, zIndex: 3, fontFamily: '$theme.headingFont', fontRole: 'heading', fontSize: 13, fontWeight: 'bold', color: '$theme.primaryColor', themeRole: 'primary', text: 'KINH NGHIỆM LÀM VIỆC' },
                  { id: 'el-exp-divider', type: 'shape', shapeType: 'line', x: 275, yOffset: 26, width: 470, height: 1, zIndex: 1, stroke: '$theme.borderColor', strokeRole: 'border', strokeWidth: 1 }
                ],
                itemLayout: 'stack',
                itemHeight: 122,
                groupPrefix: 'grp-exp',
                itemElements: [
                  { id: 'el-exp-{i}-role', type: 'text', x: 275, yOffset: 0, width: 325, height: 22, zIndex: 3, fontFamily: '$theme.headingFont', fontRole: 'heading', fontSize: 12, fontWeight: 'bold', color: '$theme.headingColor', themeRole: 'heading', placeholder: 'Vị trí công việc', binding: { target: 'sections.experience.items.{i}.role', mode: 'two-way' } },
                  { id: 'el-exp-{i}-time', type: 'text', x: 608, yOffset: 0, width: 137, height: 22, zIndex: 3, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 11, fontWeight: '600', textAlign: 'right', color: '$theme.mutedColor', themeRole: 'muted', placeholder: 'MM/YYYY - Hiện tại', binding: { target: 'sections.experience.items.{i}.time', mode: 'two-way' } },
                  { id: 'el-exp-{i}-company', type: 'text', x: 275, yOffset: 24, width: 470, height: 20, zIndex: 3, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 11, fontWeight: '600', color: '$theme.primaryColor', themeRole: 'primary', placeholder: 'Tên doanh nghiệp', binding: { target: 'sections.experience.items.{i}.company', mode: 'two-way' } },
                  { id: 'el-exp-{i}-desc', type: 'text', x: 275, yOffset: 46, width: 470, height: 66, zIndex: 3, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 11, fontWeight: 'normal', lineHeight: 1.5, color: '$theme.textColor', themeRole: 'body', placeholder: '• Mô tả trách nhiệm và thành tích đạt được...', binding: { target: 'sections.experience.items.{i}.desc', mode: 'two-way' } }
                ]
              },
              {
                sectionKey: 'education',
                headerHeight: 38,
                sectionGap: 14,
                maxItemsPerPage: 3,
                continuationTitle: 'QUÁ TRÌNH HỌC VẤN (TIẾP THEO)',
                headerGroup: 'grp-main-edu-sec',
                headerElements: [
                  { id: 'el-sec-edu-title', type: 'text', x: 275, yOffset: 0, width: 470, height: 22, zIndex: 3, fontFamily: '$theme.headingFont', fontRole: 'heading', fontSize: 13, fontWeight: 'bold', color: '$theme.primaryColor', themeRole: 'primary', text: 'HỌC VẤN & BẰNG CẤP' },
                  { id: 'el-edu-divider', type: 'shape', shapeType: 'line', x: 275, yOffset: 26, width: 470, height: 1, zIndex: 1, stroke: '$theme.borderColor', strokeRole: 'border', strokeWidth: 1 }
                ],
                itemLayout: 'stack',
                itemHeight: 76,
                groupPrefix: 'grp-edu',
                itemElements: [
                  { id: 'el-edu-{i}-school', type: 'text', x: 275, yOffset: 0, width: 325, height: 22, zIndex: 3, fontFamily: '$theme.headingFont', fontRole: 'heading', fontSize: 12, fontWeight: 'bold', color: '$theme.headingColor', themeRole: 'heading', placeholder: 'Tên trường Đại học', binding: { target: 'sections.education.items.{i}.school', mode: 'two-way' } },
                  { id: 'el-edu-{i}-time', type: 'text', x: 608, yOffset: 0, width: 137, height: 22, zIndex: 3, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 11, fontWeight: '600', textAlign: 'right', color: '$theme.mutedColor', themeRole: 'muted', placeholder: '2019 - 2023', binding: { target: 'sections.education.items.{i}.time', mode: 'two-way' } },
                  { id: 'el-edu-{i}-major', type: 'text', x: 275, yOffset: 24, width: 470, height: 20, zIndex: 3, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 11, fontWeight: '600', color: '$theme.primaryColor', themeRole: 'primary', placeholder: 'Chuyên ngành đào tạo', binding: { target: 'sections.education.items.{i}.major', mode: 'two-way' } },
                  { id: 'el-edu-{i}-desc', type: 'text', x: 275, yOffset: 46, width: 470, height: 22, zIndex: 3, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 11, fontWeight: 'normal', color: '$theme.textColor', themeRole: 'body', placeholder: 'Xếp loại tốt nghiệp • GPA', binding: { target: 'sections.education.items.{i}.desc', mode: 'two-way' } }
                ]
              }
            ]
          }
        ]
      }
    },
    {
      key: 'creative-timeline',
      name: 'Creative Timeline',
      category: 'Product / Marketing / Thiết kế',
      layoutType: 'single-column',
      description: 'Phong cách sáng tạo hiện đại với dải banner trên cùng và trục dọc timeline kết nối các mốc dự án, kinh nghiệm.',
      thumbnailSvg: `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 120 170" width="120" height="170" style="background:#ffffff;border:1px solid #e2e8f0;border-radius:4px;"><rect x="0" y="0" width="120" height="42" fill="#1e293b"/><circle cx="24" cy="21" r="12" fill="#6366f1"/><rect x="42" y="14" width="65" height="6" rx="1.5" fill="#ffffff"/><rect x="42" y="23" width="45" height="3" rx="1" fill="#c7d2fe"/><line x1="24" y1="52" x2="24" y2="160" stroke="#c7d2fe" stroke-width="1.5"/><circle cx="24" cy="62" r="3" fill="#6366f1"/><rect x="34" y="58" width="75" height="4" rx="1" fill="#0f172a"/><rect x="34" y="65" width="75" height="16" rx="1" fill="#f8fafc"/><circle cx="24" cy="98" r="3" fill="#6366f1"/><rect x="34" y="94" width="75" height="4" rx="1" fill="#0f172a"/><rect x="34" y="101" width="75" height="16" rx="1" fill="#f8fafc"/></svg>`,
      theme: {
        primaryColor: '#6366f1',
        headingColor: '#0f172a',
        textColor: '#334155',
        mutedColor: '#64748b',
        accentBgColor: '#eef2ff',
        bannerBgColor: '#1e293b',
        borderColor: '#c7d2fe',
        backgroundColor: '#ffffff',
        headingFont: 'Inter, sans-serif',
        bodyFont: 'Inter, sans-serif'
      },
      sampleData: {
        general: {
          fullName: 'Lê Hoàng Khánh Linh',
          jobTitle: 'Product Designer (UI/UX)',
          email: 'khanhlinh.ux@smartcv.vn',
          phone: '0987 654 321',
          address: 'Hà Nội, Việt Nam',
          summary: 'Chuyên viên thiết kế sản phẩm số tập trung vào nghiên cứu trải nghiệm người dùng, xây dựng hệ thống Design System đồng bộ và tối ưu tỷ lệ chuyển đổi trên nền tảng Web/Mobile.'
        },
        sections: {
          experience: {
            title: 'Kinh nghiệm làm việc',
            isVisible: true,
            items: [{ role: 'UI/UX Product Designer', company: 'Studio Sáng tạo PixelFlow', time: '06/2023 - Hiện tại', desc: '• Thiết kế luồng trải nghiệm người dùng và thư viện component dùng chung trên Figma cho sản phẩm SaaS.\n• Thực hiện kiểm thử khả dụng (Usability Testing) định kỳ để tinh chỉnh giao diện trực quan.' }]
          },
          education: {
            title: 'Học vấn & Bằng cấp',
            isVisible: true,
            items: [{ school: 'Đại học Kiến trúc Hà Nội', major: 'Thiết kế Đồ họa & Đa phương tiện', time: '2019 - 2023', desc: 'Tốt nghiệp loại Giỏi • Đồ án tốt nghiệp xuất sắc' }]
          },
          skills: {
            title: 'Kỹ năng chuyên môn',
            isVisible: true,
            items: [{ name: 'Figma / Design System' }, { name: 'User Research' }, { name: 'Wireframing & Prototyping' }, { name: 'HTML / CSS cơ bản' }]
          }
        }
      },
      blueprint: {
        pageSize: { widthPx: 794, heightPx: 1123 },
        pageBackground: '$theme.backgroundColor',
        continuationDecorations: [],
        staticElements: [
          { id: 'el-banner-bg', type: 'shape', shapeType: 'rectangle', x: 0, y: 0, width: 794, height: 140, zIndex: 1, isLocked: true, autoFlow: false, fill: '$theme.bannerBgColor', fillRole: 'bannerBg', stroke: '$theme.headingColor', strokeWidth: 0 },
          { id: 'el-avatar', type: 'shape', shapeType: 'rectangle', x: 50, y: 25, width: 90, height: 90, zIndex: 2, groupId: 'grp-banner-header', autoFlow: false, fill: '$theme.primaryColor', fillRole: 'primary', stroke: '#ffffff', strokeWidth: 3, borderRadius: 45 },
          { id: 'el-fullname', type: 'text', x: 165, y: 32, width: 575, height: 38, zIndex: 2, groupId: 'grp-banner-header', autoFlow: false, fontFamily: '$theme.headingFont', fontRole: 'heading', fontSize: 25, fontWeight: 'bold', color: '#ffffff', placeholder: 'HỌ VÀ TÊN ỨNG VIÊN', binding: { target: 'general.fullName', mode: 'two-way' } },
          { id: 'el-jobtitle', type: 'text', x: 165, y: 74, width: 575, height: 24, zIndex: 2, groupId: 'grp-banner-header', autoFlow: false, fontFamily: '$theme.headingFont', fontRole: 'heading', fontSize: 14, fontWeight: '600', color: '#c7d2fe', placeholder: 'Product Designer / Marketing Specialist', binding: { target: 'general.jobTitle', mode: 'two-way' } },
          { id: 'el-contact-email', type: 'text', x: 165, y: 102, width: 230, height: 20, zIndex: 2, groupId: 'grp-banner-header', autoFlow: false, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 11, fontWeight: 'normal', color: '#e2e8f0', placeholder: 'email@smartcv.vn', binding: { target: 'general.email', mode: 'two-way' } },
          { id: 'el-contact-phone', type: 'text', x: 405, y: 102, width: 150, height: 20, zIndex: 2, groupId: 'grp-banner-header', autoFlow: false, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 11, fontWeight: 'normal', color: '#e2e8f0', placeholder: '0987 654 321', binding: { target: 'general.phone', mode: 'two-way' } },
          { id: 'el-contact-address', type: 'text', x: 565, y: 102, width: 175, height: 20, zIndex: 2, groupId: 'grp-banner-header', autoFlow: false, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 11, fontWeight: 'normal', textAlign: 'right', color: '#e2e8f0', placeholder: 'Hà Nội, Việt Nam', binding: { target: 'general.address', mode: 'two-way' } },
          { id: 'el-sec-summary-title', type: 'text', x: 50, y: 160, width: 694, height: 22, zIndex: 3, groupId: 'grp-summary', autoFlow: true, fontFamily: '$theme.headingFont', fontRole: 'heading', fontSize: 13, fontWeight: 'bold', color: '$theme.primaryColor', themeRole: 'primary', text: 'TỔNG QUAN HỒ SƠ' },
          { id: 'el-summary-body', type: 'text', x: 50, y: 186, width: 694, height: 52, zIndex: 3, groupId: 'grp-summary', autoFlow: true, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 11, fontWeight: 'normal', lineHeight: 1.55, color: '$theme.textColor', themeRole: 'body', placeholder: 'Tóm tắt tư duy thiết kế sản phẩm, kinh nghiệm thực chiến và định hướng sáng tạo...', binding: { target: 'general.summary', mode: 'two-way' } }
        ],
        flows: [
          {
            id: 'main-flow',
            startY: 254,
            continuationStartY: 50,
            maxY: 1045,
            allowPagination: true,
            sections: [
              {
                sectionKey: 'experience',
                headerHeight: 34,
                sectionGap: 14,
                maxItemsPage1: 3,
                maxItemsPerPage: 4,
                continuationTitle: 'HÀNH TRÌNH SỰ NGHIỆP (TIẾP THEO)',
                headerGroup: 'grp-exp-sec',
                timelineAxis: { x: 75, stroke: '$theme.borderColor', strokeRole: 'accentBorder', strokeWidth: 2 },
                headerElements: [
                  { id: 'el-sec-exp-title', type: 'text', x: 50, yOffset: 0, width: 694, height: 22, zIndex: 3, fontFamily: '$theme.headingFont', fontRole: 'heading', fontSize: 13, fontWeight: 'bold', color: '$theme.primaryColor', themeRole: 'primary', text: 'HÀNH TRÌNH SỰ NGHIỆP' }
                ],
                itemLayout: 'stack',
                itemHeight: 118,
                groupPrefix: 'grp-exp',
                itemElements: [
                  { id: 'el-dot-{i}', type: 'shape', shapeType: 'rectangle', x: 69, yOffset: 4, width: 13, height: 13, zIndex: 3, fill: '$theme.primaryColor', fillRole: 'primary', stroke: '#ffffff', strokeWidth: 2, borderRadius: 7 },
                  { id: 'el-exp-{i}-role', type: 'text', x: 95, yOffset: 0, width: 440, height: 22, zIndex: 3, fontFamily: '$theme.headingFont', fontRole: 'heading', fontSize: 12, fontWeight: 'bold', color: '$theme.headingColor', themeRole: 'heading', placeholder: 'Vị trí công việc / Dự án', binding: { target: 'sections.experience.items.{i}.role', mode: 'two-way' } },
                  { id: 'el-exp-{i}-time', type: 'text', x: 545, yOffset: 0, width: 199, height: 22, zIndex: 3, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 11, fontWeight: '600', textAlign: 'right', color: '$theme.primaryColor', themeRole: 'primary', placeholder: 'MM/YYYY - Hiện tại', binding: { target: 'sections.experience.items.{i}.time', mode: 'two-way' } },
                  { id: 'el-exp-{i}-company', type: 'text', x: 95, yOffset: 24, width: 649, height: 20, zIndex: 3, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 11, fontWeight: '600', color: '$theme.mutedColor', themeRole: 'muted', placeholder: 'Tên Studio / Công ty', binding: { target: 'sections.experience.items.{i}.company', mode: 'two-way' } },
                  { id: 'el-exp-{i}-desc', type: 'text', x: 95, yOffset: 46, width: 649, height: 60, zIndex: 3, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 11, fontWeight: 'normal', lineHeight: 1.5, color: '$theme.textColor', themeRole: 'body', placeholder: '• Mô tả giải pháp thiết kế và tác động thực tế...', binding: { target: 'sections.experience.items.{i}.desc', mode: 'two-way' } }
                ]
              },
              {
                sectionKey: 'education',
                headerHeight: 34,
                sectionGap: 14,
                maxItemsPerPage: 3,
                continuationTitle: 'HỌC VẤN & ĐÀO TẠO (TIẾP THEO)',
                headerGroup: 'grp-edu-sec',
                headerElements: [
                  { id: 'el-sec-edu-title', type: 'text', x: 50, yOffset: 0, width: 694, height: 22, zIndex: 3, fontFamily: '$theme.headingFont', fontRole: 'heading', fontSize: 13, fontWeight: 'bold', color: '$theme.primaryColor', themeRole: 'primary', text: 'HỌC VẤN & ĐÀO TẠO' }
                ],
                itemLayout: 'stack',
                itemHeight: 74,
                groupPrefix: 'grp-edu',
                itemElements: [
                  { id: 'el-edu-{i}-school', type: 'text', x: 95, yOffset: 0, width: 440, height: 22, zIndex: 3, fontFamily: '$theme.headingFont', fontRole: 'heading', fontSize: 12, fontWeight: 'bold', color: '$theme.headingColor', themeRole: 'heading', placeholder: 'Tên trường Đại học / Học viện', binding: { target: 'sections.education.items.{i}.school', mode: 'two-way' } },
                  { id: 'el-edu-{i}-time', type: 'text', x: 545, yOffset: 0, width: 199, height: 22, zIndex: 3, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 11, fontWeight: '600', textAlign: 'right', color: '$theme.primaryColor', themeRole: 'primary', placeholder: '2019 - 2023', binding: { target: 'sections.education.items.{i}.time', mode: 'two-way' } },
                  { id: 'el-edu-{i}-major', type: 'text', x: 95, yOffset: 24, width: 649, height: 20, zIndex: 3, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 11, fontWeight: '600', color: '$theme.mutedColor', themeRole: 'muted', placeholder: 'Chuyên ngành thiết kế / truyền thông', binding: { target: 'sections.education.items.{i}.major', mode: 'two-way' } },
                  { id: 'el-edu-{i}-desc', type: 'text', x: 95, yOffset: 46, width: 649, height: 20, zIndex: 3, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 11, fontWeight: 'normal', color: '$theme.textColor', themeRole: 'body', placeholder: 'Thành tích nổi bật', binding: { target: 'sections.education.items.{i}.desc', mode: 'two-way' } }
                ]
              },
              {
                sectionKey: 'skills',
                headerHeight: 34,
                sectionGap: 12,
                maxItemsTotal: 12,
                headerGroup: 'grp-skills-sec',
                headerElements: [
                  { id: 'el-sec-skills-title', type: 'text', x: 50, yOffset: 0, width: 694, height: 22, zIndex: 3, fontFamily: '$theme.headingFont', fontRole: 'heading', fontSize: 13, fontWeight: 'bold', color: '$theme.primaryColor', themeRole: 'primary', text: 'CÔNG CỤ & KỸ NĂNG CHỦ ĐẠO' }
                ],
                itemLayout: 'grid',
                gridStartX: 50,
                gridMaxX: 744,
                colStepX: 174,
                rowStepY: 36,
                groupPrefix: 'grp-skill',
                itemElements: [
                  { id: 'el-skill-badge-{i}', type: 'shape', shapeType: 'rectangle', xOffset: 0, yOffset: 0, width: 164, height: 28, zIndex: 2, fill: '$theme.accentBgColor', fillRole: 'accentBg', stroke: '$theme.borderColor', strokeRole: 'accentBorder', strokeWidth: 1, borderRadius: 14 },
                  { id: 'el-skill-text-{i}', type: 'text', xOffset: 8, yOffset: 5, width: 148, height: 18, zIndex: 3, fontFamily: '$theme.bodyFont', fontRole: 'body', fontSize: 11, fontWeight: '600', textAlign: 'center', color: '$theme.primaryColor', themeRole: 'primary', placeholder: 'Kỹ năng', binding: { target: 'sections.skills.items.{i}.name', mode: 'two-way' } }
                ]
              }
            ]
          }
        ]
      }
    }
  ];

  // =========================================================================
  // 4. REGISTRY QUẢN LÝ MẪU & TƯƠNG THÍCH ĐỘNG VỚI BACKEND API
  // =========================================================================
  const registryMap = new Map();

  function createTemplateAdapter(rawDef) {
    const key = (rawDef.key || rawDef.metadata?.templateKey || '').trim();
    const meta = rawDef.metadata || {};
    const entry = {
      id: rawDef.id || 0,
      key: key,
      name: rawDef.name || meta.templateName || key,
      category: rawDef.category || meta.industryCategory || 'Đa ngành nghề',
      layoutType: rawDef.layoutType || meta.layoutType || 'single-column',
      badge: rawDef.badge || meta.badge || 'Chuẩn ATS',
      description: rawDef.description || meta.description || '',
      primaryFont: rawDef.primaryFont || meta.primaryFont || 'Inter, sans-serif',
      accentColor: rawDef.accentColor || meta.accentColor || '#2563eb',
      isPremium: !!(rawDef.isPremium ?? meta.isPremium),
      sortOrder: typeof (rawDef.sortOrder ?? meta.sortOrder) === 'number' ? (rawDef.sortOrder ?? meta.sortOrder) : 99,
      thumbnailUrl: rawDef.thumbnailUrl || meta.thumbnailUrl || '',
      thumbnailSvg: rawDef.thumbnailSvg || meta.thumbnailSvg || '',
      theme: normalizeTheme(rawDef.theme || {}),
      sampleData: rawDef.sampleData || null,
      blueprint: rawDef.blueprint || null,
      generateLayout: function (general, sections, maxPages = 3, themeOverride = null) {
        return compileBlueprint(entry, general, sections, maxPages, themeOverride);
      }
    };
    return entry;
  }

  function registerTemplate(rawDef) {
    if (!rawDef) return null;
    const key = (rawDef.key || rawDef.metadata?.templateKey || '').trim();
    if (!key) return null;

    const existing = registryMap.get(key.toLowerCase());
    // Nếu dữ liệu từ Server chưa có blueprint (ví dụ bản ghi cũ) thì giữ lại blueprint mặc định có sẵn
    const mergedDef = Object.assign({}, existing || {}, rawDef);
    if (!rawDef.blueprint && existing && existing.blueprint) {
      mergedDef.blueprint = existing.blueprint;
    }
    if (!rawDef.sampleData && existing && existing.sampleData) {
      mergedDef.sampleData = existing.sampleData;
    }
    if (!rawDef.theme && existing && existing.theme) {
      mergedDef.theme = existing.theme;
    }

    const adapted = createTemplateAdapter(mergedDef);
    registryMap.set(key.toLowerCase(), adapted);
    return adapted;
  }

  // Nạp sẵn 3 mẫu mặc định khi khởi tạo module (sortOrder 90+ để ưu tiên thứ tự từ Server)
  BUILTIN_BLUEPRINTS.forEach((bp, idx) => {
    registerTemplate(Object.assign({ sortOrder: 90 + idx }, bp));
  });

  async function syncTemplatesFromServer(apiUrl) {
    const endpoint = apiUrl || '/api/canvas-studio/templates';
    if (typeof fetch !== 'function') return getAllTemplates();
    try {
      const res = await fetch(endpoint, { headers: { 'Accept': 'application/json' } });
      if (!res.ok) return getAllTemplates();
      const payload = await res.json();
      if (payload && payload.success && Array.isArray(payload.templates)) {
        payload.templates.forEach((t, idx) => {
          registerTemplate(Object.assign({}, t, {
            sortOrder: typeof t.sortOrder === 'number' ? t.sortOrder : (idx + 1)
          }));
        });
      }
    } catch (err) {
      console.warn('[CanvasBlueprintEngine] Sử dụng bộ mẫu cục bộ do chưa đồng bộ được API:', err);
    }
    return getAllTemplates();
  }

  function getAllTemplates() {
    return Array.from(registryMap.values()).sort((a, b) => (a.sortOrder ?? 99) - (b.sortOrder ?? 99));
  }

  function getTemplate(key) {
    if (!key || typeof key !== 'string') return null;
    return registryMap.get(key.trim().toLowerCase()) || null;
  }

  return {
    A4_WIDTH: A4_WIDTH,
    A4_HEIGHT: A4_HEIGHT,
    DEFAULT_THEME: DEFAULT_THEME,
    deriveThemePalette: deriveThemePalette,
    normalizeTheme: normalizeTheme,
    resolveTokenValue: resolveTokenValue,
    applyDocumentTheme: applyDocumentTheme,
    normalizeSectionsList: normalizeSectionsList,
    compileBlueprint: compileBlueprint,
    serializeCanvasToBlueprint: serializeCanvasToBlueprint,
    registerTemplate: registerTemplate,
    syncTemplatesFromServer: syncTemplatesFromServer,
    getAllTemplates: getAllTemplates,
    getTemplate: getTemplate
  };
});
