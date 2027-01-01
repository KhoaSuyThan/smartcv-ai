/**
 * SmartCV Canvas Studio - Module: studio-state.js
 * Chức năng: Quản lý State trung tâm, Presets & Lịch sử Undo/Redo
 */
(function (Studio) {
  'use strict';
  const renderThumbnailsDrawer = (...args) => Studio.renderThumbnailsDrawer(...args);
  const renderA4Pages = (...args) => Studio.renderA4Pages(...args);
  const clearSelection = (...args) => Studio.clearSelection(...args);
  const refreshBoundingBox = (...args) => Studio.refreshBoundingBox(...args);
  const showUnplacedItemsWarning = (...args) => Studio.showUnplacedItemsWarning(...args);
  const hideUnplacedItemsWarning = (...args) => Studio.hideUnplacedItemsWarning(...args);
  const renderLayersTree = (...args) => Studio.renderLayersTree(...args);
  const syncInspectorWithSelectedElement = (...args) => Studio.syncInspectorWithSelectedElement(...args);

  // ========================================================
  // 1. STATE QUẢN TRỊ TRUNG TÂM (CENTRAL APP STATE)
  // ========================================================
  const appState = {
    documentId: window.CANVAS_STUDIO_CONFIG?.resumeId || 0,
    resumeId: window.CANVAS_STUDIO_CONFIG?.resumeId || 0,
    title: window.CANVAS_STUDIO_CONFIG?.resumeTitle || "CV Canvas Studio",
    zoom: 1.0, // Dải thu phóng: 0.5 - 2.0 (50% - 200%)
    activeRibbonTab: 'home',
    saveStatus: 'saved', // saved | saving | dirty | error | conflict
    currentVersion: 1,
    generalData: {},
    sectionsData: [],
    metadata: {},
    theme: null, // Cấu hình Theme Tokens ($theme.*) toàn cục của tài liệu (Phase 2)
    unplacedItems: [], // Danh sách các mục chưa được bố trí trên trang (SMARTCV-51)
    selectedTemplateKey: null, // Khóa mẫu được chọn trong modal đổi mẫu
    autoSaveTimer: null,
    isSaving: false,
    savePending: false,
    activeSaveContext: null, // { saveRequestId, clientVersion, bodyJson } phục vụ idempotent retry
    saveRetryCount: 0,
    documentData: null,

    // Quản lý Lựa chọn, Đa lựa chọn & Loose Grouping (Phase 2)
    selectedElementId: null,
    selectedElementIds: [],
    singleChildOverride: false,
    selectedPageId: null,
    activePageId: 'page-1',
    inlineSelection: null, // { elementId, pageId, start, end } khi đang bôi đen một phần văn bản trong contenteditable

    // Bảng công cụ bên phải (Right Resource Panel)
    isRightPanelCollapsed: false,
    activeRightPanelTab: 'blocks', // blocks | text | elements | layers | properties

    // SMARTCV-55: Chế độ Lưới căn chỉnh, Lề in an toàn, Xem trước & Xem 2 trang song song
    showGrid: false,
    showPrintMargins: false,
    isPreviewMode: false,
    isTwoPageMode: false,
    preTwoPageZoom: null,
    insertStaggerCount: 0,

    // Clipboard lưu trữ đối tượng đồ họa in-memory (SMARTCV-49)
    clipboard: null, // { sourcePageId: string, elementData: Object, pasteCount: number }

    // Khay xem trước các trang thu nhỏ (Thumbnails Drawer)
    thumbnailsDrawerOpen: false,

    // Lịch sử Thao tác (Undo / Redo Stack)
    undoStack: [],
    redoStack: [],
    maxHistorySize: 50,

    // Trạng thái gõ phím IME tiếng Việt
    isComposing: false,

    // Hiệu năng Render thời gian thực
    fpsMonitor: {
      lastFrameTime: performance.now(),
      frameCount: 0,
      currentFps: 60,
      activeMeasuring: false
    }
  };

  // Khung chờ 1 trang A4 trắng sạch trong lúc tải dữ liệu CV thật từ API (không nháy CV giả)
  const defaultBlankDocument = {
    pageSize: { widthMm: 210, heightMm: 297, widthPx: 794, heightPx: 1123 },
    pages: [
      {
        id: "page-1",
        pageIndex: 1,
        background: "#ffffff",
        isLocked: false,
        elements: []
      }
    ]
  };


  // ========================================================
  // 3. HỆ THỐNG LỊCH SỬ THAO TÁC (UNDO / REDO STACK)
  // ========================================================
  // Chụp bản snapshot toàn diện (Full State Snapshot) bao gồm documentData, general, sections, metadata, unplacedItems (SMARTCV-51)
  function takeSnapshot() {
    return JSON.stringify({
      documentData: appState.documentData,
      general: appState.generalData,
      sections: appState.sectionsData,
      metadata: appState.metadata,
      theme: appState.theme,
      unplacedItems: appState.unplacedItems || []
    });
  }

  // Khôi phục snapshot toàn diện cho cả Undo và Redo (SMARTCV-51 & Phase 2 Theme)
  function restoreSnapshot(snapJson) {
    if (!snapJson) return;
    try {
      const parsed = JSON.parse(snapJson);
      // Hỗ trợ snapshot định dạng mới { documentData, general, sections, metadata, theme, unplacedItems }
      if (parsed && parsed.documentData && Array.isArray(parsed.documentData.pages)) {
        appState.documentData = parsed.documentData;
        if (parsed.general) appState.generalData = parsed.general;
        if (parsed.sections) appState.sectionsData = parsed.sections;
        if (parsed.metadata) appState.metadata = parsed.metadata;
        if (parsed.theme !== undefined) appState.theme = parsed.theme;
        appState.unplacedItems = Array.isArray(parsed.unplacedItems) ? parsed.unplacedItems : [];
        if (appState.unplacedItems.length > 0) {
          showUnplacedItemsWarning(appState.unplacedItems);
        } else {
          hideUnplacedItemsWarning();
        }
      } else if (parsed && Array.isArray(parsed.pages)) {
        // Tương thích ngược với snapshot chỉ lưu documentData cũ
        appState.documentData = parsed;
      }
    } catch (e) {
      console.error('[CanvasStudio] Lỗi khôi phục snapshot:', e);
    }
  }

  // Đẩy snapshot vào Undo Stack (chỉ gọi trước khi bắt đầu sửa đổi)
  function pushUndoSnapshot(snapshot) {
    if (!snapshot) snapshot = takeSnapshot();
    if (appState.historyManager) {
      appState.historyManager.pushSnapshot(snapshot);
    } else {
      appState.undoStack.push(snapshot);
      if (appState.undoStack.length > appState.maxHistorySize) {
        appState.undoStack.shift();
      }
      appState.redoStack = [];
    }
    updateUndoRedoButtons();
  }

  // Chuẩn hóa tính nhất quán của Selection và Active Page sau khi khôi phục snapshot lịch sử
  function normalizeStateAfterHistoryRestore() {
    if (!appState.documentData || !Array.isArray(appState.documentData.pages) || appState.documentData.pages.length === 0) {
      return;
    }

    // 1. Kiểm tra phần tử đang chọn (selectedElementId)
    if (appState.selectedElementId) {
      let foundPage = null;
      let foundEl = null;
      for (const page of appState.documentData.pages) {
        const el = page.elements?.find(e => e.id === appState.selectedElementId);
        if (el) {
          foundPage = page;
          foundEl = el;
          break;
        }
      }

      if (foundPage && foundEl) {
        // Đồng bộ trang chứa phần tử và activePageId
        appState.selectedPageId = foundPage.id;
        if (appState.activePageId !== foundPage.id) {
          appState.activePageId = foundPage.id;
        }
      } else {
        // Phần tử không còn tồn tại trong snapshot được khôi phục
        appState.selectedElementId = null;
        appState.selectedPageId = null;
        clearSelection();
      }
    }

    // 2. Kiểm tra activePageId
    const activeExists = appState.documentData.pages.some(p => p.id === appState.activePageId);
    if (!activeExists) {
      appState.activePageId = appState.documentData.pages[0]?.id || null;
    }

    updatePageCounter();
    syncInspectorWithSelectedElement();
    if (appState.thumbnailsDrawerOpen) {
      renderThumbnailsDrawer();
    }
  }

  // Thực thi Hoàn tác (Undo)
  function performUndo() {
    const currentSnap = takeSnapshot();
    let previousSnap = null;

    if (appState.historyManager) {
      previousSnap = appState.historyManager.undo(currentSnap);
    } else if (appState.undoStack.length > 0) {
      appState.redoStack.push(currentSnap);
      previousSnap = appState.undoStack.pop();
    }

    if (!previousSnap) return;
    restoreSnapshot(previousSnap);

    // Chuẩn hóa trạng thái lựa chọn và active page trước khi render
    normalizeStateAfterHistoryRestore();

    // Render lại giao diện và đồng bộ Bounding Box + Danh sách Lớp
    renderA4Pages();
    refreshBoundingBox();
    renderLayersTree();
    updateUndoRedoButtons();
    if (typeof Studio.scheduleCompletenessRefresh === 'function') Studio.scheduleCompletenessRefresh();
    if (typeof Studio.renderBlocksCatalog === 'function') Studio.renderBlocksCatalog();
    window.cycleMockSaveState('dirty');
  }

  // Thực thi Làm lại (Redo)
  function performRedo() {
    const currentSnap = takeSnapshot();
    let nextSnap = null;

    if (appState.historyManager) {
      nextSnap = appState.historyManager.redo(currentSnap);
    } else if (appState.redoStack.length > 0) {
      appState.undoStack.push(currentSnap);
      nextSnap = appState.redoStack.pop();
    }

    if (!nextSnap) return;
    restoreSnapshot(nextSnap);

    // Chuẩn hóa trạng thái lựa chọn và active page trước khi render
    normalizeStateAfterHistoryRestore();

    // Render lại giao diện và đồng bộ Bounding Box + Danh sách Lớp
    renderA4Pages();
    refreshBoundingBox();
    renderLayersTree();
    updateUndoRedoButtons();
    if (typeof Studio.scheduleCompletenessRefresh === 'function') Studio.scheduleCompletenessRefresh();
    if (typeof Studio.renderBlocksCatalog === 'function') Studio.renderBlocksCatalog();
    window.cycleMockSaveState('dirty');
  }

  // Cập nhật trạng thái sáng/mờ của nút Undo & Redo trên Ribbon
  function updateUndoRedoButtons() {
    const btnUndo = document.getElementById('btnUndo');
    const btnRedo = document.getElementById('btnRedo');

    const canUndo = appState.historyManager
      ? appState.historyManager.canUndo()
      : (appState.undoStack.length > 0);
    const canRedo = appState.historyManager
      ? appState.historyManager.canRedo()
      : (appState.redoStack.length > 0);

    if (btnUndo) {
      btnUndo.disabled = !canUndo;
      btnUndo.style.opacity = canUndo ? '1.0' : '0.4';
      btnUndo.style.cursor = canUndo ? 'pointer' : 'not-allowed';
    }

    if (btnRedo) {
      btnRedo.disabled = !canRedo;
      btnRedo.style.opacity = canRedo ? '1.0' : '0.4';
      btnRedo.style.cursor = canRedo ? 'pointer' : 'not-allowed';
    }
  }


  function isPageLocked(pageId) {
    if (!appState.documentData || !pageId) return false;
    const page = appState.documentData.pages.find(p => p.id === pageId);
    return !!(page && page.isLocked);
  }

  // Thêm một trang trắng mới

  // Lấy dữ liệu phần tử đang được chọn
  function getSelectedElement() {
    if (!appState.selectedElementId || !appState.documentData) return null;
    for (const page of appState.documentData.pages) {
      const found = page.elements.find(el => el.id === appState.selectedElementId);
      if (found) return found;
    }
    return null;
  }

  // Lấy toàn bộ phần tử thuộc cùng một Loose Group trên trang
  function getGroupMembers(pageId, groupId) {
    if (!appState.documentData || !pageId || !groupId) return [];
    const page = appState.documentData.pages.find(p => p.id === pageId);
    if (!page || !Array.isArray(page.elements)) return [];
    return page.elements.filter(el => el.groupId === groupId);
  }

  // Xác định tập hợp các phần tử sẽ cùng di chuyển (Multi-select hoặc Loose Group trừ khi giữ Alt chọn lẻ)
  function getEffectiveMovingElements(primaryEl, pageId, altSingleOverride = false) {
    if (!primaryEl || !appState.documentData) return [];
    const page = appState.documentData.pages.find(p => p.id === pageId);
    if (!page || !Array.isArray(page.elements)) return [primaryEl];

    if (Array.isArray(appState.selectedElementIds) &&
        appState.selectedElementIds.length > 1 &&
        appState.selectedElementIds.includes(primaryEl.id)) {
      const idSet = new Set(appState.selectedElementIds);
      return page.elements.filter(e => idSet.has(e.id) && !e.isLocked);
    }

    if (primaryEl.groupId && !altSingleOverride && !appState.singleChildOverride) {
      const siblings = page.elements.filter(e => e.groupId === primaryEl.groupId && !e.isLocked);
      if (siblings.length > 0) return siblings;
    }

    return primaryEl.isLocked ? [] : [primaryEl];
  }

  // Cập nhật trạng thái kích hoạt của nút Nhóm (Group) / Bỏ nhóm (Ungroup) trên Toolbar
  function updateGroupToolbarButtons() {
    const btnGroup = document.getElementById('btnGroupElements');
    const btnUngroup = document.getElementById('btnUngroupElements');
    const selCount = Array.isArray(appState.selectedElementIds) ? appState.selectedElementIds.length : 0;
    const primaryEl = getSelectedElement();

    const canGroup = selCount >= 2;
    let canUngroup = !!(primaryEl && primaryEl.groupId);
    if (!canUngroup && selCount >= 1 && appState.selectedPageId && appState.documentData) {
      const page = appState.documentData.pages.find(p => p.id === appState.selectedPageId);
      if (page) {
        canUngroup = page.elements.some(e => appState.selectedElementIds.includes(e.id) && !!e.groupId);
      }
    }

    if (btnGroup) {
      btnGroup.disabled = !canGroup;
      btnGroup.style.opacity = canGroup ? '1.0' : '0.45';
    }
    if (btnUngroup) {
      btnUngroup.disabled = !canUngroup;
      btnUngroup.style.opacity = canUngroup ? '1.0' : '0.45';
    }
  }


  // Cập nhật số trang và đồng bộ trạng thái nút Xóa trang ở Sidebar
  function updatePageCounter() {
    const counter = document.getElementById('statusPageCounter');
    const pages = appState.documentData?.pages || [];
    if (counter && appState.documentData) {
      const activeIdx = pages.findIndex(p => p.id === appState.activePageId);
      const displayIdx = activeIdx >= 0 ? activeIdx + 1 : 1;
      counter.textContent = `Trang ${displayIdx} / ${pages.length}`;
    }
    const btnRibbonDel = document.getElementById('btnRibbonDeletePage');
    if (btnRibbonDel) {
      btnRibbonDel.disabled = pages.length <= 1;
    }
  }

  // ========================================================
  // 15. GIAI ĐOẠN 4 (SMARTCV-48): BẢNG CÔNG CỤ BÊN PHẢI (RIGHT RESOURCE PANEL)
  // Quản lý 5 Tabs: Khối CV, Văn bản, Yếu tố, Lớp (Layers Tree), Thuộc tính (Inspector)
  // ========================================================

  // 15.1. Thư viện Mẫu Khối CV (Mock Template In-Memory)
  const cvBlockTemplates = [
    {
      key: 'header',
      name: 'Thông Tin Cá Nhân & Tiêu Đề',
      category: 'Header',
      description: 'Khung ảnh đại diện, họ tên nổi bật, chức danh và thông tin liên hệ chuẩn.',
      icon: 'fa-id-card',
      elements: [
        { type: 'shape', shapeType: 'rectangle', x: 48, y: 30, width: 84, height: 84, fill: '#f1f5f9', stroke: '#cbd5e1', strokeWidth: 2, borderRadius: 42, zIndex: 2 },
        { type: 'text', x: 152, y: 36, width: 590, height: 34, text: 'HỌ VÀ TÊN ỨNG VIÊN', fontSize: 24, fontWeight: 'bold', fontFamily: 'Inter, sans-serif', color: '#0f172a', zIndex: 3 },
        { type: 'text', x: 152, y: 74, width: 590, height: 22, text: 'Chức Danh Chuyên Môn / Mục Tiêu Ứng Tuyển', fontSize: 14, fontWeight: '600', fontFamily: 'Inter, sans-serif', color: '#2563eb', zIndex: 3 },
        { type: 'text', x: 152, y: 98, width: 590, height: 20, text: 'email.ungvien@example.com • 0912 345 678 • Hà Nội, Việt Nam', fontSize: 11, fontWeight: 'normal', fontFamily: 'Inter, sans-serif', color: '#64748b', zIndex: 3 },
        { type: 'shape', shapeType: 'line', x: 48, y: 124, width: 694, height: 2, stroke: '#2563eb', strokeWidth: 2, zIndex: 2 }
      ]
    },
    {
      key: 'summary',
      name: 'Tóm Tắt Mục Tiêu Nghề Nghiệp',
      category: 'Summary',
      description: 'Tiêu đề phân mục kèm đoạn giới thiệu kinh nghiệm và thế mạnh cốt lõi.',
      icon: 'fa-bullseye',
      elements: [
        { type: 'text', x: 48, y: 0, width: 694, height: 22, text: 'TÓM TẮT MỤC TIÊU NGHỀ NGHIỆP', fontSize: 13, fontWeight: 'bold', fontFamily: 'Inter, sans-serif', color: '#0f172a', zIndex: 3 },
        { type: 'shape', shapeType: 'line', x: 48, y: 26, width: 694, height: 1, stroke: '#2563eb', strokeWidth: 1.5, zIndex: 2 },
        { type: 'text', x: 48, y: 36, width: 694, height: 55, text: 'Mô tả ngắn gọn kinh nghiệm nổi bật, thế mạnh kỹ thuật và định hướng đóng góp giá trị lâu dài cho doanh nghiệp...', fontSize: 11, fontWeight: 'normal', fontFamily: 'Inter, sans-serif', color: '#334155', lineHeight: 1.6, zIndex: 3 }
      ]
    },
    {
      key: 'experience',
      name: 'Kinh Nghiệm Làm Việc',
      category: 'Experience',
      description: 'Vị trí công tác, tên công ty, mốc thời gian và danh sách đầu việc bullet points.',
      icon: 'fa-briefcase',
      elements: [
        { type: 'text', x: 48, y: 0, width: 694, height: 22, text: 'KINH NGHIỆM LÀM VIỆC', fontSize: 13, fontWeight: 'bold', fontFamily: 'Inter, sans-serif', color: '#0f172a', zIndex: 3 },
        { type: 'shape', shapeType: 'line', x: 48, y: 26, width: 694, height: 1, stroke: '#e2e8f0', strokeWidth: 1, zIndex: 2 },
        { type: 'text', x: 48, y: 36, width: 480, height: 20, text: 'Kỹ Sư Phần Mềm — Tập Đoàn Công Nghệ SmartCorp', fontSize: 12, fontWeight: 'bold', fontFamily: 'Inter, sans-serif', color: '#1e293b', zIndex: 3 },
        { type: 'text', x: 540, y: 36, width: 202, height: 20, text: '01/2023 - Hiện tại', fontSize: 11, fontWeight: '600', fontFamily: 'Inter, sans-serif', color: '#64748b', textAlign: 'right', zIndex: 3 },
        { type: 'text', x: 48, y: 60, width: 694, height: 60, text: '• Tham gia thiết kế và triển khai kiến trúc dịch vụ chịu tải cao.\n• Tối ưu hiệu năng truy vấn cơ sở dữ liệu và tự động hóa quy trình CI/CD.\n• Đào tạo và hỗ trợ kỹ thuật trực tiếp cho các thành viên mới trong dự án.', fontSize: 11, fontWeight: 'normal', fontFamily: 'Inter, sans-serif', color: '#334155', lineHeight: 1.6, zIndex: 3 }
      ]
    },
    {
      key: 'education',
      name: 'Học Vấn & Bằng Cấp',
      category: 'Education',
      description: 'Trường đào tạo, ngành học, xếp loại tốt nghiệp và điểm trung bình GPA.',
      icon: 'fa-graduation-cap',
      elements: [
        { type: 'text', x: 48, y: 0, width: 694, height: 22, text: 'HỌC VẤN & BẰNG CẤP', fontSize: 13, fontWeight: 'bold', fontFamily: 'Inter, sans-serif', color: '#0f172a', zIndex: 3 },
        { type: 'shape', shapeType: 'line', x: 48, y: 26, width: 694, height: 1, stroke: '#e2e8f0', strokeWidth: 1, zIndex: 2 },
        { type: 'text', x: 48, y: 36, width: 694, height: 42, text: 'Cử nhân Công nghệ Thông tin — Trường Đại học Bách Khoa\nTốt nghiệp loại Giỏi • Điểm trung bình tích lũy: 3.65 / 4.0', fontSize: 11, fontWeight: 'normal', fontFamily: 'Inter, sans-serif', color: '#334155', lineHeight: 1.6, zIndex: 3 }
      ]
    },
    {
      key: 'skills',
      name: 'Kỹ Năng Chuyên Môn',
      category: 'Skills',
      description: 'Từng dòng kỹ năng riêng lẻ giống mẫu CV, dễ nhân bản (Ctrl+D) hoặc chỉnh sửa từng ý.',
      icon: 'fa-list-check',
      elements: [
        { type: 'text', x: 48, y: 0, width: 694, height: 22, text: 'KỸ NĂNG CHUYÊN MÔN', fontSize: 13, fontWeight: 'bold', fontFamily: 'Inter, sans-serif', color: '#0f172a', themeRole: 'primary', zIndex: 3 },
        { type: 'shape', shapeType: 'line', x: 48, y: 26, width: 694, height: 1, stroke: '#e2e8f0', strokeWidth: 1, zIndex: 2 },
        { type: 'text', x: 48, y: 36, width: 694, height: 22, text: '• Ngôn ngữ & Framework: HTML, CSS, JS/TypeScript, React, Vue.js, C#, Python', fontSize: 11, fontWeight: 'normal', fontFamily: 'Inter, sans-serif', color: '#334155', lineHeight: 1.45, zIndex: 3 },
        { type: 'text', x: 48, y: 62, width: 694, height: 22, text: '• Cơ sở dữ liệu & DevOps: SQL Server, MySQL, PostgreSQL, Docker, Git/GitHub', fontSize: 11, fontWeight: 'normal', fontFamily: 'Inter, sans-serif', color: '#334155', lineHeight: 1.45, zIndex: 3 },
        { type: 'text', x: 48, y: 88, width: 694, height: 22, text: '• Công cụ & Quy trình: RESTful API, Postman, Jira, Kiểm thử tự động', fontSize: 11, fontWeight: 'normal', fontFamily: 'Inter, sans-serif', color: '#334155', lineHeight: 1.45, zIndex: 3 },
        { type: 'text', x: 48, y: 114, width: 694, height: 22, text: '• Kỹ năng mềm: Làm việc nhóm, giải quyết vấn đề, tiếp thu công nghệ nhanh', fontSize: 11, fontWeight: 'normal', fontFamily: 'Inter, sans-serif', color: '#334155', lineHeight: 1.45, zIndex: 3 }
      ]
    },
    {
      key: 'skills_badges',
      name: 'Kỹ Năng Chuyên Môn (Thẻ Badges)',
      category: 'Skills',
      description: 'Thẻ tag kỹ năng nổi bật phân màu hài hòa, có thể chỉnh sửa linh hoạt.',
      icon: 'fa-layer-group',
      elements: [
        { type: 'text', x: 48, y: 0, width: 694, height: 22, text: 'KỸ NĂNG CHUYÊN MÔN', fontSize: 13, fontWeight: 'bold', fontFamily: 'Inter, sans-serif', color: '#0f172a', zIndex: 3 },
        { type: 'shape', shapeType: 'line', x: 48, y: 26, width: 694, height: 1, stroke: '#e2e8f0', strokeWidth: 1, zIndex: 2 },
        { type: 'shape', shapeType: 'rectangle', x: 48, y: 36, width: 130, height: 28, fill: '#eff6ff', stroke: '#bfdbfe', strokeWidth: 1, borderRadius: 5, zIndex: 2 },
        { type: 'text', x: 56, y: 42, width: 114, height: 18, text: 'C# / .NET Core', fontSize: 11, fontWeight: '600', fontFamily: 'Inter, sans-serif', color: '#1d4ed8', zIndex: 3 },
        { type: 'shape', shapeType: 'rectangle', x: 190, y: 36, width: 130, height: 28, fill: '#f0fdf4', stroke: '#bbf7d0', strokeWidth: 1, borderRadius: 5, zIndex: 2 },
        { type: 'text', x: 198, y: 42, width: 114, height: 18, text: 'Vue 3 / TypeScript', fontSize: 11, fontWeight: '600', fontFamily: 'Inter, sans-serif', color: '#15803d', zIndex: 3 },
        { type: 'shape', shapeType: 'rectangle', x: 332, y: 36, width: 130, height: 28, fill: '#faf5ff', stroke: '#e9d5ff', strokeWidth: 1, borderRadius: 5, zIndex: 2 },
        { type: 'text', x: 340, y: 42, width: 114, height: 18, text: 'SQL Server', fontSize: 11, fontWeight: '600', fontFamily: 'Inter, sans-serif', color: '#7e22ce', zIndex: 3 }
      ]
    },
    {
      key: 'projects',
      name: 'Dự Án Nổi Bật',
      category: 'Projects',
      description: 'Tên dự án, vai trò, thời gian, công nghệ và kết quả đạt được.',
      icon: 'fa-diagram-project',
      elements: [
        { type: 'text', x: 48, y: 0, width: 694, height: 22, text: 'DỰ ÁN NỔI BẬT', fontSize: 13, fontWeight: 'bold', fontFamily: 'Inter, sans-serif', color: '#0f172a', themeRole: 'primary', zIndex: 3 },
        { type: 'shape', shapeType: 'line', x: 48, y: 26, width: 694, height: 1, stroke: '#2563eb', strokeWidth: 1.5, strokeRole: 'primary', zIndex: 2 },
        { type: 'text', x: 48, y: 36, width: 480, height: 20, text: 'Hệ thống Nền tảng Thương mại Điện tử SmartShop', fontSize: 12, fontWeight: 'bold', fontFamily: 'Inter, sans-serif', color: '#1e293b', zIndex: 3 },
        { type: 'text', x: 540, y: 36, width: 202, height: 20, text: '06/2024 - 12/2024', fontSize: 11, fontWeight: '600', fontFamily: 'Inter, sans-serif', color: '#64748b', textAlign: 'right', zIndex: 3 },
        { type: 'text', x: 48, y: 58, width: 694, height: 48, text: '• Vai trò: Trưởng nhóm Phát triển (Nhóm 4 thành viên).\n• Xây dựng kiến trúc API, tối ưu tốc độ tải trang giảm 35% và hỗ trợ 5.000 người dùng đồng thời.', fontSize: 11, fontWeight: 'normal', fontFamily: 'Inter, sans-serif', color: '#334155', lineHeight: 1.55, zIndex: 3 }
      ]
    },
    {
      key: 'certificates',
      name: 'Chứng Chỉ Chuyên Môn',
      category: 'Certificates',
      description: 'Danh sách chứng chỉ nghề nghiệp, ngoại ngữ và năm cấp.',
      icon: 'fa-certificate',
      elements: [
        { type: 'text', x: 48, y: 0, width: 694, height: 22, text: 'CHỨNG CHỈ', fontSize: 13, fontWeight: 'bold', fontFamily: 'Inter, sans-serif', color: '#0f172a', themeRole: 'primary', zIndex: 3 },
        { type: 'shape', shapeType: 'line', x: 48, y: 26, width: 694, height: 1, stroke: '#2563eb', strokeWidth: 1.5, strokeRole: 'primary', zIndex: 2 },
        { type: 'text', x: 48, y: 36, width: 694, height: 44, text: '• 2024 — Chứng chỉ Tiếng Anh IELTS 7.0 / TOEIC 850\n• 2023 — Chứng chỉ Chuyên môn AWS Certified Cloud Practitioner', fontSize: 11, fontWeight: 'normal', fontFamily: 'Inter, sans-serif', color: '#334155', lineHeight: 1.6, zIndex: 3 }
      ]
    },
    {
      key: 'awards',
      name: 'Giải Thưởng & Danh Hiệu',
      category: 'Awards',
      description: 'Thành tích nổi bật, học bổng hoặc danh hiệu nhân viên xuất sắc.',
      icon: 'fa-trophy',
      elements: [
        { type: 'text', x: 48, y: 0, width: 694, height: 22, text: 'GIẢI THƯỞNG & DANH HIỆU', fontSize: 13, fontWeight: 'bold', fontFamily: 'Inter, sans-serif', color: '#0f172a', themeRole: 'primary', zIndex: 3 },
        { type: 'shape', shapeType: 'line', x: 48, y: 26, width: 694, height: 1, stroke: '#2563eb', strokeWidth: 1.5, strokeRole: 'primary', zIndex: 2 },
        { type: 'text', x: 48, y: 36, width: 694, height: 42, text: '• 2024 — Nhân viên xuất sắc Quý III (Top 5% khối Kỹ thuật)\n• 2023 — Giải Nhì cuộc thi Nghiên cứu Khoa học cấp Trường', fontSize: 11, fontWeight: 'normal', fontFamily: 'Inter, sans-serif', color: '#334155', lineHeight: 1.6, zIndex: 3 }
      ]
    },
    {
      key: 'activities',
      name: 'Hoạt Động Ngoại Khóa',
      category: 'Activities',
      description: 'Câu lạc bộ, tình nguyện, hội thảo và hoạt động cộng đồng.',
      icon: 'fa-people-group',
      elements: [
        { type: 'text', x: 48, y: 0, width: 694, height: 22, text: 'HOẠT ĐỘNG NGOẠI KHÓA', fontSize: 13, fontWeight: 'bold', fontFamily: 'Inter, sans-serif', color: '#0f172a', themeRole: 'primary', zIndex: 3 },
        { type: 'shape', shapeType: 'line', x: 48, y: 26, width: 694, height: 1, stroke: '#2563eb', strokeWidth: 1.5, strokeRole: 'primary', zIndex: 2 },
        { type: 'text', x: 48, y: 36, width: 694, height: 42, text: 'Thành viên Ban Chuyên môn — CLB Công nghệ & Khởi nghiệp (2022 - 2024)\n• Tổ chức 04 buổi workshop chia sẻ kỹ năng cho hơn 300 sinh viên tham dự.', fontSize: 11, fontWeight: 'normal', fontFamily: 'Inter, sans-serif', color: '#334155', lineHeight: 1.6, zIndex: 3 }
      ]
    },
    {
      key: 'languages',
      name: 'Ngoại Ngữ',
      category: 'Languages',
      description: 'Trình độ ngoại ngữ giao tiếp và đọc hiểu tài liệu chuyên ngành.',
      icon: 'fa-language',
      elements: [
        { type: 'text', x: 48, y: 0, width: 694, height: 22, text: 'NGOẠI NGỮ', fontSize: 13, fontWeight: 'bold', fontFamily: 'Inter, sans-serif', color: '#0f172a', themeRole: 'primary', zIndex: 3 },
        { type: 'shape', shapeType: 'line', x: 48, y: 26, width: 694, height: 1, stroke: '#2563eb', strokeWidth: 1.5, strokeRole: 'primary', zIndex: 2 },
        { type: 'text', x: 48, y: 36, width: 694, height: 38, text: '• Tiếng Anh: Giao tiếp trôi chảy, đọc hiểu tài liệu kỹ thuật tốt (IELTS 7.0)\n• Tiếng Nhật: Giao tiếp cơ bản (JLPT N4)', fontSize: 11, fontWeight: 'normal', fontFamily: 'Inter, sans-serif', color: '#334155', lineHeight: 1.6, zIndex: 3 }
      ]
    },
    {
      key: 'references',
      name: 'Người Tham Chiếu',
      category: 'References',
      description: 'Thông tin quản lý trực tiếp hoặc giảng viên xác nhận năng lực.',
      icon: 'fa-user-tie',
      elements: [
        { type: 'text', x: 48, y: 0, width: 694, height: 22, text: 'NGƯỜI THAM CHIẾU', fontSize: 13, fontWeight: 'bold', fontFamily: 'Inter, sans-serif', color: '#0f172a', themeRole: 'primary', zIndex: 3 },
        { type: 'shape', shapeType: 'line', x: 48, y: 26, width: 694, height: 1, stroke: '#2563eb', strokeWidth: 1.5, strokeRole: 'primary', zIndex: 2 },
        { type: 'text', x: 48, y: 36, width: 694, height: 38, text: 'Ông Trần Minh Quân — Trưởng phòng Kỹ thuật, Công ty SmartTech\nEmail: quan.tm@smarttech.vn • SĐT: 0909 888 777', fontSize: 11, fontWeight: 'normal', fontFamily: 'Inter, sans-serif', color: '#334155', lineHeight: 1.6, zIndex: 3 }
      ]
    },
    {
      key: 'hobbies',
      name: 'Sở Thích',
      category: 'Hobbies',
      description: 'Các sở thích cá nhân tích cực giúp nhà tuyển dụng hiểu thêm về bạn.',
      icon: 'fa-heart',
      elements: [
        { type: 'text', x: 48, y: 0, width: 694, height: 22, text: 'SỞ THÍCH', fontSize: 13, fontWeight: 'bold', fontFamily: 'Inter, sans-serif', color: '#0f172a', themeRole: 'primary', zIndex: 3 },
        { type: 'shape', shapeType: 'line', x: 48, y: 26, width: 694, height: 1, stroke: '#2563eb', strokeWidth: 1.5, strokeRole: 'primary', zIndex: 2 },
        { type: 'text', x: 48, y: 36, width: 694, height: 34, text: '• Đọc sách công nghệ & tìm hiểu sản phẩm mới\n• Chạy bộ, cầu lông và tham gia hoạt động cộng đồng', fontSize: 11, fontWeight: 'normal', fontFamily: 'Inter, sans-serif', color: '#334155', lineHeight: 1.6, zIndex: 3 }
      ]
    }
  ];

  // 15.2. Presets Văn Bản
  const textPresets = [
    { key: 'h1', name: 'Tiêu đề chính lớn (H1)', preview: 'Tiêu đề chính', fontSize: 24, fontWeight: 'bold', width: 420, height: 38, color: '#0f172a' },
    { key: 'h2', name: 'Tiêu đề phân mục (H2)', preview: 'Tiêu đề phân mục', fontSize: 15, fontWeight: 'bold', width: 360, height: 26, color: '#0f172a' },
    { key: 'h3', name: 'Tiêu đề phụ / Vị trí (H3)', preview: 'Vị trí công tác', fontSize: 13, fontWeight: '600', width: 320, height: 22, color: '#1e293b' },
    { key: 'body', name: 'Nội dung đoạn văn', preview: 'Đoạn văn bản mô tả chi tiết nội dung CV...', fontSize: 11, fontWeight: 'normal', width: 460, height: 42, color: '#334155', lineHeight: 1.5 },
    { key: 'caption', name: 'Chú thích / Thời gian', preview: '01/2023 - Hiện tại • Hà Nội', fontSize: 10, fontWeight: 'normal', width: 260, height: 18, color: '#64748b' }
  ];

  // 15.3. Presets Hình Khối & Icons An Toàn
  const elementPresets = {
    shapes: [
      { key: 'line', name: 'Đường phân cách', type: 'shape', shapeType: 'line', width: 400, height: 2, stroke: '#2563eb', strokeWidth: 2, icon: 'fa-grip-lines' },
      { key: 'rect', name: 'Thẻ chữ nhật', type: 'shape', shapeType: 'rectangle', width: 140, height: 34, fill: '#eff6ff', stroke: '#bfdbfe', strokeWidth: 1, borderRadius: 6, icon: 'fa-square' },
      { key: 'circle', name: 'Khung tròn avatar', type: 'shape', shapeType: 'rectangle', width: 80, height: 80, fill: '#f1f5f9', stroke: '#cbd5e1', strokeWidth: 2, borderRadius: 40, icon: 'fa-circle' }
    ],
    // Thư viện 48 biểu tượng Font Awesome 6 chuẩn cho CV, phân nhóm & hỗ trợ tìm kiếm tiếng Việt/Anh
    safeIcons: [
      // 1. Liên hệ & Mạng xã hội (14)
      { iconClass: 'fa-solid fa-phone', label: 'Điện thoại', cat: 'contact', keywords: 'phone dien thoai sdt call lien he' },
      { iconClass: 'fa-solid fa-envelope', label: 'Email', cat: 'contact', keywords: 'email mail thu dien tu gmail' },
      { iconClass: 'fa-solid fa-location-dot', label: 'Địa chỉ', cat: 'contact', keywords: 'dia chi location map noi o thanh pho' },
      { iconClass: 'fa-solid fa-globe', label: 'Website', cat: 'contact', keywords: 'website trang web portfolio web url' },
      { iconClass: 'fa-brands fa-linkedin', label: 'LinkedIn', cat: 'contact', keywords: 'linkedin mang xa hoi ho so' },
      { iconClass: 'fa-brands fa-github', label: 'GitHub', cat: 'contact', keywords: 'github git code source repo' },
      { iconClass: 'fa-brands fa-facebook', label: 'Facebook', cat: 'contact', keywords: 'facebook fb mang xa hoi' },
      { iconClass: 'fa-brands fa-youtube', label: 'YouTube', cat: 'contact', keywords: 'youtube video kenh' },
      { iconClass: 'fa-brands fa-instagram', label: 'Instagram', cat: 'contact', keywords: 'instagram ig anh' },
      { iconClass: 'fa-brands fa-twitter', label: 'X / Twitter', cat: 'contact', keywords: 'twitter x mang xa hoi' },
      { iconClass: 'fa-brands fa-telegram', label: 'Telegram', cat: 'contact', keywords: 'telegram chat nhan tin' },
      { iconClass: 'fa-solid fa-link', label: 'Liên kết', cat: 'contact', keywords: 'link lien ket url portfolio' },
      { iconClass: 'fa-solid fa-cake-candles', label: 'Ngày sinh', cat: 'contact', keywords: 'ngay sinh sinh nhat birthday dob' },
      { iconClass: 'fa-solid fa-user', label: 'Cá nhân', cat: 'contact', keywords: 'ca nhan user profile gioi tinh' },

      // 2. Công nghệ & IT (12)
      { iconClass: 'fa-solid fa-laptop-code', label: 'Lập trình', cat: 'tech', keywords: 'lap trinh code dev developer software it' },
      { iconClass: 'fa-solid fa-terminal', label: 'Terminal / CLI', cat: 'tech', keywords: 'terminal cli bash shell linux devops' },
      { iconClass: 'fa-solid fa-database', label: 'Cơ sở dữ liệu', cat: 'tech', keywords: 'database db sql mariadb mysql postgres' },
      { iconClass: 'fa-solid fa-server', label: 'Máy chủ / Backend', cat: 'tech', keywords: 'server backend api system he thong' },
      { iconClass: 'fa-solid fa-cloud', label: 'Điện toán đám mây', cat: 'tech', keywords: 'cloud aws azure gcp docker' },
      { iconClass: 'fa-solid fa-mobile-screen', label: 'Ứng dụng di động', cat: 'tech', keywords: 'mobile app android ios flutter' },
      { iconClass: 'fa-solid fa-shield-halved', label: 'Bảo mật / Security', cat: 'tech', keywords: 'security bao mat an ninh mang cyber' },
      { iconClass: 'fa-solid fa-microchip', label: 'AI / Phần cứng', cat: 'tech', keywords: 'ai chip hardware iot embedded ml' },
      { iconClass: 'fa-solid fa-bug', label: 'Kiểm thử / QA', cat: 'tech', keywords: 'bug qa qc tester kiem thu' },
      { iconClass: 'fa-solid fa-code-branch', label: 'Git / Version', cat: 'tech', keywords: 'git branch merge workflow ci cd' },
      { iconClass: 'fa-solid fa-wrench', label: 'Công cụ / Kỹ thuật', cat: 'tech', keywords: 'tool cong cu ky thuat support' },
      { iconClass: 'fa-solid fa-network-wired', label: 'Mạng máy tính', cat: 'tech', keywords: 'network mang lan internet infra' },

      // 3. Sự nghiệp & Học vấn (12)
      { iconClass: 'fa-solid fa-briefcase', label: 'Kinh nghiệm', cat: 'career', keywords: 'kinh nghiem cong viec work experience job' },
      { iconClass: 'fa-solid fa-graduation-cap', label: 'Học vấn', cat: 'career', keywords: 'hoc van education dai hoc hutech gpa' },
      { iconClass: 'fa-solid fa-certificate', label: 'Chứng chỉ', cat: 'career', keywords: 'chung chi certificate bang cap' },
      { iconClass: 'fa-solid fa-trophy', label: 'Giải thưởng', cat: 'career', keywords: 'giai thuong thanh tich trophy award' },
      { iconClass: 'fa-solid fa-rocket', label: 'Dự án', cat: 'career', keywords: 'du an project startup product' },
      { iconClass: 'fa-solid fa-award', label: 'Danh hiệu', cat: 'career', keywords: 'danh hieu huy chuong award honor' },
      { iconClass: 'fa-solid fa-chart-line', label: 'Phân tích / Tăng trưởng', cat: 'career', keywords: 'data analytics chart tang truong kpi' },
      { iconClass: 'fa-solid fa-users', label: 'Làm việc nhóm', cat: 'career', keywords: 'team nhom hoat dong ngoai khoa leader' },
      { iconClass: 'fa-solid fa-bullhorn', label: 'Marketing / Truyền thông', cat: 'career', keywords: 'marketing truyen thong pr su kien' },
      { iconClass: 'fa-solid fa-pen-nib', label: 'Thiết kế / UI-UX', cat: 'career', keywords: 'design thiet ke ui ux figma sang tao' },
      { iconClass: 'fa-solid fa-language', label: 'Ngoại ngữ', cat: 'career', keywords: 'ngoai ngu tieng anh ielts toeic language' },
      { iconClass: 'fa-solid fa-bullseye', label: 'Mục tiêu', cat: 'career', keywords: 'muc tieu target goal dinh huong' },

      // 4. Sở thích & Điểm nhấn (10)
      { iconClass: 'fa-solid fa-star', label: 'Ngôi sao / Nổi bật', cat: 'hobby', keywords: 'star ngoi sao noi bat ky nang' },
      { iconClass: 'fa-solid fa-heart', label: 'Đam mê / Sở thích', cat: 'hobby', keywords: 'heart tim dam me so thich tinh nguyen' },
      { iconClass: 'fa-solid fa-mug-hot', label: 'Cà phê / Giao tiếp', cat: 'hobby', keywords: 'coffee ca phe giao tiep' },
      { iconClass: 'fa-solid fa-music', label: 'Âm nhạc', cat: 'hobby', keywords: 'music am nhac nghe nhac' },
      { iconClass: 'fa-solid fa-camera', label: 'Nhiếp ảnh', cat: 'hobby', keywords: 'camera nhiep anh chup hinh media' },
      { iconClass: 'fa-solid fa-plane', label: 'Du lịch', cat: 'hobby', keywords: 'travel du lich kham pha' },
      { iconClass: 'fa-solid fa-dumbbell', label: 'Thể thao', cat: 'hobby', keywords: 'sport the thao gym suc khoe' },
      { iconClass: 'fa-solid fa-gamepad', label: 'Trò chơi / Esports', cat: 'hobby', keywords: 'game esports choi game' },
      { iconClass: 'fa-solid fa-book-open', label: 'Đọc sách / Nghiên cứu', cat: 'hobby', keywords: 'book doc sach nghien cuu hoc tap' },
      { iconClass: 'fa-solid fa-lightbulb', label: 'Ý tưởng / Sáng tạo', cat: 'hobby', keywords: 'idea y tuong sang tao giai phap' }
    ]
  };

  // ========================================================
  // THƯ VIỆN VECTOR 48 HÌNH DẠNG (6 NHÓM) & 14 ĐƯỜNG KẺ (3 NHÓM)
  // ========================================================
  const shapeSvgDefinitions = {
    // 1. Hình dạng cơ bản
    'triangle':        { tag: 'polygon', points: '50,6 95,92 5,92' },
    'triangle-down':   { tag: 'polygon', points: '5,8 95,8 50,94' },
    'triangle-right':  { tag: 'polygon', points: '8,8 8,92 92,92' },
    'diamond':         { tag: 'polygon', points: '50,4 96,50 50,96 4,50' },
    'parallelogram':   { tag: 'polygon', points: '22,12 96,12 78,88 4,88' },
    'parallelogram-l': { tag: 'polygon', points: '4,12 78,12 96,88 22,88' },
    'trapezoid':       { tag: 'polygon', points: '22,12 78,12 96,88 4,88' },
    'trapezoid-down':  { tag: 'polygon', points: '4,12 96,12 78,88 22,88' },
    'arch':            { tag: 'path', d: 'M12,92 V46 A38,38 0 0 1 88,46 V92 Z' },
    // 2. Đa giác & Khung thẻ
    'pentagon':        { tag: 'polygon', points: '50,4 96,38 78,94 22,94 4,38' },
    'hexagon':         { tag: 'polygon', points: '25,6 75,6 97,50 75,94 25,94 3,50' },
    'hexagon-v':       { tag: 'polygon', points: '50,3 94,26 94,74 50,97 6,74 6,26' },
    'heptagon':        { tag: 'polygon', points: '50,4 86,21 95,60 70,93 30,93 5,60 14,21' },
    'octagon':         { tag: 'polygon', points: '30,4 70,4 96,30 96,70 70,96 30,96 4,70 4,30' },
    'decagon':         { tag: 'polygon', points: '50,4 77,13 94,35 94,65 77,87 50,96 23,87 6,65 6,35 23,13' },
    'bevel-box':       { tag: 'polygon', points: '18,8 82,8 92,18 92,82 82,92 18,92 8,82 8,18' },
    'leaf-box':        { tag: 'path', d: 'M34,8 H92 V66 A26,26 0 0 1 66,92 H8 V34 A26,26 0 0 1 34,8 Z' },
    // 3. Mũi tên & Tiến độ
    'arrow-right':     { tag: 'polygon', points: '4,30 60,30 60,10 96,50 60,90 60,70 4,70' },
    'arrow-left':      { tag: 'polygon', points: '96,30 40,30 40,10 4,50 40,90 40,70 96,70' },
    'arrow-up':        { tag: 'polygon', points: '30,96 30,40 10,40 50,4 90,40 70,40 70,96' },
    'arrow-down':      { tag: 'polygon', points: '30,4 30,60 10,60 50,96 90,60 70,60 70,4' },
    'arrow-both':      { tag: 'polygon', points: '4,50 28,16 28,34 72,34 72,16 96,50 72,84 72,66 28,66 28,84' },
    'chevron':         { tag: 'polygon', points: '6,14 70,14 96,50 70,86 6,86 32,50' },
    'tag-arrow':       { tag: 'polygon', points: '6,18 72,18 96,50 72,82 6,82' },
    'ribbon-arrow':    { tag: 'polygon', points: '6,18 76,18 96,50 76,82 6,82 22,50' },
    // 4. Ngôi sao & Huy hiệu
    'star-4':          { tag: 'polygon', points: '50,3 62,38 97,50 62,62 50,97 38,62 3,50 38,38' },
    'star':            { tag: 'polygon', points: '50,4 63,36 97,38 71,60 79,94 50,76 21,94 29,60 3,38 37,36' },
    'star-6':          { tag: 'polygon', points: '50,3 62,26 89,26 75,50 89,74 62,74 50,97 38,74 11,74 25,50 11,26 38,26' },
    'star-8':          { tag: 'polygon', points: '50,3 60,24 83,17 76,40 97,50 76,60 83,83 60,76 50,97 40,76 17,83 24,60 3,50 24,40 17,17 40,24' },
    'star-12':         { tag: 'polygon', points: '50,3 57,26 74,9 68,32 91,26 74,43 97,50 74,57 91,74 68,68 74,91 57,74 50,97 43,74 26,91 32,68 9,74 26,57 3,50 26,43 9,26 32,32 26,9 43,26' },
    'burst':           { tag: 'polygon', points: '50,3 58,18 74,9 73,26 91,26 82,42 97,50 82,58 91,74 73,74 74,91 58,82 50,97 42,82 26,91 27,74 9,74 18,58 3,50 18,42 9,26 27,26 26,9 42,18' },
    'shield':          { tag: 'path', d: 'M50,4 L90,20 V52 C90,76 72,91 50,96 C28,91 10,76 10,52 V20 Z' },
    'plus-shape':      { tag: 'polygon', points: '35,6 65,6 65,35 94,35 94,65 65,65 65,94 35,94 35,65 6,65 6,35 35,35' },
    // 5. Ghi chú & Bong bóng
    'callout':         { tag: 'path', d: 'M10,10 H90 A6,6 0 0 1 96,16 V66 A6,6 0 0 1 90,72 H42 L22,92 V72 H10 A6,6 0 0 1 4,66 V16 A6,6 0 0 1 10,10 Z' },
    'speech-round':    { tag: 'path', d: 'M50,10 C76,10 96,25 96,44 C96,63 76,77 50,77 C43,77 36,76 30,74 L12,90 L18,69 C9,62 4,53 4,44 C4,25 24,10 50,10 Z' },
    'thought-bubble':  { tag: 'path', d: 'M28,68 C16,68 8,60 8,50 C8,42 13,35 21,33 C23,20 35,12 49,12 C62,12 73,19 76,30 C86,31 93,39 93,49 C93,60 84,68 72,68 Z M26,78 A5,5 0 1 1 26,88 A5,5 0 1 1 26,78 Z M16,88 A3,3 0 1 1 16,94 A3,3 0 1 1 16,88 Z' },
    'ribbon':          { tag: 'polygon', points: '4,14 96,14 82,50 96,86 4,86' },
    'ribbon-slant':    { tag: 'polygon', points: '12,16 96,16 88,84 4,84' },
    // 6. Trang trí tinh tế
    'semicircle':      { tag: 'path', d: 'M6,74 A44,44 0 0 1 94,74 Z' },
    'quarter-circle':  { tag: 'path', d: 'M10,90 V10 A80,80 0 0 1 90,90 Z' },
    'cloud':           { tag: 'path', d: 'M26,78 C14,78 6,70 6,59 C6,50 12,42 21,40 C24,25 37,16 52,16 C66,16 78,25 81,38 C90,40 96,48 96,58 C96,69 87,78 75,78 Z' },
    'heart':           { tag: 'path', d: 'M50,88 C47,85 10,60 10,34 C10,19 22,10 34,10 C42,10 47,15 50,21 C53,15 58,10 66,10 C78,10 90,19 90,34 C90,60 53,85 50,88 Z' },
    'droplet':         { tag: 'path', d: 'M50,6 C50,6 86,46 86,66 A36,36 0 0 1 14,66 C14,46 50,6 50,6 Z' }
  };

  function getShapeSvgDefinition(shapeType) {
    return shapeSvgDefinitions[(shapeType || '').toLowerCase()] || null;
  }

  // Tạo SVG đường kẻ chuẩn tỷ lệ thật (viewBox theo đúng chiều rộng W để mũi tên/chấm tròn/hình thoi không bị bóp méo)
  function renderLineSvgMarkup(lineStyle, color, thickness, targetWidth = 220) {
    const c = color || 'currentColor';
    const sw = Math.max(1.5, Number(thickness) || 2);
    const s = (lineStyle || 'solid').toLowerCase();
    const W = Math.max(80, Math.round(Number(targetWidth) || 220));
    const midY = 8;
    if (s === 'vertical-line') {
      return `<svg viewBox="0 0 16 100" preserveAspectRatio="xMidYMid meet" style="width:100%;height:100%;display:block;pointer-events:none;"><line x1="8" y1="2" x2="8" y2="98" stroke="${c}" stroke-width="${sw}"/></svg>`;
    }
    const baseSvg = (inner) => `<svg viewBox="0 0 ${W} 16" preserveAspectRatio="xMidYMid meet" style="width:100%;height:16px;display:block;pointer-events:none;">${inner}</svg>`;
    if (s === 'arrow-line') {
      return baseSvg(`<line x1="2" y1="${midY}" x2="${W - 10}" y2="${midY}" stroke="${c}" stroke-width="${sw}"/><polygon points="${W - 11},3 ${W - 1},${midY} ${W - 11},13" fill="${c}"/>`);
    }
    if (s === 'arrow-both') {
      return baseSvg(`<line x1="10" y1="${midY}" x2="${W - 10}" y2="${midY}" stroke="${c}" stroke-width="${sw}"/><polygon points="11,3 1,${midY} 11,13" fill="${c}"/><polygon points="${W - 11},3 ${W - 1},${midY} ${W - 11},13" fill="${c}"/>`);
    }
    if (s === 'arrow-dashed') {
      return baseSvg(`<line x1="2" y1="${midY}" x2="${W - 10}" y2="${midY}" stroke="${c}" stroke-width="${sw}" stroke-dasharray="6 4"/><polygon points="${W - 11},3 ${W - 1},${midY} ${W - 11},13" fill="${c}"/>`);
    }
    if (s === 'dot-both') {
      return baseSvg(`<line x1="6" y1="${midY}" x2="${W - 6}" y2="${midY}" stroke="${c}" stroke-width="${sw}"/><circle cx="5" cy="${midY}" r="4" fill="${c}"/><circle cx="${W - 5}" cy="${midY}" r="4" fill="${c}"/>`);
    }
    if (s === 'hollow-dot-both') {
      return baseSvg(`<line x1="9" y1="${midY}" x2="${W - 9}" y2="${midY}" stroke="${c}" stroke-width="${sw}"/><circle cx="5" cy="${midY}" r="3.8" fill="#ffffff" stroke="${c}" stroke-width="1.8"/><circle cx="${W - 5}" cy="${midY}" r="3.8" fill="#ffffff" stroke="${c}" stroke-width="1.8"/>`);
    }
    if (s === 'diamond-both') {
      return baseSvg(`<line x1="9" y1="${midY}" x2="${W - 9}" y2="${midY}" stroke="${c}" stroke-width="${sw}"/><polygon points="6,3 11,${midY} 6,13 1,${midY}" fill="${c}"/><polygon points="${W - 6},3 ${W - 1},${midY} ${W - 6},13 ${W - 11},${midY}" fill="${c}"/>`);
    }
    if (s === 'gradient') {
      const gradId = `lgLine_${W}_${Math.round(sw * 10)}`;
      return baseSvg(`<defs><linearGradient id="${gradId}" x1="0%" y1="0%" x2="100%" y2="0%"><stop offset="0%" stop-color="${c}" stop-opacity="0"/><stop offset="50%" stop-color="${c}" stop-opacity="1"/><stop offset="100%" stop-color="${c}" stop-opacity="0"/></linearGradient></defs><rect x="0" y="${midY - Math.max(1.5, sw / 2)}" width="${W}" height="${Math.max(3, sw)}" rx="2" fill="url(#${gradId})"/>`);
    }
    if (s === 'double') {
      return baseSvg(`<line x1="2" y1="5.5" x2="${W - 2}" y2="5.5" stroke="${c}" stroke-width="1.5"/><line x1="2" y1="10.5" x2="${W - 2}" y2="10.5" stroke="${c}" stroke-width="1.5"/>`);
    }
    if (s === 'dashed') {
      return baseSvg(`<line x1="2" y1="${midY}" x2="${W - 2}" y2="${midY}" stroke="${c}" stroke-width="${sw}" stroke-dasharray="8 5"/>`);
    }
    if (s === 'dotted') {
      return baseSvg(`<line x1="3" y1="${midY}" x2="${W - 3}" y2="${midY}" stroke="${c}" stroke-width="${sw}" stroke-dasharray="2 5" stroke-linecap="round"/>`);
    }
    return baseSvg(`<line x1="2" y1="${midY}" x2="${W - 2}" y2="${midY}" stroke="${c}" stroke-width="${sw}"/>`);
  }

  // Preview đồng nhất 100% khối đặc sắc nét (fill="currentColor")
  function renderShapePreviewSvg(kind) {
    const k = (kind || 'rectangle').toLowerCase();
    if (k === 'rectangle') return '<svg viewBox="0 0 100 100"><rect x="10" y="14" width="80" height="72" fill="currentColor"/></svg>';
    if (k === 'rounded-rect') return '<svg viewBox="0 0 100 100"><rect x="10" y="14" width="80" height="72" rx="18" fill="currentColor"/></svg>';
    if (k === 'pill') return '<svg viewBox="0 0 100 100"><rect x="6" y="28" width="88" height="44" rx="22" fill="currentColor"/></svg>';
    if (k === 'circle') return '<svg viewBox="0 0 100 100"><circle cx="50" cy="50" r="42" fill="currentColor"/></svg>';
    if (k === 'oval') return '<svg viewBox="0 0 100 100"><ellipse cx="50" cy="50" rx="45" ry="29" fill="currentColor"/></svg>';
    const def = shapeSvgDefinitions[k];
    if (!def) return '<svg viewBox="0 0 100 100"><rect x="12" y="12" width="76" height="76" fill="currentColor"/></svg>';
    if (def.tag === 'path') return `<svg viewBox="0 0 100 100"><path d="${def.d}" fill="currentColor"/></svg>`;
    return `<svg viewBox="0 0 100 100"><polygon points="${def.points}" fill="currentColor"/></svg>`;
  }

  const linesCatalog = [
    // Nhóm 1: Cơ bản (7)
    { lineStyle: 'solid',           group: 'basic',     strokeWidth: 1, label: 'Nét liền mảnh',       keywords: 'line net lien manh 1px' },
    { lineStyle: 'solid-medium',    group: 'basic',     strokeWidth: 2, label: 'Nét liền vừa',        keywords: 'line net lien vua 2px' },
    { lineStyle: 'solid-bold',      group: 'basic',     strokeWidth: 4, label: 'Nét liền đậm',        keywords: 'line net lien dam 4px' },
    { lineStyle: 'dashed',          group: 'basic',     strokeWidth: 2, label: 'Nét đứt',             keywords: 'line net dut dashed' },
    { lineStyle: 'dotted',          group: 'basic',     strokeWidth: 2, label: 'Nét chấm',            keywords: 'line net cham dotted' },
    { lineStyle: 'double',          group: 'basic',     strokeWidth: 4, label: 'Đường kẻ đôi',        keywords: 'line ke doi double' },
    { lineStyle: 'gradient',        group: 'basic',     strokeWidth: 3, label: 'Chuyển sắc mờ',       keywords: 'line gradient chuyen sac' },
    // Nhóm 2: Mũi tên & Điểm đầu cuối (6)
    { lineStyle: 'arrow-line',      group: 'decorated', strokeWidth: 2, label: 'Mũi tên 1 đầu',       keywords: 'line mui ten arrow' },
    { lineStyle: 'arrow-both',      group: 'decorated', strokeWidth: 2, label: 'Mũi tên 2 đầu',       keywords: 'line mui ten hai dau' },
    { lineStyle: 'arrow-dashed',    group: 'decorated', strokeWidth: 2, label: 'Mũi tên nét đứt',     keywords: 'line mui ten net dut' },
    { lineStyle: 'dot-both',        group: 'decorated', strokeWidth: 2, label: 'Chấm tròn đặc',       keywords: 'line cham tron dac dot' },
    { lineStyle: 'hollow-dot-both', group: 'decorated', strokeWidth: 2, label: 'Chấm tròn rỗng',      keywords: 'line cham tron rong' },
    { lineStyle: 'diamond-both',    group: 'decorated', strokeWidth: 2, label: 'Hình thoi 2 đầu',     keywords: 'line hinh thoi diamond' },
    // Nhóm 3: Chia cột (1)
    { lineStyle: 'vertical-line',   group: 'divider',   strokeWidth: 2, label: 'Đường kẻ dọc',        keywords: 'line ke doc chia cot vertical' }
  ];

  const shapesCatalog = [
    // Nhóm 1: Hình dạng cơ bản (14)
    { kind: 'rectangle',       group: 'basic',   label: 'Hình vuông / Chữ nhật', keywords: 'vuong chu nhat rect box' },
    { kind: 'rounded-rect',    group: 'basic',   label: 'Bo góc mềm',            keywords: 'bo goc rounded rect' },
    { kind: 'pill',            group: 'basic',   label: 'Viên thuốc (Pill)',     keywords: 'pill vien thuoc tag' },
    { kind: 'circle',          group: 'basic',   label: 'Hình tròn',             keywords: 'tron circle' },
    { kind: 'oval',            group: 'basic',   label: 'Hình bầu dục (Oval)',   keywords: 'bau duc oval ellipse' },
    { kind: 'triangle',        group: 'basic',   label: 'Tam giác lên',          keywords: 'tam giac triangle' },
    { kind: 'triangle-down',   group: 'basic',   label: 'Tam giác xuống',        keywords: 'tam giac xuong triangle' },
    { kind: 'triangle-right',  group: 'basic',   label: 'Tam giác vuông',        keywords: 'tam giac vuong right triangle' },
    { kind: 'diamond',         group: 'basic',   label: 'Hình thoi',             keywords: 'thoi diamond' },
    { kind: 'parallelogram',   group: 'basic',   label: 'Bình hành nghiêng phải', keywords: 'binh hanh parallelogram' },
    { kind: 'parallelogram-l', group: 'basic',   label: 'Bình hành nghiêng trái', keywords: 'binh hanh trai parallelogram' },
    { kind: 'trapezoid',       group: 'basic',   label: 'Hình thang lên',        keywords: 'hinh thang trapezoid' },
    { kind: 'trapezoid-down',  group: 'basic',   label: 'Hình thang xuống',      keywords: 'hinh thang xuong trapezoid' },
    { kind: 'arch',            group: 'basic',   label: 'Khung vòm (Arch)',      keywords: 'khung vom arch cua' },
    // Nhóm 2: Đa giác & Khung thẻ (8)
    { kind: 'pentagon',        group: 'polygon', label: 'Hình ngũ giác',         keywords: 'ngu giac pentagon da giac' },
    { kind: 'hexagon',         group: 'polygon', label: 'Lục giác ngang',        keywords: 'luc giac hexagon da giac' },
    { kind: 'hexagon-v',       group: 'polygon', label: 'Lục giác đứng',         keywords: 'luc giac dung hexagon' },
    { kind: 'heptagon',        group: 'polygon', label: 'Hình thất giác',        keywords: 'that giac heptagon 7 canh' },
    { kind: 'octagon',         group: 'polygon', label: 'Hình bát giác',         keywords: 'bat giac octagon 8 canh' },
    { kind: 'decagon',         group: 'polygon', label: 'Hình thập giác',        keywords: 'thap giac decagon 10 canh' },
    { kind: 'bevel-box',       group: 'polygon', label: 'Khung cắt 4 góc',       keywords: 'cat goc bevel ticket' },
    { kind: 'leaf-box',        group: 'polygon', label: 'Khung bo 2 góc chéo',   keywords: 'bo goc cheo leaf' },
    // Nhóm 3: Mũi tên & Tiến độ (8)
    { kind: 'arrow-right',     group: 'arrow',   label: 'Mũi tên phải',          keywords: 'mui ten phai arrow right' },
    { kind: 'arrow-left',      group: 'arrow',   label: 'Mũi tên trái',          keywords: 'mui ten trai arrow left' },
    { kind: 'arrow-up',        group: 'arrow',   label: 'Mũi tên lên',           keywords: 'mui ten len arrow up' },
    { kind: 'arrow-down',      group: 'arrow',   label: 'Mũi tên xuống',         keywords: 'mui ten xuong arrow down' },
    { kind: 'arrow-both',      group: 'arrow',   label: 'Mũi tên 2 chiều',       keywords: 'mui ten hai chieu arrow both' },
    { kind: 'chevron',         group: 'arrow',   label: 'Mũi tên Chevron',       keywords: 'chevron tien do' },
    { kind: 'tag-arrow',       group: 'arrow',   label: 'Thẻ mũi tên (Tag)',     keywords: 'the mui ten tag' },
    { kind: 'ribbon-arrow',    group: 'arrow',   label: 'Mũi tên ruy-băng',      keywords: 'mui ten ruy bang' },
    // Nhóm 4: Ngôi sao & Huy hiệu (8)
    { kind: 'star-4',          group: 'star',    label: 'Ngôi sao 4 cánh',       keywords: 'sao 4 canh star' },
    { kind: 'star',            group: 'star',    label: 'Ngôi sao 5 cánh',       keywords: 'sao 5 canh star' },
    { kind: 'star-6',          group: 'star',    label: 'Ngôi sao 6 cánh',       keywords: 'sao 6 canh star' },
    { kind: 'star-8',          group: 'star',    label: 'Ngôi sao 8 cánh',       keywords: 'sao 8 canh star' },
    { kind: 'star-12',         group: 'star',    label: 'Ngôi sao 12 cánh nhọn', keywords: 'sao 12 canh star sparkle' },
    { kind: 'burst',           group: 'star',    label: 'Huy hiệu răng cưa',     keywords: 'huy hieu rang cua burst seal' },
    { kind: 'shield',          group: 'star',    label: 'Khiên / Huy hiệu',      keywords: 'khien huy hieu shield badge' },
    { kind: 'plus-shape',      group: 'star',    label: 'Dấu cộng / Chữ thập',   keywords: 'dau cong chu thap plus' },
    // Nhóm 5: Ghi chú & Bong bóng (5)
    { kind: 'callout',         group: 'callout', label: 'Khung ghi chú vuông',   keywords: 'ghi chu callout note' },
    { kind: 'speech-round',    group: 'callout', label: 'Bong bóng trò chuyện',  keywords: 'bong bong tro chuyen speech' },
    { kind: 'thought-bubble',  group: 'callout', label: 'Bong bóng suy nghĩ',    keywords: 'suy nghi thought bubble' },
    { kind: 'ribbon',          group: 'callout', label: 'Thẻ ruy-băng nhọn',     keywords: 'ruy bang ribbon banner' },
    { kind: 'ribbon-slant',    group: 'callout', label: 'Thẻ ruy-băng vát',      keywords: 'ruy bang vat ribbon' },
    // Nhóm 6: Trang trí tinh tế (5)
    { kind: 'semicircle',      group: 'decor',   label: 'Nửa vòng tròn',         keywords: 'nua vong tron ban nguyet semicircle' },
    { kind: 'quarter-circle',  group: 'decor',   label: 'Góc phần tư vòng tròn', keywords: 'goc phan tu quarter' },
    { kind: 'cloud',           group: 'decor',   label: 'Đám mây',               keywords: 'dam may cloud' },
    { kind: 'heart',           group: 'decor',   label: 'Trái tim',              keywords: 'trai tim heart love' },
    { kind: 'droplet',         group: 'decor',   label: 'Giọt nước',             keywords: 'giot nuoc droplet' }
  ];

  // Tạo cấu hình chuẩn cho 48 Hình dạng (dùng chung cho click, kéo thả & Ghost Preview)
  function buildShapePresetByKind(kind, accentColor, accentBg) {
    const primary = accentColor || '#2563eb';
    const bg = accentBg || '#eff6ff';
    const k = (kind || 'rectangle').toLowerCase();
    const base = {
      shapeType: 'rectangle',
      width: 140,
      height: 60,
      fill: bg,
      stroke: primary,
      strokeWidth: 1,
      borderRadius: 0
    };
    switch (k) {
      case 'rounded-rect':
        return Object.assign(base, { borderRadius: 12 });
      case 'pill':
        return Object.assign(base, { width: 130, height: 34, borderRadius: 999 });
      case 'circle':
        return Object.assign(base, { shapeType: 'circle', width: 80, height: 80, borderRadius: 40 });
      case 'oval':
        return Object.assign(base, { shapeType: 'circle', width: 120, height: 70, borderRadius: 999 });
      case 'triangle':
      case 'triangle-down':
      case 'triangle-right':
        return Object.assign(base, { shapeType: k, width: 80, height: 72, fill: primary, stroke: primary });
      case 'diamond':
        return Object.assign(base, { shapeType: k, width: 76, height: 76 });
      case 'parallelogram':
      case 'parallelogram-l':
      case 'trapezoid':
      case 'trapezoid-down':
        return Object.assign(base, { shapeType: k, width: 120, height: 64 });
      case 'arch':
      case 'pentagon':
      case 'hexagon':
      case 'hexagon-v':
      case 'heptagon':
      case 'octagon':
      case 'decagon':
      case 'bevel-box':
      case 'leaf-box':
      case 'shield':
      case 'quarter-circle':
      case 'droplet':
        return Object.assign(base, { shapeType: k, width: 84, height: 84 });
      case 'semicircle':
      case 'cloud':
        return Object.assign(base, { shapeType: k, width: 116, height: 70 });
      case 'heart':
        return Object.assign(base, { shapeType: k, width: 70, height: 66, fill: primary, stroke: primary });
      case 'star':
      case 'star-4':
      case 'star-6':
      case 'star-8':
      case 'star-12':
      case 'burst':
        return Object.assign(base, { shapeType: k, width: 68, height: 68, fill: k === 'star' ? '#f59e0b' : primary, stroke: k === 'star' ? '#d97706' : primary });
      case 'plus-shape':
        return Object.assign(base, { shapeType: k, width: 60, height: 60, fill: primary, stroke: primary });
      case 'arrow-right':
      case 'arrow-left':
      case 'arrow-both':
      case 'chevron':
      case 'tag-arrow':
      case 'ribbon-arrow':
        return Object.assign(base, { shapeType: k, width: 120, height: 48, fill: primary, stroke: primary });
      case 'arrow-up':
      case 'arrow-down':
        return Object.assign(base, { shapeType: k, width: 48, height: 110, fill: primary, stroke: primary });
      case 'ribbon':
      case 'ribbon-slant':
        return Object.assign(base, { shapeType: k, width: 160, height: 38, fill: primary, stroke: primary });
      case 'callout':
      case 'speech-round':
      case 'thought-bubble':
        return Object.assign(base, { shapeType: k, width: 150, height: 84, fill: bg, stroke: primary, strokeWidth: 1.5 });
      default:
        return base;
    }
  }

  // Tạo cấu hình chuẩn cho 14 Đường kẻ (solid, dashed, dotted, double, gradient, arrows, dots, diamond, vertical)
  function buildLinePresetByStyle(rawStyle, strokeWidth, accentColor) {
    const primary = accentColor || '#2563eb';
    const sw = Number(strokeWidth) || 2;
    const allowedStyles = new Set([
      'solid', 'dashed', 'dotted', 'double', 'gradient',
      'arrow-line', 'arrow-both', 'arrow-dashed',
      'dot-both', 'hollow-dot-both', 'diamond-both', 'vertical-line'
    ]);
    const normalizedRaw = (rawStyle || 'solid').toLowerCase();
    const strokeStyle = allowedStyles.has(normalizedRaw) ? normalizedRaw : 'solid';
    if (strokeStyle === 'vertical-line') {
      return {
        shapeType: 'line',
        width: Math.max(sw + 10, 12),
        height: 220,
        stroke: primary,
        strokeWidth: sw,
        strokeStyle: 'vertical-line',
        fill: 'transparent'
      };
    }
    const decorated = new Set(['arrow-line', 'arrow-both', 'arrow-dashed', 'dot-both', 'hollow-dot-both', 'diamond-both']);
    const height = decorated.has(strokeStyle) ? Math.max(sw + 12, 16)
      : strokeStyle === 'double' ? Math.max(sw + 4, 10)
      : Math.max(sw, 6);
    return {
      shapeType: 'line',
      width: 380,
      height,
      stroke: primary,
      strokeWidth: sw,
      strokeStyle,
      fill: 'transparent'
    };
  }

  // Đặt trang thao tác hiện hành (Active Page Synchronization)
  function setActivePage(pageId) {
    if (!pageId || !appState.documentData) return;
    const page = appState.documentData.pages.find(p => p.id === pageId);
    if (!page) return;

    appState.activePageId = pageId;

    // Cập nhật viền sáng active trên các thẻ trang A4
    document.querySelectorAll('.a4-page-card').forEach(card => {
      if (card.dataset.pageId === pageId) {
        card.classList.add('active-page');
      } else {
        card.classList.remove('active-page');
      }
    });

    // Cập nhật chỉ báo trên tab Layers
    const indicator = document.getElementById('layersActivePageIndicator');
    if (indicator) {
      indicator.innerHTML = `<i class="fa-regular fa-file-lines me-1"></i> Trang hiện hành: Trang ${page.pageIndex}`;
    }

    // Cập nhật bộ đếm trang ở bottom status bar
    updatePageCounter();

    // Render lại danh sách lớp khớp với trang hiện hành
    renderLayersTree();
  }


  // ========================================================
  // 13. ĐO LƯỜNG ĐỘ TRỄ XỬ LÝ SỰ KIỆN KÉO/RESIZE (HANDLER LATENCY)
  // ========================================================
  const activeBenchmark = {
    isInteracting: false,
    actionType: '',
    execTimes: []
  };


  Object.assign(Studio, {
    appState,
    defaultBlankDocument,
    cvBlockTemplates,
    textPresets,
    elementPresets,
    shapesCatalog,
    linesCatalog,
    getShapeSvgDefinition,
    renderLineSvgMarkup,
    renderShapePreviewSvg,
    buildShapePresetByKind,
    buildLinePresetByStyle,
    activeBenchmark,
    takeSnapshot,
    restoreSnapshot,
    pushUndoSnapshot,
    normalizeStateAfterHistoryRestore,
    performUndo,
    performRedo,
    updateUndoRedoButtons,
    isPageLocked,
    getSelectedElement,
    getGroupMembers,
    getEffectiveMovingElements,
    updateGroupToolbarButtons,
    updatePageCounter,
    setActivePage
  });
})(window.CanvasStudio = window.CanvasStudio || {});
