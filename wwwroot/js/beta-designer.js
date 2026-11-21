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
    saveStatus: 'saved', // saved | saving | dirty | error | conflict
    currentVersion: 1,
    generalData: {},
    sectionsData: [],
    metadata: {},
    unplacedItems: [], // Danh sách các mục chưa được bố trí trên trang (SMARTCV-51)
    selectedTemplateKey: null, // Khóa mẫu được chọn trong modal đổi mẫu
    autoSaveTimer: null,
    isSaving: false,
    savePending: false,
    activeSaveContext: null, // { saveRequestId, clientVersion, bodyJson } phục vụ idempotent retry
    saveRetryCount: 0,
    documentData: null,

    // Quản lý Lựa chọn & Trang hiện hành (Active Page)
    selectedElementId: null,
    selectedPageId: null,
    activePageId: 'page-1',

    // Bảng công cụ bên phải (Right Resource Panel)
    isRightPanelCollapsed: false,
    activeRightPanelTab: 'blocks', // blocks | text | elements | layers | properties

    // SMARTCV-55: Chế độ Lưới căn chỉnh & Xem 2 trang song song
    showGrid: false,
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

  // Tài liệu mẫu 2 trang A4 chuẩn (Fixture kiểm định từ Giai đoạn 1)
  const defaultMockDocument = {
    pageSize: { widthMm: 210, heightMm: 297, widthPx: 794, heightPx: 1123 },
    pages: [
      {
        id: "page-1",
        pageIndex: 1,
        background: "#ffffff",
        isLocked: false,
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
        isLocked: false,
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
    bindRightResourcePanel();
    bindSidebarLeft();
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

    // Nạp dữ liệu thực tế từ API Persistence Beta (SMARTCV-50)
    loadDocumentFromApi();
  }

  // ========================================================
  // 2.1. CƠ CHẾ AUTO-SAVE, PERSISTENCE & CONCURRENCY (SMARTCV-50)
  // ========================================================
  function setSaveStatus(status, customText) {
    appState.saveStatus = status;
    const badge = document.getElementById('statusSaveBadge');
    if (!badge) return;

    badge.className = 'status-badge status-' + status;

    let iconHtml = '<i class="fa-solid fa-cloud-check"></i>';
    let text = customText || 'Đã lưu vào tài khoản';

    if (status === 'saving') {
      iconHtml = '<i class="fa-solid fa-arrows-rotate fa-spin"></i>';
      text = customText || 'Đang tự động lưu...';
    } else if (status === 'dirty') {
      iconHtml = '<i class="fa-solid fa-circle-dot" style="color: #f59e0b;"></i>';
      text = customText || 'Có thay đổi chưa lưu';
      scheduleAutoSave(2000);
    } else if (status === 'error') {
      iconHtml = '<i class="fa-solid fa-triangle-exclamation"></i>';
      text = customText || 'Lỗi kết nối';
    } else if (status === 'conflict') {
      iconHtml = '<i class="fa-solid fa-triangle-exclamation"></i>';
      text = customText || 'Xung đột phiên bản - CV đã được sửa ở nơi khác';
    } else if (status === 'saved') {
      iconHtml = '<i class="fa-solid fa-cloud-check"></i>';
      text = customText || 'Đã lưu vào tài khoản';
    }

    badge.innerHTML = `${iconHtml} <span>${text}</span>`;
  }
  window.cycleMockSaveState = setSaveStatus;

  function scheduleAutoSave(delayMs = 2000) {
    if (appState.autoSaveTimer) {
      clearTimeout(appState.autoSaveTimer);
      appState.autoSaveTimer = null;
    }
    // Nếu đang trong tiến trình lưu HTTP, đánh dấu cờ savePending để kích hoạt lại ngay sau khi request kết thúc
    if (appState.isSaving) {
      appState.savePending = true;
      return;
    }
    appState.autoSaveTimer = setTimeout(() => {
      saveDocumentToServer(false);
    }, delayMs);
  }

  async function saveDocumentToServer(isManual = false) {
    if (appState.autoSaveTimer) {
      clearTimeout(appState.autoSaveTimer);
      appState.autoSaveTimer = null;
    }
    // Nếu đang trong một lượt lưu khác, đánh dấu savePending và đợi lượt đó hoàn tất
    if (appState.isSaving) {
      appState.savePending = true;
      return;
    }
    if (!appState.documentData) return;

    const adapter = window.BetaDesignerAdapter;
    if (!adapter) {
      console.warn('[BetaDesigner] Chưa tải module BetaDesignerAdapter');
      return;
    }

    appState.isSaving = true;
    setSaveStatus('saving');

    const csrfToken = document.querySelector('meta[name="csrf-token"]')?.getAttribute('content') || '';

    // Khởi tạo hoặc duy trì Idempotent Save Context:
    // Khi retry (do lỗi mạng hoặc timeout), BẮT BUỘC giữ nguyên saveRequestId, clientVersion và payload
    // để trúng cache Idempotency phía server, tránh lỗi 409 sai lệch
    if (!appState.activeSaveContext) {
      const saveRequestId = (typeof crypto !== 'undefined' && crypto.randomUUID)
        ? crypto.randomUUID()
        : ('req-' + Date.now() + '-' + Math.random().toString(36).substring(2, 9));

      const envelope = adapter.toPersistenceEnvelope(
        appState.documentData,
        appState.generalData,
        appState.sectionsData,
        appState.metadata
      );

      appState.activeSaveContext = {
        saveRequestId: saveRequestId,
        clientVersion: appState.currentVersion,
        bodyJson: JSON.stringify({
          clientVersion: appState.currentVersion,
          saveRequestId: saveRequestId,
          jsonContent: JSON.stringify(envelope)
        })
      };
    }

    const { saveRequestId, bodyJson } = appState.activeSaveContext;

    try {
      const response = await fetch(`/api/cvbuilder-beta/save/${appState.documentId}`, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          'RequestVerificationToken': csrfToken,
          'X-Save-Request-Id': saveRequestId
        },
        body: bodyJson
      });

      if (response.ok) {
        const data = await response.json();
        if (data.success) {
          appState.currentVersion = data.newVersion;
          appState.saveRetryCount = 0;
          appState.activeSaveContext = null; // Giải phóng context sau khi lưu thành công
          const timeStr = new Date().toLocaleTimeString();
          setSaveStatus('saved', `Đã lưu lúc ${timeStr}`);
        } else {
          setSaveStatus('error', data.message || 'Lỗi lưu dữ liệu');
        }
      } else if (response.status === 409) {
        const errData = await response.json().catch(() => ({}));
        appState.activeSaveContext = null; // Khi xung đột phiên bản, hủy context lưu cũ
        setSaveStatus('conflict', errData.message || 'Xung đột phiên bản: CV đã được sửa ở nơi khác');
      } else {
        const errData = await response.json().catch(() => ({}));
        throw new Error(errData.message || `Lỗi HTTP ${response.status}`);
      }
    } catch (err) {
      console.error('[BetaDesigner] Lỗi lưu CV:', err);
      if (!isManual && appState.saveRetryCount < 3) {
        appState.saveRetryCount++;
        const retryDelay = appState.saveRetryCount * 2000;
        setSaveStatus('error', `Lỗi kết nối - Đang thử lại (Lần ${appState.saveRetryCount}/3)`);
        // Giữ nguyên appState.activeSaveContext để retry chính xác
        setTimeout(() => saveDocumentToServer(false), retryDelay);
      } else {
        appState.activeSaveContext = null;
        setSaveStatus('error', 'Lưu thất bại: ' + (err.message || 'Lỗi mạng'));
      }
    } finally {
      appState.isSaving = false;
      // Nếu trong lúc HTTP request đang chạy người dùng tiếp tục thao tác, lên lịch lưu tiếp ngay lập tức
      if (appState.savePending) {
        appState.savePending = false;
        scheduleAutoSave(300);
      }
    }
  }

  // ========================================================
  // 2.2. LUỒNG TẢI ẢNH ASSET AN TOÀN (SMARTCV-50)
  // ========================================================
  function initImageUploadControls() {
    const fileInput = document.getElementById('assetImageUploadInput');
    const uploadBtn = document.getElementById('btnRibbonUploadImage');
    if (!fileInput) return;

    if (uploadBtn) {
      uploadBtn.addEventListener('click', (e) => {
        e.preventDefault();
        fileInput.value = '';
        fileInput.click();
      });
    }

    fileInput.addEventListener('change', async (e) => {
      const file = e.target.files?.[0];
      if (!file) return;

      if (file.size > 3 * 1024 * 1024) {
        alert('Kích thước ảnh tối đa cho phép là 3MB.');
        return;
      }

      const validExts = ['image/png', 'image/jpeg', 'image/webp'];
      if (!validExts.includes(file.type)) {
        alert('Chỉ chấp nhận các định dạng ảnh: PNG, JPEG, WEBP.');
        return;
      }

      const formData = new FormData();
      formData.append('file', file);

      const csrfToken = document.querySelector('meta[name="csrf-token"]')?.getAttribute('content') || '';
      setSaveStatus('saving', 'Đang tải ảnh lên máy chủ...');

      try {
        const response = await fetch(`/api/cvbuilder-beta/upload-asset/${appState.documentId}`, {
          method: 'POST',
          headers: {
            'RequestVerificationToken': csrfToken
          },
          body: formData
        });

        const data = await response.json();
        if (response.ok && data.success) {
          const activePage = appState.documentData?.pages?.find(p => p.id === appState.activePageId) || appState.documentData?.pages?.[0];
          if (!activePage) {
            alert('Không tìm thấy trang để chèn ảnh.');
            return;
          }

          if (activePage.isLocked) {
            alert('Trang hiện tại đang bị khóa. Vui lòng mở khóa trang trước khi chèn ảnh.');
            return;
          }

          const beforeSnap = takeSnapshot ? takeSnapshot() : null;

          const newImgEl = {
            id: 'img-' + Date.now(),
            type: 'image',
            src: data.fileUrl,
            x: 60,
            y: 60,
            width: 140,
            height: 140,
            rotation: 0,
            zIndex: (activePage.elements?.length || 0) + 1,
            isLocked: false,
            style: {
              borderRadius: '8px',
              objectFit: 'cover'
            }
          };

          if (!activePage.elements) activePage.elements = [];
          activePage.elements.push(newImgEl);

          if (beforeSnap && pushUndoSnapshot) pushUndoSnapshot(beforeSnap);
          renderA4Pages();
          if (typeof selectElement === 'function') {
            selectElement(newImgEl.id, activePage.id);
          }
          setSaveStatus('dirty', 'Đã chèn ảnh mới');
          scheduleAutoSave(1000);
        } else {
          alert('Tải ảnh thất bại: ' + (data.message || 'Lỗi máy chủ'));
          setSaveStatus('error', 'Lỗi tải ảnh');
        }
      } catch (err) {
        console.error('[BetaDesigner] Lỗi tải ảnh:', err);
        alert('Lỗi kết nối khi tải ảnh.');
        setSaveStatus('error', 'Lỗi kết nối');
      }
    });
  }

  // ========================================================
  // 2.3. BỘ QUẢN LÝ MẪU THIẾT KẾ & ĐỔI MẪU AN TOÀN (SMARTCV-51)
  // ========================================================
  function bindTemplateModalControls() {
    const modal = document.getElementById('changeTemplateModal');
    const btnClose = document.getElementById('btnCloseTemplateModal');
    const btnCancel = document.getElementById('btnCancelTemplateModal');
    const btnApply = document.getElementById('btnApplyTemplate');

    if (btnClose) btnClose.addEventListener('click', closeChangeTemplateModal);
    if (btnCancel) btnCancel.addEventListener('click', closeChangeTemplateModal);
    if (btnApply) btnApply.addEventListener('click', applySelectedTemplate);

    // Đóng khi click ngoài vùng modal box
    if (modal) {
      modal.addEventListener('click', (e) => {
        if (e.target === modal) closeChangeTemplateModal();
      });
    }
  }

  function openChangeTemplateModal() {
    const modal = document.getElementById('changeTemplateModal');
    if (!modal) return;
    renderTemplateCards();
    modal.style.display = 'flex';
  }

  function closeChangeTemplateModal() {
    const modal = document.getElementById('changeTemplateModal');
    if (modal) modal.style.display = 'none';
  }

  function renderTemplateCards() {
    const grid = document.getElementById('templateCardGrid');
    if (!grid) return;
    const registry = window.BetaTemplatesRegistry;
    if (!registry) {
      grid.innerHTML = '<div style="color:#ef4444;grid-column:1/-1;">Chưa tải BetaTemplatesRegistry module.</div>';
      return;
    }

    const currentKey = appState.metadata.templateKey || 'modern-minimalist';
    appState.selectedTemplateKey = appState.selectedTemplateKey || currentKey;

    const templates = registry.getAllTemplates();
    grid.innerHTML = templates.map(t => {
      const isSelected = t.key === appState.selectedTemplateKey;
      const isCurrent = t.key === currentKey;
      return `
        <div class="template-card-item" data-template-key="${t.key}" style="background:#0f172a;border:2px solid ${isSelected ? '#3b82f6' : '#334155'};border-radius:8px;padding:12px;cursor:pointer;display:flex;flex-direction:column;align-items:center;transition:all 0.2s ease;">
          <div style="width:100%;display:flex;justify-content:center;margin-bottom:10px;">
            ${t.thumbnailSvg || ''}
          </div>
          <div style="font-weight:600;font-size:14px;color:#f8fafc;margin-bottom:4px;text-align:center;">
            ${t.name}
            ${isCurrent ? '<span style="font-size:10px;background:#1e3a8a;color:#93c5fd;padding:2px 6px;border-radius:4px;margin-left:4px;">Hiện tại</span>' : ''}
          </div>
          <div style="font-size:11px;color:#94a3b8;text-align:center;line-height:1.4;">
            ${t.description}
          </div>
        </div>
      `;
    }).join('');

    // Bắt sự kiện chọn card
    grid.querySelectorAll('.template-card-item').forEach(card => {
      card.addEventListener('click', () => {
        appState.selectedTemplateKey = card.getAttribute('data-template-key');
        renderTemplateCards();
      });
    });
  }

  function applySelectedTemplate() {
    const registry = window.BetaTemplatesRegistry;
    if (!registry) return;

    const targetKey = appState.selectedTemplateKey || 'modern-minimalist';
    const targetTpl = registry.getTemplate(targetKey);
    if (!targetTpl) return;

    const applyModeInput = document.querySelector('input[name="tplApplyMode"]:checked');
    const applyMode = applyModeInput ? applyModeInput.value : 'keep-content';

    // 1. Chụp Full State Snapshot trước khi đổi mẫu
    pushUndoSnapshot();

    // 2. Xử lý dữ liệu
    if (applyMode === 'sample-content') {
      // Tùy chọn 2: Nạp dữ liệu mẫu minh họa
      appState.generalData = {
        fullName: 'NGUYỄN VĂN AN',
        jobTitle: 'Kỹ sư Phần mềm Cao cấp / Senior Software Engineer',
        email: 'nguyenvanan.dev@email.com',
        phone: '0901 234 567',
        address: 'Hà Nội, Việt Nam',
        summary: 'Kỹ sư phần mềm với hơn 5 năm kinh nghiệm phát triển hệ thống web quy mô lớn, thành thạo C#/.NET Core, Vue 3 và kiến trúc Microservices.'
      };
      appState.sectionsData = [
        {
          id: 'experience',
          type: 'experience',
          title: 'Kinh nghiệm làm việc',
          isVisible: true,
          items: [
            {
              role: 'Tech Lead / Senior Fullstack Developer',
              company: 'Smart Tech Solution Corp',
              time: '2022 - Hiện tại',
              desc: 'Chịu trách nhiệm thiết kế kiến trúc hệ thống, lãnh đạo đội ngũ 8 kỹ sư phát triển giải pháp tuyển dụng AI và xử lý hàng triệu hồ sơ.'
            },
            {
              role: 'Software Engineer',
              company: 'VinaSoftware Joint Stock Company',
              time: '2019 - 2022',
              desc: 'Phát triển backend RESTful API và tối ưu hóa hiệu năng cơ sở dữ liệu cho khách hàng quốc tế.'
            }
          ]
        },
        {
          id: 'education',
          type: 'education',
          title: 'Học vấn',
          isVisible: true,
          items: [
            {
              school: 'Đại học Bách Khoa Hà Nội',
              time: '2015 - 2019',
              major: 'Cử nhân Kỹ thuật Phần mềm — Tốt nghiệp loại Giỏi (GPA 3.6/4.0)'
            }
          ]
        },
        {
          id: 'skills',
          type: 'skills',
          title: 'Kỹ năng chuyên môn',
          isVisible: true,
          items: [
            { name: 'C# / ASP.NET' },
            { name: 'Vue 3 / TypeScript' },
            { name: 'SQL Server' },
            { name: 'Docker / CI-CD' },
            { name: 'Microservices' },
            { name: 'System Design' }
          ]
        }
      ];
    }
    // Chế độ 'keep-content' mặc định: Giữ nguyên 100% appState.generalData và appState.sectionsData

    // 3. Sinh layout mới
    const layout = targetTpl.generateLayout(appState.generalData, appState.sectionsData);
    const runtimeFromTpl = (window.BetaDesignerAdapter && window.BetaDesignerAdapter.toRuntimeState)
      ? window.BetaDesignerAdapter.toRuntimeState({
          general: appState.generalData,
          sections: appState.sectionsData,
          metadata: appState.metadata,
          designDocument: {
            width: 794,
            height: 1123,
            pages: layout.pages
          }
        })
      : null;

    if (runtimeFromTpl && runtimeFromTpl.documentData) {
      appState.documentData = runtimeFromTpl.documentData;
    } else {
      appState.documentData = {
        pageSize: { widthMm: 210, heightMm: 297, widthPx: 794, heightPx: 1123 },
        width: 794,
        height: 1123,
        unit: 'px',
        pages: layout.pages
      };
    }
    appState.metadata.templateKey = targetKey;

    // 4. Xử lý unplaced items
    appState.unplacedItems = layout.unplacedItems || [];
    if (appState.unplacedItems.length > 0) {
      showUnplacedItemsWarning(appState.unplacedItems);
    } else {
      hideUnplacedItemsWarning();
    }

    // 5. Render lại và đồng bộ giao diện
    closeChangeTemplateModal();
    renderA4Pages();
    setActivePage(appState.documentData.pages[0]?.id || 'page-1');
    updatePageCounter();
    window.cycleMockSaveState('dirty');
  }

  // ========================================================
  // 2.3. DỊCH THUẬT CV THÔNG MINH (AI TRANSLATE - SMARTCV-52 HẠNG MỤC 8.2)
  // ========================================================
  function bindAiTranslationControls() {
    const btnOpenTranslate = document.getElementById('btnTranslateCV');
    const modal = document.getElementById('modalTranslateBeta');
    const btnClose = document.getElementById('btnCloseTranslateModal');
    const btnCancel = document.getElementById('btnCancelTranslate');
    const btnExecute = document.getElementById('btnExecuteTranslate');
    const spinner = document.getElementById('translateLoadingState');

    if (btnOpenTranslate && modal) {
      btnOpenTranslate.addEventListener('click', () => {
        modal.style.display = 'flex';
      });
    }

    function closeTranslateModal() {
      if (modal) modal.style.display = 'none';
      if (spinner) spinner.style.display = 'none';
      if (btnExecute) btnExecute.disabled = false;
    }

    if (btnClose) btnClose.addEventListener('click', closeTranslateModal);
    if (btnCancel) btnCancel.addEventListener('click', closeTranslateModal);

    if (btnExecute) {
      btnExecute.addEventListener('click', async () => {
        const targetLangRadio = document.querySelector('input[name="radioTargetLang"]:checked');
        const targetLang = targetLangRadio ? targetLangRadio.value : 'en';

        if (spinner) spinner.style.display = 'block';
        btnExecute.disabled = true;

        try {
          const csrfToken = document.querySelector('meta[name="csrf-token"]')?.getAttribute('content') ||
                            document.querySelector('input[name="__RequestVerificationToken"]')?.value || '';

          const res = await fetch(`/api/cvbuilder-beta/translate/${appState.resumeId}`, {
            method: 'POST',
            headers: {
              'Content-Type': 'application/json',
              'RequestVerificationToken': csrfToken
            },
            body: JSON.stringify({
              targetLanguage: targetLang,
              clientVersion: appState.currentVersion || 0
            })
          });

          if (!res.ok) {
            const errData = await res.json().catch(() => ({}));
            throw new Error(errData.message || 'Lỗi khi gọi dịch vụ dịch thuật AI.');
          }

          const envelope = await res.json();
          pushUndoSnapshot();

          if (envelope.general) appState.generalData = envelope.general;
          if (envelope.sections) appState.sectionsData = envelope.sections;
          if (envelope.designDocument) {
            appState.documentData = envelope.designDocument;
          }
          if (envelope.version) {
            appState.currentVersion = envelope.version;
          }

          renderA4Pages();
          updatePageCounter();
          syncRibbonWithSelectedElement();
          closeTranslateModal();

          alert('Đã hoàn tất dịch thuật CV! Toàn bộ vị trí và bố cục được giữ nguyên vẹn 100%. Bạn có thể bấm Hoàn tác (Ctrl+Z) bất kỳ lúc nào.');
        } catch (err) {
          alert('Không thể dịch CV: ' + err.message);
        } finally {
          if (spinner) spinner.style.display = 'none';
          btnExecute.disabled = false;
        }
      });
    }
  }

  // ========================================================
  // 2.3.1. AI VIẾT LẠI BULLET POINT (AI REWRITE - SMARTCV-52 HẠNG MỤC 8.3)
  // ========================================================
  let activeRewriteTargetElement = null;

  function bindAiBulletRewriteControls() {
    const btnOpenRewrite = document.getElementById('btnAiRewriteBullet');
    const modal = document.getElementById('modalRewriteBulletBeta');
    const btnClose = document.getElementById('btnCloseRewriteModal');
    const btnCancel = document.getElementById('btnCancelRewrite');
    const btnAccept = document.getElementById('btnAcceptRewrite');
    const originalTextContainer = document.getElementById('rewriteOriginalText');
    const suggestedTextContainer = document.getElementById('rewriteSuggestedText');
    const spinner = document.getElementById('rewriteSpinner');

    function closeRewriteModal() {
      if (modal) modal.style.display = 'none';
      activeRewriteTargetElement = null;
    }

    if (btnClose) btnClose.addEventListener('click', closeRewriteModal);
    if (btnCancel) btnCancel.addEventListener('click', closeRewriteModal);

    if (btnOpenRewrite && modal) {
      btnOpenRewrite.addEventListener('click', async () => {
        const el = getSelectedElement();
        if (!el || el.type !== 'text') return;

        activeRewriteTargetElement = el;
        const currentText = el.text || '';
        if (originalTextContainer) originalTextContainer.textContent = currentText;
        if (suggestedTextContainer) suggestedTextContainer.textContent = '';
        if (spinner) spinner.style.display = 'flex';
        if (btnAccept) btnAccept.disabled = true;

        modal.style.display = 'flex';

        const jobTitle = appState.generalData?.jobTitle || '';

        try {
          const csrfToken = document.querySelector('meta[name="csrf-token"]')?.getAttribute('content') ||
                            document.querySelector('input[name="__RequestVerificationToken"]')?.value || '';

          const res = await fetch(`/api/cvbuilder-beta/ai/rewrite-bullet/${appState.resumeId}`, {
            method: 'POST',
            headers: {
              'Content-Type': 'application/json',
              'RequestVerificationToken': csrfToken
            },
            body: JSON.stringify({ bulletText: currentText, jobTitle: jobTitle })
          });

          if (!res.ok) {
            const errData = await res.json().catch(() => ({}));
            throw new Error(errData.message || 'Lỗi khi gọi AI viết lại bullet point.');
          }

          const data = await res.json();
          if (suggestedTextContainer) suggestedTextContainer.textContent = data.suggestedText || '';
          if (btnAccept) btnAccept.disabled = false;
        } catch (err) {
          if (suggestedTextContainer) suggestedTextContainer.textContent = 'Lỗi: ' + err.message;
        } finally {
          if (spinner) spinner.style.display = 'none';
        }
      });
    }

    if (btnAccept) {
      btnAccept.addEventListener('click', () => {
        if (!activeRewriteTargetElement || !suggestedTextContainer) return;
        const newText = suggestedTextContainer.textContent.trim();
        if (!newText || newText.startsWith('Lỗi:')) return;

        pushUndoSnapshot();

        activeRewriteTargetElement.text = newText;
        const node = document.getElementById(`node_${activeRewriteTargetElement.id}`);
        if (node) {
          node.textContent = newText;
        }

        // Cập nhật binding vào general/sections chuẩn Stage 0
        if (activeRewriteTargetElement.binding?.target && window.BetaDesignerAdapter?.setNestedValue) {
          const targetWrapper = { general: appState.generalData, sections: appState.sectionsData };
          window.BetaDesignerAdapter.setNestedValue(targetWrapper, activeRewriteTargetElement.binding.target, newText);
          appState.generalData = targetWrapper.general;
          appState.sectionsData = targetWrapper.sections;
        }

        window.cycleMockSaveState('dirty');
        syncRibbonWithSelectedElement();
        closeRewriteModal();
      });
    }
  }

  // ========================================================
  // 2.4. QUẢN LÝ CẢNH BÁO MỤC CHƯA BỐ TRÍ (UNPLACED ITEMS)
  // ========================================================
  function bindUnplacedItemsControls() {
    const btnClose = document.getElementById('btnCloseUnplacedBanner');
    if (btnClose) {
      btnClose.addEventListener('click', hideUnplacedItemsWarning);
    }

    const btnAdd = document.getElementById('btnAddPageForUnplaced');
    if (btnAdd) {
      btnAdd.addEventListener('click', () => {
        addNewPageWithUnplacedItems();
      });
    }
  }

  function showUnplacedItemsWarning(unplaced) {
    const banner = document.getElementById('unplacedItemsBanner');
    const text = document.getElementById('unplacedItemsText');
    if (!banner || !unplaced || unplaced.length === 0) return;

    const count = unplaced.length;
    if (text) {
      text.textContent = `CV có ${count} mục nội dung chưa được hiển thị do vượt quá giới hạn trang. Toàn bộ dữ liệu vẫn được lưu an toàn.`;
    }
    banner.style.display = 'flex';
  }

  function hideUnplacedItemsWarning() {
    const banner = document.getElementById('unplacedItemsBanner');
    if (banner) banner.style.display = 'none';
  }

  function addNewPageWithUnplacedItems() {
    if (!appState.unplacedItems || appState.unplacedItems.length === 0) {
      addNewBlankPage();
      hideUnplacedItemsWarning();
      return;
    }

    pushUndoSnapshot();

    const newPageNum = appState.documentData.pages.length + 1;
    const newPageId = `page-${Date.now()}`;
    const newElements = [
      {
        id: `el-p${newPageNum}-sec-title`,
        type: 'text',
        x: 50,
        y: 50,
        width: 694,
        height: 24,
        fontFamily: 'Inter, sans-serif',
        fontSize: 14,
        fontWeight: 'bold',
        color: '#0f172a',
        text: 'NỘI DUNG BỔ SUNG (TIẾP THEO)'
      },
      {
        id: `el-p${newPageNum}-divider`,
        type: 'shape',
        shapeType: 'line',
        x: 50,
        y: 78,
        width: 694,
        height: 1,
        stroke: '#e2e8f0',
        strokeWidth: 1,
        zIndex: 1
      }
    ];

    let currY = 95;
    const remaining = [...appState.unplacedItems];
    const placedThisPage = [];

    for (let i = 0; i < remaining.length; i++) {
      if (currY > 950) break; // Giới hạn chiều cao trang A4
      const entry = remaining[i];

      if (entry.section === 'experience') {
        newElements.push({
          id: `el-extra-exp-${entry.index}-role`,
          type: 'text',
          x: 50,
          y: currY,
          width: 480,
          height: 22,
          fontFamily: 'Inter, sans-serif',
          fontSize: 12,
          fontWeight: 'bold',
          color: '#1e293b',
          binding: { target: `sections.experience.items.${entry.index}.role`, mode: 'two-way' }
        });
        newElements.push({
          id: `el-extra-exp-${entry.index}-time`,
          type: 'text',
          x: 540,
          y: currY,
          width: 204,
          height: 22,
          fontFamily: 'Inter, sans-serif',
          fontSize: 11,
          fontWeight: '600',
          color: '#64748b',
          textAlign: 'right',
          binding: { target: `sections.experience.items.${entry.index}.time`, mode: 'two-way' }
        });
        newElements.push({
          id: `el-extra-exp-${entry.index}-company`,
          type: 'text',
          x: 50,
          y: currY + 22,
          width: 694,
          height: 18,
          fontFamily: 'Inter, sans-serif',
          fontSize: 11,
          fontWeight: '600',
          color: '#2563eb',
          binding: { target: `sections.experience.items.${entry.index}.company`, mode: 'two-way' }
        });
        newElements.push({
          id: `el-extra-exp-${entry.index}-desc`,
          type: 'text',
          x: 50,
          y: currY + 42,
          width: 694,
          height: 55,
          fontFamily: 'Inter, sans-serif',
          fontSize: 11,
          fontWeight: 'normal',
          color: '#334155',
          lineHeight: 1.5,
          binding: { target: `sections.experience.items.${entry.index}.desc`, mode: 'two-way' }
        });
        currY += 110;
        placedThisPage.push(entry);
      } else if (entry.section === 'education') {
        newElements.push({
          id: `el-extra-edu-${entry.index}-school`,
          type: 'text',
          x: 50,
          y: currY,
          width: 480,
          height: 22,
          fontFamily: 'Inter, sans-serif',
          fontSize: 12,
          fontWeight: 'bold',
          color: '#1e293b',
          binding: { target: `sections.education.items.${entry.index}.school`, mode: 'two-way' }
        });
        newElements.push({
          id: `el-extra-edu-${entry.index}-time`,
          type: 'text',
          x: 540,
          y: currY,
          width: 204,
          height: 22,
          fontFamily: 'Inter, sans-serif',
          fontSize: 11,
          fontWeight: '600',
          color: '#64748b',
          textAlign: 'right',
          binding: { target: `sections.education.items.${entry.index}.time`, mode: 'two-way' }
        });
        newElements.push({
          id: `el-extra-edu-${entry.index}-degree`,
          type: 'text',
          x: 50,
          y: currY + 22,
          width: 694,
          height: 35,
          fontFamily: 'Inter, sans-serif',
          fontSize: 11,
          fontWeight: 'normal',
          color: '#334155',
          binding: { target: `sections.education.items.${entry.index}.major`, mode: 'two-way' }
        });
        currY += 70;
        placedThisPage.push(entry);
      } else if (entry.section === 'skills') {
        newElements.push({
          id: `el-extra-skill-badge-${entry.index}`,
          type: 'shape',
          shapeType: 'rectangle',
          x: 50,
          y: currY,
          width: 140,
          height: 28,
          fill: '#eff6ff',
          stroke: '#bfdbfe',
          strokeWidth: 1,
          borderRadius: 5,
          zIndex: 2
        });
        newElements.push({
          id: `el-extra-skill-text-${entry.index}`,
          type: 'text',
          x: 56,
          y: currY + 5,
          width: 128,
          height: 18,
          fontFamily: 'Inter, sans-serif',
          fontSize: 11,
          fontWeight: '600',
          color: '#1d4ed8',
          textAlign: 'center',
          zIndex: 3,
          binding: { target: `sections.skills.items.${entry.index}.name`, mode: 'two-way' }
        });
        currY += 36;
        placedThisPage.push(entry);
      } else {
        // Hỗ trợ hiển thị các section khác (projects, certificates, custom)
        newElements.push({
          id: `el-extra-${entry.section}-${entry.index}-name`,
          type: 'text',
          x: 50,
          y: currY,
          width: 480,
          height: 22,
          fontFamily: 'Inter, sans-serif',
          fontSize: 12,
          fontWeight: 'bold',
          color: '#1e293b',
          binding: { target: `sections.${entry.section}.items.${entry.index}.name`, mode: 'two-way' }
        });
        newElements.push({
          id: `el-extra-${entry.section}-${entry.index}-time`,
          type: 'text',
          x: 540,
          y: currY,
          width: 204,
          height: 22,
          fontFamily: 'Inter, sans-serif',
          fontSize: 11,
          fontWeight: '600',
          color: '#64748b',
          textAlign: 'right',
          binding: { target: `sections.${entry.section}.items.${entry.index}.time`, mode: 'two-way' }
        });
        newElements.push({
          id: `el-extra-${entry.section}-${entry.index}-desc`,
          type: 'text',
          x: 50,
          y: currY + 22,
          width: 694,
          height: 45,
          fontFamily: 'Inter, sans-serif',
          fontSize: 11,
          fontWeight: 'normal',
          color: '#334155',
          lineHeight: 1.5,
          binding: { target: `sections.${entry.section}.items.${entry.index}.desc`, mode: 'two-way' }
        });
        currY += 75;
        placedThisPage.push(entry);
      }
    }

    appState.unplacedItems = remaining.filter(r => !placedThisPage.includes(r));

    appState.documentData.pages.push({
      id: newPageId,
      pageIndex: newPageNum,
      background: '#ffffff',
      isLocked: false,
      elements: newElements
    });

    if (appState.unplacedItems.length > 0) {
      showUnplacedItemsWarning(appState.unplacedItems);
    } else {
      hideUnplacedItemsWarning();
    }

    renderA4Pages();
    setActivePage(newPageId);
    updatePageCounter();
    window.cycleMockSaveState('dirty');
  }

  async function loadDocumentFromApi() {
    if (window.BETADESIGNER_CONFIG?.needsClone || window.BETADESIGNER_CONFIG?.unsupportedFormat) {
      return;
    }
    const docId = appState.documentId;
    if (!docId) return;

    try {
      const response = await fetch(`/api/cvbuilder-beta/data/${docId}`);
      if (response.ok) {
        const result = await response.json();
        if (result.success && result.data) {
          appState.currentVersion = result.version || 1;
          const adapter = window.BetaDesignerAdapter;
          if (adapter && result.data.designDocument) {
            const adapted = adapter.toRuntimeState(result.data);
            if (adapted && adapted.documentData) {
              appState.documentData = adapted.documentData;
              appState.generalData = adapted.general || {};
              appState.sectionsData = adapted.sections || [];
              appState.metadata = adapted.metadata || {};

              // Chỉ tự sinh bố cục ban đầu khi tài liệu được clone mới hoàn toàn có cờ needsInitialLayout = true
              // hoặc khi tài liệu chưa hề có trang nào (tránh ghi đè bố cục người dùng đã chỉnh sửa)
              const needsLayout = appState.metadata.needsInitialLayout === true ||
                !appState.documentData.pages ||
                appState.documentData.pages.length === 0;

              let initialLayoutGenerated = false;

              if (needsLayout) {
                let generatedLayout = null;
                // Kiểm tra mẫu Vue ModernBlueSidebar duy nhất qua Spike Adapter
                if (appState.metadata.sourceVueTemplate === 'ModernBlueSidebar' && window.BetaVueAdapter) {
                  generatedLayout = window.BetaVueAdapter.adaptModernBlueSidebar(appState.generalData, appState.sectionsData);
                } else if (window.BetaTemplatesRegistry) {
                  const tplKey = appState.metadata.templateKey || 'modern-minimalist';
                  const tpl = window.BetaTemplatesRegistry.getTemplate(tplKey) || window.BetaTemplatesRegistry.getTemplate('modern-minimalist');
                  if (tpl) {
                    generatedLayout = tpl.generateLayout(appState.generalData, appState.sectionsData);
                  }
                }

                if (generatedLayout && generatedLayout.pages) {
                  // Chuyển đổi qua Adapter Runtime để đồng bộ toàn bộ Data Binding vào text của từng phần tử
                  const runtimeFromGenerated = (adapter && adapter.toRuntimeState)
                    ? adapter.toRuntimeState({
                        general: appState.generalData,
                        sections: appState.sectionsData,
                        metadata: appState.metadata,
                        designDocument: {
                          width: 794,
                          height: 1123,
                          pages: generatedLayout.pages
                        }
                      })
                    : null;

                  if (runtimeFromGenerated && runtimeFromGenerated.documentData) {
                    appState.documentData = runtimeFromGenerated.documentData;
                  } else {
                    appState.documentData = {
                      pageSize: { widthMm: 210, heightMm: 297, widthPx: 794, heightPx: 1123 },
                      width: 794,
                      height: 1123,
                      unit: 'px',
                      pages: generatedLayout.pages
                    };
                  }
                  delete appState.metadata.needsInitialLayout;

                  // Lưu và cảnh báo các mục chưa được bố trí do vượt quá maxPages
                  appState.unplacedItems = generatedLayout.unplacedItems || [];
                  if (appState.unplacedItems.length > 0) {
                    showUnplacedItemsWarning(appState.unplacedItems);
                  } else {
                    hideUnplacedItemsWarning();
                  }

                  initialLayoutGenerated = true;
                }
              }

              // Cập nhật tiêu đề hiển thị nếu có
              if (result.title) {
                appState.title = result.title;
                const titleInput = document.getElementById('docTitleInput');
                if (titleInput) titleInput.value = result.title;
              }

              renderA4Pages();
              setActivePage(appState.activePageId);
              updatePageCounter();

              // Nếu có sinh bố cục mới, bắt buộc kích hoạt lưu và hiển thị trạng thái đang lưu,
              // tuyệt đối KHÔNG báo "Đã đồng bộ" trước khi request lưu thành công!
              if (initialLayoutGenerated) {
                setSaveStatus('dirty', 'Đang lưu bố cục mới...');
                saveDocumentToServer(false);
              } else {
                setSaveStatus('saved', 'Đã đồng bộ');
              }
              return;
            }
          }
        }
      }
    } catch (err) {
      console.warn('[BetaDesigner] Không thể nạp dữ liệu từ API, sử dụng dữ liệu mặc định:', err);
    }
  }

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
      unplacedItems: appState.unplacedItems || []
    });
  }

  // Khôi phục snapshot toàn diện cho cả Undo và Redo (SMARTCV-51)
  function restoreSnapshot(snapJson) {
    if (!snapJson) return;
    try {
      const parsed = JSON.parse(snapJson);
      // Hỗ trợ snapshot định dạng mới { documentData, general, sections, metadata, unplacedItems }
      if (parsed && parsed.documentData && Array.isArray(parsed.documentData.pages)) {
        appState.documentData = parsed.documentData;
        if (parsed.general) appState.generalData = parsed.general;
        if (parsed.sections) appState.sectionsData = parsed.sections;
        if (parsed.metadata) appState.metadata = parsed.metadata;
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
      console.error('[BetaDesigner] Lỗi khôi phục snapshot:', e);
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
    restoreSnapshot(nextSnap);

    // Chuẩn hóa trạng thái lựa chọn và active page trước khi render
    normalizeStateAfterHistoryRestore();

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
        setSaveStatus('dirty');
      });
    }

    const btnManualSave = document.getElementById('btnManualSave');
    if (btnManualSave) {
      btnManualSave.addEventListener('click', () => {
        saveDocumentToServer(true);
      });
    }

    // Helper chuẩn hóa tên file xuất gợi ý (khử dấu tiếng Việt chuẩn và lọc ký tự an toàn)
    function sanitizeDocTitleForPrint(fullName, jobTitle) {
      const cleanStr = (str) => {
        if (!str || typeof str !== 'string') return '';
        return str
          .normalize('NFD')
          .replace(/[\u0300-\u036f]/g, '')
          .replace(/[đĐ]/g, m => (m === 'đ' ? 'd' : 'D'))
          .trim()
          .replace(/[^a-zA-Z0-9_-]+/g, '_')
          .replace(/^_+|_+$/g, '');
      };
      const name = cleanStr(fullName) || 'Ung_Vien';
      const role = cleanStr(jobTitle) || 'CV';
      return `CV_${name}_${role}`;
    }

    // Đưa helper ra window để test runner có thể gọi trực tiếp production code
    if (typeof window !== 'undefined') {
      window.sanitizeDocTitleForPrint = sanitizeDocTitleForPrint;
    }

    // Lắng nghe sự kiện in toàn cục (hỗ trợ cả bấm nút In lẫn phím tắt Ctrl+P / Menu trình duyệt)
    let originalDocumentTitleBeforePrint = null;

    window.addEventListener('beforeprint', () => {
      // 1. Gắn class is-printing lên body để hỗ trợ định dạng in ấn sạch sẽ
      document.body.classList.add('is-printing');

      // 2. Tự động bỏ chọn phần tử trước khi in để bản in sạch 100% không dính handles/bounding-box
      if (typeof clearSelection === 'function') {
        clearSelection();
      }

      // 3. Lưu lại title ban đầu và gợi ý tên file PDF sạch chuẩn ATS
      originalDocumentTitleBeforePrint = document.title;
      const printTitle = sanitizeDocTitleForPrint(appState.generalData?.fullName, appState.generalData?.jobTitle);
      document.title = printTitle;
    });

    window.addEventListener('afterprint', () => {
      // 4. Gỡ bỏ class is-printing khỏi body
      document.body.classList.remove('is-printing');

      // 5. Khôi phục lại document.title ngay sau khi hoàn tất hoặc đóng hộp thoại in
      if (originalDocumentTitleBeforePrint !== null) {
        document.title = originalDocumentTitleBeforePrint;
        originalDocumentTitleBeforePrint = null;
      }
    });

    const printBtn = document.getElementById('btnPrintDoc');
    if (printBtn) {
      printBtn.addEventListener('click', () => {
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
    const floatZoomVal = document.getElementById('floatZoomVal');
    const btnResetZoom = document.getElementById('btnResetZoom');
    const btnFitWidth = document.getElementById('btnFitWidth');

    function applyZoom(val) {
      const zoomNum = parseInt(val, 10);
      appState.zoom = zoomNum / 100;
      if (zoomText) zoomText.textContent = `${zoomNum}%`;
      if (floatZoomVal) floatZoomVal.textContent = `${zoomNum}%`;
      if (zoomSlider) zoomSlider.value = zoomNum;

      const slotW = Math.round(794 * appState.zoom);
      const slotH = Math.round(1123 * appState.zoom);

      // Cập nhật khung slot chứa trang để kích thước chiếm dụng thực tế trong DOM luôn khớp chính xác với tỷ lệ zoom
      // Khoảng cách giữa các trang cố định 100% bằng CSS margin/gap, tuyệt đối không bị đè lên nhau khi phóng to
      document.querySelectorAll('.a4-page-card-slot').forEach(slot => {
        slot.style.width = `${slotW}px`;
        slot.style.height = `${slotH}px`;
      });

      document.querySelectorAll('.a4-page-card').forEach(card => {
        card.style.transform = `scale(${appState.zoom})`;
        card.style.marginBottom = '0px';
      });

      document.querySelectorAll('.page-insert-divider').forEach(div => {
        div.style.width = `${slotW}px`;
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

    const btnZoomIn = document.getElementById('btnZoomIn');
    if (btnZoomIn) {
      btnZoomIn.addEventListener('click', () => {
        const cur = parseInt(zoomSlider ? zoomSlider.value : '100', 10);
        applyZoom(Math.min(200, cur + 10));
      });
    }

    const btnZoomOut = document.getElementById('btnZoomOut');
    if (btnZoomOut) {
      btnZoomOut.addEventListener('click', () => {
        const cur = parseInt(zoomSlider ? zoomSlider.value : '100', 10);
        applyZoom(Math.max(50, cur - 10));
      });
    }

    // SMARTCV-56: Nút Phóng to / Thu nhỏ nổi trên Canvas (Floating Zoom Pill - Chuẩn Tạo CV gốc)
    const btnFloatZoomIn = document.getElementById('btnFloatZoomIn');
    if (btnFloatZoomIn) {
      btnFloatZoomIn.addEventListener('click', () => {
        const cur = Math.round(appState.zoom * 100);
        applyZoom(Math.min(200, cur + 10));
      });
    }

    const btnFloatZoomOut = document.getElementById('btnFloatZoomOut');
    if (btnFloatZoomOut) {
      btnFloatZoomOut.addEventListener('click', () => {
        const cur = Math.round(appState.zoom * 100);
        applyZoom(Math.max(50, cur - 10));
      });
    }
  }

  // ========================================================
  // 5. QUẢN LÝ VÒNG ĐỜI TRANG A4 & THAO TÁC CẤU TRÚC (SMARTCV-49)
  // ========================================================

  // Kiểm tra xem trang có đang bị khóa hay không
  function isPageLocked(pageId) {
    if (!appState.documentData || !pageId) return false;
    const page = appState.documentData.pages.find(p => p.id === pageId);
    return !!(page && page.isLocked);
  }

  // Thêm một trang trắng mới
  function addNewBlankPage(afterPageId = null) {
    const beforeSnap = takeSnapshot();
    const mathCore = window.CanvasMathCore;
    const existingIds = new Set();
    appState.documentData.pages.forEach(p => {
      existingIds.add(p.id);
      p.elements?.forEach(el => existingIds.add(el.id));
    });

    const newPageId = mathCore ? mathCore.generateUniqueId('page', existingIds) : `page-${Date.now().toString(36)}`;
    const newPage = {
      id: newPageId,
      pageIndex: appState.documentData.pages.length + 1,
      orderIndex: appState.documentData.pages.length + 1,
      background: "#ffffff",
      isLocked: false,
      elements: []
    };

    if (afterPageId) {
      const idx = appState.documentData.pages.findIndex(p => p.id === afterPageId);
      if (idx !== -1) {
        appState.documentData.pages.splice(idx + 1, 0, newPage);
      } else {
        appState.documentData.pages.push(newPage);
      }
    } else {
      appState.documentData.pages.push(newPage);
    }

    // Đánh lại pageIndex
    appState.documentData.pages.forEach((p, i) => {
      p.pageIndex = i + 1;
      p.orderIndex = i + 1;
    });

    pushUndoSnapshot(beforeSnap);
    appState.activePageId = newPageId;
    clearSelection();
    renderA4Pages();
    updatePageCounter();
    if (appState.thumbnailsDrawerOpen) renderThumbnailsDrawer();
    window.cycleMockSaveState('dirty');

    // Cuộn mượt đến trang vừa thêm
    setTimeout(() => {
      document.getElementById(`a4Card_${newPageId}`)?.scrollIntoView({ behavior: 'smooth', block: 'center' });
    }, 50);
  }

  // Nhân bản sâu trang A4
  function duplicatePageAction(pageId) {
    const targetPageId = pageId || appState.activePageId;
    const targetPage = appState.documentData.pages.find(p => p.id === targetPageId);
    if (!targetPage) return;

    const beforeSnap = takeSnapshot();
    const mathCore = window.CanvasMathCore;
    const existingIds = new Set();
    appState.documentData.pages.forEach(p => {
      existingIds.add(p.id);
      p.elements?.forEach(el => existingIds.add(el.id));
    });

    const targetIdx = appState.documentData.pages.findIndex(p => p.id === targetPageId);
    const clonedPage = mathCore && mathCore.deepClonePage
      ? mathCore.deepClonePage(targetPage, existingIds, targetIdx + 2)
      : JSON.parse(JSON.stringify(targetPage));

    if (!mathCore || !mathCore.deepClonePage) {
      clonedPage.id = `page-${Date.now().toString(36)}`;
      clonedPage.isLocked = false;
      clonedPage.elements = (clonedPage.elements || []).map((el, i) => ({
        ...el,
        id: `el-${Date.now().toString(36)}-${i}`
      }));
    }

    appState.documentData.pages.splice(targetIdx + 1, 0, clonedPage);

    // Chuẩn hóa lại thứ tự
    appState.documentData.pages.forEach((p, i) => {
      p.pageIndex = i + 1;
      p.orderIndex = i + 1;
    });

    pushUndoSnapshot(beforeSnap);
    appState.activePageId = clonedPage.id;
    clearSelection();
    renderA4Pages();
    updatePageCounter();
    if (appState.thumbnailsDrawerOpen) renderThumbnailsDrawer();
    window.cycleMockSaveState('dirty');

    setTimeout(() => {
      document.getElementById(`a4Card_${clonedPage.id}`)?.scrollIntoView({ behavior: 'smooth', block: 'center' });
    }, 50);
  }

  // Xóa trang với kiểm tra an toàn
  function deletePageAction(pageId) {
    const targetPageId = pageId || appState.activePageId;
    const mathCore = window.CanvasMathCore;
    const result = mathCore && mathCore.deletePage
      ? mathCore.deletePage(appState.documentData.pages, targetPageId)
      : {
          success: appState.documentData.pages.length > 1,
          pages: appState.documentData.pages.filter(p => p.id !== targetPageId)
        };

    if (!result.success) {
      if (result.reason === 'CANNOT_DELETE_LAST_PAGE') {
        alert('Không thể xóa trang duy nhất còn lại của tài liệu!');
      } else if (result.reason === 'PAGE_IS_LOCKED') {
        alert('Trang đang bị khóa! Vui lòng mở khóa trước khi xóa.');
      }
      return;
    }

    const beforeSnap = takeSnapshot();
    appState.documentData.pages = result.pages;
    appState.documentData.pages.forEach((p, i) => {
      p.pageIndex = i + 1;
      p.orderIndex = i + 1;
    });

    normalizeStateAfterHistoryRestore();
    pushUndoSnapshot(beforeSnap);
    renderA4Pages();
    updatePageCounter();
    if (appState.thumbnailsDrawerOpen) renderThumbnailsDrawer();
    window.cycleMockSaveState('dirty');
  }

  // Đổi thứ tự trang (Move Up / Down)
  function movePageAction(pageId, direction) {
    const mathCore = window.CanvasMathCore;
    if (!mathCore || !mathCore.reorderPages) return;

    const beforeSnap = takeSnapshot();
    const updated = mathCore.reorderPages(appState.documentData.pages, pageId, direction);
    appState.documentData.pages = updated;
    appState.documentData.pages.forEach((p, i) => {
      p.pageIndex = i + 1;
    });

    pushUndoSnapshot(beforeSnap);
    renderA4Pages();
    updatePageCounter();
    if (appState.thumbnailsDrawerOpen) renderThumbnailsDrawer();
    window.cycleMockSaveState('dirty');

    setTimeout(() => {
      document.getElementById(`a4Card_${pageId}`)?.scrollIntoView({ behavior: 'smooth', block: 'center' });
    }, 50);
  }

  // Bật/tắt khóa trang
  function togglePageLock(pageId) {
    const page = appState.documentData.pages.find(p => p.id === pageId);
    if (!page) return;

    const beforeSnap = takeSnapshot();
    page.isLocked = !page.isLocked;

    // Nếu trang bị khóa, bỏ chọn nếu element đang chọn nằm trên trang đó
    if (page.isLocked && appState.selectedPageId === pageId) {
      clearSelection();
    }

    pushUndoSnapshot(beforeSnap);
    renderA4Pages();
    if (appState.thumbnailsDrawerOpen) renderThumbnailsDrawer();
    window.cycleMockSaveState('dirty');
  }

  // Dán phần tử từ Clipboard
  function pasteClipboardElement() {
    if (!appState.clipboard || !appState.clipboard.elementData) return;
    const targetPageId = appState.activePageId;
    if (isPageLocked(targetPageId)) {
      alert('Trang hiện tại đang bị khóa, không thể dán đối tượng vào trang này!');
      return;
    }

    const targetPage = appState.documentData.pages.find(p => p.id === targetPageId);
    if (!targetPage) return;

    const beforeSnap = takeSnapshot();
    const mathCore = window.CanvasMathCore;
    const orig = appState.clipboard.elementData;

    const pos = mathCore && mathCore.computePastePosition
      ? mathCore.computePastePosition(appState.clipboard.sourcePageId, targetPageId, orig, appState.clipboard.pasteCount)
      : { x: orig.x + 24, y: orig.y + 24 };

    // Cập nhật pasteCount nếu dán cùng trang, reset nếu dán sang trang khác
    if (appState.clipboard.sourcePageId === targetPageId) {
      appState.clipboard.pasteCount++;
    } else {
      appState.clipboard.sourcePageId = targetPageId;
      appState.clipboard.pasteCount = 0;
    }

    const existingIds = new Set();
    appState.documentData.pages.forEach(p => {
      existingIds.add(p.id);
      p.elements?.forEach(el => existingIds.add(el.id));
    });

    const newId = mathCore && mathCore.generateUniqueId
      ? mathCore.generateUniqueId('el', existingIds)
      : `el-${Date.now().toString(36)}`;

    // Tìm max zIndex trên trang đích
    let maxZ = 1;
    (targetPage.elements || []).forEach(el => {
      if ((el.zIndex || 1) > maxZ) maxZ = el.zIndex;
    });

    const newEl = {
      ...JSON.parse(JSON.stringify(orig)),
      id: newId,
      x: pos.x,
      y: pos.y,
      zIndex: maxZ + 1,
      isLocked: orig.isLocked || false
    };

    if (!targetPage.elements) targetPage.elements = [];
    targetPage.elements.push(newEl);

    pushUndoSnapshot(beforeSnap);
    renderA4Pages();
    selectElement(newEl.id, targetPageId);
    if (appState.thumbnailsDrawerOpen) renderThumbnailsDrawer();
    window.cycleMockSaveState('dirty');
  }

  // Xóa phần tử đang chọn
  function deleteSelectedElement() {
    if (!appState.selectedElementId || !appState.selectedPageId) return;
    if (isPageLocked(appState.selectedPageId)) return;

    const page = appState.documentData.pages.find(p => p.id === appState.selectedPageId);
    if (!page || !page.elements) return;

    const el = page.elements.find(e => e.id === appState.selectedElementId);
    if (el && el.isLocked) return;

    const beforeSnap = takeSnapshot();
    page.elements = page.elements.filter(e => e.id !== appState.selectedElementId);
    clearSelection();
    pushUndoSnapshot(beforeSnap);
    renderA4Pages();
    if (appState.thumbnailsDrawerOpen) renderThumbnailsDrawer();
    window.cycleMockSaveState('dirty');
  }

  // Di chuyển nhích phần tử bằng phím mũi tên (Nudge)
  function nudgeSelectedElement(dx, dy) {
    if (!appState.selectedElementId || !appState.selectedPageId) return;
    if (isPageLocked(appState.selectedPageId)) return;

    const el = getSelectedElement();
    if (!el || el.isLocked) return;

    const beforeSnap = takeSnapshot();
    el.x = Math.max(0, Math.min(el.x + dx, 794 - el.width));
    el.y = Math.max(0, Math.min(el.y + dy, 1123 - el.height));

    const node = document.getElementById(`node_${el.id}`);
    if (node) {
      node.style.left = `${el.x}px`;
      node.style.top = `${el.y}px`;
    }
    refreshBoundingBox();
    syncInspectorWithSelectedElement();
    pushUndoSnapshot(beforeSnap);
    window.cycleMockSaveState('dirty');
  }

  // Lắng nghe phím tắt toàn cục có bảo vệ IME & ContentEditable
  function bindGlobalKeyboardShortcuts() {
    window.addEventListener('compositionstart', () => { appState.isComposing = true; });
    window.addEventListener('compositionend', () => { appState.isComposing = false; });

    document.addEventListener('keydown', (e) => {
      const mathCore = window.CanvasMathCore;
      const canIntercept = mathCore && mathCore.shouldInterceptGlobalHotkey
        ? mathCore.shouldInterceptGlobalHotkey(e)
        : !appState.isComposing;

      if (!canIntercept) {
        return; // Nhường nguyên vẹn cho IME và trình duyệt
      }

      const isCtrlOrCmd = e.ctrlKey || e.metaKey;

      // Ctrl+S: Lưu CV thủ công ngay lập tức
      if (isCtrlOrCmd && (e.key === 's' || e.key === 'S')) {
        e.preventDefault();
        saveDocumentToServer(true);
        return;
      }

      // Ctrl+Z: Undo / Ctrl+Shift+Z: Redo
      if (isCtrlOrCmd && (e.key === 'z' || e.key === 'Z')) {
        e.preventDefault();
        if (e.shiftKey) {
          performRedo();
        } else {
          performUndo();
        }
        return;
      }

      // Ctrl+Y: Redo
      if (isCtrlOrCmd && (e.key === 'y' || e.key === 'Y')) {
        e.preventDefault();
        performRedo();
        return;
      }

      // Ctrl+C: Copy đối tượng đồ họa
      if (isCtrlOrCmd && (e.key === 'c' || e.key === 'C')) {
        const el = getSelectedElement();
        if (el) {
          e.preventDefault();
          appState.clipboard = {
            sourcePageId: appState.selectedPageId,
            elementData: JSON.parse(JSON.stringify(el)),
            pasteCount: 0
          };
        }
        return;
      }

      // Ctrl+V: Paste đối tượng đồ họa
      if (isCtrlOrCmd && (e.key === 'v' || e.key === 'V')) {
        if (appState.clipboard && appState.clipboard.elementData) {
          e.preventDefault();
          pasteClipboardElement();
        }
        return;
      }

      // Delete hoặc Backspace: Xóa đối tượng đồ họa
      if (e.key === 'Delete' || e.key === 'Backspace') {
        if (appState.selectedElementId) {
          e.preventDefault();
          deleteSelectedElement();
        }
        return;
      }

      // Phím mũi tên: Nudge
      if (e.key.startsWith('Arrow')) {
        if (appState.selectedElementId) {
          e.preventDefault();
          const step = e.shiftKey ? 10 : 1;
          if (e.key === 'ArrowLeft') nudgeSelectedElement(-step, 0);
          else if (e.key === 'ArrowRight') nudgeSelectedElement(step, 0);
          else if (e.key === 'ArrowUp') nudgeSelectedElement(0, -step);
          else if (e.key === 'ArrowDown') nudgeSelectedElement(0, step);
        }
        return;
      }
    });
  }

  // Khởi tạo và đồng bộ Thumbnails Drawer
  function bindThumbnailsDrawer() {
    const btnToggle = document.getElementById('btnToggleThumbnails');
    const btnClose = document.getElementById('btnCloseThumbnailsDrawer');
    const btnDrawerAdd = document.getElementById('btnDrawerAddPage');

    if (btnToggle) {
      btnToggle.addEventListener('click', () => {
        toggleThumbnailsDrawer();
      });
    }

    if (btnClose) {
      btnClose.addEventListener('click', () => {
        toggleThumbnailsDrawer(false);
      });
    }

    if (btnDrawerAdd) {
      btnDrawerAdd.addEventListener('click', () => {
        addNewBlankPage();
      });
    }

    // Các nút trên Ribbon Bố cục
    const btnRibbonAdd = document.getElementById('btnRibbonAddPage');
    if (btnRibbonAdd) {
      btnRibbonAdd.addEventListener('click', () => addNewBlankPage());
    }

    const btnRibbonDup = document.getElementById('btnRibbonDuplicatePage');
    if (btnRibbonDup) {
      btnRibbonDup.addEventListener('click', () => duplicatePageAction(appState.activePageId));
    }

    const btnRibbonDel = document.getElementById('btnRibbonDeletePage');
    if (btnRibbonDel) {
      btnRibbonDel.addEventListener('click', () => deletePageAction(appState.activePageId));
    }
  }

  function toggleThumbnailsDrawer(forceState = null) {
    const drawer = document.getElementById('bottomPagesDrawer');
    const btnToggle = document.getElementById('btnToggleThumbnails');
    if (!drawer) return;

    if (forceState !== null) {
      appState.thumbnailsDrawerOpen = forceState;
    } else {
      appState.thumbnailsDrawerOpen = !appState.thumbnailsDrawerOpen;
    }

    if (appState.thumbnailsDrawerOpen) {
      drawer.style.display = 'flex';
      btnToggle?.classList.add('active');
      renderThumbnailsDrawer();
    } else {
      drawer.style.display = 'none';
      btnToggle?.classList.remove('active');
    }
  }

  // Render danh sách các thumbnail trang thu nhỏ (không clone DOM thật)
  function renderThumbnailsDrawer() {
    const container = document.getElementById('thumbnailsCardsContainer');
    const countBadge = document.getElementById('drawerPageCountBadge');
    if (!container || !appState.documentData) return;

    container.innerHTML = '';
    const pages = appState.documentData.pages || [];
    if (countBadge) countBadge.textContent = `${pages.length} trang`;

    // Tỉ lệ thu nhỏ cho thumbnail (A4 794x1123 -> 100 x 141)
    const scaleX = 100 / 794;
    const scaleY = 141 / 1123;

    pages.forEach(p => {
      const card = document.createElement('div');
      card.className = `thumb-page-card ${p.id === appState.activePageId ? 'active' : ''}`;
      card.dataset.pageId = p.id;

      if (p.isLocked) {
        const lockIcon = document.createElement('div');
        lockIcon.className = 'thumb-lock-badge';
        lockIcon.innerHTML = '<i class="fa-solid fa-lock"></i>';
        card.appendChild(lockIcon);
      }

      // Mặt vẽ các phần tử thu nhỏ trừu tượng (chỉ đọc)
      const surface = document.createElement('div');
      surface.className = 'thumb-preview-surface';

      (p.elements || []).forEach(el => {
        if (el.isHidden) return;
        const mini = document.createElement('div');
        mini.className = 'thumb-mini-el';
        mini.style.left = `${Math.round(el.x * scaleX)}px`;
        mini.style.top = `${Math.round(el.y * scaleY)}px`;
        mini.style.width = `${Math.max(2, Math.round(el.width * scaleX))}px`;
        mini.style.height = `${Math.max(1, Math.round(el.height * scaleY))}px`;
        if (el.type === 'shape' && el.fill && el.fill !== 'transparent') {
          mini.style.backgroundColor = el.fill;
        } else if (el.type === 'text') {
          mini.style.backgroundColor = el.color || '#94a3b8';
        }
        surface.appendChild(mini);
      });

      card.appendChild(surface);

      const badge = document.createElement('div');
      badge.className = 'thumb-page-badge';
      badge.textContent = `Trang ${p.pageIndex}`;
      card.appendChild(badge);

      card.addEventListener('click', () => {
        setActivePage(p.id);
        document.getElementById(`a4Card_${p.id}`)?.scrollIntoView({ behavior: 'smooth', block: 'center' });
      });

      container.appendChild(card);
    });
  }

  // ========================================================
  // 6. THIẾT KẾ ĐA TẦNG CHO TRANG A4 (SURFACE & OVERLAY)
  // ========================================================
  // Render lại toàn bộ trang A4 với tách biệt rõ:
  // - Surface: chứa nội dung CV (overflow: hidden, chuẩn khổ in A4)
  // - Interactive Overlay: chứa Bounding Box, Handles, Guides, OOB Warnings (overflow: visible, không bị cắt)
  function renderA4Pages() {
    const viewport = document.getElementById('canvasViewport');
    if (!viewport || !appState.documentData) return;

    viewport.innerHTML = '';
    const totalPages = appState.documentData.pages.length;
    const mathCore = window.CanvasMathCore;

    appState.documentData.pages.forEach((page, pageIdx) => {
      // 0. Container Slot để cố định kích thước khung trang và khoảng cách khi zoom (SMARTCV-56)
      const pageSlot = document.createElement('div');
      pageSlot.className = 'a4-page-card-slot';
      if (pageIdx === totalPages - 1) {
        pageSlot.classList.add('is-last-page');
      }
      pageSlot.id = `slot_${page.id}`;
      pageSlot.dataset.pageId = page.id;
      pageSlot.style.width = `${Math.round(794 * appState.zoom)}px`;
      pageSlot.style.height = `${Math.round(1123 * appState.zoom)}px`;

      // 1. Container bao ngoài trang A4
      const pageWrapper = document.createElement('div');
      pageWrapper.className = 'a4-page-card';
      if (page.id === appState.activePageId) {
        pageWrapper.classList.add('active-page');
      }
      if (page.isLocked) {
        pageWrapper.classList.add('page-locked');
      }
      // Đánh dấu trang cuối cùng để CSS @media print hủy ngắt trang chống thừa trang trắng
      if (pageIdx === totalPages - 1) {
        pageWrapper.classList.add('is-last-page');
      }
      pageWrapper.id = `a4Card_${page.id}`;
      pageWrapper.dataset.pageId = page.id;
      pageWrapper.style.transform = `scale(${appState.zoom})`;
      pageWrapper.style.transformOrigin = 'top center';
      pageWrapper.style.marginBottom = '0px';

      // Nhấp vào bất kỳ đâu trên trang để đặt làm trang hiện hành
      pageWrapper.addEventListener('mousedown', () => {
        setActivePage(page.id);
      });

      // Nhận diện kéo thả khối CV từ panel vào trang
      pageWrapper.addEventListener('dragover', (e) => {
        e.preventDefault();
        e.dataTransfer.dropEffect = 'copy';
      });

      pageWrapper.addEventListener('drop', (e) => {
        e.preventDefault();
        if (page.isLocked) {
          alert('Trang này đang bị khóa, không thể chèn nội dung mới!');
          return;
        }
        handlePageDrop(e, page.id);
      });

      // 2. Thanh tiêu đề và công cụ thao tác trang (Page Actions Header Bar)
      const headerBar = document.createElement('div');
      headerBar.className = 'a4-page-header-bar';

      const titleLabel = document.createElement('div');
      titleLabel.className = 'a4-page-title-label';

      const pageNumText = document.createElement('span');
      pageNumText.className = 'page-num-text';
      pageNumText.textContent = `TRANG ${page.pageIndex} / ${totalPages} (${appState.documentData.pageSize.widthMm} × ${appState.documentData.pageSize.heightMm} mm)`;
      titleLabel.appendChild(pageNumText);

      if (page.isLocked) {
        const lockTag = document.createElement('span');
        lockTag.className = 'page-lock-tag';
        lockTag.innerHTML = '<i class="fa-solid fa-lock"></i> Đã khóa';
        titleLabel.appendChild(lockTag);
      }
      headerBar.appendChild(titleLabel);

      // Cụm nút hành động trang
      const actionsGroup = document.createElement('div');
      actionsGroup.className = 'a4-page-actions-group';

      // Nút Di chuyển Lên
      const btnMoveUp = document.createElement('button');
      btnMoveUp.type = 'button';
      btnMoveUp.className = 'btn-page-action btn-page-move-up';
      btnMoveUp.title = 'Di chuyển trang lên trên';
      btnMoveUp.innerHTML = '<i class="fa-solid fa-arrow-up"></i>';
      btnMoveUp.disabled = pageIdx === 0;
      btnMoveUp.addEventListener('click', (e) => {
        e.stopPropagation();
        movePageAction(page.id, 'up');
      });
      actionsGroup.appendChild(btnMoveUp);

      // Nút Di chuyển Xuống
      const btnMoveDown = document.createElement('button');
      btnMoveDown.type = 'button';
      btnMoveDown.className = 'btn-page-action btn-page-move-down';
      btnMoveDown.title = 'Di chuyển trang xuống dưới';
      btnMoveDown.innerHTML = '<i class="fa-solid fa-arrow-down"></i>';
      btnMoveDown.disabled = pageIdx === totalPages - 1;
      btnMoveDown.addEventListener('click', (e) => {
        e.stopPropagation();
        movePageAction(page.id, 'down');
      });
      actionsGroup.appendChild(btnMoveDown);

      // Nút Khóa / Mở khóa
      const btnLock = document.createElement('button');
      btnLock.type = 'button';
      btnLock.className = `btn-page-action btn-page-lock ${page.isLocked ? 'locked' : ''}`;
      btnLock.title = page.isLocked ? 'Mở khóa trang' : 'Khóa trang';
      btnLock.innerHTML = `<i class="fa-solid ${page.isLocked ? 'fa-lock' : 'fa-lock-open'}"></i>`;
      btnLock.addEventListener('click', (e) => {
        e.stopPropagation();
        togglePageLock(page.id);
      });
      actionsGroup.appendChild(btnLock);

      // Nút Nhân bản
      const btnDuplicate = document.createElement('button');
      btnDuplicate.type = 'button';
      btnDuplicate.className = 'btn-page-action btn-page-duplicate';
      btnDuplicate.title = 'Nhân bản trang này';
      btnDuplicate.innerHTML = '<i class="fa-regular fa-copy"></i>';
      btnDuplicate.addEventListener('click', (e) => {
        e.stopPropagation();
        duplicatePageAction(page.id);
      });
      actionsGroup.appendChild(btnDuplicate);

      // Nút Xóa trang
      const btnDelete = document.createElement('button');
      btnDelete.type = 'button';
      btnDelete.className = 'btn-page-action btn-page-delete';
      btnDelete.title = 'Xóa trang này';
      btnDelete.innerHTML = '<i class="fa-solid fa-trash-can"></i>';
      btnDelete.disabled = totalPages <= 1 || page.isLocked;
      btnDelete.addEventListener('click', (e) => {
        e.stopPropagation();
        deletePageAction(page.id);
      });
      actionsGroup.appendChild(btnDelete);

      headerBar.appendChild(actionsGroup);
      pageWrapper.appendChild(headerBar);

      // 3. Mặt giấy A4 chứa nội dung
      const surface = document.createElement('div');
      surface.className = `a4-page-surface${appState.showGrid ? ' show-grid' : ''}`;
      surface.id = `surface_${page.id}`;

      if (page.isLocked) {
        const watermark = document.createElement('div');
        watermark.className = 'page-lock-watermark';
        watermark.innerHTML = '<i class="fa-solid fa-lock"></i> Trang đã khóa';
        surface.appendChild(watermark);
      }

      const sorted = [...(page.elements || [])].sort((a, b) => (a.zIndex || 1) - (b.zIndex || 1));
      sorted.forEach(el => {
        const node = createBoundNode(el, page.id);
        surface.appendChild(node);
      });

      pageWrapper.appendChild(surface);

      // 4. Lớp tương tác phủ trên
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

      // Cảnh báo Out-of-bounds cho các phần tử trên trang
      if (mathCore && mathCore.isElementOutOfBounds) {
        (page.elements || []).forEach(el => {
          const oob = mathCore.isElementOutOfBounds(el, 794, 1123);
          if (oob.isOutOfBounds) {
            const oobDiv = document.createElement('div');
            oobDiv.className = 'a4-oob-indicator';
            oobDiv.id = `oob_${el.id}`;
            oobDiv.style.left = `${oob.aabb.minX}px`;
            oobDiv.style.top = `${oob.aabb.minY}px`;
            oobDiv.style.width = `${oob.aabb.width}px`;
            oobDiv.style.height = `${oob.aabb.height}px`;

            const badge = document.createElement('div');
            badge.className = 'a4-oob-badge';
            badge.innerHTML = '<i class="fa-solid fa-triangle-exclamation"></i> Vượt mép in';
            oobDiv.appendChild(badge);

            overlay.appendChild(oobDiv);
          }
        });
      }

      pageWrapper.appendChild(overlay);

      // Nhấp vào vùng trống để bỏ chọn
      pageWrapper.addEventListener('mousedown', (e) => {
        if (e.target === pageWrapper || e.target === surface || e.target === overlay) {
          clearSelection();
        }
      });

      pageSlot.appendChild(pageWrapper);
      viewport.appendChild(pageSlot);

      // 5. Thước phân cách chèn trang giữa các trang
      const insertDivider = document.createElement('div');
      insertDivider.className = 'page-insert-divider';
      insertDivider.style.width = `${Math.round(794 * appState.zoom)}px`;
      const insertBtn = document.createElement('button');
      insertBtn.type = 'button';
      insertBtn.className = 'btn-insert-page';
      insertBtn.innerHTML = `<i class="fa-solid fa-plus"></i> Thêm trang sau Trang ${page.pageIndex}`;
      insertBtn.addEventListener('click', (e) => {
        e.stopPropagation();
        addNewBlankPage(page.id);
      });
      insertDivider.appendChild(insertBtn);
      viewport.appendChild(insertDivider);
    });

    updatePageCounter();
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
    if (el.isHidden) {
      node.style.display = 'none';
    }
    if (el.opacity !== undefined && el.opacity !== null) {
      node.style.opacity = (el.opacity / 100).toString();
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
        if (el.isLocked || isPageLocked(pageId)) return;
        e.stopPropagation();
        startInlineTextEditing(node, el);
      });
    } else if (el.type === 'icon') {
      const mathCore = window.CanvasMathCore;
      const safeClass = (mathCore && mathCore.validateIconClass)
        ? mathCore.validateIconClass(el.iconClass, 'fa-solid fa-star')
        : (el.iconClass || 'fa-solid fa-star');
      const icon = document.createElement('i');
      icon.className = safeClass;
      icon.style.fontSize = `${el.fontSize || 16}px`;
      icon.style.color = el.color || '#2563eb';
      node.appendChild(icon);
      node.style.display = el.isHidden ? 'none' : 'flex';
      node.style.alignItems = 'center';
      node.style.justifyContent = 'center';
    } else if (el.type === 'image') {
      const img = document.createElement('img');
      img.src = el.src || '';
      img.alt = 'Ảnh CV';
      img.loading = 'lazy';
      img.draggable = false;
      img.style.width = '100%';
      img.style.height = '100%';
      img.style.objectFit = el.objectFit || 'cover';
      if (el.borderRadius) img.style.borderRadius = `${el.borderRadius}px`;
      node.appendChild(img);
      node.style.display = el.isHidden ? 'none' : 'block';
    }

    // Sự kiện Mousedown: Chọn phần tử & Bắt đầu Kéo di chuyển (Move)
    node.addEventListener('mousedown', (e) => {
      if (e.button !== 0) return; // Chỉ nhận chuột trái
      if (node.getAttribute('contenteditable') === 'true') return; // Không kéo khi đang gõ chữ

      e.stopPropagation();
      selectElement(el.id, pageId);

      // Nếu phần tử hoặc trang đang bị khóa, không cho kéo
      if (el.isLocked || isPageLocked(pageId)) return;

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
        if (!el || el.isLocked || isPageLocked(pageId)) return;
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
      if (!el || el.isLocked || isPageLocked(pageId)) return;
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
    if (pageId && appState.activePageId !== pageId) {
      setActivePage(pageId);
    }

    // Bỏ chọn tất cả các node khác
    document.querySelectorAll('.cv-bound-node').forEach(n => n.classList.remove('selected'));

    const node = document.getElementById(`node_${elementId}`);
    if (node) {
      node.classList.add('selected');
    }

    refreshBoundingBox();
    syncRibbonWithSelectedElement();
    syncInspectorWithSelectedElement();
    highlightLayerItem(elementId);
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
    syncInspectorWithSelectedElement();
    highlightLayerItem(null);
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
      b.classList.remove('active', 'locked-box', 'out-of-bounds');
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

    if (el.isLocked || isPageLocked(appState.selectedPageId)) {
      bBox.classList.add('locked-box');
    }

    // Kiểm tra và hiển thị cảnh báo Out-of-bounds trên Bounding Box
    const mathCore = window.CanvasMathCore;
    if (mathCore && mathCore.isElementOutOfBounds) {
      const oob = mathCore.isElementOutOfBounds(el, 794, 1123);
      if (oob.isOutOfBounds) {
        bBox.classList.add('out-of-bounds');
      }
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

        // SMARTCV-55: Nếu Lưới đang bật, snap làm tròn tọa độ theo bước nhảy 10px trước
        if (appState.showGrid) {
          targetX = Math.round(targetX / 10) * 10;
          targetY = Math.round(targetY / 10) * 10;
        }

        // Áp dụng thuật toán Bắt dính Thông minh (Smart Snapping): Smart Guide ƯU TIÊN TUYỆT ĐỐI nếu trong ngưỡng 5px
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

    // 3. Căn lề văn bản: Left, Center, Right, Justify
    ['Left', 'Center', 'Right', 'Justify'].forEach(align => {
      const btn = document.getElementById(`btnAlign${align}`);
      if (btn) {
        btn.addEventListener('click', () => {
          applyFormattingToSelected('textAlign', align.toLowerCase());
        });
      }
    });

    // 4. Màu chữ & Màu nền
    const inputTextColor = document.getElementById('inputTextColor');
    const barTextColor = document.getElementById('barTextColor');
    if (inputTextColor) {
      inputTextColor.addEventListener('input', (e) => {
        applyFormattingToSelected('color', e.target.value);
        if (barTextColor) barTextColor.style.background = e.target.value;
      });
    }

    const inputBgColor = document.getElementById('inputBgColor');
    const barBgColor = document.getElementById('barBgColor');
    if (inputBgColor) {
      inputBgColor.addEventListener('input', (e) => {
        const el = getSelectedElement();
        if (barBgColor) barBgColor.style.background = e.target.value;
        if (!el) return;
        if (el.type === 'shape') {
          applyFormattingToSelected('fill', e.target.value);
        } else if (el.type === 'text') {
          applyFormattingToSelected('backgroundColor', e.target.value);
        }
      });
    }

    // 4.1. Danh sách số, Danh sách chấm & Xóa định dạng (Chuẩn Tạo CV gốc)
    const btnListOrdered = document.getElementById('btnListOrdered');
    if (btnListOrdered) {
      btnListOrdered.addEventListener('click', () => {
        const el = getSelectedElement();
        if (!el || el.type !== 'text') return;
        const beforeSnap = takeSnapshot();
        const lines = (el.text || '').split('\n');
        const newText = lines.map((line, idx) => {
          const trimmed = line.replace(/^\d+[\.\)]\s*/, '').replace(/^[•\-\*]\s*/, '');
          return `${idx + 1}. ${trimmed}`;
        }).join('\n');
        el.text = newText;
        const node = document.getElementById(`node_${el.id}`);
        if (node) {
          const innerSpan = node.querySelector('.cv-text-content');
          if (innerSpan) innerSpan.innerText = newText;
        }
        pushUndoSnapshot(beforeSnap);
        setSaveStatus('dirty');
      });
    }

    const btnListUnordered = document.getElementById('btnListUnordered');
    if (btnListUnordered) {
      btnListUnordered.addEventListener('click', () => {
        const el = getSelectedElement();
        if (!el || el.type !== 'text') return;
        const beforeSnap = takeSnapshot();
        const lines = (el.text || '').split('\n');
        const newText = lines.map(line => {
          const trimmed = line.replace(/^\d+[\.\)]\s*/, '').replace(/^[•\-\*]\s*/, '');
          return `• ${trimmed}`;
        }).join('\n');
        el.text = newText;
        const node = document.getElementById(`node_${el.id}`);
        if (node) {
          const innerSpan = node.querySelector('.cv-text-content');
          if (innerSpan) innerSpan.innerText = newText;
        }
        pushUndoSnapshot(beforeSnap);
        setSaveStatus('dirty');
      });
    }

    const btnClearFormat = document.getElementById('btnClearFormatting');
    if (btnClearFormat) {
      btnClearFormat.addEventListener('click', () => {
        const el = getSelectedElement();
        if (!el || el.type !== 'text') return;
        const beforeSnap = takeSnapshot();
        el.fontWeight = 'normal';
        el.fontStyle = 'normal';
        el.textDecoration = 'none';
        el.fontSize = 12;
        el.color = '#0f172a';
        el.backgroundColor = 'transparent';
        const node = document.getElementById(`node_${el.id}`);
        if (node) {
          node.style.fontWeight = 'normal';
          node.style.fontStyle = 'normal';
          node.style.textDecoration = 'none';
          node.style.fontSize = '12px';
          node.style.color = '#0f172a';
          node.style.backgroundColor = 'transparent';
        }
        pushUndoSnapshot(beforeSnap);
        setSaveStatus('dirty');
        syncRibbonWithSelectedElement();
      });
    }

    // 4.2. Nút AI SCAN trên Toolbar
    const btnAiScan = document.getElementById('btnAiScanToolbar');
    if (btnAiScan) {
      btnAiScan.addEventListener('click', () => {
        const railAiBtn = document.querySelector('.rail-btn[data-sidebar-tab="ai"]');
        if (railAiBtn) railAiBtn.click();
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

    // 7. Đổi Mẫu Thiết Kế Canvas (SMARTCV-51)
    const btnChangeTpl = document.getElementById('btnRibbonChangeTemplate');
    if (btnChangeTpl) {
      btnChangeTpl.addEventListener('click', openChangeTemplateModal);
    }
    const btnChangeTplHome = document.getElementById('btnRibbonChangeTemplateHome');
    if (btnChangeTplHome) {
      btnChangeTplHome.addEventListener('click', openChangeTemplateModal);
    }

    // ========================================================
    // SMARTCV-55: KẾT NỐI 100% CHỨC NĂNG CÁC NÚT TRÊN RIBBON
    // ========================================================

    // 8. Tab Chèn: Nối vào bộ Presets dùng chung của Panel
    const btnInsertHeading = document.getElementById('btnRibbonInsertHeading');
    if (btnInsertHeading) {
      btnInsertHeading.addEventListener('click', () => {
        const h1Preset = textPresets.find(p => p.key === 'h1') || textPresets[0];
        insertTextPreset(h1Preset, null, null, appState.activePageId);
      });
    }

    const btnInsertParagraph = document.getElementById('btnRibbonInsertParagraph');
    if (btnInsertParagraph) {
      btnInsertParagraph.addEventListener('click', () => {
        const bodyPreset = textPresets.find(p => p.key === 'body') || textPresets[3];
        insertTextPreset(bodyPreset, null, null, appState.activePageId);
      });
    }

    const btnInsertExp = document.getElementById('btnRibbonInsertExp');
    if (btnInsertExp) {
      btnInsertExp.addEventListener('click', () => {
        const expTpl = cvBlockTemplates.find(t => t.key === 'experience');
        if (expTpl) insertBlockIntoActivePage(expTpl, null, null, appState.activePageId);
      });
    }

    const btnInsertSkill = document.getElementById('btnRibbonInsertSkill');
    if (btnInsertSkill) {
      btnInsertSkill.addEventListener('click', () => {
        const skillTpl = cvBlockTemplates.find(t => t.key === 'skills');
        if (skillTpl) insertBlockIntoActivePage(skillTpl, null, null, appState.activePageId);
      });
    }

    const btnInsertEdu = document.getElementById('btnRibbonInsertEdu');
    if (btnInsertEdu) {
      btnInsertEdu.addEventListener('click', () => {
        const eduTpl = cvBlockTemplates.find(t => t.key === 'education');
        if (eduTpl) insertBlockIntoActivePage(eduTpl, null, null, appState.activePageId);
      });
    }

    const btnInsertRect = document.getElementById('btnRibbonInsertRect');
    if (btnInsertRect) {
      btnInsertRect.addEventListener('click', () => {
        const rectPreset = elementPresets.shapes.find(s => s.key === 'rect');
        if (rectPreset) insertShapePreset(rectPreset, null, null, appState.activePageId);
      });
    }

    const btnInsertLine = document.getElementById('btnRibbonInsertLine');
    if (btnInsertLine) {
      btnInsertLine.addEventListener('click', () => {
        const linePreset = elementPresets.shapes.find(s => s.key === 'line');
        if (linePreset) insertShapePreset(linePreset, null, null, appState.activePageId);
      });
    }

    // 9. Tab Bố cục: Nút Bật/Tắt Lưới Căn Chỉnh (Canvas Grid)
    const btnToggleGrid = document.getElementById('btnToggleCanvasGrid');
    if (btnToggleGrid) {
      btnToggleGrid.addEventListener('click', () => {
        appState.showGrid = !appState.showGrid;
        btnToggleGrid.classList.toggle('active', appState.showGrid);
        document.querySelectorAll('.a4-page-surface').forEach(surface => {
          surface.classList.toggle('show-grid', appState.showGrid);
        });
      });
    }

    // 10. Tab Xem: Nút Xem 2 Trang Song Song (Two-Page Spread View)
    const btnTwoPages = document.getElementById('btnViewTwoPages');
    const viewportEl = document.getElementById('canvasViewport');
    if (btnTwoPages && viewportEl) {
      btnTwoPages.addEventListener('click', () => {
        appState.isTwoPageMode = !appState.isTwoPageMode;
        btnTwoPages.classList.toggle('active', appState.isTwoPageMode);
        viewportEl.classList.toggle('two-page-mode', appState.isTwoPageMode);

        if (appState.isTwoPageMode) {
          appState.preTwoPageZoom = appState.zoom;
          const availableW = viewportEl.clientWidth - 80;
          // 2 trang 794px * 2 = 1588px + 32px gap = 1620px
          const fitRatio = Math.min(0.85, Math.max(0.4, availableW / 1620));
          const zoomPercent = Math.round(fitRatio * 100);
          if (typeof applyZoom === 'function') {
            applyZoom(zoomPercent);
          } else {
            const zoomSlider = document.getElementById('zoomSlider');
            if (zoomSlider) {
              zoomSlider.value = zoomPercent;
              zoomSlider.dispatchEvent(new Event('input'));
            }
          }
        } else {
          const restorePercent = Math.round((appState.preTwoPageZoom || 1.0) * 100);
          if (typeof applyZoom === 'function') {
            applyZoom(restorePercent);
          } else {
            const zoomSlider = document.getElementById('zoomSlider');
            if (zoomSlider) {
              zoomSlider.value = restorePercent;
              zoomSlider.dispatchEvent(new Event('input'));
            }
          }
        }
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
      if (property === 'lineHeight') node.style.lineHeight = value;
      if (property === 'letterSpacing') node.style.letterSpacing = `${value}px`;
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
    const btnAiRewrite = document.getElementById('btnAiRewriteBullet');

    if (!el) {
      if (iconLock) iconLock.className = 'fa-solid fa-lock-open';
      if (textLock) textLock.textContent = 'Khóa';
      if (btnAiRewrite) btnAiRewrite.style.display = 'none';
      return;
    }

    // Hiển thị nút AI Viết lại nếu là phần tử văn bản mô tả phù hợp
    if (btnAiRewrite) {
      const isText = el && el.type === 'text' && !el.isLocked;
      const isCandidate = isText && (
        (el.binding?.target && (el.binding.target.includes('role') || el.binding.target.includes('desc') || el.binding.target.includes('experience') || el.binding.target.includes('project'))) ||
        (el.text && el.text.length >= 10 && el.text.length <= 500)
      );
      btnAiRewrite.style.display = isCandidate ? 'inline-flex' : 'none';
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

    // Cập nhật Font & Size & Style
    const selectFontSidebar = document.getElementById('selectFontFamilySidebar');
    const sliderSize = document.getElementById('sliderFontSize');
    const textSizeVal = document.getElementById('textFontSizeVal');
    const barTextColor = document.getElementById('barTextColor');
    const inputTextColor = document.getElementById('inputTextColor');
    const barBgColor = document.getElementById('barBgColor');
    const inputBgColor = document.getElementById('inputBgColor');

    if (el.type === 'text') {
      if (selectFont && el.fontFamily) selectFont.value = el.fontFamily;
      if (selectFontSidebar && el.fontFamily) selectFontSidebar.value = el.fontFamily;

      const fs = el.fontSize || 12;
      if (selectSize) selectSize.value = fs.toString();
      const sliderSize = document.getElementById('sliderFontSize');
      const inputSizeNum = document.getElementById('inputFontSizeNum');
      if (sliderSize) sliderSize.value = fs;
      if (inputSizeNum) inputSizeNum.value = fs;

      const lh = el.lineHeight || 1.5;
      const sliderLineH = document.getElementById('sliderLineHeight');
      const inputLineHNum = document.getElementById('inputLineHeightNum');
      if (sliderLineH) sliderLineH.value = lh;
      if (inputLineHNum) inputLineHNum.value = lh;

      const ls = el.letterSpacing !== undefined ? el.letterSpacing : 0;
      const sliderLetterS = document.getElementById('sliderLetterSpacing');
      const inputLetterSNum = document.getElementById('inputLetterSpacingNum');
      if (sliderLetterS) sliderLetterS.value = ls;
      if (inputLetterSNum) inputLetterSNum.value = ls;

      if (btnBold) {
        const isBold = el.fontWeight === 'bold' || el.fontWeight === '700';
        btnBold.classList.toggle('active', isBold);
      }
      if (btnItalic) {
        const isItalic = el.fontStyle === 'italic';
        btnItalic.classList.toggle('active', isItalic);
      }
      if (btnUnderline) {
        const isUnder = el.textDecoration === 'underline';
        btnUnderline.classList.toggle('active', isUnder);
      }

      if (el.color) {
        if (barTextColor) barTextColor.style.background = el.color;
        if (inputTextColor) inputTextColor.value = el.color;
      }
      if (el.backgroundColor && el.backgroundColor !== 'transparent') {
        if (barBgColor) barBgColor.style.background = el.backgroundColor;
        if (inputBgColor) inputBgColor.value = el.backgroundColor;
      }
    } else if (el.type === 'shape') {
      if (el.fill && el.fill !== 'transparent') {
        if (barBgColor) barBgColor.style.background = el.fill;
        if (inputBgColor) inputBgColor.value = el.fill;
      }
    }
  }

  // Cập nhật số trang
  function updatePageCounter() {
    const counter = document.getElementById('statusPageCounter');
    if (counter && appState.documentData) {
      const activeIdx = appState.documentData.pages.findIndex(p => p.id === appState.activePageId);
      const displayIdx = activeIdx >= 0 ? activeIdx + 1 : 1;
      counter.textContent = `Trang ${displayIdx} / ${appState.documentData.pages.length}`;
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
    safeIcons: [
      { iconClass: 'fa-solid fa-phone', label: 'Điện thoại' },
      { iconClass: 'fa-solid fa-envelope', label: 'Email' },
      { iconClass: 'fa-solid fa-location-dot', label: 'Địa chỉ' },
      { iconClass: 'fa-solid fa-briefcase', label: 'Công việc' },
      { iconClass: 'fa-solid fa-graduation-cap', label: 'Học vấn' },
      { iconClass: 'fa-solid fa-star', label: 'Ngôi sao' },
      { iconClass: 'fa-solid fa-code', label: 'Mã lệnh' },
      { iconClass: 'fa-solid fa-globe', label: 'Trang web' }
    ]
  };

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

  // Khởi tạo các sự kiện điều khiển Right Resource Panel
  function bindRightResourcePanel() {
    // 1. Nút Thu gọn / Mở rộng bảng bên phải
    const panel = document.getElementById('rightResourcePanel');
    const toggleBtn = document.getElementById('btnToggleRightPanel');
    if (toggleBtn && panel) {
      toggleBtn.addEventListener('click', () => {
        appState.isRightPanelCollapsed = !appState.isRightPanelCollapsed;
        panel.classList.toggle('collapsed', appState.isRightPanelCollapsed);
        const icon = toggleBtn.querySelector('i');
        if (icon) {
          icon.className = appState.isRightPanelCollapsed ? 'fa-solid fa-chevron-left' : 'fa-solid fa-chevron-right';
        }
        toggleBtn.title = appState.isRightPanelCollapsed ? 'Mở rộng bảng công cụ' : 'Thu gọn bảng công cụ';
      });
    }

    // 2. Chuyển đổi 5 tabs
    const tabButtons = document.querySelectorAll('.panel-tab-btn');
    const headerTitle = document.getElementById('rightPanelHeaderTitle');
    const tabTitles = {
      blocks: 'Thư viện Khối CV',
      text: 'Thêm Văn Bản',
      elements: 'Yếu tố & Biểu tượng',
      layers: 'Quản lý Lớp (Layers)',
      properties: 'Thuộc tính Đối tượng'
    };

    tabButtons.forEach(btn => {
      btn.addEventListener('click', () => {
        const tabTarget = btn.dataset.panelTab;
        if (!tabTarget) return;

        tabButtons.forEach(b => b.classList.remove('active'));
        btn.classList.add('active');

        document.querySelectorAll('.panel-tab-pane').forEach(p => p.classList.remove('active'));
        const pane = document.getElementById(`panelPane_${tabTarget}`);
        if (pane) pane.classList.add('active');

        if (headerTitle && tabTitles[tabTarget]) {
          headerTitle.textContent = tabTitles[tabTarget];
        }

        appState.activeRightPanelTab = tabTarget;

        // Nếu bảng đang bị thu gọn, tự động mở rộng khi bấm chọn tab
        if (appState.isRightPanelCollapsed && panel) {
          appState.isRightPanelCollapsed = false;
          panel.classList.remove('collapsed');
          const icon = toggleBtn ? toggleBtn.querySelector('i') : null;
          if (icon) icon.className = 'fa-solid fa-chevron-right';
        }

        if (tabTarget === 'layers') {
          renderLayersTree();
        } else if (tabTarget === 'properties') {
          syncInspectorWithSelectedElement();
        }
      });
    });

    // 3. Tìm kiếm khối CV
    const searchInput = document.getElementById('inputSearchBlocks');
    if (searchInput) {
      searchInput.addEventListener('input', (e) => {
        const query = e.target.value.toLowerCase().trim();
        const cards = document.querySelectorAll('#blocksCatalogList .block-card-item');
        cards.forEach(card => {
          const title = card.querySelector('.block-card-title')?.textContent.toLowerCase() || '';
          const desc = card.querySelector('.block-card-desc')?.textContent.toLowerCase() || '';
          if (title.includes(query) || desc.includes(query)) {
            card.style.display = 'flex';
          } else {
            card.style.display = 'none';
          }
        });
      });
    }

    // 4. Nút đổi thứ tự lớp nhanh ở Layers Header
    const btnUp = document.getElementById('btnLayerBringForward');
    const btnDown = document.getElementById('btnLayerSendBackward');
    if (btnUp) {
      btnUp.addEventListener('click', () => {
        if (appState.selectedElementId) moveLayer(appState.selectedElementId, 'up');
      });
    }
    if (btnDown) {
      btnDown.addEventListener('click', () => {
        if (appState.selectedElementId) moveLayer(appState.selectedElementId, 'down');
      });
    }

    // 5. Gắn sự kiện 2-way data binding cho Properties Inspector
    bindInspectorEvents();
  }

  // ========================================================
  // 15.2. THIẾT KẾ MỚI: BIND THANH BÊN BÊN TRÁI (LEFT SIDEBAR TOPCV + SMARTCV)
  // ========================================================
  function bindSidebarLeft() {
    const sidebarLeft = document.getElementById('sidebarLeft');
    if (!sidebarLeft) return;

    // 1. Chuyển đổi tab trên Icon Rail (~68px)
    const railBtns = document.querySelectorAll('.sidebar-rail .rail-btn');
    const panelTitle = document.getElementById('sidebarPanelTitle');
    const tabTitles = {
      design: 'Thiết kế & Font',
      blocks: 'Thêm mục & Khối CV',
      layout: 'Bố cục & Quản lý Trang',
      templates: 'Đổi mẫu giao diện',
      ai: 'Trợ lý AI & Độ hoàn thiện CV',
      layers: 'Quản lý Lớp & Thuộc tính'
    };

    railBtns.forEach(btn => {
      btn.addEventListener('click', () => {
        const tabTarget = btn.dataset.sidebarTab;
        if (!tabTarget) return;

        railBtns.forEach(b => b.classList.remove('active'));
        btn.classList.add('active');

        document.querySelectorAll('.sidebar-panel-body .sidebar-pane').forEach(p => p.classList.remove('active'));
        const pane = document.getElementById(`sidebarPane_${tabTarget}`);
        if (pane) pane.classList.add('active');

        if (panelTitle && tabTitles[tabTarget]) {
          panelTitle.textContent = tabTitles[tabTarget];
        }

        // Mở rộng sidebar nếu đang thu gọn
        if (sidebarLeft.classList.contains('collapsed')) {
          sidebarLeft.classList.remove('collapsed');
          const toggleIcon = document.getElementById('iconSidebarToggle');
          if (toggleIcon) toggleIcon.className = 'fa-solid fa-chevron-left';
        }

        if (tabTarget === 'layers') {
          renderLayersTree();
          syncInspectorWithSelectedElement();
        } else if (tabTarget === 'templates') {
          renderSidebarTemplates();
        }
      });
    });

    // 2. Nút Thu gọn / Mở rộng panel
    const btnToggle = document.getElementById('btnCollapseSidebar');
    const toggleIcon = document.getElementById('iconSidebarToggle');
    if (btnToggle) {
      btnToggle.addEventListener('click', () => {
        const isCollapsed = sidebarLeft.classList.toggle('collapsed');
        if (toggleIcon) {
          toggleIcon.className = isCollapsed ? 'fa-solid fa-chevron-right' : 'fa-solid fa-chevron-left';
        }
        btnToggle.title = isCollapsed ? 'Mở rộng thanh bên' : 'Thu gọn thanh bên';
      });
    }

    // 3. Tab Thiết kế & Font
    // 3.1. Ngôn ngữ CV
    const btnLangVi = document.getElementById('btnLangVi');
    const btnLangEn = document.getElementById('btnLangEn');
    if (btnLangVi && btnLangEn) {
      btnLangVi.addEventListener('click', () => {
        btnLangVi.classList.add('active');
        btnLangEn.classList.remove('active');
      });
      btnLangEn.addEventListener('click', () => {
        btnLangEn.classList.add('active');
        btnLangVi.classList.remove('active');
        // Mở modal dịch thuật sang Tiếng Anh
        const modal = document.getElementById('modalTranslateBeta');
        if (modal) modal.style.display = 'flex';
      });
    }

    // 3.2. Phông chữ sidebar & toolbar đồng bộ
    const fontSidebar = document.getElementById('selectFontFamilySidebar');
    const fontToolbar = document.getElementById('selectFontFamily');
    if (fontSidebar) {
      fontSidebar.addEventListener('change', (e) => {
        applyFormattingToSelected('fontFamily', e.target.value);
        if (fontToolbar) fontToolbar.value = e.target.value;
      });
    }
    if (fontToolbar) {
      fontToolbar.addEventListener('change', (e) => {
        applyFormattingToSelected('fontFamily', e.target.value);
        if (fontSidebar) fontSidebar.value = e.target.value;
      });
    }

    // 3.3. Cỡ chữ đồng nhất (10 - 48): Thanh ngang chọn sẵn, Thanh trái vừa kéo vừa nhập tùy ý
    const sliderSize = document.getElementById('sliderFontSize');
    const inputSizeNum = document.getElementById('inputFontSizeNum');
    const selectSize = document.getElementById('selectFontSize');

    function updateFontSizeAll(val) {
      const clamped = Math.max(10, Math.min(48, Math.round(val)));
      if (sliderSize) sliderSize.value = clamped;
      if (inputSizeNum) inputSizeNum.value = clamped;
      if (selectSize) selectSize.value = clamped.toString();
      applyFormattingToSelected('fontSize', clamped);
    }

    if (sliderSize) {
      sliderSize.addEventListener('input', (e) => {
        updateFontSizeAll(parseInt(e.target.value, 10));
      });
    }

    if (inputSizeNum) {
      inputSizeNum.addEventListener('input', (e) => {
        const parsed = parseInt(e.target.value, 10);
        if (!isNaN(parsed)) {
          updateFontSizeAll(parsed);
        }
      });
      inputSizeNum.addEventListener('blur', (e) => {
        const parsed = parseInt(e.target.value, 10);
        const clamped = isNaN(parsed) ? 12 : Math.max(10, Math.min(48, parsed));
        inputSizeNum.value = clamped;
      });
    }

    if (selectSize) {
      selectSize.addEventListener('change', (e) => {
        updateFontSizeAll(parseInt(e.target.value, 10));
      });
    }

    // Giãn cách chữ (Letter Spacing - Tham khảo ảnh 1)
    const sliderLetterS = document.getElementById('sliderLetterSpacing');
    const inputLetterSNum = document.getElementById('inputLetterSpacingNum');

    function updateLetterSpacingAll(val) {
      const clamped = Math.max(-2, Math.min(10, parseFloat(val)));
      if (sliderLetterS) sliderLetterS.value = clamped;
      if (inputLetterSNum) inputLetterSNum.value = clamped;
      applyFormattingToSelected('letterSpacing', clamped);
    }

    if (sliderLetterS) {
      sliderLetterS.addEventListener('input', (e) => {
        updateLetterSpacingAll(e.target.value);
      });
    }

    if (inputLetterSNum) {
      inputLetterSNum.addEventListener('input', (e) => {
        const parsed = parseFloat(e.target.value);
        if (!isNaN(parsed)) {
          updateLetterSpacingAll(parsed);
        }
      });
    }

    // Khoảng cách dòng (Line Height - Tham khảo ảnh 1)
    const sliderLineH = document.getElementById('sliderLineHeight');
    const inputLineHNum = document.getElementById('inputLineHeightNum');

    function updateLineHeightAll(val) {
      const clamped = Math.max(1.0, Math.min(2.5, parseFloat(val)));
      if (sliderLineH) sliderLineH.value = clamped;
      if (inputLineHNum) inputLineHNum.value = clamped.toFixed(1);
      applyFormattingToSelected('lineHeight', clamped);
    }

    if (sliderLineH) {
      sliderLineH.addEventListener('input', (e) => {
        updateLineHeightAll(e.target.value);
      });
    }

    if (inputLineHNum) {
      inputLineHNum.addEventListener('input', (e) => {
        const parsed = parseFloat(e.target.value);
        if (!isNaN(parsed)) {
          updateLineHeightAll(parsed);
        }
      });
    }

    // 3.4. Màu chủ đề (Canva Style Popover - Tham khảo ảnh 3)
    const btnOpenColorPop = document.getElementById('btnOpenThemeColorPopover');
    const btnQuickEye = document.getElementById('btnQuickEyedropper');
    const colorPopover = document.getElementById('themeColorPopover');
    const btnCloseColorPop = document.getElementById('btnCloseColorPopover');
    const tabSolid = document.getElementById('tabSolidColor');
    const tabGrad = document.getElementById('tabGradientColor');
    const paneSolid = document.getElementById('paneSolidColor');
    const paneGrad = document.getElementById('paneGradientColor');
    const hueSlider = document.getElementById('popoverHueSlider');
    const gradientBox = document.getElementById('popoverGradientBox');
    const gradientPointer = document.getElementById('gradientPointer');
    const inputHex = document.getElementById('inputCustomThemeColorHex');
    const previewDot = document.getElementById('canvaCurrentColorSwatch');
    const btnEyedropper = document.getElementById('btnEyedropperTool');
    const paletteDots = document.querySelectorAll('#sbColorPalette .color-swatch-dot');
    const gradBoxes = document.querySelectorAll('.grad-swatch-box');

    function toggleColorPopover(e) {
      if (e) e.stopPropagation();
      if (!colorPopover) return;
      const isHidden = colorPopover.style.display === 'none' || !colorPopover.style.display;
      colorPopover.style.display = isHidden ? 'block' : 'none';
    }

    if (btnOpenColorPop) btnOpenColorPop.addEventListener('click', toggleColorPopover);
    if (btnCloseColorPop) {
      btnCloseColorPop.addEventListener('click', (e) => {
        e.stopPropagation();
        if (colorPopover) colorPopover.style.display = 'none';
      });
    }

    // Chuyển Tab Màu đồng nhất vs Gradient
    if (tabSolid && tabGrad && paneSolid && paneGrad) {
      tabSolid.addEventListener('click', () => {
        tabSolid.classList.add('active');
        tabGrad.classList.remove('active');
        paneSolid.style.display = 'block';
        paneGrad.style.display = 'none';
      });
      tabGrad.addEventListener('click', () => {
        tabGrad.classList.add('active');
        tabSolid.classList.remove('active');
        paneSolid.style.display = 'none';
        paneGrad.style.display = 'block';
      });
    }

    function applyCanvaColor(hex) {
      let cleanHex = hex.trim();
      if (!cleanHex.startsWith('#')) cleanHex = '#' + cleanHex;
      cleanHex = cleanHex.toUpperCase();

      if (inputHex) inputHex.value = cleanHex.replace('#', '');
      if (previewDot) previewDot.style.background = cleanHex;

      paletteDots.forEach(d => {
        d.classList.toggle('active', d.dataset.color.toUpperCase() === cleanHex);
      });

      const el = getSelectedElement();
      if (el) {
        if (el.type === 'shape') {
          applyFormattingToSelected('fill', cleanHex);
        } else {
          applyFormattingToSelected('color', cleanHex);
        }
      }
    }

    let isDraggingGradient = false;
    function pickFromGradient(e) {
      if (!gradientBox) return;
      const rect = gradientBox.getBoundingClientRect();
      const x = Math.max(0, Math.min(rect.width, e.clientX - rect.left));
      const y = Math.max(0, Math.min(rect.height, e.clientY - rect.top));
      if (gradientPointer) {
        gradientPointer.style.left = `${x}px`;
        gradientPointer.style.top = `${y}px`;
      }
      const sat = Math.round((x / rect.width) * 100);
      const val = Math.round((1 - y / rect.height) * 100);
      const hue = hueSlider ? parseInt(hueSlider.value, 10) : 217;

      const h = hue / 360, s = sat / 100, v = val / 100;
      let r, g, b;
      const i = Math.floor(h * 6);
      const f = h * 6 - i;
      const p = v * (1 - s);
      const q = v * (1 - f * s);
      const t = v * (1 - (1 - f) * s);
      switch (i % 6) {
        case 0: r = v; g = t; b = p; break;
        case 1: r = q; g = v; b = p; break;
        case 2: r = p; g = v; b = t; break;
        case 3: r = p; g = q; b = v; break;
        case 4: r = t; g = p; b = v; break;
        case 5: r = v; g = p; b = q; break;
      }
      const toHex = (n) => Math.round(n * 255).toString(16).padStart(2, '0').toUpperCase();
      const hex = `#${toHex(r)}${toHex(g)}${toHex(b)}`;
      applyCanvaColor(hex);
    }

    if (gradientBox) {
      gradientBox.addEventListener('mousedown', (e) => {
        isDraggingGradient = true;
        pickFromGradient(e);
      });
      window.addEventListener('mousemove', (e) => {
        if (isDraggingGradient) pickFromGradient(e);
      });
      window.addEventListener('mouseup', () => {
        isDraggingGradient = false;
      });
    }

    if (hueSlider && gradientBox) {
      hueSlider.addEventListener('input', (e) => {
        const hue = e.target.value;
        gradientBox.style.background = `linear-gradient(to bottom, transparent, #000000), linear-gradient(to right, #ffffff, hsl(${hue}, 100%, 50%))`;
        if (gradientPointer) {
          const rect = gradientBox.getBoundingClientRect();
          const left = parseFloat(gradientPointer.style.left) || rect.width;
          const top = parseFloat(gradientPointer.style.top) || 0;
          pickFromGradient({ clientX: rect.left + left, clientY: rect.top + top });
        }
      });
    }

    if (inputHex) {
      inputHex.addEventListener('input', (e) => {
        const val = e.target.value.replace(/[^0-9A-Fa-f]/g, '').slice(0, 6);
        e.target.value = val;
        if (val.length === 6) {
          applyCanvaColor('#' + val);
        }
      });
    }

    async function triggerEyedropper() {
      if (window.EyeDropper) {
        try {
          const eyeDropper = new EyeDropper();
          const res = await eyeDropper.open();
          if (res && res.sRGBHex) {
            applyCanvaColor(res.sRGBHex);
          }
        } catch (err) {}
      } else {
        const hiddenColor = document.getElementById('inputTextColor');
        if (hiddenColor) hiddenColor.click();
      }
    }

    if (btnEyedropper) btnEyedropper.addEventListener('click', triggerEyedropper);
    if (btnQuickEye) btnQuickEye.addEventListener('click', (e) => {
      e.stopPropagation();
      triggerEyedropper();
    });

    paletteDots.forEach(dot => {
      dot.addEventListener('click', () => {
        const color = dot.dataset.color;
        applyCanvaColor(color);
      });
    });

    gradBoxes.forEach(box => {
      box.addEventListener('click', () => {
        const grad = box.dataset.gradient;
        const el = getSelectedElement();
        if (el) {
          applyFormattingToSelected('fill', grad);
        }
      });
    });

    // 3.5. Màu nền trang CV
    const bgPresetBoxes = document.querySelectorAll('.sb-bg-presets .bg-preset-box');
    bgPresetBoxes.forEach(box => {
      box.addEventListener('click', () => {
        bgPresetBoxes.forEach(b => b.classList.remove('active'));
        box.classList.add('active');
        const bg = box.dataset.bg;
        const page = appState.documentData?.pages.find(p => p.id === appState.activePageId);
        if (page) {
          const beforeSnap = takeSnapshot();
          page.background = bg;
          const card = document.getElementById(`page_${page.id}`);
          if (card) {
            const surface = card.querySelector('.a4-page-surface');
            if (surface) surface.style.backgroundColor = bg;
          }
          pushUndoSnapshot(beforeSnap);
          setSaveStatus('dirty');
        }
      });
    });

    // 4. Tab Thêm mục: Tìm kiếm & Các nút chèn nhanh
    const searchBlocksSidebar = document.getElementById('inputSearchBlocksSidebar');
    if (searchBlocksSidebar) {
      searchBlocksSidebar.addEventListener('input', (e) => {
        const query = e.target.value.toLowerCase().trim();
        const cards = document.querySelectorAll('#blocksCatalogList .block-card-compact, #blocksCatalogList .block-card-item');
        cards.forEach(card => {
          const title = card.querySelector('.block-compact-title, .block-card-title')?.textContent.toLowerCase() || '';
          card.style.display = title.includes(query) ? 'flex' : 'none';
        });
      });
    }

    // 4.1. Dropdown Tiêu đề H1-H6
    const btnHeadingDropdown = document.getElementById('btnRibbonInsertHeading') || document.getElementById('btnDropdownHeading');
    const headingMenu = document.getElementById('headingLevelMenu');
    if (btnHeadingDropdown && headingMenu) {
      btnHeadingDropdown.addEventListener('click', (e) => {
        e.stopPropagation();
        const isHidden = headingMenu.style.display === 'none';
        headingMenu.style.display = isHidden ? 'block' : 'none';
      });
    }

    const headingChoices = document.querySelectorAll('.btn-heading-choice');
    headingChoices.forEach(btn => {
      btn.addEventListener('click', (e) => {
        e.stopPropagation();
        const level = btn.dataset.level || 'h1';
        const size = parseInt(btn.dataset.size, 10) || 28;
        const weight = btn.dataset.weight || 'bold';
        insertTextPreset({
          key: level,
          preview: `Tiêu đề ${level.toUpperCase()}`,
          fontSize: size,
          fontWeight: weight,
          color: '#0f172a',
          width: 340,
          height: size + 16
        }, null, null, appState.activePageId);
        if (headingMenu) headingMenu.style.display = 'none';
      });
    });

    // 4.2. Dropdown Hình dạng (Canva Style)
    const btnShapesDropdown = document.getElementById('btnDropdownShapes');
    const shapesMenu = document.getElementById('canvaShapesMenu');
    if (btnShapesDropdown && shapesMenu) {
      btnShapesDropdown.addEventListener('click', (e) => {
        e.stopPropagation();
        const isHidden = shapesMenu.style.display === 'none';
        shapesMenu.style.display = isHidden ? 'block' : 'none';
      });
    }

    const shapeChoices = document.querySelectorAll('.btn-shape-icon-choice');
    shapeChoices.forEach(btn => {
      btn.addEventListener('click', (e) => {
        e.stopPropagation();
        const shapeKind = btn.dataset.shape || 'rect';
        let shapePreset = {
          shapeType: 'rect',
          width: 140,
          height: 60,
          fill: '#e2e8f0',
          stroke: '#94a3b8',
          strokeWidth: 1,
          borderRadius: 0
        };
        if (shapeKind === 'rounded-rect') {
          shapePreset.borderRadius = 12;
        } else if (shapeKind === 'circle') {
          shapePreset.width = 80;
          shapePreset.height = 80;
          shapePreset.borderRadius = 50;
        } else if (shapeKind === 'triangle') {
          shapePreset.shapeType = 'triangle';
          shapePreset.width = 80;
          shapePreset.height = 80;
        } else if (shapeKind === 'diamond') {
          shapePreset.shapeType = 'diamond';
          shapePreset.width = 80;
          shapePreset.height = 80;
        } else if (shapeKind === 'star') {
          shapePreset.shapeType = 'star';
          shapePreset.width = 60;
          shapePreset.height = 60;
          shapePreset.fill = '#f59e0b';
          shapePreset.stroke = '#d97706';
        }
        insertShapePreset(shapePreset, null, null, appState.activePageId);
        if (shapesMenu) shapesMenu.style.display = 'none';
      });
    });

    // 4.3. Dropdown Đường kẻ (Canva Style)
    const btnLinesDropdown = document.getElementById('btnDropdownLines');
    const linesMenu = document.getElementById('canvaLinesMenu');
    if (btnLinesDropdown && linesMenu) {
      btnLinesDropdown.addEventListener('click', (e) => {
        e.stopPropagation();
        const isHidden = linesMenu.style.display === 'none';
        linesMenu.style.display = isHidden ? 'block' : 'none';
      });
    }

    const lineChoices = document.querySelectorAll('.btn-line-item-choice');
    lineChoices.forEach(btn => {
      btn.addEventListener('click', (e) => {
        e.stopPropagation();
        const lineStyle = btn.dataset.lineStyle || 'solid';
        const width = parseInt(btn.dataset.width, 10) || 2;
        insertShapePreset({
          shapeType: 'line',
          width: 380,
          height: Math.max(width, 2),
          stroke: '#2563eb',
          strokeWidth: width,
          fill: 'transparent',
          lineStyle: lineStyle
        }, null, null, appState.activePageId);
        if (linesMenu) linesMenu.style.display = 'none';
      });
    });

    // 4.4. Đoạn văn & Upload ảnh
    const btnSbInsertP = document.getElementById('btnRibbonInsertParagraph');
    if (btnSbInsertP) {
      btnSbInsertP.addEventListener('click', () => {
        const bodyPreset = textPresets.find(p => p.key === 'body') || textPresets[3];
        insertTextPreset(bodyPreset, null, null, appState.activePageId);
      });
    }

    const btnSbUploadImg = document.getElementById('btnRibbonUploadImage');
    if (btnSbUploadImg) {
      btnSbUploadImg.addEventListener('click', () => {
        const fileInput = document.getElementById('assetImageUploadInput');
        if (fileInput) fileInput.click();
      });
    }

    // 5. Tab Lớp: Chuyển đổi 2 Sub-tabs [Thứ tự Lớp] và [Thuộc tính]
    const btnSubtabLayers = document.getElementById('btnSubtabLayersList');
    const btnSubtabProps = document.getElementById('btnSubtabProps');
    const subpaneLayers = document.getElementById('subpaneLayersList');
    const subpaneProps = document.getElementById('subpaneProps');

    if (btnSubtabLayers && btnSubtabProps && subpaneLayers && subpaneProps) {
      btnSubtabLayers.addEventListener('click', () => {
        btnSubtabLayers.classList.add('active');
        btnSubtabProps.classList.remove('active');
        subpaneLayers.classList.add('active');
        subpaneProps.classList.remove('active');
        renderLayersTree();
      });

      btnSubtabProps.addEventListener('click', () => {
        btnSubtabProps.classList.add('active');
        btnSubtabLayers.classList.remove('active');
        subpaneProps.classList.add('active');
        subpaneLayers.classList.remove('active');
        syncInspectorWithSelectedElement();
      });
    }

    // Tự động đóng các Popover khi nhấp ra ngoài
    document.addEventListener('click', (e) => {
      if (colorPopover && !colorPopover.contains(e.target) && (!btnOpenColorPop || !btnOpenColorPop.contains(e.target)) && (!btnQuickEye || !btnQuickEye.contains(e.target))) {
        colorPopover.style.display = 'none';
      }
      if (headingMenu && !headingMenu.contains(e.target) && (!btnHeadingDropdown || !btnHeadingDropdown.contains(e.target))) {
        headingMenu.style.display = 'none';
      }
      if (shapesMenu && !shapesMenu.contains(e.target) && (!btnShapesDropdown || !btnShapesDropdown.contains(e.target))) {
        shapesMenu.style.display = 'none';
      }
      if (linesMenu && !linesMenu.contains(e.target) && (!btnLinesDropdown || !btnLinesDropdown.contains(e.target))) {
        linesMenu.style.display = 'none';
      }
    });

    // 5. Tab Bố cục & Quản lý Trang
    const btnSbAddPage = document.getElementById('btnSbAddPage');
    if (btnSbAddPage) btnSbAddPage.addEventListener('click', () => addNewBlankPage());

    const btnSbDupPage = document.getElementById('btnSbDuplicatePage');
    if (btnSbDupPage) btnSbDupPage.addEventListener('click', () => duplicatePageAction(appState.activePageId));

    const btnSbDelPage = document.getElementById('btnSbDeletePage');
    if (btnSbDelPage) btnSbDelPage.addEventListener('click', () => deletePageAction(appState.activePageId));

    const btnSbToggleThumb = document.getElementById('btnSbToggleThumbnails');
    if (btnSbToggleThumb) btnSbToggleThumb.addEventListener('click', () => toggleThumbnailsDrawer());

    const btnSbGrid = document.getElementById('btnSbToggleGrid');
    if (btnSbGrid) {
      btnSbGrid.addEventListener('click', () => {
        appState.showGrid = !appState.showGrid;
        btnSbGrid.classList.toggle('active', appState.showGrid);
        document.querySelectorAll('.a4-page-surface').forEach(s => s.classList.toggle('show-grid', appState.showGrid));
      });
    }

    const btnSbTwoPages = document.getElementById('btnSbToggleTwoPages');
    const viewport = document.getElementById('canvasViewport');
    if (btnSbTwoPages && viewport) {
      btnSbTwoPages.addEventListener('click', () => {
        appState.isTwoPageMode = !appState.isTwoPageMode;
        btnSbTwoPages.classList.toggle('active', appState.isTwoPageMode);
        viewport.classList.toggle('two-page-mode', appState.isTwoPageMode);
      });
    }

    // 6. Tab Đổi mẫu CV
    const btnOpenTplModal = document.getElementById('btnOpenFullTemplateModal');
    if (btnOpenTplModal) btnOpenTplModal.addEventListener('click', openChangeTemplateModal);

    // 7. Tab Trợ lý AI
    const btnSbAiRewrite = document.getElementById('btnSbAiRewriteBullet');
    if (btnSbAiRewrite) {
      btnSbAiRewrite.addEventListener('click', () => {
        const btnOpenRewrite = document.getElementById('btnAiRewriteBullet');
        if (btnOpenRewrite && btnOpenRewrite.style.display !== 'none') {
          btnOpenRewrite.click();
        } else {
          const modal = document.getElementById('modalRewriteBulletBeta');
          if (modal) modal.style.display = 'flex';
        }
      });
    }

    const btnSbAiTrans = document.getElementById('btnSbAiTranslate');
    if (btnSbAiTrans) {
      btnSbAiTrans.addEventListener('click', () => {
        const modal = document.getElementById('modalTranslateBeta');
        if (modal) modal.style.display = 'flex';
      });
    }

    // 8. Tab Lớp & Thuộc tính: Nút đưa lên/xuống
    const btnSbUp = document.getElementById('btnSbLayerUp');
    const btnSbDown = document.getElementById('btnSbLayerDown');
    if (btnSbUp) btnSbUp.addEventListener('click', () => { if (appState.selectedElementId) moveLayer(appState.selectedElementId, 'up'); });
    if (btnSbDown) btnSbDown.addEventListener('click', () => { if (appState.selectedElementId) moveLayer(appState.selectedElementId, 'down'); });
  }

  // Render các mẫu thu nhỏ vào Tab Đổi mẫu CV trên Sidebar
  function renderSidebarTemplates() {
    const container = document.getElementById('sbTemplateCardsList');
    if (!container) return;
    const registry = window.BetaTemplatesRegistry;
    if (!registry) return;

    const templates = registry.getAllTemplates();
    const currentKey = appState.metadata.templateKey || 'modern-minimalist';

    container.innerHTML = templates.map(t => {
      const isCurrent = t.key === currentKey;
      return `
        <div class="sb-template-item ${isCurrent ? 'active' : ''}" data-template-key="${t.key}" title="${t.name}">
          <div style="height: 100px; overflow: hidden; background: #f8fafc; display: flex; align-items: center; justify-content: center; padding: 4px;">
            <div style="transform: scale(0.42); transform-origin: center center; pointer-events: none;">
              ${t.thumbnailSvg || ''}
            </div>
          </div>
          <div class="sb-template-name">${t.name}</div>
        </div>
      `;
    }).join('');

    container.querySelectorAll('.sb-template-item').forEach(card => {
      card.addEventListener('click', () => {
        appState.selectedTemplateKey = card.getAttribute('data-template-key');
        openChangeTemplateModal();
      });
    });
  }

  // Render nội dung các tab Blocks, Text, Elements
  function renderRightPanelContent() {
    // 1. Render Blocks Catalog (Tinh gọn chuẩn TopCV: chỉ icon + tiêu đề, không mô tả dài dòng, không nút [+])
    const blocksList = document.getElementById('blocksCatalogList');
    if (blocksList) {
      blocksList.innerHTML = '';
      cvBlockTemplates.forEach(template => {
        const card = document.createElement('div');
        card.className = 'block-card-compact';
        card.draggable = true;
        card.dataset.blockKey = template.key;
        card.title = `Nhấp hoặc kéo thả để thêm mục ${template.name}`;

        card.innerHTML = `
          <div class="block-compact-icon"><i class="fa-solid ${template.icon}"></i></div>
          <div class="block-compact-title">${template.name}</div>
        `;

        // Bắt đầu kéo thả khối
        card.addEventListener('dragstart', (e) => {
          e.dataTransfer.setData('application/json', JSON.stringify({
            kind: 'cv-block',
            templateKey: template.key
          }));
          e.dataTransfer.effectAllowed = 'copy';
        });

        // Nhấp cả card để chèn nhanh
        card.addEventListener('click', () => {
          insertBlockIntoActivePage(template, null, null, appState.activePageId);
        });

        blocksList.appendChild(card);
      });
    }

    // 2. Render Text Presets
    const textList = document.getElementById('textPresetsList');
    if (textList) {
      textList.innerHTML = '';
      textPresets.forEach(preset => {
        const item = document.createElement('div');
        item.className = 'text-preset-item';
        item.draggable = true;
        item.dataset.presetKey = preset.key;

        item.innerHTML = `
          <div class="text-preset-preview" style="font-size: ${Math.min(preset.fontSize, 16)}px; font-weight: ${preset.fontWeight}; color: ${preset.color};">
            ${preset.preview}
          </div>
          <div class="text-preset-info">
            <span class="text-preset-name">${preset.name}</span>
            <button type="button" class="btn-insert-block" title="Chèn văn bản"><i class="fa-solid fa-plus"></i></button>
          </div>
        `;

        item.addEventListener('dragstart', (e) => {
          e.dataTransfer.setData('application/json', JSON.stringify({
            kind: 'preset-text',
            presetKey: preset.key
          }));
          e.dataTransfer.effectAllowed = 'copy';
        });

        item.addEventListener('click', () => {
          insertTextPreset(preset, null, null, appState.activePageId);
        });

        textList.appendChild(item);
      });
    }

    // 3. Render Elements & Icons Catalog
    const elementsList = document.getElementById('elementsCatalogList');
    if (elementsList) {
      elementsList.innerHTML = '';

      // Phần Shape
      const shapeSecTitle = document.createElement('div');
      shapeSecTitle.className = 'elements-section-title';
      shapeSecTitle.textContent = 'Hình khối & Đường kẻ';
      elementsList.appendChild(shapeSecTitle);

      const shapesGrid = document.createElement('div');
      shapesGrid.className = 'elements-grid-shapes';

      elementPresets.shapes.forEach(shapePreset => {
        const card = document.createElement('div');
        card.className = 'element-shape-card';
        card.draggable = true;
        card.innerHTML = `
          <i class="fa-solid ${shapePreset.icon}"></i>
          <span>${shapePreset.name}</span>
        `;

        card.addEventListener('dragstart', (e) => {
          e.dataTransfer.setData('application/json', JSON.stringify({
            kind: 'preset-shape',
            shapeKey: shapePreset.key
          }));
          e.dataTransfer.effectAllowed = 'copy';
        });

        card.addEventListener('click', () => {
          insertShapePreset(shapePreset, null, null, appState.activePageId);
        });

        shapesGrid.appendChild(card);
      });
      elementsList.appendChild(shapesGrid);

      // Phần Icon an toàn
      const iconSecTitle = document.createElement('div');
      iconSecTitle.className = 'elements-section-title mt-3';
      iconSecTitle.textContent = 'Biểu tượng thông dụng';
      elementsList.appendChild(iconSecTitle);

      const iconsGrid = document.createElement('div');
      iconsGrid.className = 'elements-grid-icons';

      elementPresets.safeIcons.forEach(iconPreset => {
        const iconBtn = document.createElement('button');
        iconBtn.type = 'button';
        iconBtn.className = 'element-icon-btn';
        iconBtn.draggable = true;
        iconBtn.title = iconPreset.label;
        iconBtn.innerHTML = `<i class="${iconPreset.iconClass}"></i>`;

        iconBtn.addEventListener('dragstart', (e) => {
          e.dataTransfer.setData('application/json', JSON.stringify({
            kind: 'preset-icon',
            iconClass: iconPreset.iconClass
          }));
          e.dataTransfer.effectAllowed = 'copy';
        });

        iconBtn.addEventListener('click', () => {
          insertIconPreset(iconPreset.iconClass, null, null, appState.activePageId);
        });

        iconsGrid.appendChild(iconBtn);
      });
      elementsList.appendChild(iconsGrid);
    }
  }

  // Xử lý sự kiện thả (Drop) vào trang A4
  function handlePageDrop(e, pageId) {
    setActivePage(pageId);

    let payload = null;
    try {
      const dataStr = e.dataTransfer.getData('application/json');
      if (dataStr) payload = JSON.parse(dataStr);
    } catch (err) {
      return;
    }
    if (!payload || !payload.kind) return;

    if (payload.kind === 'cv-block') {
      const tpl = cvBlockTemplates.find(t => t.key === payload.templateKey);
      if (tpl) insertBlockIntoActivePage(tpl, e.clientX, e.clientY, pageId);
    } else if (payload.kind === 'preset-text') {
      const preset = textPresets.find(p => p.key === payload.presetKey);
      if (preset) insertTextPreset(preset, e.clientX, e.clientY, pageId);
    } else if (payload.kind === 'preset-shape') {
      const shapePreset = elementPresets.shapes.find(s => s.key === payload.shapeKey);
      if (shapePreset) insertShapePreset(shapePreset, e.clientX, e.clientY, pageId);
    } else if (payload.kind === 'preset-icon') {
      insertIconPreset(payload.iconClass, e.clientX, e.clientY, pageId);
    }
  }

  // Chèn khối CV vào trang với Group Bounding Box Clamping
  function insertBlockIntoActivePage(template, mouseX, mouseY, pageId) {
    if (!template || !template.elements || template.elements.length === 0) return;
    const targetPageId = pageId || appState.activePageId;
    if (isPageLocked(targetPageId)) {
      alert('Trang này đang bị khóa. Vui lòng mở khóa trang trước khi chèn nội dung mới!');
      return;
    }
    const page = appState.documentData.pages.find(p => p.id === targetPageId);
    if (!page) return;

    // Tính kích thước bao bọc của cả nhóm khối
    let minX = Infinity, minY = Infinity, maxX = -Infinity, maxY = -Infinity;
    template.elements.forEach(el => {
      minX = Math.min(minX, el.x);
      minY = Math.min(minY, el.y);
      maxX = Math.max(maxX, el.x + el.width);
      maxY = Math.max(maxY, el.y + el.height);
    });
    const groupWidth = maxX - minX;
    const groupHeight = maxY - minY;

    let targetOriginX = 48;
    let targetOriginY = 48;

    const pageCard = document.getElementById(`a4Card_${targetPageId}`);
    const mathCore = window.CanvasMathCore;

    if (mouseX !== null && mouseY !== null && pageCard && mathCore && mathCore.computeGroupDropCoordinates) {
      const pageRect = pageCard.getBoundingClientRect();
      const coords = mathCore.computeGroupDropCoordinates(
        mouseX, mouseY, pageRect, appState.zoom,
        groupWidth, groupHeight, 794, 1123, 20
      );
      targetOriginX = coords.x;
      targetOriginY = coords.y;
    } else {
      // Nếu chèn bằng nút bấm: đặt ở vị trí hợp lý dưới phần tử cuối cùng
      if (page.elements.length > 0) {
        const lowestEl = page.elements.reduce((max, el) => (el.y + el.height > max.y + max.height ? el : max), page.elements[0]);
        targetOriginY = Math.min(lowestEl.y + lowestEl.height + 24, 1123 - groupHeight - 30);
      }
    }

    // Tìm max zIndex hiện tại
    const maxZ = page.elements.reduce((max, el) => Math.max(max, el.zIndex || 1), 1);

    // Sinh các phần tử mới với ID duy nhất và giữ nguyên layout nhóm
    let newElements = [];
    if (mathCore && mathCore.generateBlockElements) {
      newElements = mathCore.generateBlockElements(template.elements, targetOriginX, targetOriginY, maxZ + 1);
    } else {
      // Fallback
      const timePrefix = Date.now().toString(36);
      newElements = template.elements.map((tplEl, idx) => ({
        ...tplEl,
        id: `el_blk_${timePrefix}_${idx}`,
        x: targetOriginX + (tplEl.x - minX),
        y: targetOriginY + (tplEl.y - minY),
        zIndex: maxZ + 1 + idx,
        isLocked: false,
        rotation: 0
      }));
    }

    // Đẩy DUY NHẤT 1 snapshot Undo trước khi chèn cả nhóm
    pushUndoSnapshot();

    // Thêm các phần tử vào trang
    page.elements.push(...newElements);

    // Render lại trang và chọn phần tử đầu tiên
    renderA4Pages();
    if (newElements.length > 0) {
      selectElement(newElements[0].id, targetPageId);
    }

    renderLayersTree();
    window.cycleMockSaveState('dirty');
  }

  // Chèn một preset văn bản
  function insertTextPreset(preset, mouseX, mouseY, pageId) {
    const targetPageId = pageId || appState.activePageId;
    if (isPageLocked(targetPageId)) {
      alert('Trang này đang bị khóa. Vui lòng mở khóa trang trước khi chèn nội dung mới!');
      return;
    }
    const page = appState.documentData.pages.find(p => p.id === targetPageId);
    if (!page) return;

    // Tính toán độ lệch so le khi chèn bằng nút bấm liên tiếp
    const staggerOffset = (mouseX === null && mouseY === null) ? ((appState.insertStaggerCount++ % 5) * 20) : 0;
    let posX = 48 + staggerOffset, posY = 100 + staggerOffset;
    const pageCard = document.getElementById(`a4Card_${targetPageId}`);
    if (mouseX !== null && mouseY !== null && pageCard) {
      const rect = pageCard.getBoundingClientRect();
      const mathCore = window.CanvasMathCore;
      if (mathCore && mathCore.computeGroupDropCoordinates) {
        const coords = mathCore.computeGroupDropCoordinates(mouseX, mouseY, rect, appState.zoom, preset.width, preset.height, 794, 1123, 20);
        posX = coords.x;
        posY = coords.y;
      }
    }

    const maxZ = page.elements.reduce((max, el) => Math.max(max, el.zIndex || 1), 1);
    const newEl = {
      id: `el_txt_${Date.now().toString(36)}_${Math.random().toString(36).substring(2, 6)}`,
      type: 'text',
      x: posX,
      y: posY,
      width: preset.width,
      height: preset.height,
      text: preset.preview,
      fontSize: preset.fontSize,
      fontWeight: preset.fontWeight,
      fontFamily: 'Inter, sans-serif',
      color: preset.color,
      zIndex: maxZ + 1,
      isLocked: false,
      rotation: 0
    };

    pushUndoSnapshot();
    page.elements.push(newEl);
    renderA4Pages();
    selectElement(newEl.id, targetPageId);
    renderLayersTree();
    window.cycleMockSaveState('dirty');
  }

  // Chèn một hình khối mẫu
  function insertShapePreset(shapePreset, mouseX, mouseY, pageId) {
    const targetPageId = pageId || appState.activePageId;
    if (isPageLocked(targetPageId)) {
      alert('Trang này đang bị khóa. Vui lòng mở khóa trang trước khi chèn nội dung mới!');
      return;
    }
    const page = appState.documentData.pages.find(p => p.id === targetPageId);
    if (!page) return;

    // Tính toán độ lệch so le khi chèn bằng nút bấm liên tiếp
    const staggerOffset = (mouseX === null && mouseY === null) ? ((appState.insertStaggerCount++ % 5) * 20) : 0;
    let posX = 48 + staggerOffset, posY = 120 + staggerOffset;
    const pageCard = document.getElementById(`a4Card_${targetPageId}`);
    if (mouseX !== null && mouseY !== null && pageCard) {
      const rect = pageCard.getBoundingClientRect();
      const mathCore = window.CanvasMathCore;
      if (mathCore && mathCore.computeGroupDropCoordinates) {
        const coords = mathCore.computeGroupDropCoordinates(mouseX, mouseY, rect, appState.zoom, shapePreset.width, shapePreset.height, 794, 1123, 20);
        posX = coords.x;
        posY = coords.y;
      }
    }

    const maxZ = page.elements.reduce((max, el) => Math.max(max, el.zIndex || 1), 1);
    const newEl = {
      id: `el_shp_${Date.now().toString(36)}_${Math.random().toString(36).substring(2, 6)}`,
      type: 'shape',
      shapeType: shapePreset.shapeType,
      x: posX,
      y: posY,
      width: shapePreset.width,
      height: shapePreset.height,
      fill: shapePreset.fill || 'transparent',
      stroke: shapePreset.stroke || '#000000',
      strokeWidth: shapePreset.strokeWidth || 1,
      borderRadius: shapePreset.borderRadius || 0,
      zIndex: maxZ + 1,
      isLocked: false,
      rotation: 0
    };

    pushUndoSnapshot();
    page.elements.push(newEl);
    renderA4Pages();
    selectElement(newEl.id, targetPageId);
    renderLayersTree();
    window.cycleMockSaveState('dirty');
  }

  // Chèn biểu tượng icon an toàn
  function insertIconPreset(iconClass, mouseX, mouseY, pageId) {
    const targetPageId = pageId || appState.activePageId;
    if (isPageLocked(targetPageId)) {
      alert('Trang này đang bị khóa. Vui lòng mở khóa trang trước khi chèn nội dung mới!');
      return;
    }
    const page = appState.documentData.pages.find(p => p.id === targetPageId);
    if (!page) return;

    const mathCore = window.CanvasMathCore;
    const safeClass = (mathCore && mathCore.validateIconClass)
      ? mathCore.validateIconClass(iconClass)
      : 'fa-solid fa-star';

    const staggerOffset = (mouseX === null && mouseY === null) ? ((appState.insertStaggerCount++ % 5) * 20) : 0;
    let posX = 60 + staggerOffset, posY = 140 + staggerOffset;
    const pageCard = document.getElementById(`a4Card_${targetPageId}`);
    if (mouseX !== null && mouseY !== null && pageCard && mathCore && mathCore.computeGroupDropCoordinates) {
      const rect = pageCard.getBoundingClientRect();
      const coords = mathCore.computeGroupDropCoordinates(mouseX, mouseY, rect, appState.zoom, 40, 40, 794, 1123, 20);
      posX = coords.x;
      posY = coords.y;
    }

    const maxZ = page.elements.reduce((max, el) => Math.max(max, el.zIndex || 1), 1);
    const newEl = {
      id: `el_icn_${Date.now().toString(36)}_${Math.random().toString(36).substring(2, 6)}`,
      type: 'icon',
      iconClass: safeClass,
      x: posX,
      y: posY,
      width: 36,
      height: 36,
      color: '#2563eb',
      fontSize: 24,
      zIndex: maxZ + 1,
      isLocked: false,
      rotation: 0
    };

    pushUndoSnapshot();
    page.elements.push(newEl);
    renderA4Pages();
    selectElement(newEl.id, targetPageId);
    renderLayersTree();
    window.cycleMockSaveState('dirty');
  }

  // ========================================================
  // 15.4. QUẢN LÝ CÂY LỚP (LAYERS TREE MANAGEMENT)
  // Hiển thị thứ tự zIndex giảm dần, hỗ trợ Kéo đổi lớp, Ẩn/Hiện, Khóa/Mở, Xóa
  // ========================================================
  function renderLayersTree() {
    const list = document.getElementById('layersTreeList');
    if (!list || !appState.documentData) return;

    list.innerHTML = '';
    const page = appState.documentData.pages.find(p => p.id === appState.activePageId);
    if (!page || !page.elements || page.elements.length === 0) {
      list.innerHTML = '<div class="text-center py-4 text-muted" style="font-size: 12px;">Trang chưa có phần tử nào</div>';
      return;
    }

    // Sắp xếp các phần tử theo zIndex giảm dần (Lớp cao nhất hiển thị trên cùng cây)
    const sorted = [...page.elements].sort((a, b) => (b.zIndex || 1) - (a.zIndex || 1));

    sorted.forEach((el, index) => {
      const row = document.createElement('div');
      row.className = 'layer-item-row';
      row.id = `layerItem_${el.id}`;
      row.dataset.elementId = el.id;
      row.draggable = true;

      if (el.id === appState.selectedElementId) {
        row.classList.add('active');
      }

      // Icon nhận diện loại đối tượng
      let typeIcon = 'fa-shapes';
      let titleText = 'Hình khối';
      if (el.type === 'text') {
        typeIcon = 'fa-font';
        titleText = el.text ? el.text.trim().substring(0, 24) : 'Văn bản';
      } else if (el.type === 'icon') {
        const mathCore = window.CanvasMathCore;
        typeIcon = (mathCore && mathCore.validateIconClass)
          ? mathCore.validateIconClass(el.iconClass, 'fa-solid fa-star')
          : 'fa-solid fa-star';
        titleText = 'Biểu tượng';
      } else if (el.type === 'shape') {
        if (el.shapeType === 'line') {
          typeIcon = 'fa-grip-lines';
          titleText = 'Đường phân cách';
        } else if (el.borderRadius > 20) {
          typeIcon = 'fa-circle';
          titleText = 'Hình tròn / Avatar';
        } else {
          typeIcon = 'fa-square';
          titleText = 'Khung chữ nhật';
        }
      }

      // Xây dựng DOM node an toàn 100% bằng DOM API, gán textContent (Triệt tiêu lỗ hổng DOM XSS)
      const dragHandle = document.createElement('div');
      dragHandle.className = 'layer-item-drag-handle';
      dragHandle.title = 'Kéo để đổi thứ tự lớp';
      const gripIcon = document.createElement('i');
      gripIcon.className = 'fa-solid fa-grip-vertical';
      dragHandle.appendChild(gripIcon);
      row.appendChild(dragHandle);

      const iconWrap = document.createElement('div');
      iconWrap.className = 'layer-item-icon';
      const itemIcon = document.createElement('i');
      itemIcon.className = (typeIcon.startsWith('fa-') && !typeIcon.startsWith('fa-solid') && !typeIcon.startsWith('fa-brands') && !typeIcon.startsWith('fa-regular'))
        ? `fa-solid ${typeIcon}`
        : typeIcon;
      iconWrap.appendChild(itemIcon);
      row.appendChild(iconWrap);

      // Gán nhãn phần tử thông qua textContent - Tuyệt đối không nội suy HTML
      const labelDiv = document.createElement('div');
      labelDiv.className = 'layer-item-label';
      labelDiv.textContent = titleText;
      labelDiv.title = titleText;
      row.appendChild(labelDiv);

      const actionsDiv = document.createElement('div');
      actionsDiv.className = 'layer-item-actions';

      const eyeBtn = document.createElement('button');
      eyeBtn.type = 'button';
      eyeBtn.className = 'btn-layer-action btn-layer-eye';
      eyeBtn.title = el.isHidden ? 'Hiện phần tử' : 'Ẩn phần tử';
      const eyeIcon = document.createElement('i');
      eyeIcon.className = `fa-solid ${el.isHidden ? 'fa-eye-slash' : 'fa-eye'}`;
      eyeBtn.appendChild(eyeIcon);
      actionsDiv.appendChild(eyeBtn);

      const lockBtn = document.createElement('button');
      lockBtn.type = 'button';
      lockBtn.className = 'btn-layer-action btn-layer-lock';
      lockBtn.title = el.isLocked ? 'Mở khóa' : 'Khóa phần tử';
      const lockIcon = document.createElement('i');
      lockIcon.className = `fa-solid ${el.isLocked ? 'fa-lock' : 'fa-lock-open'}`;
      lockBtn.appendChild(lockIcon);
      actionsDiv.appendChild(lockBtn);

      const delBtn = document.createElement('button');
      delBtn.type = 'button';
      delBtn.className = 'btn-layer-action btn-layer-del';
      delBtn.title = 'Xóa phần tử';
      const delIcon = document.createElement('i');
      delIcon.className = 'fa-solid fa-trash-can';
      delBtn.appendChild(delIcon);
      actionsDiv.appendChild(delBtn);

      row.appendChild(actionsDiv);

      // Chọn phần tử khi click vào hàng lớp
      row.addEventListener('click', (e) => {
        if (e.target.closest('.btn-layer-action')) return;
        selectElement(el.id, page.id);
      });

      // 1. Nút Ẩn / Hiện (Toggle Visibility)
      eyeBtn.disabled = !!page.isLocked;
      eyeBtn.addEventListener('click', (e) => {
        if (page.isLocked) return;
        e.stopPropagation();
        pushUndoSnapshot();
        el.isHidden = !el.isHidden;
        const node = document.getElementById(`node_${el.id}`);
        if (node) {
          // Khôi phục kiểu hiển thị theo đúng loại phần tử: icon khôi phục flex để giữ căn giữa
          node.style.display = el.isHidden ? 'none' : (el.type === 'icon' ? 'flex' : '');
        }
        if (el.isHidden && appState.selectedElementId === el.id) {
          clearSelection();
        }
        renderLayersTree();
        window.cycleMockSaveState('dirty');
      });

      // 2. Nút Khóa / Mở khóa (Toggle Lock)
      lockBtn.disabled = !!page.isLocked;
      lockBtn.addEventListener('click', (e) => {
        if (page.isLocked) return;
        e.stopPropagation();
        pushUndoSnapshot();
        el.isLocked = !el.isLocked;
        const node = document.getElementById(`node_${el.id}`);
        if (node) {
          node.classList.toggle('is-locked', el.isLocked);
        }
        refreshBoundingBox();
        renderLayersTree();
        window.cycleMockSaveState('dirty');
      });

      // 3. Nút Xóa (Delete Layer)
      delBtn.disabled = !!page.isLocked;
      delBtn.addEventListener('click', (e) => {
        if (page.isLocked) return;
        e.stopPropagation();
        pushUndoSnapshot();
        page.elements = page.elements.filter(item => item.id !== el.id);
        const node = document.getElementById(`node_${el.id}`);
        if (node) node.remove();
        if (appState.selectedElementId === el.id) {
          clearSelection();
        }
        renderLayersTree();
        window.cycleMockSaveState('dirty');
      });

      // 4. Kéo thả đổi thứ tự lớp trong danh sách (Drag and Drop Layer Reordering)
      row.addEventListener('dragstart', (e) => {
        e.dataTransfer.setData('text/plain', el.id);
        e.dataTransfer.effectAllowed = 'move';
        row.classList.add('dragging');
      });

      row.addEventListener('dragend', () => {
        row.classList.remove('dragging');
        document.querySelectorAll('.layer-item-row').forEach(r => r.classList.remove('drag-over'));
      });

      row.addEventListener('dragover', (e) => {
        e.preventDefault();
        e.dataTransfer.dropEffect = 'move';
        row.classList.add('drag-over');
      });

      row.addEventListener('dragleave', () => {
        row.classList.remove('drag-over');
      });

      row.addEventListener('drop', (e) => {
        e.preventDefault();
        row.classList.remove('drag-over');
        const draggedId = e.dataTransfer.getData('text/plain');
        if (!draggedId || draggedId === el.id) return;

        // Hoán đổi hoặc sắp xếp lại danh sách
        pushUndoSnapshot();
        const draggedIdx = page.elements.findIndex(item => item.id === draggedId);
        const targetIdx = page.elements.findIndex(item => item.id === el.id);
        if (draggedIdx >= 0 && targetIdx >= 0) {
          const [draggedItem] = page.elements.splice(draggedIdx, 1);
          page.elements.splice(targetIdx, 0, draggedItem);

          // Chuẩn hóa lại zIndex liên tục 1 đến N
          page.elements.forEach((item, idx) => {
            item.zIndex = idx + 1;
            const itemNode = document.getElementById(`node_${item.id}`);
            if (itemNode) itemNode.style.zIndex = item.zIndex;
          });

          renderA4Pages();
          renderLayersTree();
          syncInspectorWithSelectedElement();
          window.cycleMockSaveState('dirty');
        }
      });

      list.appendChild(row);
    });
  }

  // Đổi thứ tự lớp 1 nấc (Lên / Xuống)
  function moveLayer(elementId, direction) {
    const page = appState.documentData.pages.find(p => p.id === appState.activePageId);
    if (!page || !elementId) return;

    pushUndoSnapshot();
    const mathCore = window.CanvasMathCore;
    if (mathCore && mathCore.reorderLayers) {
      page.elements = mathCore.reorderLayers(page.elements, elementId, direction);
      page.elements.forEach(el => {
        const node = document.getElementById(`node_${el.id}`);
        if (node) node.style.zIndex = el.zIndex;
      });
    }

    renderA4Pages();
    renderLayersTree();
    syncInspectorWithSelectedElement();
    window.cycleMockSaveState('dirty');
  }

  // Làm nổi bật hàng trong cây layers khi chọn phần tử trên canvas
  function highlightLayerItem(elementId) {
    document.querySelectorAll('.layer-item-row').forEach(row => {
      if (elementId && row.dataset.elementId === elementId) {
        row.classList.add('active');
        row.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
      } else {
        row.classList.remove('active');
      }
    });
  }

  // ========================================================
  // 15.5. BỘ ĐIỀU KHIỂN THUỘC TÍNH (PROPERTIES INSPECTOR)
  // Hai chiều (2-way data binding): X, Y, W, H, Rotation, zIndex, Opacity, Bo góc, Viền
  // Batching: Sự kiện 'input' cập nhật live, 'change'/'blur' mới đẩy Undo snapshot
  // ========================================================
  function syncInspectorWithSelectedElement() {
    const emptyState = document.getElementById('inspectorEmptyState');
    const content = document.getElementById('inspectorContent');
    if (!emptyState || !content) return;

    const el = getSelectedElement();
    if (!el) {
      emptyState.style.display = 'block';
      content.style.display = 'none';
      return;
    }

    emptyState.style.display = 'none';
    content.style.display = 'block';

    const inputX = document.getElementById('propInputX');
    const inputY = document.getElementById('propInputY');
    const inputW = document.getElementById('propInputW');
    const inputH = document.getElementById('propInputH');
    const inputRot = document.getElementById('propInputRotation');
    const inputZ = document.getElementById('propInputZIndex');
    const sliderOp = document.getElementById('propSliderOpacity');
    const textOp = document.getElementById('propTextOpacity');

    if (inputX) inputX.value = Math.round(el.x);
    if (inputY) inputY.value = Math.round(el.y);
    if (inputW) inputW.value = Math.round(el.width);
    if (inputH) inputH.value = Math.round(el.height);
    if (inputRot) inputRot.value = Math.round(el.rotation || 0);
    if (inputZ) inputZ.value = el.zIndex || 1;

    const currentOp = (el.opacity !== undefined && el.opacity !== null) ? el.opacity : 100;
    if (sliderOp) sliderOp.value = currentOp;
    if (textOp) textOp.textContent = `${currentOp}%`;

    // Khóa các trường nhập liệu nếu phần tử hoặc trang bị khóa
    const isLocked = el.isLocked || isPageLocked(appState.selectedPageId);
    [inputX, inputY, inputW, inputH, inputRot, inputZ, sliderOp].forEach(inp => {
      if (inp) inp.disabled = isLocked;
    });

    // Phần định dạng hình khối
    const shapeSection = document.getElementById('inspectorShapeStyles');
    if (shapeSection) {
      if (el.type === 'shape' && el.shapeType === 'rectangle') {
        shapeSection.style.display = 'block';
        const inputRad = document.getElementById('propInputRadius');
        const inputStroke = document.getElementById('propInputStrokeWidth');
        if (inputRad) {
          inputRad.value = el.borderRadius || 0;
          inputRad.disabled = isLocked;
        }
        if (inputStroke) {
          inputStroke.value = el.strokeWidth || 1;
          inputStroke.disabled = isLocked;
        }
      } else {
        shapeSection.style.display = 'none';
      }
    }
  }

  // Gắn sự kiện 2-way binding cho Inspector (Tuân thủ Batching Undo)
  function bindInspectorEvents() {
    let beforeEditSnapshot = null;

    function startPropertyEdit() {
      if (!beforeEditSnapshot) {
        beforeEditSnapshot = takeSnapshot();
      }
    }

    function commitPropertyEdit() {
      if (beforeEditSnapshot) {
        pushUndoSnapshot(beforeEditSnapshot);
        beforeEditSnapshot = null;
        window.cycleMockSaveState('dirty');
      }
    }

    // Helper gắn live preview cho input số
    function attachField(id, onInput, onChange) {
      const field = document.getElementById(id);
      if (!field) return;

      field.addEventListener('focus', startPropertyEdit);
      field.addEventListener('input', (e) => {
        const el = getSelectedElement();
        if (!el || el.isLocked || isPageLocked(appState.selectedPageId)) return;
        onInput(el, parseFloat(e.target.value) || 0);
        refreshBoundingBox();
      });
      field.addEventListener('change', (e) => {
        const el = getSelectedElement();
        if (!el || el.isLocked || isPageLocked(appState.selectedPageId)) return;
        if (onChange) onChange(el, parseFloat(e.target.value) || 0);
        commitPropertyEdit();
        renderA4Pages();
        refreshBoundingBox();
      });
      field.addEventListener('blur', commitPropertyEdit);
    }

    // Tọa độ X
    attachField('propInputX', (el, val) => {
      el.x = val;
      const node = document.getElementById(`node_${el.id}`);
      if (node) node.style.left = `${val}px`;
    });

    // Tọa độ Y
    attachField('propInputY', (el, val) => {
      el.y = val;
      const node = document.getElementById(`node_${el.id}`);
      if (node) node.style.top = `${val}px`;
    });

    // Chiều rộng W
    attachField('propInputW', (el, val) => {
      el.width = Math.max(10, val);
      const node = document.getElementById(`node_${el.id}`);
      if (node) node.style.width = `${el.width}px`;
    });

    // Chiều cao H
    attachField('propInputH', (el, val) => {
      el.height = Math.max(10, val);
      const node = document.getElementById(`node_${el.id}`);
      if (node) node.style.height = `${el.height}px`;
    });

    // Góc xoay Rotation
    attachField('propInputRotation', (el, val) => {
      el.rotation = ((val % 360) + 360) % 360;
      const node = document.getElementById(`node_${el.id}`);
      if (node) node.style.transform = `rotate(${el.rotation}deg)`;
    });

    // Thứ tự lớp zIndex
    attachField('propInputZIndex', (el, val) => {
      el.zIndex = Math.max(1, Math.round(val));
      const node = document.getElementById(`node_${el.id}`);
      if (node) node.style.zIndex = el.zIndex;
    }, () => {
      renderLayersTree();
    });

    // Bo góc
    attachField('propInputRadius', (el, val) => {
      if (el.type === 'shape') {
        el.borderRadius = Math.max(0, val);
        const node = document.getElementById(`node_${el.id}`);
        if (node) node.style.borderRadius = `${el.borderRadius}px`;
      }
    });

    // Độ dày viền
    attachField('propInputStrokeWidth', (el, val) => {
      if (el.type === 'shape') {
        el.strokeWidth = Math.max(0, val);
        const node = document.getElementById(`node_${el.id}`);
        if (node) node.style.borderWidth = `${el.strokeWidth}px`;
      }
    });

    // Độ trong suốt Opacity
    const sliderOp = document.getElementById('propSliderOpacity');
    const textOp = document.getElementById('propTextOpacity');
    if (sliderOp) {
      sliderOp.addEventListener('mousedown', startPropertyEdit);
      sliderOp.addEventListener('input', (e) => {
        const val = parseInt(e.target.value, 10);
        if (textOp) textOp.textContent = `${val}%`;
        const el = getSelectedElement();
        if (el && !el.isLocked && !isPageLocked(appState.selectedPageId)) {
          el.opacity = val;
          const node = document.getElementById(`node_${el.id}`);
          if (node) node.style.opacity = (val / 100).toString();
        }
      });
      sliderOp.addEventListener('change', commitPropertyEdit);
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
