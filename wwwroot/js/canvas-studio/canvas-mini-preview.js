  /**
 * SmartCV Canvas Studio - Module: canvas-mini-preview.js
 * Dựng Live Mini A4 Preview trực tiếp từ Blueprint + Theme + SampleData chuẩn tỷ lệ A4 (794x1123px -> 210:297).
 * Dùng chung cho cả Kho Mẫu (/Resume/CanvasTemplates) và tab Đổi mẫu trong Canvas Studio (100% WYSIWYG, không viền trắng thừa).
 */
(function (root, factory) {
  const api = factory(root);
  if (typeof module === 'object' && module.exports) {
    module.exports = api;
  }
  if (root) {
    root.CanvasMiniPreview = api;
  }
})(typeof globalThis !== 'undefined' ? globalThis : this, function (root) {
  'use strict';

  const A4_WIDTH = 794;
  const A4_HEIGHT = 1123;

  // Chuẩn hóa sections từ sampleData (hỗ trợ cả Object dictionary lẫn Array)
  function normalizeSampleSections(rawSections) {
    if (root && root.CanvasDataAdapter && typeof root.CanvasDataAdapter.normalizeSectionsInput === 'function') {
      return root.CanvasDataAdapter.normalizeSectionsInput(rawSections);
    }
    if (Array.isArray(rawSections)) {
      return JSON.parse(JSON.stringify(rawSections));
    }
    if (rawSections && typeof rawSections === 'object') {
      return Object.keys(rawSections).map(function (key) {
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

  /**
   * Biên dịch dữ liệu mẫu của 1 template thành Trang 1 A4 (794x1123px).
   * Tái sử dụng 100% CanvasTemplatesRegistry.compileBlueprint của Studio.
   */
  function compileSampleFirstPage(rawTemplate, registryOverride) {
    const registry = registryOverride || (root && root.CanvasTemplatesRegistry);
    if (!registry || !rawTemplate) return null;

    let adapter = null;
    if (rawTemplate.blueprint) {
      adapter = registry.registerTemplate ? registry.registerTemplate(rawTemplate) : rawTemplate;
    } else if (rawTemplate.key && registry.getTemplate) {
      adapter = registry.getTemplate(rawTemplate.key);
    }
    if (!adapter || !adapter.blueprint) return null;

    const sample = adapter.sampleData || rawTemplate.sampleData || {};
    const general = sample.general ? JSON.parse(JSON.stringify(sample.general)) : {};
    const sections = normalizeSampleSections(sample.sections);
    const theme = adapter.theme || rawTemplate.theme || null;

    const compiled = typeof adapter.generateLayout === 'function'
      ? adapter.generateLayout(general, sections, 1, theme)
      : registry.compileBlueprint(adapter, general, sections, 1, theme);

    if (!compiled || !Array.isArray(compiled.pages) || compiled.pages.length === 0) {
      return null;
    }

    let firstPage = compiled.pages[0];
    const resolvedTheme = compiled.theme || compiled.themeConfig || theme || registry.DEFAULT_THEME;

    // Quan trọng: Bind dữ liệu mẫu từ general & sections vào từng phần tử có thuộc tính binding (y hệt Canvas Studio)
    const dataAdapter = (root && root.CanvasDataAdapter) || null;
    if (dataAdapter && typeof dataAdapter.toRuntimeState === 'function') {
      const runtime = dataAdapter.toRuntimeState({
        general: general,
        sections: sections,
        metadata: { templateKey: adapter.key },
        theme: resolvedTheme,
        designDocument: {
          width: A4_WIDTH,
          height: A4_HEIGHT,
          pages: [firstPage]
        }
      });
      if (runtime && runtime.documentData && Array.isArray(runtime.documentData.pages) && runtime.documentData.pages[0]) {
        firstPage = runtime.documentData.pages[0];
      }
    }

    return {
      page: firstPage,
      theme: resolvedTheme
    };
  }

  // Tạo node DOM chỉ-đọc khớp 1:1 với createBoundNode trong studio-renderer.js
  function buildPreviewNode(doc, el) {
    const node = doc.createElement('div');
    node.style.position = 'absolute';
    node.style.boxSizing = 'border-box';
    node.style.left = `${el.x || 0}px`;
    node.style.top = `${el.y || 0}px`;
    node.style.width = `${el.width || 0}px`;
    node.style.height = `${el.height || 0}px`;
    node.style.zIndex = String(el.zIndex || 1);
    node.style.pointerEvents = 'none';

    if (el.rotation) {
      node.style.transform = `rotate(${el.rotation}deg)`;
    }
    if (el.isHidden) {
      node.style.display = 'none';
    }
    if (el.opacity !== undefined && el.opacity !== null) {
      node.style.opacity = String(el.opacity / 100);
    }

    if (el.type === 'shape') {
      if (el.shapeType === 'line') {
        node.style.backgroundColor = el.stroke || '#000000';
        node.style.height = `${el.strokeWidth || 1}px`;
      } else {
        node.style.backgroundColor = el.fill || 'transparent';
        if (el.stroke && (el.strokeWidth === undefined || el.strokeWidth > 0)) {
          node.style.border = `${el.strokeWidth || 1}px solid ${el.stroke}`;
        }
        if (el.shapeType === 'circle') {
          node.style.borderRadius = '9999px';
        } else if (el.borderRadius) {
          node.style.borderRadius = `${el.borderRadius}px`;
        }
      }
    } else if (el.type === 'text') {
      node.textContent = el.text || '';
      node.style.fontSize = `${el.fontSize || 12}px`;
      node.style.fontWeight = el.fontWeight || 'normal';
      node.style.fontFamily = el.fontFamily || 'Inter, sans-serif';
      // Khóa màu chữ theo đúng thiết kế mẫu (tránh bị CSS Dark Mode toàn cục đè màu chữ trên nền sidebar tối)
      node.style.setProperty('color', el.color || '#0f172a', 'important');
      if (el.backgroundColor) node.style.setProperty('background-color', el.backgroundColor, 'important');
      if (el.fontStyle) node.style.fontStyle = el.fontStyle;
      if (el.textDecoration) node.style.textDecoration = el.textDecoration;
      if (el.lineHeight) node.style.lineHeight = String(el.lineHeight);
      if (el.letterSpacing !== undefined) node.style.letterSpacing = `${el.letterSpacing}px`;
      if (el.textAlign) node.style.textAlign = el.textAlign;
      if (el.padding) node.style.padding = el.padding;
      node.style.whiteSpace = 'pre-wrap';
      node.style.wordBreak = 'break-word';
      node.style.overflow = 'hidden';
    } else if (el.type === 'icon') {
      const icon = doc.createElement('i');
      icon.className = (typeof el.iconClass === 'string' && el.iconClass.trim()) ? el.iconClass : 'fa-solid fa-star';
      icon.style.fontSize = `${el.fontSize || 16}px`;
      icon.style.setProperty('color', el.color || '#2563eb', 'important');
      node.appendChild(icon);
      node.style.display = el.isHidden ? 'none' : 'flex';
      node.style.alignItems = 'center';
      node.style.justifyContent = 'center';
    } else if (el.type === 'image') {
      const img = doc.createElement('img');
      img.src = el.src || '';
      img.alt = '';
      img.loading = 'lazy';
      img.decoding = 'async';
      img.style.width = '100%';
      img.style.height = '100%';
      img.style.objectFit = el.objectFit || 'cover';
      img.style.display = 'block';
      if (el.borderRadius) img.style.borderRadius = `${el.borderRadius}px`;
      if (el.stroke && (el.strokeWidth === undefined || el.strokeWidth > 0)) {
        img.style.border = `${el.strokeWidth || 1}px solid ${el.stroke}`;
      }
      node.appendChild(img);
    }

    return node;
  }

  /**
   * Tự động tính tỷ lệ thu nhỏ khớp 100% chiều rộng khung chứa chuẩn A4 (210:297).
   */
  function applyScale(container, surface) {
    if (!container || !surface) return;
    const width = container.clientWidth || container.getBoundingClientRect().width || 0;
    if (width <= 0) return;
    const scale = width / A4_WIDTH;
    surface.style.transform = `scale(${scale})`;
  }

  /**
   * Dựng Live Mini A4 Preview vào 1 phần tử DOM đích.
   * Khung đích cần có tỷ lệ aspect-ratio: 210 / 297; width: 100%; overflow: hidden; position: relative.
   */
  function renderInto(container, rawTemplate, options) {
    if (!container || typeof document === 'undefined') return false;
    const compiled = compileSampleFirstPage(rawTemplate, options && options.registry);
    if (!compiled || !compiled.page) return false;

    const page = compiled.page;
    const surface = document.createElement('div');
    surface.className = 'a4-mini-surface';
    surface.style.position = 'absolute';
    surface.style.top = '0';
    surface.style.left = '0';
    surface.style.width = `${A4_WIDTH}px`;
    surface.style.height = `${A4_HEIGHT}px`;
    surface.style.transformOrigin = 'top left';
    surface.style.backgroundColor = page.background || (compiled.theme && compiled.theme.backgroundColor) || '#ffffff';
    surface.style.color = '#0f172a';
    surface.style.overflow = 'hidden';
    surface.style.userSelect = 'none';
    surface.style.pointerEvents = 'none';

    const elements = [...(page.elements || [])].sort(function (a, b) {
      return (a.zIndex || 1) - (b.zIndex || 1);
    });
    for (let i = 0; i < elements.length; i++) {
      surface.appendChild(buildPreviewNode(document, elements[i]));
    }

    container.innerHTML = '';
    container.appendChild(surface);
    applyScale(container, surface);

    // Gắn ResizeObserver để luôn vừa khít khi đổi kích thước màn hình hoặc thu gọn Sidebar
    if (typeof ResizeObserver === 'function') {
      if (container._a4MiniResizeObserver) {
        container._a4MiniResizeObserver.disconnect();
      }
      const ro = new ResizeObserver(function () {
        applyScale(container, surface);
      });
      ro.observe(container);
      container._a4MiniResizeObserver = ro;
    }

    return true;
  }

  /**
   * Quét và dựng toàn bộ các khung có thuộc tính [data-a4-preview-key] trong DOM.
   */
  function renderAll(templatesList, rootEl) {
    if (typeof document === 'undefined') return 0;
    const scope = rootEl || document;
    const byKey = new Map();
    if (Array.isArray(templatesList)) {
      templatesList.forEach(function (t) {
        const k = (t && (t.key || (t.metadata && t.metadata.templateKey)) || '').trim().toLowerCase();
        if (k) byKey.set(k, t);
      });
    }

    const targets = scope.querySelectorAll('[data-a4-preview-key]');
    let count = 0;
    targets.forEach(function (el) {
      const key = (el.getAttribute('data-a4-preview-key') || '').trim().toLowerCase();
      const tpl = byKey.get(key) || (root && root.CanvasTemplatesRegistry && root.CanvasTemplatesRegistry.getTemplate(key));
      if (tpl && renderInto(el, tpl)) {
        el.dataset.a4PreviewRendered = '1';
        count++;
      }
    });
    return count;
  }

  return {
    A4_WIDTH: A4_WIDTH,
    A4_HEIGHT: A4_HEIGHT,
    compileSampleFirstPage: compileSampleFirstPage,
    renderInto: renderInto,
    renderAll: renderAll
  };
});
