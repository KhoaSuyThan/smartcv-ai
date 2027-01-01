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

  // Cache kết quả biên dịch Trang 1 A4 theo templateKey (tránh biên dịch lại trên băng chuyền 2-pass & Quick Preview)
  const samplePageCache = new Map();

  // Dùng chung 1 ResizeObserver duy nhất cho mọi thẻ Mini A4 thay vì tạo 20 observer riêng lẻ
  const observedSurfaces = typeof WeakMap === 'function' ? new WeakMap() : null;
  let sharedResizeObserver = null;
  function getSharedResizeObserver() {
    if (sharedResizeObserver || typeof ResizeObserver !== 'function' || !observedSurfaces) return sharedResizeObserver;
    sharedResizeObserver = new ResizeObserver(function (entries) {
      for (let i = 0; i < entries.length; i++) {
        const container = entries[i].target;
        const surface = observedSurfaces.get(container);
        if (surface) applyScale(container, surface);
      }
    });
    return sharedResizeObserver;
  }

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

    // Dùng cache theo templateKey khi gọi qua registry mặc định của trình duyệt
    const cacheKey = !registryOverride
      ? String(rawTemplate.key || (rawTemplate.metadata && rawTemplate.metadata.templateKey) || '').trim().toLowerCase()
      : '';
    if (cacheKey && samplePageCache.has(cacheKey)) {
      return samplePageCache.get(cacheKey);
    }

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

    const result = {
      page: firstPage,
      theme: resolvedTheme
    };
    if (cacheKey) {
      samplePageCache.set(cacheKey, result);
    }
    return result;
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
          node.style.borderRadius = '50%';
        } else if (el.borderRadius) {
          const isAvRing = String(el.id || '').toLowerCase().includes('avatar') || String(el.groupId || '').toLowerCase().includes('avatar');
          const minS = Math.min(Number(el.width || 0), Number(el.height || 0));
          const fullRound = el.borderRadius >= 500 || (isAvRing && minS >= 40 && el.borderRadius >= minS / 2 - 2);
          node.style.borderRadius = fullRound ? '50%' : `${el.borderRadius}px`;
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
      const minS = Math.min(Number(el.width || 0), Number(el.height || 0));
      const fullRound = Number(el.borderRadius || 0) >= 500 || (minS >= 40 && Number(el.borderRadius || 0) >= minS / 2 - 2);
      const rad = fullRound ? '50%' : (el.borderRadius ? `${el.borderRadius}px` : '0px');
      node.style.borderRadius = rad;
      node.style.overflow = 'hidden';
      const borderCss = (el.stroke && (el.strokeWidth === undefined || el.strokeWidth > 0))
        ? `${el.strokeWidth || 1}px solid ${el.stroke}`
        : 'none';
      const renderMiniFallback = function () {
        node.innerHTML = '';
        const ph = doc.createElement('div');
        ph.style.width = '100%';
        ph.style.height = '100%';
        ph.style.display = 'flex';
        ph.style.alignItems = 'center';
        ph.style.justifyContent = 'center';
        ph.style.backgroundColor = '#f1f5f9';
        ph.style.color = '#94a3b8';
        ph.style.borderRadius = rad;
        if (borderCss !== 'none') ph.style.border = borderCss;
        ph.innerHTML = '<svg width="46%" height="46%" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="8" r="4"></circle><path d="M5 20c0-3.8 3.1-6.5 7-6.5s7 2.7 7 6.5"></path></svg>';
        node.appendChild(ph);
      };
      if (el.src && String(el.src).trim().length > 0) {
        const img = doc.createElement('img');
        img.src = el.src;
        img.alt = '';
        img.loading = 'lazy';
        img.decoding = 'async';
        img.style.width = '100%';
        img.style.height = '100%';
        img.style.objectFit = el.objectFit || 'cover';
        img.style.display = 'block';
        if (el.borderRadius) img.style.borderRadius = rad;
        if (borderCss !== 'none') img.style.border = borderCss;
        img.onerror = renderMiniFallback;
        node.appendChild(img);
      } else {
        renderMiniFallback();
      }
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
   * Dựng DOM trang A4 (794x1123) và tự động thu phóng vừa khít khung chứa.
   */
  function mountPageSurface(container, page, fallbackBg) {
    if (!container || !page || typeof document === 'undefined') return false;

    const surface = document.createElement('div');
    surface.className = 'a4-mini-surface';
    surface.style.position = 'absolute';
    surface.style.top = '0';
    surface.style.left = '0';
    surface.style.width = `${A4_WIDTH}px`;
    surface.style.height = `${A4_HEIGHT}px`;
    surface.style.transformOrigin = 'top left';
    surface.style.background = page.background || fallbackBg || '#ffffff';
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

    // Gắn vào ResizeObserver dùng chung (tiết kiệm bộ nhớ & giảm layout thrashing)
    const sharedRo = getSharedResizeObserver();
    if (sharedRo && observedSurfaces) {
      observedSurfaces.set(container, surface);
      sharedRo.observe(container);
    }

    return true;
  }

  /**
   * Dựng Live Mini A4 Preview vào 1 phần tử DOM đích từ Template mẫu.
   * Khung đích cần có tỷ lệ aspect-ratio: 210 / 297; width: 100%; overflow: hidden; position: relative.
   */
  function renderInto(container, rawTemplate, options) {
    if (!container || typeof document === 'undefined') return false;
    const compiled = compileSampleFirstPage(rawTemplate, options && options.registry);
    if (!compiled || !compiled.page) return false;

    return mountPageSurface(
      container,
      compiled.page,
      compiled.theme && compiled.theme.backgroundColor
    );
  }

  /**
   * Biên dịch dữ liệu 1 bản CV đã lưu thành trang 1 A4 đầy đủ nội dung thật (dùng cho trang CV của tôi).
   */
  function compileSavedResumeFirstPage(resumePayload, fallbackTemplate, registryOverride) {
    if (!resumePayload) return null;
    const registry = registryOverride || (root && root.CanvasTemplatesRegistry);
    const dataAdapter = (root && root.CanvasDataAdapter) || null;

    const general = resumePayload.general && typeof resumePayload.general === 'object'
      ? JSON.parse(JSON.stringify(resumePayload.general))
      : {};
    const sections = normalizeSampleSections(resumePayload.sections);
    const theme = resumePayload.theme || (fallbackTemplate && fallbackTemplate.theme) || null;
    const tplKey = (resumePayload.templateKey || (resumePayload.metadata && resumePayload.metadata.templateKey) || (fallbackTemplate && fallbackTemplate.key) || 'modern-minimalist').trim();

    let pages = Array.isArray(resumePayload.designDocument && resumePayload.designDocument.pages)
      ? JSON.parse(JSON.stringify(resumePayload.designDocument.pages))
      : [];

    const hasElements = pages.some(function (p) {
      return Array.isArray(p && p.elements) && p.elements.length > 0;
    });

    // Nếu bản nháp mới tạo chưa lưu layout elements -> biên dịch trực tiếp từ Blueprint template với thông tin sinh viên
    if (!hasElements && registry) {
      let adapter = null;
      if (fallbackTemplate && fallbackTemplate.blueprint) {
        adapter = registry.registerTemplate ? registry.registerTemplate(fallbackTemplate) : fallbackTemplate;
      } else if (registry.getTemplate) {
        adapter = registry.getTemplate(tplKey) || registry.getTemplate('modern-minimalist');
      }
      if (adapter && adapter.blueprint) {
        const compiled = typeof adapter.generateLayout === 'function'
          ? adapter.generateLayout(general, sections, 1, theme)
          : registry.compileBlueprint(adapter, general, sections, 1, theme);
        if (compiled && Array.isArray(compiled.pages) && compiled.pages.length > 0) {
          pages = compiled.pages;
        }
      }
    }

    if (!pages.length) return null;
    let firstPage = pages[0];

    // Hydrate dữ liệu bound (Họ tên, Email, SĐT, Học vấn, Kinh nghiệm...) vào từng text element
    if (dataAdapter && typeof dataAdapter.toRuntimeState === 'function') {
      const runtime = dataAdapter.toRuntimeState({
        general: general,
        sections: sections,
        metadata: Object.assign({ templateKey: tplKey }, resumePayload.metadata || {}),
        theme: theme,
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
      theme: theme
    };
  }

  /**
   * Dựng Live Mini A4 Preview của một bản CV đã lưu vào phần tử DOM đích.
   */
  function renderSavedResume(container, resumePayload, fallbackTemplate, options) {
    if (!container || typeof document === 'undefined') return false;
    const compiled = compileSavedResumeFirstPage(resumePayload, fallbackTemplate, options && options.registry);
    if (!compiled || !compiled.page) return false;

    return mountPageSurface(
      container,
      compiled.page,
      compiled.theme && compiled.theme.backgroundColor
    );
  }

  /**
   * Quét và dựng các khung [data-a4-preview-key] theo cơ chế Progressive + IntersectionObserver:
   * - 5 mẫu đầu tiên dựng ngay lập tức (hàng đầu tiên hiện tức thì < 50ms)
   * - Các mẫu tiếp theo dựng dần theo khung hình (requestAnimationFrame) hoặc khi cuộn gần tới viewport.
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

    const targets = Array.prototype.slice.call(scope.querySelectorAll('[data-a4-preview-key]'));
    if (!targets.length) return 0;

    function renderTarget(el) {
      if (!el || el.dataset.a4PreviewRendered === '1') return false;
      const key = (el.getAttribute('data-a4-preview-key') || '').trim().toLowerCase();
      const tpl = byKey.get(key) || (root && root.CanvasTemplatesRegistry && root.CanvasTemplatesRegistry.getTemplate(key));
      if (tpl && renderInto(el, tpl)) {
        el.dataset.a4PreviewRendered = '1';
        return true;
      }
      return false;
    }

    // 1. Dựng ngay 5 mẫu đầu tiên để người dùng thấy tức thì hàng trên cùng
    let immediateCount = 0;
    const IMMEDIATE_BATCH = 5;
    const remaining = [];
    for (let i = 0; i < targets.length; i++) {
      if (i < IMMEDIATE_BATCH) {
        if (renderTarget(targets[i])) immediateCount++;
      } else {
        remaining.push(targets[i]);
      }
    }

    if (!remaining.length) return immediateCount;

    // 2. Dựng dần phần còn lại không chặn main thread (ưu tiên phần tử vào gần viewport)
    const raf = typeof requestAnimationFrame === 'function' ? requestAnimationFrame : function (cb) { return setTimeout(cb, 16); };
    const queue = [];
    let isFlushing = false;

    function flushQueue() {
      isFlushing = false;
      let processed = 0;
      while (queue.length > 0 && processed < 3) {
        const nextEl = queue.shift();
        if (renderTarget(nextEl)) processed++;
      }
      if (queue.length > 0) {
        isFlushing = true;
        raf(flushQueue);
      }
    }

    function enqueue(el) {
      if (!el || el.dataset.a4PreviewRendered === '1' || el.dataset.a4PreviewQueued === '1') return;
      el.dataset.a4PreviewQueued = '1';
      queue.push(el);
      if (!isFlushing) {
        isFlushing = true;
        raf(flushQueue);
      }
    }

    if (typeof IntersectionObserver === 'function') {
      const io = new IntersectionObserver(function (entries) {
        entries.forEach(function (entry) {
          if (entry.isIntersecting) {
            io.unobserve(entry.target);
            enqueue(entry.target);
          }
        });
      }, { rootMargin: '350px 0px' });

      remaining.forEach(function (el) {
        io.observe(el);
      });
    } else {
      remaining.forEach(enqueue);
    }

    return immediateCount;
  }

  return {
    A4_WIDTH: A4_WIDTH,
    A4_HEIGHT: A4_HEIGHT,
    compileSampleFirstPage: compileSampleFirstPage,
    compileSavedResumeFirstPage: compileSavedResumeFirstPage,
    renderInto: renderInto,
    renderSavedResume: renderSavedResume,
    renderAll: renderAll
  };
});
