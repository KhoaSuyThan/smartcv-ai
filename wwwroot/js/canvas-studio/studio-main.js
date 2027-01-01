/**
 * SmartCV Canvas Studio - Module: studio-main.js
 * Chức năng: Điểm khởi chạy trung tâm SmartCV Canvas Studio
 */
(function (Studio) {
  'use strict';
  const { appState, defaultBlankDocument } = Studio;
  const updateUndoRedoButtons = (...args) => Studio.updateUndoRedoButtons(...args);
  const updatePageCounter = (...args) => Studio.updatePageCounter(...args);
  const setActivePage = (...args) => Studio.setActivePage(...args);
  const initImageUploadControls = (...args) => Studio.initImageUploadControls(...args);
  const loadDocumentFromApi = (...args) => Studio.loadDocumentFromApi(...args);
  const bindAiTranslationControls = (...args) => Studio.bindAiTranslationControls(...args);
  const bindAiBulletRewriteControls = (...args) => Studio.bindAiBulletRewriteControls(...args);
  const bindThumbnailsDrawer = (...args) => Studio.bindThumbnailsDrawer(...args);
  const renderA4Pages = (...args) => Studio.renderA4Pages(...args);
  const bindGlobalKeyboardShortcuts = (...args) => Studio.bindGlobalKeyboardShortcuts(...args);
  const startFpsMonitor = (...args) => Studio.startFpsMonitor(...args);
  const bindTemplateModalControls = (...args) => Studio.bindTemplateModalControls(...args);
  const bindUnplacedItemsControls = (...args) => Studio.bindUnplacedItemsControls(...args);
  const bindHeaderEvents = (...args) => Studio.bindHeaderEvents(...args);
  const bindRibbonTabs = (...args) => Studio.bindRibbonTabs(...args);
  const bindZoomControls = (...args) => Studio.bindZoomControls(...args);
  const bindRibbonToolbarControls = (...args) => Studio.bindRibbonToolbarControls(...args);
  const bindRightResourcePanel = (...args) => Studio.bindRightResourcePanel(...args);
  const bindSidebarLeft = (...args) => Studio.bindSidebarLeft(...args);
  const renderSidebarTemplates = (...args) => Studio.renderSidebarTemplates(...args);
  const renderRightPanelContent = (...args) => Studio.renderRightPanelContent(...args);
  const syncInspectorWithSelectedElement = (...args) => Studio.syncInspectorWithSelectedElement(...args);

  // ========================================================
  // 2. KHỞI CHẠY ỨNG DỤNG (INITIALIZATION)
  // ========================================================
  function initApp() {
    // Khởi tạo khung chờ 1 trang A4 trắng sạch trong lúc chờ API tải CV thật
    appState.documentData = JSON.parse(JSON.stringify(defaultBlankDocument));

    // Nối bộ quản lý lịch sử Undo/Redo từ module dùng chung CanvasMathCore
    const mathCore = window.CanvasMathCore;
    appState.historyManager = (mathCore && mathCore.createUndoRedoManager)
      ? mathCore.createUndoRedoManager(appState.maxHistorySize)
      : null;

    bindHeaderEvents();
    bindRibbonToolbarControls();
    bindZoomControls();
    bindGlobalKeyboardShortcuts();
    bindSidebarLeft();
    if (typeof Studio.bindInspectorEvents === 'function') {
      Studio.bindInspectorEvents();
    }
    renderRightPanelContent();
    renderSidebarTemplates();
    bindThumbnailsDrawer();
    renderA4Pages();
    setActivePage(appState.activePageId);
    syncInspectorWithSelectedElement();
    updatePageCounter();
    updateUndoRedoButtons();
    startFpsMonitor();
    initImageUploadControls();
    bindTemplateModalControls();
    bindUnplacedItemsControls();
    bindAiTranslationControls();
    bindAiBulletRewriteControls();
    if (typeof Studio.bindCoverLetterControls === 'function') {
      Studio.bindCoverLetterControls();
    }
    if (typeof Studio.bindAtsScanControls === 'function') {
      Studio.bindAtsScanControls();
    }
    if (typeof Studio.bindJobMatchStudioControls === 'function') {
      Studio.bindJobMatchStudioControls();
    }
    if (typeof Studio.bindDataModeSwitch === 'function') {
      Studio.bindDataModeSwitch();
    }
    if (typeof Studio.bindAdminTemplateControls === 'function') {
      Studio.bindAdminTemplateControls();
    }
    if (typeof Studio.bindStudioExtras === 'function') {
      Studio.bindStudioExtras();
    }

    // Nạp dữ liệu thực tế từ API Persistence Canvas Studio
    loadDocumentFromApi();
  }


  // Khởi chạy khi DOM hoàn tất
  window.addEventListener('DOMContentLoaded', initApp);

  Object.assign(Studio, {
    initApp
  });
})(window.CanvasStudio = window.CanvasStudio || {});
