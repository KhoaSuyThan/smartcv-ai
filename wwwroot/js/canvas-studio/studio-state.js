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

  // Tạo cấu hình chuẩn cho 12 Hình dạng (dùng chung cho click, kéo thả & Ghost Preview)
  function buildShapePresetByKind(kind, accentColor, accentBg) {
    const primary = accentColor || '#2563eb';
    const bg = accentBg || '#eff6ff';
    const base = {
      shapeType: 'rectangle',
      width: 140,
      height: 60,
      fill: bg,
      stroke: primary,
      strokeWidth: 1,
      borderRadius: 0
    };
    switch (kind) {
      case 'rounded-rect':
        return Object.assign(base, { borderRadius: 12 });
      case 'pill':
        return Object.assign(base, { width: 130, height: 34, borderRadius: 999, fill: bg, stroke: primary, strokeWidth: 1 });
      case 'circle':
        return Object.assign(base, { shapeType: 'circle', width: 80, height: 80, borderRadius: 40 });
      case 'triangle':
        return Object.assign(base, { shapeType: 'triangle', width: 80, height: 72, fill: primary, stroke: primary });
      case 'diamond':
        return Object.assign(base, { shapeType: 'diamond', width: 76, height: 76 });
      case 'pentagon':
        return Object.assign(base, { shapeType: 'pentagon', width: 80, height: 76 });
      case 'hexagon':
        return Object.assign(base, { shapeType: 'hexagon', width: 86, height: 76 });
      case 'star':
        return Object.assign(base, { shapeType: 'star', width: 64, height: 64, fill: '#f59e0b', stroke: '#d97706' });
      case 'arrow-right':
        return Object.assign(base, { shapeType: 'arrow-right', width: 120, height: 48, fill: primary, stroke: primary });
      case 'ribbon':
        return Object.assign(base, { shapeType: 'ribbon', width: 160, height: 38, fill: primary, stroke: primary });
      case 'callout':
        return Object.assign(base, { shapeType: 'callout', width: 150, height: 76, fill: bg, stroke: primary, strokeWidth: 1.5 });
      default:
        return base;
    }
  }

  // Tạo cấu hình chuẩn cho 8 Đường kẻ (solid, dashed, dotted, double, gradient, arrow-line)
  function buildLinePresetByStyle(rawStyle, strokeWidth, accentColor) {
    const primary = accentColor || '#2563eb';
    const sw = Number(strokeWidth) || 2;
    let strokeStyle = 'solid';
    if (rawStyle === 'dashed' || rawStyle === 'dotted' || rawStyle === 'double' || rawStyle === 'gradient' || rawStyle === 'arrow-line') {
      strokeStyle = rawStyle;
    }
    const height = strokeStyle === 'arrow-line' ? Math.max(sw + 12, 16)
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
