/**
 * SmartCV Canvas Studio - Module: canvas-data-adapter.js (Phase 2)
 * Chuyển đổi hai chiều giữa Persistence Envelope và Runtime Model (canvas-studio).
 * Hỗ trợ:
 * 1. Mô hình dữ liệu 3 trạng thái: SampleData <-> Placeholder <-> User Data (không bao giờ lưu Placeholder vào DB).
 * 2. Chuẩn hóa sections linh hoạt (chấp nhận cả Array và Dictionary Object từ SampleData JSON).
 * 3. Bảo toàn thuộc tính Phase 2: Loose Grouping (groupId, autoFlow), Theme Roles (themeRole, fillRole, strokeRole, fontRole) và Theme Config.
 */

(function (root, factory) {
  if (typeof module === 'object' && module.exports) {
    module.exports = factory();
  } else {
    root.CanvasDataAdapter = factory();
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
    'general.github': 'github.com/username',
    'general.portfolio': 'portfolio.dev',
    'general.linkedin': 'linkedin.com/in/username',
    'general.summary': 'Tóm tắt mục tiêu nghề nghiệp, thế mạnh chuyên môn và định hướng phát triển bản thân.'
  };

  /**
   * Tra cứu chuỗi giữ chỗ (Placeholder) thông minh cho mọi trường binding (kể cả phần tử lặp trong sections)
   */
  function getPlaceholderForBinding(targetPath, explicitPlaceholder) {
    if (explicitPlaceholder && typeof explicitPlaceholder === 'string' && explicitPlaceholder.trim() !== '') {
      return explicitPlaceholder;
    }
    if (!targetPath || typeof targetPath !== 'string') return '';
    if (DEFAULT_PLACEHOLDERS[targetPath]) {
      return DEFAULT_PLACEHOLDERS[targetPath];
    }

    const lower = targetPath.toLowerCase();
    if (lower.endsWith('.role') || lower.endsWith('.position')) return 'Vị trí công việc';
    if (lower.endsWith('.company') || lower.endsWith('.organization')) return 'Tên công ty / Tổ chức';
    if (lower.endsWith('.school') || lower.endsWith('.institution')) return 'Tên trường Đại học / Cơ sở đào tạo';
    if (lower.endsWith('.major') || lower.endsWith('.degree')) return 'Chuyên ngành / Bằng cấp';
    if (lower.endsWith('.time') || lower.endsWith('.period') || lower.endsWith('.date')) return 'MM/YYYY - Hiện tại';
    if (lower.endsWith('.desc') || lower.endsWith('.description')) return '• Mô tả trách nhiệm và thành tích đạt được...';
    if (lower.endsWith('.level') || lower.endsWith('.detail')) return 'Mô tả mức độ thành thạo và ứng dụng thực tế';
    if (lower.includes('skills') && lower.endsWith('.name')) return 'Kỹ năng';
    if (lower.endsWith('.name') || lower.endsWith('.title')) return 'Tiêu đề mục';
    return '';
  }

  // Chuẩn hóa sections từ cả định dạng Dictionary Object lẫn Array sang chuẩn Array canonical
  function normalizeSectionsInput(rawSections) {
    if (Array.isArray(rawSections)) {
      return JSON.parse(JSON.stringify(rawSections));
    }
    if (rawSections && typeof rawSections === 'object') {
      return Object.keys(rawSections).map(key => {
        const sec = rawSections[key] || {};
        return {
          id: key.toLowerCase(),
          type: (sec.type || key).toLowerCase(),
          title: sec.title || key,
          isVisible: sec.isVisible !== false,
          items: Array.isArray(sec.items) ? JSON.parse(JSON.stringify(sec.items)) : []
        };
      });
    }
    return [];
  }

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

      if (Array.isArray(curr) && tokens[i - 1] === 'sections' && isNaN(token)) {
        const secKey = token.toLowerCase();
        curr = curr.find(s => s && (
          (s.id && s.id.toLowerCase() === secKey) ||
          (s.type && s.type.toLowerCase() === secKey)
        ));
        continue;
      }

      if (Array.isArray(curr) && !isNaN(token)) {
        curr = curr[parseInt(token, 10)];
        continue;
      }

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

      if (token === 'items' && !Array.isArray(curr[token])) {
        curr[token] = [];
      }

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
        if (curr.degree !== undefined || lastToken === 'degree') {
          curr.degree = value;
        }
      } else if (lastToken === 'school' || lastToken === 'institution' || lastToken === 'university') {
        curr.school = value;
      }
    }
  }

  /**
   * 1. Chuyển đổi từ Persistence Envelope sang Runtime State cho Canvas Studio
   */
  function toRuntimeState(persistedEnvelope) {
    if (!persistedEnvelope) return null;

    const general = persistedEnvelope.general ? JSON.parse(JSON.stringify(persistedEnvelope.general)) : {};
    const sections = normalizeSectionsInput(persistedEnvelope.sections);
    const metadata = persistedEnvelope.metadata ? JSON.parse(JSON.stringify(persistedEnvelope.metadata)) : {};
    const theme = persistedEnvelope.theme ? JSON.parse(JSON.stringify(persistedEnvelope.theme)) : null;

    const rawDesign = persistedEnvelope.designDocument || {};

    const pageSize = {
      widthMm: 210,
      heightMm: 297,
      widthPx: rawDesign.width || rawDesign.pageSize?.widthPx || 794,
      heightPx: rawDesign.height || rawDesign.pageSize?.heightPx || 1123
    };

    const runtimePages = (rawDesign.pages || []).map((p, idx) => {
      let bg = '#ffffff';
      if (typeof p.background === 'string') {
        bg = p.background;
      } else if (p.background && typeof p.background.color === 'string') {
        bg = p.background.color;
      }

      const elements = (p.elements || []).map(el => {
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

        // Bảo toàn các thuộc tính Phase 2: Loose Grouping, AutoFlow & Theme Roles
        if (el.groupId) runtimeEl.groupId = el.groupId;
        if (el.autoFlow !== undefined) runtimeEl.autoFlow = !!el.autoFlow;
        if (el.placeholder) runtimeEl.placeholder = el.placeholder;
        if (el.themeRole) runtimeEl.themeRole = el.themeRole;
        if (el.fillRole) runtimeEl.fillRole = el.fillRole;
        if (el.strokeRole) runtimeEl.strokeRole = el.strokeRole;
        if (el.fontRole) runtimeEl.fontRole = el.fontRole;
        if (el.sourceBlockId !== undefined && el.sourceBlockId !== null) runtimeEl.sourceBlockId = el.sourceBlockId;
        if (el.sourceBlockRole) runtimeEl.sourceBlockRole = el.sourceBlockRole;

        // Làm phẳng thuộc tính style lồng nhau nếu có
        if (el.style && typeof el.style === 'object') {
          if (el.style.fontFamily) runtimeEl.fontFamily = el.style.fontFamily;
          if (el.style.fontSize) runtimeEl.fontSize = el.style.fontSize;
          if (el.style.fontWeight) runtimeEl.fontWeight = el.style.fontWeight;
          if (el.style.fontStyle) runtimeEl.fontStyle = el.style.fontStyle;
          if (el.style.color) runtimeEl.color = el.style.color;
          if (el.style.backgroundColor) runtimeEl.backgroundColor = el.style.backgroundColor;
          if (el.style.fill) runtimeEl.fill = el.style.fill;
          if (el.style.stroke) runtimeEl.stroke = el.style.stroke;
          if (el.style.strokeWidth !== undefined) runtimeEl.strokeWidth = el.style.strokeWidth;
          if (el.style.strokeStyle) runtimeEl.strokeStyle = el.style.strokeStyle;
          if (el.style.borderRadius !== undefined) runtimeEl.borderRadius = el.style.borderRadius;
          if (el.style.textAlign) runtimeEl.textAlign = el.style.textAlign;
          if (el.style.lineHeight) runtimeEl.lineHeight = el.style.lineHeight;
          if (el.style.letterSpacing !== undefined) runtimeEl.letterSpacing = el.style.letterSpacing;
          if (el.style.textDecoration) runtimeEl.textDecoration = el.style.textDecoration;
          if (el.style.objectFit) runtimeEl.objectFit = el.style.objectFit;
          if (el.style.objectPosition) runtimeEl.objectPosition = el.style.objectPosition;
        }

        // Bổ sung các thuộc tính khai báo phẳng trên phần tử
        if (el.shapeType) runtimeEl.shapeType = el.shapeType;
        if (el.iconClass) runtimeEl.iconClass = el.iconClass;
        if (el.src) runtimeEl.src = el.src;
        if (el.text !== undefined) runtimeEl.text = el.text;
        if (Array.isArray(el.runs) && el.runs.length > 0) {
          runtimeEl.runs = JSON.parse(JSON.stringify(el.runs));
        }
        if (el.fontFamily && !runtimeEl.fontFamily) runtimeEl.fontFamily = el.fontFamily;
        if (el.fontSize && !runtimeEl.fontSize) runtimeEl.fontSize = el.fontSize;
        if (el.fontWeight && !runtimeEl.fontWeight) runtimeEl.fontWeight = el.fontWeight;
        if (el.fontStyle && !runtimeEl.fontStyle) runtimeEl.fontStyle = el.fontStyle;
        if (el.textAlign && !runtimeEl.textAlign) runtimeEl.textAlign = el.textAlign;
        if (el.lineHeight && !runtimeEl.lineHeight) runtimeEl.lineHeight = el.lineHeight;
        if (el.letterSpacing !== undefined && runtimeEl.letterSpacing === undefined) runtimeEl.letterSpacing = el.letterSpacing;
        if (el.textDecoration && !runtimeEl.textDecoration) runtimeEl.textDecoration = el.textDecoration;
        if (el.color && !runtimeEl.color) runtimeEl.color = el.color;
        if (el.backgroundColor && !runtimeEl.backgroundColor) runtimeEl.backgroundColor = el.backgroundColor;
        if (el.fill && !runtimeEl.fill) runtimeEl.fill = el.fill;
        if (el.stroke && !runtimeEl.stroke) runtimeEl.stroke = el.stroke;
        if (el.strokeWidth !== undefined && runtimeEl.strokeWidth === undefined) runtimeEl.strokeWidth = el.strokeWidth;
        if (el.strokeStyle && !runtimeEl.strokeStyle) runtimeEl.strokeStyle = el.strokeStyle;
        if (el.borderRadius !== undefined && runtimeEl.borderRadius === undefined) runtimeEl.borderRadius = el.borderRadius;
        if (el.objectFit && !runtimeEl.objectFit) runtimeEl.objectFit = el.objectFit;
        if (el.objectPosition && !runtimeEl.objectPosition) runtimeEl.objectPosition = el.objectPosition;

        // Xử lý 3-state Data Binding: UserData -> Placeholder -> Empty
        if (el.binding) {
          runtimeEl.binding = JSON.parse(JSON.stringify(el.binding));

          if (runtimeEl.binding.target) {
            const boundVal = getNestedValue({ general, sections }, runtimeEl.binding.target);
            const fallbackPlaceholder = getPlaceholderForBinding(runtimeEl.binding.target, runtimeEl.placeholder);
            if (fallbackPlaceholder && !runtimeEl.placeholder) {
              runtimeEl.placeholder = fallbackPlaceholder;
            }

            if (boundVal !== undefined && typeof boundVal === 'string' && boundVal.trim() !== '') {
              runtimeEl.text = cleanHtmlString(boundVal);
              runtimeEl.isPlaceholder = false;
            } else if (fallbackPlaceholder) {
              runtimeEl.text = fallbackPlaceholder;
              runtimeEl.isPlaceholder = true;
            } else {
              runtimeEl.text = runtimeEl.text || '';
              runtimeEl.isPlaceholder = !!el.isPlaceholder;
            }
          }
        } else if (el.isPlaceholder === true && runtimeEl.placeholder) {
          runtimeEl.text = runtimeEl.placeholder;
          runtimeEl.isPlaceholder = true;
        }

        // Chỉ giữ runs khi khớp chính xác với nội dung text sau khi bind dữ liệu (tránh lệch nếu nguồn text ngoài đã đổi)
        if (runtimeEl.isPlaceholder || !Array.isArray(runtimeEl.runs) || runtimeEl.runs.length === 0) {
          delete runtimeEl.runs;
        } else {
          const decodeRun = (s) => typeof s === 'string'
            ? s.replace(/&amp;/g, '&').replace(/&lt;/g, '<').replace(/&gt;/g, '>').replace(/&quot;/g, '"').replace(/&#39;/g, "'")
            : '';
          const joinedRuns = runtimeEl.runs.map(r => decodeRun(r?.t || '')).join('');
          const normalizedPlain = decodeRun(runtimeEl.text || '');
          if (joinedRuns !== normalizedPlain) {
            delete runtimeEl.runs;
          }
        }

        return runtimeEl;
      });

      return {
        id: p.id || `page-${idx + 1}`,
        pageIndex: p.pageNumber || p.pageIndex || (idx + 1),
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
      metadata: metadata,
      theme: theme
    };
  }

  /**
   * 2. Chuyển đổi từ Runtime State sang Persistence Envelope để lưu xuống Server
   */
  function toPersistenceEnvelope(runtimeDocument, generalData, sectionsData, metaData, themeData, unplacedItemsData) {
    const general = generalData ? JSON.parse(JSON.stringify(generalData)) : {};
    const sections = normalizeSectionsInput(sectionsData);
    const meta = metaData ? JSON.parse(JSON.stringify(metaData)) : {};

    const pages = (runtimeDocument?.pages || []).map((p, idx) => {
      const elements = (p.elements || []).map(el => {
        let isPlaceholder = false;
        if (el.binding && el.binding.target && el.text !== undefined) {
          const targetPath = el.binding.target;
          const resolvedPlaceholder = getPlaceholderForBinding(targetPath, el.placeholder);
          isPlaceholder = el.isPlaceholder === true || (!!resolvedPlaceholder && el.text === resolvedPlaceholder);

          // Bảo vệ nghiêm ngặt: Nếu đang ở trạng thái Placeholder, ghi chuỗi rỗng "" vào general/sections, tuyệt đối không lưu chữ gợi ý!
          const rootState = { general, sections };
          if (isPlaceholder) {
            const existingVal = getNestedValue(rootState, targetPath);
            if (existingVal === resolvedPlaceholder) {
              setNestedValue(rootState, targetPath, '');
            }
          } else {
            setNestedValue(rootState, targetPath, el.text);
          }
        } else if (el.isPlaceholder === true) {
          isPlaceholder = true;
        }

        const style = {};
        if (el.fontFamily) style.fontFamily = el.fontFamily;
        if (el.fontSize) style.fontSize = el.fontSize;
        if (el.fontWeight) style.fontWeight = el.fontWeight;
        if (el.fontStyle) style.fontStyle = el.fontStyle;
        if (el.color) style.color = el.color;
        if (el.backgroundColor) style.backgroundColor = el.backgroundColor;
        if (el.fill) style.fill = el.fill;
        if (el.stroke) style.stroke = el.stroke;
        if (el.strokeWidth !== undefined) style.strokeWidth = el.strokeWidth;
        if (el.strokeStyle) style.strokeStyle = el.strokeStyle;
        if (el.borderRadius !== undefined) style.borderRadius = el.borderRadius;
        if (el.textAlign) style.textAlign = el.textAlign;
        if (el.lineHeight) style.lineHeight = el.lineHeight;
        if (el.letterSpacing !== undefined) style.letterSpacing = el.letterSpacing;
        if (el.textDecoration) style.textDecoration = el.textDecoration;
        if (el.objectFit) style.objectFit = el.objectFit;
        if (el.objectPosition) style.objectPosition = el.objectPosition;

        const persistedEl = {
          id: el.id,
          type: el.type,
          x: Math.round((el.x || 0) * 100) / 100,
          y: Math.round((el.y || 0) * 100) / 100,
          width: Math.max(1, Math.round((el.width || 100) * 100) / 100),
          height: Math.max(1, Math.round((el.height || 50) * 100) / 100),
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
        if (!isPlaceholder && Array.isArray(el.runs) && el.runs.length > 0) {
          persistedEl.runs = JSON.parse(JSON.stringify(el.runs));
        }
        if (el.placeholder) persistedEl.placeholder = el.placeholder;
        if (isPlaceholder) persistedEl.isPlaceholder = true;
        if (el.groupId) persistedEl.groupId = el.groupId;
        if (el.autoFlow !== undefined) persistedEl.autoFlow = !!el.autoFlow;
        if (el.themeRole) persistedEl.themeRole = el.themeRole;
        if (el.fillRole) persistedEl.fillRole = el.fillRole;
        if (el.strokeRole) persistedEl.strokeRole = el.strokeRole;
        if (el.fontRole) persistedEl.fontRole = el.fontRole;
        if (el.sourceBlockId !== undefined && el.sourceBlockId !== null) persistedEl.sourceBlockId = el.sourceBlockId;
        if (el.sourceBlockRole) persistedEl.sourceBlockRole = el.sourceBlockRole;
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

    // Sinh phép chiếu (Projections) cấp root cho AI Search / ATS / Portfolio
    const rootSkills = [];
    const rootWork = [];

    sections.forEach(sec => {
      const secId = (sec.id || sec.type || '').toLowerCase();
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
    if (!meta.templateKey) meta.templateKey = 'modern-minimalist';

    const envelope = {
      schemaVersion: 2,
      editor: 'canvas',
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

    if (themeData && typeof themeData === 'object') {
      envelope.theme = JSON.parse(JSON.stringify(themeData));
    }
    if (Array.isArray(unplacedItemsData) && unplacedItemsData.length > 0) {
      envelope.unplacedItems = JSON.parse(JSON.stringify(unplacedItemsData));
    }

    return envelope;
  }

  return {
    DEFAULT_PLACEHOLDERS: DEFAULT_PLACEHOLDERS,
    getPlaceholderForBinding: getPlaceholderForBinding,
    normalizeSectionsInput: normalizeSectionsInput,
    parsePathTokens: parsePathTokens,
    getNestedValue: getNestedValue,
    setNestedValue: setNestedValue,
    toRuntimeState: toRuntimeState,
    toPersistenceEnvelope: toPersistenceEnvelope
  };
});
