/**
 * SmartCV - Beta Designer Adapter (SMARTCV-50 Giai đoạn 6)
 * Chuyển đổi hai chiều giữa Persistence Envelope (chuẩn Stage 0) và Runtime Model (beta-designer.js).
 * Đảm bảo đồng bộ binding hai chiều với general/sections và cấu trúc phẳng/lồng style.
 */

(function (root, factory) {
  if (typeof module === 'object' && module.exports) {
    module.exports = factory();
  } else {
    root.BetaDesignerAdapter = factory();
  }
})(typeof self !== 'undefined' ? self : this, function () {
  'use strict';

  // Danh sách placeholder mặc định chuẩn (chỉ dùng hiển thị trên Canvas, không lưu ngược vào DB)
  const DEFAULT_PLACEHOLDERS = {
    'general.fullName': 'HỌ VÀ TÊN ỨNG VIÊN',
    'general.jobTitle': 'Chức danh / Vị trí ứng tuyển',
    'general.email': 'email@example.com',
    'general.phone': '0912 345 678',
    'general.address': 'Hà Nội, Việt Nam',
    'general.summary': 'Tóm tắt mục tiêu nghề nghiệp, thế mạnh chuyên môn và định hướng phát triển bản thân.'
  };

  // Làm sạch các thẻ HTML thô và thực thể HTML từ Vue Builder Rich-Text
  function cleanHtmlString(str) {
    if (!str || typeof str !== 'string') return str;
    return str
      .replace(/<br\s*[\/]?>/gi, '\n')
      .replace(/<\/div>\s*<div>/gi, '\n')
      .replace(/<div>/gi, '\n')
      .replace(/<\/div>/gi, '')
      .replace(/<\/p>\s*<p>/gi, '\n')
      .replace(/<p>/gi, '')
      .replace(/<\/p>/gi, '\n')
      .replace(/&amp;/g, '&')
      .replace(/&lt;/g, '<')
      .replace(/&gt;/g, '>')
      .replace(/&quot;/g, '"')
      .replace(/&#39;/g, "'")
      .replace(/&nbsp;/g, ' ')
      .replace(/<[^>]*>/g, '')
      .replace(/\n{3,}/g, '\n\n')
      .trim();
  }

  // Chuẩn hóa đường dẫn binding sang danh sách token
  function parsePathTokens(path) {
    if (!path) return [];
    // Hỗ trợ cả sections[id='experience'].items[0].role hoặc sections.experience.items.0.role
    const normalized = path
      .replace(/\[(?:id=['"]?)?([^'"\]]+)['"]?\]/g, '.$1')
      .replace(/\.+/g, '.');
    return normalized.split('.').filter(Boolean);
  }

  // Lấy giá trị lồng nhau từ đường dẫn dạng "general.fullName" hoặc "sections.experience.items.0.role"
  function getNestedValue(rootObj, path) {
    if (!rootObj || !path) return undefined;
    const tokens = parsePathTokens(path);
    let curr = rootObj;

    for (let i = 0; i < tokens.length; i++) {
      if (curr === null || curr === undefined) return undefined;
      const token = tokens[i];

      // Nếu đang ở mảng sections và token tiếp theo là chuỗi tên section (kinh nghiệm, kỹ năng...)
      if (Array.isArray(curr) && tokens[i - 1] === 'sections' && isNaN(token)) {
        const secKey = token.toLowerCase();
        curr = curr.find(s => s && (
          (s.id && s.id.toLowerCase() === secKey) ||
          (s.type && s.type.toLowerCase() === secKey)
        ));
        continue;
      }

      // Nếu đang ở mảng items và token là chỉ số số (0, 1, 2...)
      if (Array.isArray(curr) && !isNaN(token)) {
        curr = curr[parseInt(token, 10)];
        continue;
      }

      // Nếu là item đối tượng và đang truy vấn các trường kinh nghiệm / học vấn / kỹ năng có alias
      if (typeof curr === 'object' && !Array.isArray(curr) && i === tokens.length - 1) {
        if (token === 'role' || token === 'position' || token === 'title') {
          return curr.role || curr.position || curr.title || '';
        }
        if (token === 'company' || token === 'organization' || token === 'subtitle') {
          return curr.company || curr.organization || curr.subtitle || '';
        }
        if (token === 'time' || token === 'period' || token === 'date') {
          return curr.time || curr.period || curr.date || '';
        }
        if (token === 'desc' || token === 'description') {
          return curr.desc || curr.description || '';
        }
        if (token === 'name') {
          return curr.name || curr.title || '';
        }
        if (token === 'major' || token === 'degree') {
          return curr.major || curr.degree || '';
        }
        if (token === 'school' || token === 'institution' || token === 'university') {
          return curr.school || curr.institution || curr.university || '';
        }
      }

      curr = curr[token];
    }
    return curr;
  }

  // Gán giá trị lồng nhau vào đối tượng theo đường dẫn
  function setNestedValue(rootObj, path, value) {
    if (!rootObj || !path) return;
    const tokens = parsePathTokens(path);
    let curr = rootObj;

    for (let i = 0; i < tokens.length - 1; i++) {
      const token = tokens[i];
      const nextToken = tokens[i + 1];

      // Nếu đang ở mảng sections và muốn gán vào section cụ thể
      if (Array.isArray(curr) && tokens[i - 1] === 'sections' && isNaN(token)) {
        const secKey = token.toLowerCase();
        let foundSec = curr.find(s => s && (
          (s.id && s.id.toLowerCase() === secKey) ||
          (s.type && s.type.toLowerCase() === secKey)
        ));
        if (!foundSec) {
          foundSec = { id: secKey, type: secKey, title: token, isVisible: true, items: [] };
          curr.push(foundSec);
        }
        curr = foundSec;
        continue;
      }

      // Nếu chuẩn bị đi vào items dạng mảng
      if (token === 'items' && !Array.isArray(curr[token])) {
        curr[token] = [];
      }

      // Nếu truy cập phần tử trong mảng items theo index
      if (Array.isArray(curr) && !isNaN(token)) {
        const idx = parseInt(token, 10);
        while (curr.length <= idx) {
          curr.push({});
        }
        curr = curr[idx];
        continue;
      }

      if (!curr[token] || typeof curr[token] !== 'object') {
        curr[token] = !isNaN(nextToken) ? [] : {};
      }
      curr = curr[token];
    }

    const lastToken = tokens[tokens.length - 1];
    if (curr && typeof curr === 'object') {
      curr[lastToken] = value;

      // Đồng bộ canonical và aliases tương ứng
      if (lastToken === 'role' || lastToken === 'position' || lastToken === 'title') {
        curr.role = value;
        curr.position = value;
        curr.title = value;
      } else if (lastToken === 'time' || lastToken === 'period') {
        curr.time = value;
        curr.period = value;
      } else if (lastToken === 'desc' || lastToken === 'description') {
        curr.desc = value;
        curr.description = value;
      } else if (lastToken === 'name') {
        curr.name = value;
      } else if (lastToken === 'major' || lastToken === 'degree') {
        curr.major = value;
        // Bảo vệ Stage 0: Nếu trường degree sẵn có hoặc đang bind trực tiếp vào degree thì đồng bộ hai chiều,
        // không tự ý tạo thêm key thừa nếu đối tượng gốc chỉ dùng major canonical
        if (curr.degree !== undefined || lastToken === 'degree') {
          curr.degree = value;
        }
      } else if (lastToken === 'school' || lastToken === 'institution' || lastToken === 'university') {
        curr.school = value;
      }
    }
  }

  /**
   * 1. Chuyển đổi từ Persistence Envelope (Stage 0) sang Runtime State cho Canvas
   */
  function toRuntimeState(persistedEnvelope) {
    if (!persistedEnvelope) return null;

    const general = persistedEnvelope.general ? JSON.parse(JSON.stringify(persistedEnvelope.general)) : {};
    const sections = Array.isArray(persistedEnvelope.sections) ? JSON.parse(JSON.stringify(persistedEnvelope.sections)) : [];
    const metadata = persistedEnvelope.metadata ? JSON.parse(JSON.stringify(persistedEnvelope.metadata)) : {};

    const rawDesign = persistedEnvelope.designDocument || {};

    // Chuẩn hóa khổ giấy runtime
    const pageSize = {
      widthMm: 210,
      heightMm: 297,
      widthPx: rawDesign.width || 794,
      heightPx: rawDesign.height || 1123
    };

    const runtimePages = (rawDesign.pages || []).map((p, idx) => {
      // Chuẩn hóa background: Nếu là object { color: "..." } thì trích xuất chuỗi
      let bg = '#ffffff';
      if (typeof p.background === 'string') {
        bg = p.background;
      } else if (p.background && typeof p.background.color === 'string') {
        bg = p.background.color;
      }

      const elements = (p.elements || []).map(el => {
        // Sao chép thuộc tính gốc
        const runtimeEl = {
          id: el.id,
          type: el.type,
          x: el.x || 0,
          y: el.y || 0,
          width: el.width || 100,
          height: el.height || 50,
          zIndex: el.zIndex || 1,
          rotation: el.rotation || 0,
          isLocked: !!el.isLocked,
          isHidden: !!el.isHidden,
          opacity: el.opacity !== undefined ? el.opacity : 100
        };

        // Làm phẳng thuộc tính style lồng nhau nếu có
        if (el.style && typeof el.style === 'object') {
          if (el.style.fontFamily) runtimeEl.fontFamily = el.style.fontFamily;
          if (el.style.fontSize) runtimeEl.fontSize = el.style.fontSize;
          if (el.style.fontWeight) runtimeEl.fontWeight = el.style.fontWeight;
          if (el.style.fontStyle) runtimeEl.fontStyle = el.style.fontStyle;
          if (el.style.color) runtimeEl.color = el.style.color;
          if (el.style.fill) runtimeEl.fill = el.style.fill;
          if (el.style.stroke) runtimeEl.stroke = el.style.stroke;
          if (el.style.strokeWidth) runtimeEl.strokeWidth = el.style.strokeWidth;
          if (el.style.borderRadius) runtimeEl.borderRadius = el.style.borderRadius;
          if (el.style.textAlign) runtimeEl.textAlign = el.style.textAlign;
          if (el.style.lineHeight) runtimeEl.lineHeight = el.style.lineHeight;
          if (el.style.textDecoration) runtimeEl.textDecoration = el.style.textDecoration;
          if (el.style.objectFit) runtimeEl.objectFit = el.style.objectFit;
        }

        // Bổ sung các thuộc tính đặc thù của element type nếu khai báo phẳng
        if (el.shapeType) runtimeEl.shapeType = el.shapeType;
        if (el.iconClass) runtimeEl.iconClass = el.iconClass;
        if (el.src) runtimeEl.src = el.src;
        if (el.text !== undefined) runtimeEl.text = el.text;
        if (el.fontSize && !runtimeEl.fontSize) runtimeEl.fontSize = el.fontSize;
        if (el.color && !runtimeEl.color) runtimeEl.color = el.color;
        if (el.fill && !runtimeEl.fill) runtimeEl.fill = el.fill;
        if (el.stroke && !runtimeEl.stroke) runtimeEl.stroke = el.stroke;
        if (el.strokeWidth && !runtimeEl.strokeWidth) runtimeEl.strokeWidth = el.strokeWidth;
        if (el.borderRadius && !runtimeEl.borderRadius) runtimeEl.borderRadius = el.borderRadius;

        // Giữ thông tin two-way data binding
        if (el.binding) {
          runtimeEl.binding = JSON.parse(JSON.stringify(el.binding));

          // Nạp dữ liệu ban đầu từ nguồn chuẩn canonical (general / sections)
          if (runtimeEl.binding.target) {
            let boundVal = getNestedValue({ general, sections }, runtimeEl.binding.target);
            if (boundVal !== undefined && typeof boundVal === 'string' && boundVal.trim() !== '') {
              runtimeEl.text = cleanHtmlString(boundVal);
              runtimeEl.isPlaceholder = false;
            } else {
              // Tiêu chí hiển thị: Tự động gán placeholder giữ chỗ khi trường rỗng để tránh tàng hình trên Canvas
              const defaultPlaceholder = DEFAULT_PLACEHOLDERS[runtimeEl.binding.target];
              if (defaultPlaceholder && (!runtimeEl.text || runtimeEl.text.trim() === '')) {
                runtimeEl.text = defaultPlaceholder;
                runtimeEl.isPlaceholder = true;
              } else if (!runtimeEl.text) {
                runtimeEl.text = '';
                runtimeEl.isPlaceholder = false;
              }
            }
          }
        }

        return runtimeEl;
      });

      return {
        id: p.id || `page-${idx + 1}`,
        pageIndex: p.pageNumber || (idx + 1),
        background: bg,
        isLocked: !!p.isLocked,
        elements: elements
      };
    });

    return {
      documentData: {
        pageSize: pageSize,
        pages: runtimePages
      },
      general: general,
      sections: sections,
      metadata: metadata
    };
  }

  /**
   * 2. Chuyển đổi từ Runtime State sang Persistence Envelope (Stage 0)
   */
  function toPersistenceEnvelope(runtimeDocument, generalData, sectionsData, metaData) {
    const general = generalData ? JSON.parse(JSON.stringify(generalData)) : {};
    const sections = Array.isArray(sectionsData) ? JSON.parse(JSON.stringify(sectionsData)) : [];
    const meta = metaData ? JSON.parse(JSON.stringify(metaData)) : {};

    const pages = (runtimeDocument?.pages || []).map((p, idx) => {
      const elements = (p.elements || []).map(el => {
        // Đồng bộ ngược hai chiều: Nếu phần tử có binding và là text, ghi ngược về general/sections
        let isPlaceholder = false;
        if (el.binding && el.binding.target && el.text !== undefined) {
          const targetPath = el.binding.target;
          const defaultPlaceholder = DEFAULT_PLACEHOLDERS[targetPath];
          isPlaceholder = el.isPlaceholder === true || (defaultPlaceholder && el.text === defaultPlaceholder);

          // Tiêu chí bảo vệ: Nếu là placeholder thì TUYỆT ĐỐI không ghi ngược placeholder text vào general/sections
          if (!isPlaceholder) {
            const rootState = { general, sections };
            setNestedValue(rootState, targetPath, el.text);
          }
        }

        // Đóng gói style lồng nhau
        const style = {};
        if (el.fontFamily) style.fontFamily = el.fontFamily;
        if (el.fontSize) style.fontSize = el.fontSize;
        if (el.fontWeight) style.fontWeight = el.fontWeight;
        if (el.fontStyle) style.fontStyle = el.fontStyle;
        if (el.color) style.color = el.color;
        if (el.fill) style.fill = el.fill;
        if (el.stroke) style.stroke = el.stroke;
        if (el.strokeWidth) style.strokeWidth = el.strokeWidth;
        if (el.borderRadius) style.borderRadius = el.borderRadius;
        if (el.textAlign) style.textAlign = el.textAlign;
        if (el.lineHeight) style.lineHeight = el.lineHeight;
        if (el.textDecoration) style.textDecoration = el.textDecoration;
        if (el.objectFit) style.objectFit = el.objectFit;

        const persistedEl = {
          id: el.id,
          type: el.type,
          x: el.x || 0,
          y: el.y || 0,
          width: el.width || 100,
          height: el.height || 50,
          zIndex: el.zIndex || 1,
          rotation: el.rotation || 0,
          isLocked: !!el.isLocked,
          isHidden: !!el.isHidden,
          opacity: el.opacity !== undefined ? el.opacity : 100,
          style: style
        };

        if (el.shapeType) persistedEl.shapeType = el.shapeType;
        if (el.iconClass) persistedEl.iconClass = el.iconClass;
        if (el.src) persistedEl.src = el.src;
        if (el.text !== undefined) persistedEl.text = el.text;
        if (el.binding) persistedEl.binding = JSON.parse(JSON.stringify(el.binding));

        return persistedEl;
      });

      return {
        id: p.id,
        pageNumber: p.pageIndex || (idx + 1),
        background: { color: p.background || '#ffffff' },
        isLocked: !!p.isLocked,
        elements: elements
      };
    });

    // Sinh phép chiếu (Projections) cấp root
    const rootSkills = [];
    const rootWork = [];

    sections.forEach(sec => {
      const secId = (sec.id || '').toLowerCase();
      const items = Array.isArray(sec.items) ? sec.items : [];

      if (secId.includes('skill')) {
        items.forEach(it => {
          if (it.name || it.title) {
            rootSkills.push({
              name: it.name || it.title,
              level: it.level || 'Thành thạo'
            });
          }
        });
      }

      if (secId.includes('exp') || secId.includes('work')) {
        items.forEach(it => {
          const role = it.role || it.position || it.title || '';
          const desc = it.desc || it.description || '';
          const company = it.company || it.subtitle || '';
          const time = it.time || it.period || it.date || '';

          // Gán cả canonical và alias
          it.role = role;
          it.position = role;
          it.company = company;
          it.time = time;
          it.period = time;
          it.desc = desc;
          it.description = desc;

          if (role || desc) {
            rootWork.push({
              position: role,
              summary: desc
            });
          }
        });
      }
    });

    meta.updatedAt = new Date().toISOString();
    if (!meta.templateKey) meta.templateKey = 'canvas-modern-clean';

    return {
      schemaVersion: 1,
      editor: 'canvas-beta',
      general: general,
      skills: rootSkills,
      work: rootWork,
      sections: sections,
      designDocument: {
        pageSize: 'A4',
        width: 794,
        height: 1123,
        unit: 'px',
        pages: pages
      },
      metadata: meta
    };
  }

  return {
    DEFAULT_PLACEHOLDERS: DEFAULT_PLACEHOLDERS,
    parsePathTokens: parsePathTokens,
    getNestedValue: getNestedValue,
    setNestedValue: setNestedValue,
    toRuntimeState: toRuntimeState,
    toPersistenceEnvelope: toPersistenceEnvelope
  };
});
