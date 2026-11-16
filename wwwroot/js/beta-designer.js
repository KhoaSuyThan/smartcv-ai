/**
 * SmartCV - Beta Designer Canvas Interaction Engine (Stage 3 - SMARTCV-47)
 * Quản lý Bounding Box 8-point handles, Co giãn, Xoay, Bắt dính (Smart Guides),
 * Lịch sử Undo/Redo đa tầng, Inline Rich Text Editor và Bảo vệ IME tiếng Việt.
 */

(function () {
  'use strict';

  // ========================================================
  // 1. STATE QUẢN TRỊ TRUNG TÂM (CENTRAL APP STATE)
  // ========================================================
  const appState = {
    documentId: window.BETADESIGNER_CONFIG?.resumeId || 0,
    title: window.BETADESIGNER_CONFIG?.resumeTitle || "CV Bản Thử Nghiệm",
    zoom: 1.0, // Dải thu phóng: 0.5 - 2.0 (50% - 200%)
    activeRibbonTab: 'home',
    saveStatus: 'prototype', // prototype | dirty | saving | error
    documentData: null,

    // Quản lý Lựa chọn (Selection)
    selectedElementId: null,
    selectedPageId: null,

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

  // Tài liệu mẫu 2 trang A4 chuẩn (Fixture kiểm định từ Giai đoạn 1)
  const defaultMockDocument = {
    pageSize: { widthMm: 210, heightMm: 297, widthPx: 794, heightPx: 1123 },
    pages: [
      {
        id: "page-1",
        pageIndex: 1,
        background: "#ffffff",
        elements: [
          { id: "el-bg-header", type: "shape", shapeType: "rectangle", x: 0, y: 0, width: 794, height: 130, fill: "#f8fafc", stroke: "#e2e8f0", strokeWidth: 1, zIndex: 1, isLocked: false, rotation: 0 },
          { id: "el-avatar-placeholder", type: "shape", shapeType: "rectangle", x: 48, y: 20, width: 90, height: 90, fill: "#e2e8f0", stroke: "#cbd5e1", strokeWidth: 2, borderRadius: 45, zIndex: 2, isLocked: false, rotation: 0 },
          { id: "el-fullname", type: "text", x: 160, y: 28, width: 580, height: 40, text: "NGUYỄN VĂN AN", fontSize: 26, fontWeight: "bold", fontFamily: "Inter, sans-serif", color: "#0f172a", zIndex: 3, isLocked: false, rotation: 0 },
          { id: "el-jobtitle", type: "text", x: 160, y: 70, width: 580, height: 26, text: "Kỹ Sư Phần Mềm Cao Cấp (Full-Stack Engineer)", fontSize: 15, fontWeight: "600", fontFamily: "Inter, sans-serif", color: "#2563eb", zIndex: 3, isLocked: false, rotation: 0 },
          { id: "el-contact", type: "text", x: 160, y: 98, width: 580, height: 20, text: "an.nguyen@example.com • 0912 345 678 • Hà Nội, Việt Nam", fontSize: 12, fontWeight: "normal", fontFamily: "Inter, sans-serif", color: "#64748b", zIndex: 3, isLocked: false, rotation: 0 },
          { id: "el-divider-1", type: "shape", shapeType: "line", x: 48, y: 150, width: 698, height: 2, stroke: "#2563eb", strokeWidth: 2, zIndex: 2, isLocked: false, rotation: 0 },
          { id: "el-summary-heading", type: "text", x: 48, y: 165, width: 698, height: 24, text: "TÓM TẮT MỤC TIÊU NGHỀ NGHIỆP", fontSize: 14, fontWeight: "bold", fontFamily: "Inter, sans-serif", color: "#0f172a", zIndex: 3, isLocked: false, rotation: 0 },
          { id: "el-summary-content", type: "text", x: 48, y: 195, width: 698, height: 70, text: "Hơn 5 năm kinh nghiệm chuyên sâu trong việc phát triển hệ thống web quy mô lớn với kiến trúc microservices trên nền tảng .NET Core và Vue 3. Am hiểu quy trình CI/CD và tối ưu hóa hiệu năng đa nền tảng.", fontSize: 12, fontWeight: "normal", fontFamily: "Inter, sans-serif", color: "#334155", lineHeight: 1.6, zIndex: 3, isLocked: false, rotation: 0 },
          { id: "el-exp-heading", type: "text", x: 48, y: 285, width: 698, height: 24, text: "KINH NGHIỆM LÀM VIỆC", fontSize: 14, fontWeight: "bold", fontFamily: "Inter, sans-serif", color: "#0f172a", zIndex: 3, isLocked: false, rotation: 0 },
          { id: "el-divider-2", type: "shape", shapeType: "line", x: 48, y: 312, width: 698, height: 1, stroke: "#e2e8f0", strokeWidth: 1, zIndex: 2, isLocked: false, rotation: 0 },
          { id: "el-exp-item-1-title", type: "text", x: 48, y: 325, width: 480, height: 22, text: "Trưởng Nhóm Lập Trình Backend — Tập đoàn Công nghệ VinaTech", fontSize: 13, fontWeight: "bold", fontFamily: "Inter, sans-serif", color: "#1e293b", zIndex: 3, isLocked: false, rotation: 0 },
          { id: "el-exp-item-1-date", type: "text", x: 540, y: 325, width: 206, height: 22, text: "03/2022 - Hiện tại", fontSize: 12, fontWeight: "600", fontFamily: "Inter, sans-serif", color: "#64748b", textAlign: "right", zIndex: 3, isLocked: false, rotation: 0 },
          { id: "el-exp-item-1-desc", type: "text", x: 48, y: 352, width: 698, height: 80, text: "• Chỉ đạo kiến trúc hệ thống xử lý phân tán phục vụ 250.000 người dùng hoạt động mỗi ngày.\n• Tái cấu trúc cơ sở dữ liệu SQL Server, giảm độ trễ truy vấn trung bình 45%.\n• Đào tạo và hướng dẫn trực tiếp cho đội ngũ 8 kỹ sư phần mềm trẻ.", fontSize: 12, fontWeight: "normal", fontFamily: "Inter, sans-serif", color: "#334155", lineHeight: 1.6, zIndex: 3, isLocked: false, rotation: 0 }
        ]
      },
      {
        id: "page-2",
        pageIndex: 2,
        background: "#ffffff",
        elements: [
          { id: "el-skills-heading", type: "text", x: 48, y: 48, width: 698, height: 24, text: "KỸ NĂNG CHUYÊN MÔN & CHỨNG CHỈ", fontSize: 14, fontWeight: "bold", fontFamily: "Inter, sans-serif", color: "#0f172a", zIndex: 3, isLocked: false, rotation: 0 },
          { id: "el-divider-p2-1", type: "shape", shapeType: "line", x: 48, y: 75, width: 698, height: 1, stroke: "#e2e8f0", strokeWidth: 1, zIndex: 2, isLocked: false, rotation: 0 },
          { id: "el-skills-badge-1", type: "shape", shapeType: "rectangle", x: 48, y: 90, width: 140, height: 32, fill: "#eff6ff", stroke: "#bfdbfe", strokeWidth: 1, borderRadius: 6, zIndex: 2, isLocked: false, rotation: 0 },
          { id: "el-skills-text-1", type: "text", x: 58, y: 97, width: 120, height: 20, text: "C# / ASP.NET Core", fontSize: 11, fontWeight: "600", fontFamily: "Inter, sans-serif", color: "#1d4ed8", zIndex: 3, isLocked: false, rotation: 0 },
          { id: "el-skills-badge-2", type: "shape", shapeType: "rectangle", x: 200, y: 90, width: 140, height: 32, fill: "#f0fdf4", stroke: "#bbf7d0", strokeWidth: 1, borderRadius: 6, zIndex: 2, isLocked: false, rotation: 0 },
          { id: "el-skills-text-2", type: "text", x: 210, y: 97, width: 120, height: 20, text: "Vue 3 / TypeScript", fontSize: 11, fontWeight: "600", fontFamily: "Inter, sans-serif", color: "#15803d", zIndex: 3, isLocked: false, rotation: 0 },
          { id: "el-edu-heading", type: "text", x: 48, y: 150, width: 698, height: 24, text: "HỌC VẤN & BẰNG CẤP", fontSize: 14, fontWeight: "bold", fontFamily: "Inter, sans-serif", color: "#0f172a", zIndex: 3, isLocked: false, rotation: 0 },
          { id: "el-divider-p2-2", type: "shape", shapeType: "line", x: 48, y: 178, width: 698, height: 1, stroke: "#e2e8f0", strokeWidth: 1, zIndex: 2, isLocked: false, rotation: 0 },
          { id: "el-edu-item-1", type: "text", x: 48, y: 195, width: 698, height: 45, text: "Cử nhân Kỹ thuật Phần mềm — Đại học Bách Khoa Hà Nội (2017 - 2021)\nTốt nghiệp loại Giỏi, GPA: 3.56 / 4.0", fontSize: 12, fontWeight: "normal", fontFamily: "Inter, sans-serif", color: "#334155", lineHeight: 1.6, zIndex: 3, isLocked: false, rotation: 0 }
        ]
      }
    ]
  };

  // ========================================================
  // 2. KHỞI CHẠY ỨNG DỤNG (INITIALIZATION)
  // ========================================================
  function initApp() {
    appState.documentData = JSON.parse(JSON.stringify(defaultMockDocument));

    // Nối bộ quản lý lịch sử Undo/Redo từ module dùng chung CanvasMathCore
    const mathCore = window.CanvasMathCore;
    appState.historyManager = (mathCore && mathCore.createUndoRedoManager)
      ? mathCore.createUndoRedoManager(appState.maxHistorySize)
      : null;

    bindHeaderEvents();
    bindRibbonTabs();
    bindRibbonToolbarControls();
    bindZoomControls();
    bindGlobalKeyboardShortcuts();
    renderA4Pages();
    updatePageCounter();
    updateUndoRedoButtons();
    startFpsMonitor();
  }

  // ========================================================
  // 3. HỆ THỐNG LỊCH SỬ THAO TÁC (UNDO / REDO STACK)
  // ========================================================
  // Chụp bản snapshot tài liệu in-memory
  function takeSnapshot() {
    return JSON.stringify(appState.documentData);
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
    appState.documentData = JSON.parse(previousSnap);

    // Render lại giao diện và đồng bộ Bounding Box
    renderA4Pages();
    refreshBoundingBox();
    updateUndoRedoButtons();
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
    appState.documentData = JSON.parse(nextSnap);

    // Render lại giao diện và đồng bộ Bounding Box
    renderA4Pages();
    refreshBoundingBox();
    updateUndoRedoButtons();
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

  // ========================================================
  // 4. QUẢN LÝ TOP BAR & TỰ DO THU PHÓNG (ZOOM CONTROLS)
  // ========================================================
  function bindHeaderEvents() {
    const titleInput = document.getElementById('docTitleInput');
    if (titleInput) {
      titleInput.value = appState.title;
      titleInput.addEventListener('input', (e) => {
        appState.title = e.target.value;
      });
    }

    const printBtn = document.getElementById('btnPrintDoc');
    if (printBtn) {
      printBtn.addEventListener('click', () => {
        // Bỏ chọn phần tử trước khi in để bản in sạch 100%
        clearSelection();
        window.print();
      });
    }
  }

  function bindRibbonTabs() {
    const tabButtons = document.querySelectorAll('.ribbon-tab-btn');
    tabButtons.forEach(btn => {
      btn.addEventListener('click', () => {
        const tabTarget = btn.dataset.tab;
        if (!tabTarget) return;

        tabButtons.forEach(b => b.classList.remove('active'));
        btn.classList.add('active');

        document.querySelectorAll('.ribbon-panel-content').forEach(p => {
          p.classList.remove('active');
        });

        const activePanel = document.getElementById(`ribbonPanel_${tabTarget}`);
        if (activePanel) {
          activePanel.classList.add('active');
        }
        appState.activeRibbonTab = tabTarget;
      });
    });
  }

  function bindZoomControls() {
    const zoomSlider = document.getElementById('zoomSlider');
    const zoomText = document.getElementById('zoomTextVal');
    const btnResetZoom = document.getElementById('btnResetZoom');
    const btnFitWidth = document.getElementById('btnFitWidth');

    function applyZoom(val) {
      const zoomNum = parseInt(val, 10);
      appState.zoom = zoomNum / 100;
      if (zoomText) zoomText.textContent = `${zoomNum}%`;
      if (zoomSlider) zoomSlider.value = zoomNum;

      document.querySelectorAll('.a4-page-card').forEach(card => {
        card.style.transform = `scale(${appState.zoom})`;
      });

      // Cập nhật lại khung bounding box khớp với zoom
      refreshBoundingBox();
    }

    if (zoomSlider) {
      zoomSlider.addEventListener('input', (e) => {
        applyZoom(e.target.value);
      });
    }

    if (btnResetZoom) {
      btnResetZoom.addEventListener('click', () => {
        applyZoom(100);
      });
    }

    if (btnFitWidth) {
      btnFitWidth.addEventListener('click', () => {
        const viewport = document.getElementById('canvasViewport');
        if (!viewport) return;
        const availableW = viewport.clientWidth - 80;
        const fitRatio = Math.min(2.0, Math.max(0.5, availableW / 794));
        applyZoom(Math.round(fitRatio * 100));
      });
    }
  }

  // ========================================================
  // 5. THIẾT KẾ ĐA TẦNG CHO TRANG A4 (SURFACE & OVERLAY)
  // ========================================================
  // Render lại toàn bộ trang A4 với tách biệt rõ:
  // - Surface: chứa nội dung CV (overflow: hidden, chuẩn khổ in A4)
  // - Interactive Overlay: chứa Bounding Box, Handles, Guides (overflow: visible, không bị cắt)
  function renderA4Pages() {
    const viewport = document.getElementById('canvasViewport');
    if (!viewport || !appState.documentData) return;

    viewport.innerHTML = '';

    appState.documentData.pages.forEach((page) => {
      // 1. Container bao ngoài trang A4
      const pageWrapper = document.createElement('div');
      pageWrapper.className = 'a4-page-card';
      pageWrapper.id = `a4Card_${page.id}`;
      pageWrapper.dataset.pageId = page.id;
      pageWrapper.style.transform = `scale(${appState.zoom})`;

      // Nhãn tiêu đề trang
      const tag = document.createElement('div');
      tag.className = 'a4-page-header-tag';
      tag.textContent = `TRANG A4 #${page.pageIndex} (${appState.documentData.pageSize.widthMm} x ${appState.documentData.pageSize.heightMm} mm)`;
      pageWrapper.appendChild(tag);

      // 2. Mặt giấy A4 chứa nội dung (bị clip chuẩn khổ giấy)
      const surface = document.createElement('div');
      surface.className = 'a4-page-surface';
      surface.id = `surface_${page.id}`;

      // Sắp xếp zIndex tăng dần trước khi render DOM
      const sorted = [...page.elements].sort((a, b) => (a.zIndex || 1) - (b.zIndex || 1));

      sorted.forEach(el => {
        const node = createBoundNode(el, page.id);
        surface.appendChild(node);
      });

      pageWrapper.appendChild(surface);

      // 3. Lớp tương tác phủ trên (chứa Bounding Box, 8 Handles, Smart Guides)
      const overlay = document.createElement('div');
      overlay.className = 'a4-page-interactive-overlay';
      overlay.id = `overlay_${page.id}`;

      // Bounding Box cho trang này
      const bBox = createBoundingBoxElement(page.id);
      overlay.appendChild(bBox);

      // Smart Guide ngang & dọc
      const guideH = document.createElement('div');
      guideH.className = 'smart-guide-line smart-guide-h';
      guideH.id = `guideH_${page.id}`;
      overlay.appendChild(guideH);

      const guideV = document.createElement('div');
      guideV.className = 'smart-guide-line smart-guide-v';
      guideV.id = `guideV_${page.id}`;
      overlay.appendChild(guideV);

      pageWrapper.appendChild(overlay);

      // Nhấp vào vùng trống của trang để bỏ chọn
      pageWrapper.addEventListener('mousedown', (e) => {
        if (e.target === pageWrapper || e.target === surface || e.target === overlay) {
          clearSelection();
        }
      });

      viewport.appendChild(pageWrapper);
    });
  }

  // Tạo phần tử DOM đại diện cho đối tượng CV
  function createBoundNode(el, pageId) {
    const node = document.createElement('div');
    node.className = 'cv-bound-node';
    node.id = `node_${el.id}`;
    node.dataset.elementId = el.id;
    node.dataset.pageId = pageId;

    node.style.left = `${el.x}px`;
    node.style.top = `${el.y}px`;
    node.style.width = `${el.width}px`;
    node.style.height = `${el.height}px`;
    node.style.zIndex = el.zIndex || 1;
    if (el.rotation) {
      node.style.transform = `rotate(${el.rotation}deg)`;
    }
    if (el.isLocked) {
      node.classList.add('is-locked');
    }

    if (el.type === 'shape') {
      if (el.shapeType === 'rectangle') {
        node.style.backgroundColor = el.fill || 'transparent';
        if (el.stroke) node.style.border = `${el.strokeWidth || 1}px solid ${el.stroke}`;
        if (el.borderRadius) node.style.borderRadius = `${el.borderRadius}px`;
      } else if (el.shapeType === 'line') {
        node.style.backgroundColor = el.stroke || '#000000';
        node.style.height = `${el.strokeWidth || 1}px`;
      }
    } else if (el.type === 'text') {
      node.textContent = el.text;
      node.style.fontSize = `${el.fontSize}px`;
      node.style.fontWeight = el.fontWeight || 'normal';
      node.style.fontFamily = el.fontFamily || 'Inter, sans-serif';
      node.style.color = el.color || '#000000';
      if (el.fontStyle) node.style.fontStyle = el.fontStyle;
      if (el.textDecoration) node.style.textDecoration = el.textDecoration;
      if (el.lineHeight) node.style.lineHeight = el.lineHeight;
      if (el.textAlign) node.style.textAlign = el.textAlign;
      node.style.whiteSpace = 'pre-wrap';
      node.style.wordBreak = 'break-word';

      // Inline Rich Text Editing: Nhấp đúp chuột để gõ chữ
      node.addEventListener('dblclick', (e) => {
        if (el.isLocked) return;
        e.stopPropagation();
        startInlineTextEditing(node, el);
      });
    }

    // Sự kiện Mousedown: Chọn phần tử & Bắt đầu Kéo di chuyển (Move)
    node.addEventListener('mousedown', (e) => {
      if (e.button !== 0) return; // Chỉ nhận chuột trái
      if (node.getAttribute('contenteditable') === 'true') return; // Không kéo khi đang gõ chữ

      e.stopPropagation();
      selectElement(el.id, pageId);

      // Nếu phần tử đang bị khóa, không cho kéo
      if (el.isLocked) return;

      initiateElementMove(e, el, pageId);
    });

    return node;
  }

  // ========================================================
  // 6. KHUNG BAO LỰA CHỌN & 8 ĐIỂM NEO (BOUNDING BOX & HANDLES)
  // ========================================================
  function createBoundingBoxElement(pageId) {
    const box = document.createElement('div');
    box.className = 'canvas-bounding-box';
    box.id = `bBox_${pageId}`;

    // 8 Handles co giãn
    const handles = ['nw', 'n', 'ne', 'e', 'se', 's', 'sw', 'w'];
    handles.forEach(h => {
      const handle = document.createElement('div');
      handle.className = `bb-handle handle-${h}`;
      handle.dataset.handleType = h;
      handle.title = `Co giãn (${h.toUpperCase()})`;

      handle.addEventListener('mousedown', (e) => {
        if (e.button !== 0) return;
        e.stopPropagation();
        const el = getSelectedElement();
        if (!el || el.isLocked) return;
        initiateElementResize(e, el, h, pageId);
      });

      box.appendChild(handle);
    });

    // Điểm xoay Rotate Handle
    const rotConn = document.createElement('div');
    rotConn.className = 'bb-rotate-connector';
    box.appendChild(rotConn);

    const rotHandle = document.createElement('div');
    rotHandle.className = 'bb-rotate-handle';
    rotHandle.title = 'Xoay đối tượng (Giữ Shift để xoay góc 15 độ)';
    rotHandle.innerHTML = '<i class="fa-solid fa-rotate"></i>';

    rotHandle.addEventListener('mousedown', (e) => {
      if (e.button !== 0) return;
      e.stopPropagation();
      const el = getSelectedElement();
      if (!el || el.isLocked) return;
      initiateElementRotate(e, el, pageId);
    });

    box.appendChild(rotHandle);

    // Huy hiệu khóa (Lock Badge)
    const lockBadge = document.createElement('div');
    lockBadge.className = 'bb-lock-badge';
    lockBadge.innerHTML = '<i class="fa-solid fa-lock"></i> Đã khóa';
    box.appendChild(lockBadge);

    return box;
  }

  // Chọn phần tử theo ID
  function selectElement(elementId, pageId) {
    appState.selectedElementId = elementId;
    appState.selectedPageId = pageId;

    // Bỏ chọn tất cả các node khác
    document.querySelectorAll('.cv-bound-node').forEach(n => n.classList.remove('selected'));

    const node = document.getElementById(`node_${elementId}`);
    if (node) {
      node.classList.add('selected');
    }

    refreshBoundingBox();
    syncRibbonWithSelectedElement();
  }

  // Bỏ chọn phần tử
  function clearSelection() {
    appState.selectedElementId = null;
    appState.selectedPageId = null;

    document.querySelectorAll('.cv-bound-node').forEach(n => {
      n.classList.remove('selected');
      if (n.getAttribute('contenteditable') === 'true') {
        n.removeAttribute('contenteditable');
      }
    });

    document.querySelectorAll('.canvas-bounding-box').forEach(b => {
      b.classList.remove('active');
    });

    syncRibbonWithSelectedElement();
  }

  // Lấy dữ liệu phần tử đang được chọn
  function getSelectedElement() {
    if (!appState.selectedElementId || !appState.documentData) return null;
    for (const page of appState.documentData.pages) {
      const found = page.elements.find(el => el.id === appState.selectedElementId);
      if (found) return found;
    }
    return null;
  }

  // Làm mới vị trí khung Bounding Box khớp với phần tử đang chọn
  function refreshBoundingBox() {
    // Ẩn tất cả các bounding box trước
    document.querySelectorAll('.canvas-bounding-box').forEach(b => {
      b.classList.remove('active', 'locked-box');
    });

    const el = getSelectedElement();
    if (!el || !appState.selectedPageId) return;

    const bBox = document.getElementById(`bBox_${appState.selectedPageId}`);
    if (!bBox) return;

    bBox.style.left = `${el.x}px`;
    bBox.style.top = `${el.y}px`;
    bBox.style.width = `${el.width}px`;
    bBox.style.height = `${el.height}px`;

    if (el.rotation) {
      bBox.style.transform = `rotate(${el.rotation}deg)`;
    } else {
      bBox.style.transform = 'none';
    }

    if (el.isLocked) {
      bBox.classList.add('locked-box');
    }

    bBox.classList.add('active');
  }

  // ========================================================
  // 7. DI CHUYỂN & CĂN DÓNG BẮT DÍNH (MOVE & SMART GUIDES)
  // ========================================================
  function initiateElementMove(startEvent, el, pageId) {
    const startMouseX = startEvent.clientX;
    const startMouseY = startEvent.clientY;
    const initialX = el.x;
    const initialY = el.y;
    const zoom = appState.zoom || 1.0;
    const node = document.getElementById(`node_${el.id}`);
    const bBox = document.getElementById(`bBox_${pageId}`);

    // Chụp lại snapshot trước khi bắt đầu di chuyển
    const beforeSnapshot = takeSnapshot();
    let hasMoved = false;

    // Danh sách các mục tiêu căn dóng trên cùng trang
    const page = appState.documentData.pages.find(p => p.id === pageId);
    const otherElements = page ? page.elements.filter(o => o.id !== el.id) : [];

    // Bắt đầu theo dõi hiệu năng thao tác Move thực tế
    startInteractionBenchmark('Move');

    function onMouseMove(moveEvent) {
      const t0 = performance.now();
      const mathCore = window.CanvasMathCore;
      const dx = mathCore ? mathCore.normalizeZoomDelta(moveEvent.clientX - startMouseX, zoom) : ((moveEvent.clientX - startMouseX) / zoom);
      const dy = mathCore ? mathCore.normalizeZoomDelta(moveEvent.clientY - startMouseY, zoom) : ((moveEvent.clientY - startMouseY) / zoom);

      if (!hasMoved && (Math.abs(dx) > 2 || Math.abs(dy) > 2)) {
        hasMoved = true;
        if (node) node.style.opacity = '0.85';
      }

      if (hasMoved) {
        let targetX = Math.round(initialX + dx);
        let targetY = Math.round(initialY + dy);

        // Áp dụng thuật toán Bắt dính Thông minh (Smart Snapping)
        const snapped = applySmartSnapping(targetX, targetY, el.width, el.height, otherElements, pageId);
        targetX = snapped.x;
        targetY = snapped.y;

        el.x = targetX;
        el.y = targetY;

        if (node) {
          node.style.left = `${targetX}px`;
          node.style.top = `${targetY}px`;
        }
        if (bBox) {
          bBox.style.left = `${targetX}px`;
          bBox.style.top = `${targetY}px`;
        }

        const t1 = performance.now();
        recordActiveFrame(t1 - t0);
      }
    }

    function onMouseUp() {
      window.removeEventListener('mousemove', onMouseMove);
      window.removeEventListener('mouseup', onMouseUp);

      // Kết thúc benchmark thao tác
      stopInteractionBenchmark();

      // Ẩn đường căn dóng
      hideSmartGuides(pageId);

      if (node) node.style.opacity = '1.0';

      if (hasMoved) {
        // Ghi một bước Undo duy nhất khi kết thúc kéo
        pushUndoSnapshot(beforeSnapshot);
        window.cycleMockSaveState('dirty');
      }
    }

    window.addEventListener('mousemove', onMouseMove);
    window.addEventListener('mouseup', onMouseUp);
  }

  // Thuật toán Bắt dính Thông minh (Smart Snapping)
  function applySmartSnapping(x, y, w, h, others, pageId) {
    const snapThreshold = 5; // Ngưỡng bắt dính 5px

    // Tập hợp các mục tiêu căn dóng trục X và trục Y (Lề A4 và các phần tử khác)
    const targetsX = [48, 397, 746];
    const targetsY = [48, 561.5, 1075];

    others.forEach(o => {
      targetsX.push(o.x, o.x + o.width / 2, o.x + o.width);
      targetsY.push(o.y, o.y + o.height / 2, o.y + o.height);
    });

    const mathCore = window.CanvasMathCore;
    const snapped = mathCore
      ? mathCore.applySmartSnapping(x, y, w, h, targetsX, targetsY, snapThreshold)
      : { x, y, guideX: null, guideY: null };

    // Hiển thị đường dóng trực quan
    showSmartGuides(pageId, snapped.guideX, snapped.guideY);

    return { x: snapped.x, y: snapped.y };
  }

  function showSmartGuides(pageId, guideX, guideY) {
    const gH = document.getElementById(`guideH_${pageId}`);
    const gV = document.getElementById(`guideV_${pageId}`);

    if (gV) {
      if (guideX !== null) {
        gV.style.left = `${guideX}px`;
        gV.classList.add('active');
      } else {
        gV.classList.remove('active');
      }
    }

    if (gH) {
      if (guideY !== null) {
        gH.style.top = `${guideY}px`;
        gH.classList.add('active');
      } else {
        gH.classList.remove('active');
      }
    }
  }

  function hideSmartGuides(pageId) {
    const gH = document.getElementById(`guideH_${pageId}`);
    const gV = document.getElementById(`guideV_${pageId}`);
    if (gH) gH.classList.remove('active');
    if (gV) gV.classList.remove('active');
  }

  // ========================================================
  // 8. CO GIÃN KÍCH THƯỚC CHUẨN MỰC (FIXED ANCHOR & ROTATION PROJECTION)
  // ========================================================
  function initiateElementResize(startEvent, el, handleType, pageId) {
    const startMouseX = startEvent.clientX;
    const startMouseY = startEvent.clientY;
    const initialX = el.x;
    const initialY = el.y;
    const initialW = el.width;
    const initialH = el.height;
    const zoom = appState.zoom || 1.0;
    const initialRotation = el.rotation || 0;
    const node = document.getElementById(`node_${el.id}`);
    const bBox = document.getElementById(`bBox_${pageId}`);

    const beforeSnapshot = takeSnapshot();
    let hasResized = false;

    // Bắt đầu theo dõi độ trễ xử lý thao tác Resize
    startInteractionBenchmark('Resize');

    function onMouseMove(moveEvent) {
      const t0 = performance.now();

      // 1. Độ dịch chuyển chuột trên màn hình quy đổi theo tỉ lệ zoom qua CanvasMathCore
      const mathCore = window.CanvasMathCore;
      const globalDx = mathCore ? mathCore.normalizeZoomDelta(moveEvent.clientX - startMouseX, zoom) : ((moveEvent.clientX - startMouseX) / zoom);
      const globalDy = mathCore ? mathCore.normalizeZoomDelta(moveEvent.clientY - startMouseY, zoom) : ((moveEvent.clientY - startMouseY) / zoom);

      if (!hasResized && (Math.abs(globalDx) > 1 || Math.abs(globalDy) > 1)) {
        hasResized = true;
      }

      if (hasResized) {
        // 2. Chiếu vector dịch chuyển chuột và tính toán co giãn neo đối diện cố định qua CanvasMathCore
        const mathCore = window.CanvasMathCore;
        const lockAspect = moveEvent.shiftKey; // Giữ Shift để khóa tỉ lệ khung hình

        let newX = initialX;
        let newY = initialY;
        let newW = initialW;
        let newH = initialH;

        if (mathCore) {
          const pointer = mathCore.projectPointerToLocal(globalDx, globalDy, initialRotation);
          const resized = mathCore.computeResizeWithAnchor(
            initialX, initialY, initialW, initialH,
            pointer.localDx, pointer.localDy,
            handleType, lockAspect, initialRotation
          );
          newX = resized.x;
          newY = resized.y;
          newW = resized.width;
          newH = resized.height;
        }

        if (node) {
          node.style.left = `${newX}px`;
          node.style.top = `${newY}px`;
          node.style.width = `${newW}px`;
          node.style.height = `${newH}px`;
        }
        if (bBox) {
          bBox.style.left = `${newX}px`;
          bBox.style.top = `${newY}px`;
          bBox.style.width = `${newW}px`;
          bBox.style.height = `${newH}px`;
        }

        el.x = newX;
        el.y = newY;
        el.width = newW;
        el.height = newH;

        const t1 = performance.now();
        recordActiveFrame(t1 - t0);
      }
    }

    function onMouseUp() {
      window.removeEventListener('mousemove', onMouseMove);
      window.removeEventListener('mouseup', onMouseUp);

      // Kết thúc benchmark thao tác
      stopInteractionBenchmark();

      if (hasResized) {
        pushUndoSnapshot(beforeSnapshot);
        window.cycleMockSaveState('dirty');
      }
    }

    window.addEventListener('mousemove', onMouseMove);
    window.addEventListener('mouseup', onMouseUp);
  }

  // ========================================================
  // 9. XOAY ĐỐI TƯỢNG (ELEMENT ROTATION)
  // ========================================================
  function initiateElementRotate(startEvent, el, pageId) {
    const node = document.getElementById(`node_${el.id}`);
    const bBox = document.getElementById(`bBox_${pageId}`);
    const card = document.getElementById(`a4Card_${pageId}`);
    if (!card) return;

    const cardRect = card.getBoundingClientRect();
    const zoom = appState.zoom || 1.0;

    // Tâm xoay của đối tượng
    const centerX = cardRect.left + (el.x + el.width / 2) * zoom;
    const centerY = cardRect.top + (el.y + el.height / 2) * zoom;

    const beforeSnapshot = takeSnapshot();
    let hasRotated = false;

    function onMouseMove(moveEvent) {
      const mouseX = moveEvent.clientX;
      const mouseY = moveEvent.clientY;

      // Tính góc xoay bằng hàm Arc Tangent 2
      const radians = Math.atan2(mouseY - centerY, mouseX - centerX);
      let degrees = Math.round(radians * (180 / Math.PI)) + 90;

      // Chuẩn hóa góc xoay 0 - 360
      if (degrees < 0) degrees += 360;
      if (degrees >= 360) degrees -= 360;

      // Giữ Shift để snap góc mỗi 15 độ
      if (moveEvent.shiftKey) {
        degrees = Math.round(degrees / 15) * 15;
      }

      if (degrees !== el.rotation) {
        hasRotated = true;
        el.rotation = degrees;

        if (node) node.style.transform = `rotate(${degrees}deg)`;
        if (bBox) bBox.style.transform = `rotate(${degrees}deg)`;

        recordFramePerformance();
      }
    }

    function onMouseUp() {
      window.removeEventListener('mousemove', onMouseMove);
      window.removeEventListener('mouseup', onMouseUp);

      if (hasRotated) {
        pushUndoSnapshot(beforeSnapshot);
        window.cycleMockSaveState('dirty');
      }
    }

    window.addEventListener('mousemove', onMouseMove);
    window.addEventListener('mouseup', onMouseUp);
  }

  // ========================================================
  // 10. SOẠN THẢO VĂN BẢN TRỰC TIẾP & BẢO VỆ IME TIẾNG VIỆT
  // ========================================================
  function startInlineTextEditing(node, el) {
    const beforeSnapshot = takeSnapshot();
    const originalText = el.text;

    node.setAttribute('contenteditable', 'true');
    node.focus();

    // Đưa con trỏ văn bản về cuối
    const range = document.createRange();
    range.selectNodeContents(node);
    range.collapse(false);
    const sel = window.getSelection();
    sel.removeAllRanges();
    sel.addRange(range);

    // Bắt trạng thái gõ bàn phím tiếng Việt (Unikey Telex/VNI)
    node.addEventListener('compositionstart', () => {
      appState.isComposing = true;
    });

    node.addEventListener('compositionend', () => {
      appState.isComposing = false;
    });

    function onBlur() {
      node.removeAttribute('contenteditable');
      node.removeEventListener('blur', onBlur);

      const updatedText = node.innerText.trim();
      if (updatedText !== originalText) {
        el.text = updatedText;
        pushUndoSnapshot(beforeSnapshot);
        window.cycleMockSaveState('dirty');
      }
    }

    node.addEventListener('blur', onBlur);
  }

  // ========================================================
  // 11. BẢO VỆ PHÍM TẮT TOÀN CỤC (GLOBAL KEYBOARD SHORTCUTS)
  // ========================================================
  function bindGlobalKeyboardShortcuts() {
    window.addEventListener('keydown', (e) => {
      // BẢO VỆ IME & Ô NHẬP LIỆU:
      // Sử dụng CanvasMathCore.shouldInterceptGlobalHotkey để kiểm tra an toàn bàn phím
      const activeEl = document.activeElement;
      const isContentEditable = Boolean(activeEl && activeEl.isContentEditable);
      const tagName = activeEl ? activeEl.tagName : '';
      const mathCore = window.CanvasMathCore;

      const canIntercept = mathCore
        ? mathCore.shouldInterceptGlobalHotkey(appState.isComposing, isContentEditable, tagName)
        : (!appState.isComposing && !isContentEditable && !['INPUT', 'TEXTAREA', 'SELECT'].includes(tagName));

      if (!canIntercept) {
        return;
      }

      // 1. Phím tắt Undo: Ctrl + Z
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'z' && !e.shiftKey) {
        e.preventDefault();
        performUndo();
        return;
      }

      // 2. Phím tắt Redo: Ctrl + Y hoặc Ctrl + Shift + Z
      if ((e.ctrlKey || e.metaKey) && (e.key.toLowerCase() === 'y' || (e.shiftKey && e.key.toLowerCase() === 'z'))) {
        e.preventDefault();
        performRedo();
        return;
      }

      // 3. Phím Delete hoặc Backspace: Xóa phần tử đang chọn
      if (e.key === 'Delete' || e.key === 'Backspace') {
        const el = getSelectedElement();
        if (el && !el.isLocked) {
          e.preventDefault();
          deleteSelectedElement();
        }
        return;
      }

      // 4. Phím Mũi tên: Di chuyển vi chỉnh (1px, hoặc 10px với Shift)
      if (['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown'].includes(e.key)) {
        const el = getSelectedElement();
        if (el && !el.isLocked) {
          e.preventDefault();
          const step = e.shiftKey ? 10 : 1;
          const beforeSnap = takeSnapshot();

          if (e.key === 'ArrowLeft') el.x -= step;
          if (e.key === 'ArrowRight') el.x += step;
          if (e.key === 'ArrowUp') el.y -= step;
          if (e.key === 'ArrowDown') el.y += step;

          const node = document.getElementById(`node_${el.id}`);
          if (node) {
            node.style.left = `${el.x}px`;
            node.style.top = `${el.y}px`;
          }
          refreshBoundingBox();
          pushUndoSnapshot(beforeSnap);
          window.cycleMockSaveState('dirty');
        }
      }
    });
  }

  // ========================================================
  // 12. CÔNG CỤ ĐỊNH DẠNG RIBBON TOOLBAR & KHÓA ĐỐI TƯỢNG
  // ========================================================
  function bindRibbonToolbarControls() {
    // 1. Nút Hoàn tác & Làm lại
    const btnUndo = document.getElementById('btnUndo');
    if (btnUndo) btnUndo.addEventListener('click', performUndo);

    const btnRedo = document.getElementById('btnRedo');
    if (btnRedo) btnRedo.addEventListener('click', performRedo);

    // 2. Định dạng Văn bản: Font Family, Size, Bold, Italic, Underline
    const selectFont = document.getElementById('selectFontFamily');
    if (selectFont) {
      selectFont.addEventListener('change', (e) => {
        applyFormattingToSelected('fontFamily', e.target.value);
      });
    }

    const selectSize = document.getElementById('selectFontSize');
    if (selectSize) {
      selectSize.addEventListener('change', (e) => {
        applyFormattingToSelected('fontSize', parseInt(e.target.value, 10));
      });
    }

    const btnBold = document.getElementById('btnBold');
    if (btnBold) {
      btnBold.addEventListener('click', () => {
        const el = getSelectedElement();
        if (!el || el.type !== 'text') return;
        const newWeight = (el.fontWeight === 'bold' || el.fontWeight === '700') ? 'normal' : 'bold';
        applyFormattingToSelected('fontWeight', newWeight);
      });
    }

    const btnItalic = document.getElementById('btnItalic');
    if (btnItalic) {
      btnItalic.addEventListener('click', () => {
        const el = getSelectedElement();
        if (!el || el.type !== 'text') return;
        const newStyle = (el.fontStyle === 'italic') ? 'normal' : 'italic';
        applyFormattingToSelected('fontStyle', newStyle);
      });
    }

    const btnUnderline = document.getElementById('btnUnderline');
    if (btnUnderline) {
      btnUnderline.addEventListener('click', () => {
        const el = getSelectedElement();
        if (!el || el.type !== 'text') return;
        const newDeco = (el.textDecoration === 'underline') ? 'none' : 'underline';
        applyFormattingToSelected('textDecoration', newDeco);
      });
    }

    // 3. Căn lề văn bản
    ['Left', 'Center', 'Right'].forEach(align => {
      const btn = document.getElementById(`btnAlign${align}`);
      if (btn) {
        btn.addEventListener('click', () => {
          applyFormattingToSelected('textAlign', align.toLowerCase());
        });
      }
    });

    // 4. Màu chữ & Màu nền
    const inputTextColor = document.getElementById('inputTextColor');
    if (inputTextColor) {
      inputTextColor.addEventListener('input', (e) => {
        applyFormattingToSelected('color', e.target.value);
      });
    }

    const inputBgColor = document.getElementById('inputBgColor');
    if (inputBgColor) {
      inputBgColor.addEventListener('input', (e) => {
        const el = getSelectedElement();
        if (!el) return;
        if (el.type === 'shape') {
          applyFormattingToSelected('fill', e.target.value);
        } else if (el.type === 'text') {
          applyFormattingToSelected('backgroundColor', e.target.value);
        }
      });
    }

    // 5. Khóa / Mở khóa đối tượng (Lock / Unlock)
    const btnLock = document.getElementById('btnLockElement');
    if (btnLock) {
      btnLock.addEventListener('click', () => {
        const el = getSelectedElement();
        if (!el) return;
        const beforeSnap = takeSnapshot();
        el.isLocked = !el.isLocked;

        const node = document.getElementById(`node_${el.id}`);
        if (node) {
          node.classList.toggle('is-locked', el.isLocked);
        }

        refreshBoundingBox();
        syncRibbonWithSelectedElement();
        pushUndoSnapshot(beforeSnap);
        window.cycleMockSaveState('dirty');
      });
    }

    // 6. Xóa đối tượng
    const btnDelete = document.getElementById('btnDeleteElement');
    if (btnDelete) {
      btnDelete.addEventListener('click', () => {
        deleteSelectedElement();
      });
    }
  }

  // Áp dụng thuộc tính định dạng cho phần tử đang chọn và lưu Undo
  function applyFormattingToSelected(property, value) {
    const el = getSelectedElement();
    if (!el || el.isLocked) return;

    const beforeSnap = takeSnapshot();
    el[property] = value;

    const node = document.getElementById(`node_${el.id}`);
    if (node) {
      if (property === 'fontFamily') node.style.fontFamily = value;
      if (property === 'fontSize') node.style.fontSize = `${value}px`;
      if (property === 'fontWeight') node.style.fontWeight = value;
      if (property === 'fontStyle') node.style.fontStyle = value;
      if (property === 'textDecoration') node.style.textDecoration = value;
      if (property === 'textAlign') node.style.textAlign = value;
      if (property === 'color') node.style.color = value;
      if (property === 'fill') node.style.backgroundColor = value;
      if (property === 'backgroundColor') node.style.backgroundColor = value;
    }

    pushUndoSnapshot(beforeSnap);
    window.cycleMockSaveState('dirty');
    syncRibbonWithSelectedElement();
  }

  // Đồng bộ trạng thái của Ribbon Toolbar theo phần tử đang chọn
  function syncRibbonWithSelectedElement() {
    const el = getSelectedElement();
    const selectFont = document.getElementById('selectFontFamily');
    const selectSize = document.getElementById('selectFontSize');
    const btnBold = document.getElementById('btnBold');
    const btnItalic = document.getElementById('btnItalic');
    const btnUnderline = document.getElementById('btnUnderline');
    const iconLock = document.getElementById('iconLock');
    const textLock = document.getElementById('textLock');

    if (!el) {
      if (iconLock) iconLock.className = 'fa-solid fa-lock-open';
      if (textLock) textLock.textContent = 'Khóa';
      return;
    }

    // Cập nhật trạng thái khóa
    if (iconLock && textLock) {
      if (el.isLocked) {
        iconLock.className = 'fa-solid fa-lock';
        textLock.textContent = 'Mở khóa';
      } else {
        iconLock.className = 'fa-solid fa-lock-open';
        textLock.textContent = 'Khóa';
      }
    }

    // Cập nhật Font & Size
    if (el.type === 'text') {
      if (selectFont && el.fontFamily) selectFont.value = el.fontFamily;
      if (selectSize && el.fontSize) selectSize.value = el.fontSize.toString();

      if (btnBold) {
        const isBold = el.fontWeight === 'bold' || el.fontWeight === '700';
        btnBold.style.color = isBold ? '#2563eb' : '';
      }
      if (btnItalic) {
        btnItalic.style.color = (el.fontStyle === 'italic') ? '#2563eb' : '';
      }
      if (btnUnderline) {
        btnUnderline.style.color = (el.textDecoration === 'underline') ? '#2563eb' : '';
      }
    }
  }

  // Xóa phần tử đang chọn và lưu vào Undo
  function deleteSelectedElement() {
    const el = getSelectedElement();
    if (!el || el.isLocked || !appState.selectedPageId) return;

    const beforeSnap = takeSnapshot();
    const page = appState.documentData.pages.find(p => p.id === appState.selectedPageId);
    if (!page) return;

    // Loại bỏ phần tử khỏi mảng
    page.elements = page.elements.filter(item => item.id !== el.id);

    // Xóa DOM node
    const node = document.getElementById(`node_${el.id}`);
    if (node) node.remove();

    clearSelection();
    pushUndoSnapshot(beforeSnap);
    window.cycleMockSaveState('dirty');
  }

  // Cập nhật số trang
  function updatePageCounter() {
    const counter = document.getElementById('statusPageCounter');
    if (counter && appState.documentData) {
      counter.textContent = `Trang 1 / ${appState.documentData.pages.length}`;
    }
  }

  // ========================================================
  // 13. ĐO LƯỜNG ĐỘ TRỄ XỬ LÝ SỰ KIỆN KÉO/RESIZE (HANDLER LATENCY)
  // ========================================================
  const activeBenchmark = {
    isInteracting: false,
    actionType: '',
    execTimes: []
  };

  function startInteractionBenchmark(action) {
    activeBenchmark.isInteracting = true;
    activeBenchmark.actionType = action;
    activeBenchmark.execTimes = [];
  }

  function recordActiveFrame(execDurationMs) {
    if (!activeBenchmark.isInteracting) return;
    activeBenchmark.execTimes.push(execDurationMs);

    // Cập nhật nhãn trạng thái: thời gian xử lý của sự kiện gần nhất
    const fpsCounter = document.getElementById('statusFpsCounter');
    if (fpsCounter) {
      fpsCounter.textContent = `⚡ [${activeBenchmark.actionType}]: ${execDurationMs.toFixed(2)}ms xử lý`;
      fpsCounter.style.color = (execDurationMs < 2.0) ? '#059669' : '#d97706';
    }
  }

  function stopInteractionBenchmark() {
    if (!activeBenchmark.isInteracting) return;
    activeBenchmark.isInteracting = false;

    const samples = activeBenchmark.execTimes;
    if (samples.length > 0) {
      samples.sort((a, b) => a - b);
      const median = samples[Math.floor(samples.length / 2)].toFixed(3);
      const p95 = samples[Math.floor(samples.length * 0.95)].toFixed(3);
      const max = samples[samples.length - 1].toFixed(3);

      const report = {
        action: activeBenchmark.actionType,
        sampleCount: samples.length,
        medianLatencyMs: parseFloat(median),
        p95LatencyMs: parseFloat(p95),
        maxLatencyMs: parseFloat(max),
        timestamp: new Date().toISOString()
      };

      window.ACTIVE_INTERACTION_BENCHMARK_REPORT = report;
      console.log(`[Interaction Latency] Thao tác: ${report.action} | Số mẫu: ${report.sampleCount} | Median: ${report.medianLatencyMs}ms | p95: ${report.p95LatencyMs}ms | Max: ${report.maxLatencyMs}ms`);

      const fpsCounter = document.getElementById('statusFpsCounter');
      if (fpsCounter) {
        fpsCounter.textContent = `⚡ ${report.action}: ${report.medianLatencyMs}ms (p95: ${report.p95LatencyMs}ms)`;
        fpsCounter.style.color = '#059669';
      }
    }
  }

  // ========================================================
  // 14. ĐO TẦN SUẤT CALLBACK REQUESTANIMATIONFRAME (RAF RATE)
  // Chỉ số này đo nhịp gọi callback RAF của trình duyệt trước chu kỳ vẽ màn hình,
  // không suy diễn thành GPU presentation rate (tốc độ trình chiếu khung hình thực tế).
  // ========================================================
  function startFpsMonitor() {
    let lastTime = performance.now();
    let frames = 0;

    function checkFps(now) {
      frames++;
      if (now >= lastTime + 1000) {
        if (!activeBenchmark.isInteracting) {
          const rafHz = Math.round((frames * 1000) / (now - lastTime));
          const frameTimeMs = (1000 / Math.max(1, rafHz)).toFixed(1);
          const fpsCounter = document.getElementById('statusFpsCounter');
          if (fpsCounter) {
            fpsCounter.textContent = `⚡ RAF: ${rafHz} Hz (${frameTimeMs}ms)`;
            fpsCounter.style.color = (rafHz >= 55) ? '#059669' : '#d97706';
            fpsCounter.title = `Tần suất callback requestAnimationFrame: ${rafHz} Hz (chu kỳ ~${frameTimeMs}ms)`;
          }
        }
        frames = 0;
        lastTime = now;
      }
      requestAnimationFrame(checkFps);
    }

    requestAnimationFrame(checkFps);
  }

  // Khởi chạy khi DOM hoàn tất
  window.addEventListener('DOMContentLoaded', initApp);
})();
