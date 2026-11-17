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

  // Lấy giá trị lồng nhau từ đường dẫn dạng "general.fullName"
  function getNestedValue(obj, path) {
    if (!obj || !path) return undefined;
    const parts = path.split('.');
    let curr = obj;
    for (let i = 0; i < parts.length; i++) {
      if (curr === null || curr === undefined) return undefined;
      curr = curr[parts[i]];
    }
    return curr;
  }

  // Gán giá trị lồng nhau vào đối tượng theo đường dẫn
  function setNestedValue(obj, path, value) {
    if (!obj || !path) return;
    const parts = path.split('.');
    let curr = obj;
    for (let i = 0; i < parts.length - 1; i++) {
      const part = parts[i];
      if (!curr[part] || typeof curr[part] !== 'object') {
        curr[part] = {};
      }
      curr = curr[part];
    }
    curr[parts[parts.length - 1]] = value;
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
            const boundVal = getNestedValue({ general, sections }, runtimeEl.binding.target);
            if (boundVal !== undefined && typeof boundVal === 'string') {
              runtimeEl.text = boundVal;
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
        if (el.binding && el.binding.target && el.text !== undefined) {
          const rootState = { general, sections };
          setNestedValue(rootState, el.binding.target, el.text);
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
    getNestedValue: getNestedValue,
    setNestedValue: setNestedValue,
    toRuntimeState: toRuntimeState,
    toPersistenceEnvelope: toPersistenceEnvelope
  };
});
