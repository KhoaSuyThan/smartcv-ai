/**
 * SmartCV Canvas Studio - Module: studio-ui-panels.js
 * Chức năng: Điều khiển Sidebar Trái, Top Toolbar, Bảng màu 2D, Đổi mẫu, Lớp & Thuộc tính
 */
(function (Studio) {
  'use strict';
  const { appState, cvBlockTemplates, textPresets, elementPresets } = Studio;
  const takeSnapshot = (...args) => Studio.takeSnapshot(...args);
  const pushUndoSnapshot = (...args) => Studio.pushUndoSnapshot(...args);
  const performUndo = (...args) => Studio.performUndo(...args);
  const performRedo = (...args) => Studio.performRedo(...args);
  const isPageLocked = (...args) => Studio.isPageLocked(...args);
  const getSelectedElement = (...args) => Studio.getSelectedElement(...args);
  const updatePageCounter = (...args) => Studio.updatePageCounter(...args);
  const setActivePage = (...args) => Studio.setActivePage(...args);
  const setSaveStatus = (...args) => Studio.setSaveStatus(...args);
  const saveDocumentToServer = (...args) => Studio.saveDocumentToServer(...args);
  const toggleThumbnailsDrawer = (...args) => Studio.toggleThumbnailsDrawer(...args);
  const renderA4Pages = (...args) => Studio.renderA4Pages(...args);
  const selectElement = (...args) => Studio.selectElement(...args);
  const clearSelection = (...args) => Studio.clearSelection(...args);
  const refreshBoundingBox = (...args) => Studio.refreshBoundingBox(...args);
  const addNewBlankPage = (...args) => Studio.addNewBlankPage(...args);
  const duplicatePageAction = (...args) => Studio.duplicatePageAction(...args);
  const deletePageAction = (...args) => Studio.deletePageAction(...args);
  const deleteSelectedElement = (...args) => Studio.deleteSelectedElement(...args);
  const insertBlockIntoActivePage = (...args) => Studio.insertBlockIntoActivePage(...args);
  const insertTextPreset = (...args) => Studio.insertTextPreset(...args);
  const insertShapePreset = (...args) => Studio.insertShapePreset(...args);
  const insertIconPreset = (...args) => Studio.insertIconPreset(...args);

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
    const registry = window.CanvasTemplatesRegistry;
    if (!registry) {
      grid.innerHTML = '<div style="color:#ef4444;grid-column:1/-1;">Chưa tải CanvasTemplatesRegistry module.</div>';
      return;
    }

    const currentKey = appState.metadata.templateKey || 'modern-minimalist';
    appState.selectedTemplateKey = appState.selectedTemplateKey || currentKey;

    const templates = registry.getAllTemplates();
    grid.innerHTML = templates.map(t => {
      const isSelected = t.key === appState.selectedTemplateKey;
      const isCurrent = t.key === currentKey;
      return `
        <div class="template-card-item" data-template-key="${t.key}" style="background:#0f172a;border:2px solid ${isSelected ? '#3b82f6' : '#334155'};border-radius:10px;padding:10px;cursor:pointer;display:flex;flex-direction:column;align-items:center;transition:all 0.2s ease;">
          <div style="width:100%;margin-bottom:10px;">
            <div class="sb-template-a4-frame" data-a4-preview-key="${t.key}"></div>
          </div>
          <div style="font-weight:600;font-size:13.5px;color:#f8fafc;margin-bottom:4px;text-align:center;">
            ${t.name}
            ${isCurrent ? '<span style="font-size:10px;background:#1e3a8a;color:#93c5fd;padding:2px 6px;border-radius:4px;margin-left:4px;">Hiện tại</span>' : ''}
          </div>
          <div style="font-size:11px;color:#94a3b8;text-align:center;line-height:1.4;display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical;overflow:hidden;">
            ${t.description}
          </div>
        </div>
      `;
    }).join('');

    // Dựng Live Mini A4 thật chuẩn tỷ lệ 210:297 cho toàn bộ mẫu trong modal
    if (window.CanvasMiniPreview && typeof window.CanvasMiniPreview.renderAll === 'function') {
      requestAnimationFrame(() => window.CanvasMiniPreview.renderAll(templates, grid));
    }

    // Bắt sự kiện chọn card
    grid.querySelectorAll('.template-card-item').forEach(card => {
      card.addEventListener('click', () => {
        appState.selectedTemplateKey = card.getAttribute('data-template-key');
        renderTemplateCards();
      });
    });
  }

  function applySelectedTemplate() {
    const registry = window.CanvasTemplatesRegistry;
    if (!registry) return;

    const targetKey = appState.selectedTemplateKey || 'modern-minimalist';
    const targetTpl = registry.getTemplate(targetKey);
    if (!targetTpl) return;

    const applyModeInput = document.querySelector('input[name="tplApplyMode"]:checked');
    const applyMode = applyModeInput ? applyModeInput.value : 'keep-content';

    // 1. Chụp Full State Snapshot trước khi đổi mẫu
    pushUndoSnapshot();

    // 2. Xử lý dữ liệu 3 trạng thái: Nạp SampleData chuyên ngành của mẫu nếu chọn 'sample-content'
    if (applyMode === 'sample-content') {
      if (targetTpl.sampleData && targetTpl.sampleData.general) {
        appState.generalData = JSON.parse(JSON.stringify(targetTpl.sampleData.general));
        appState.sectionsData = window.CanvasDataAdapter?.normalizeSectionsInput
          ? window.CanvasDataAdapter.normalizeSectionsInput(targetTpl.sampleData.sections)
          : [];
      } else {
        appState.generalData = {
          fullName: 'NGUYỄN VĂN AN',
          jobTitle: 'Kỹ sư Phần mềm Cao cấp / Senior Software Engineer',
          email: 'nguyenvanan.dev@email.com',
          phone: '0901 234 567',
          address: 'Hà Nội, Việt Nam',
          summary: 'Kỹ sư phần mềm với hơn 5 năm kinh nghiệm phát triển hệ thống web quy mô lớn, thành thạo C#/.NET Core, Vue 3 và kiến trúc Microservices.'
        };
      }
    }
    // Chế độ 'keep-content' mặc định: Giữ nguyên 100% appState.generalData và appState.sectionsData

    // 3. Sinh layout mới từ JSON Blueprint + Theme của mẫu
    const layout = targetTpl.generateLayout(appState.generalData, appState.sectionsData, 3);
    appState.theme = layout.theme || (targetTpl.theme ? JSON.parse(JSON.stringify(targetTpl.theme)) : appState.theme);

    const runtimeFromTpl = (window.CanvasDataAdapter && window.CanvasDataAdapter.toRuntimeState)
      ? window.CanvasDataAdapter.toRuntimeState({
          general: appState.generalData,
          sections: appState.sectionsData,
          metadata: appState.metadata,
          theme: appState.theme,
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

    // 5. Render lại, chạy Auto-Reflow và đồng bộ giao diện
    closeChangeTemplateModal();
    renderA4Pages();
    if (typeof Studio.measureAndReflowAllPages === 'function') {
      Studio.measureAndReflowAllPages();
    }
    renderSidebarTemplates();
    syncDataModeSwitchUi();
    setActivePage(appState.documentData.pages[0]?.id || 'page-1');
    updatePageCounter();
    window.cycleMockSaveState('dirty');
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

    // Đánh dấu CV đã xuất PDF (IsDraft = false) để chốt lưu vĩnh viễn trên Server
    let hasLoggedExportInSession = false;
    async function markCanvasAsExported() {
      if (!appState.documentId) return;
      if (appState.saveStatus === 'dirty' && typeof saveDocumentToServer === 'function') {
        await saveDocumentToServer(false);
      }
      if (hasLoggedExportInSession) return;
      hasLoggedExportInSession = true;
      try {
        await fetch(`/Resume/LogExport?resumeId=${encodeURIComponent(appState.documentId)}`, {
          method: 'POST',
          credentials: 'same-origin'
        });
      } catch (err) {
        hasLoggedExportInSession = false;
      }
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

      // 6. Chốt lưu vĩnh viễn CV đã mở hộp thoại xuất PDF (IsDraft = false)
      markCanvasAsExported();
    });

    const printBtn = document.getElementById('btnPrintDoc');
    if (printBtn) {
      printBtn.addEventListener('click', async () => {
        await markCanvasAsExported();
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

    // 6. Xóa đối tượng & Nhóm / Bỏ nhóm (Loose Grouping Phase 2)
    const btnDelete = document.getElementById('btnDeleteElement');
    if (btnDelete) {
      btnDelete.addEventListener('click', () => {
        deleteSelectedElement();
      });
    }

    const btnGroup = document.getElementById('btnGroupElements');
    if (btnGroup) {
      btnGroup.addEventListener('click', () => {
        if (typeof Studio.groupSelectedElements === 'function') {
          Studio.groupSelectedElements();
        }
      });
    }

    const btnUngroup = document.getElementById('btnUngroupElements');
    if (btnUngroup) {
      btnUngroup.addEventListener('click', () => {
        if (typeof Studio.ungroupSelectedElements === 'function') {
          Studio.ungroupSelectedElements();
        }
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

    if (['fontFamily', 'fontSize', 'fontWeight', 'lineHeight', 'letterSpacing'].includes(property) &&
        el.type === 'text' && typeof Studio.measureAndReflow === 'function') {
      Studio.measureAndReflow(appState.selectedPageId || appState.activePageId, el.id);
    }

    pushUndoSnapshot(beforeSnap);
    window.cycleMockSaveState('dirty');
    syncRibbonWithSelectedElement();
  }

  // Đồng bộ trạng thái của Ribbon Toolbar theo phần tử đang chọn
  function syncRibbonWithSelectedElement() {
    if (typeof Studio.updateGroupToolbarButtons === 'function') {
      Studio.updateGroupToolbarButtons();
    }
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
        const modal = document.getElementById('modalTranslateStudio');
        if (modal) modal.style.display = 'flex';
      });
    }

    // 3.2. Phông chữ sidebar & toolbar đồng bộ (Nếu chưa chọn phần tử thì đổi Font toàn cục qua Theme Tokens)
    const fontSidebar = document.getElementById('selectFontFamilySidebar');
    const fontToolbar = document.getElementById('selectFontFamily');
    function handleFontSelectionChange(newFont) {
      const selected = getSelectedElement();
      if (selected) {
        applyFormattingToSelected('fontFamily', newFont);
      } else if (window.CanvasTemplatesRegistry?.applyDocumentTheme && appState.documentData) {
        const beforeSnap = takeSnapshot();
        appState.theme = window.CanvasTemplatesRegistry.applyDocumentTheme(
          appState.documentData,
          appState.theme,
          { headingFont: newFont, bodyFont: newFont }
        );
        renderA4Pages();
        if (typeof Studio.measureAndReflowAllPages === 'function') {
          Studio.measureAndReflowAllPages();
        }
        pushUndoSnapshot(beforeSnap);
        setSaveStatus('dirty');
      }
      if (fontSidebar) fontSidebar.value = newFont;
      if (fontToolbar) fontToolbar.value = newFont;
    }
    if (fontSidebar) {
      fontSidebar.addEventListener('change', (e) => handleFontSelectionChange(e.target.value));
    }
    if (fontToolbar) {
      fontToolbar.addEventListener('change', (e) => handleFontSelectionChange(e.target.value));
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
      } else if (window.CanvasTemplatesRegistry?.applyDocumentTheme && appState.documentData) {
        // Khi không chọn phần tử riêng lẻ: Đổi màu chủ đề toàn CV 1-click ($theme.primaryColor + accentBgColor)
        const beforeSnap = takeSnapshot();
        appState.theme = window.CanvasTemplatesRegistry.applyDocumentTheme(
          appState.documentData,
          appState.theme,
          { primaryColor: cleanHex }
        );
        renderA4Pages();
        pushUndoSnapshot(beforeSnap);
        setSaveStatus('dirty');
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
          if (appState.theme) appState.theme.backgroundColor = bg;
          const surface = document.getElementById(`surface_${page.id}`);
          if (surface) surface.style.backgroundColor = bg;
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
          const modal = document.getElementById('modalRewriteBulletStudio');
          if (modal) modal.style.display = 'flex';
        }
      });
    }

    const btnSbAiTrans = document.getElementById('btnSbAiTranslate');
    if (btnSbAiTrans) {
      btnSbAiTrans.addEventListener('click', () => {
        const modal = document.getElementById('modalTranslateStudio');
        if (modal) modal.style.display = 'flex';
      });
    }

    // 8. Tab Lớp & Thuộc tính: Nút đưa lên/xuống
    const btnSbUp = document.getElementById('btnSbLayerUp');
    const btnSbDown = document.getElementById('btnSbLayerDown');
    if (btnSbUp) btnSbUp.addEventListener('click', () => { if (appState.selectedElementId) moveLayer(appState.selectedElementId, 'up'); });
    if (btnSbDown) btnSbDown.addEventListener('click', () => { if (appState.selectedElementId) moveLayer(appState.selectedElementId, 'down'); });
  }

  // Render các mẫu thu nhỏ dạng Live Mini A4 thật vào Tab Đổi mẫu CV trên Sidebar
  function renderSidebarTemplates() {
    const container = document.getElementById('sbTemplateCardsList');
    if (!container) return;
    const registry = window.CanvasTemplatesRegistry;
    if (!registry) return;

    const templates = registry.getAllTemplates();
    const currentKey = appState.metadata.templateKey || 'modern-minimalist';

    container.innerHTML = templates.map(t => {
      const isCurrent = t.key === currentKey;
      return `
        <div class="sb-template-item ${isCurrent ? 'active' : ''}" data-template-key="${t.key}" title="${t.name}">
          <div class="sb-template-a4-wrap">
            <div class="sb-template-a4-frame" data-a4-preview-key="${t.key}"></div>
          </div>
          <div class="sb-template-name">${t.name}</div>
        </div>
      `;
    }).join('');

    if (window.CanvasMiniPreview && typeof window.CanvasMiniPreview.renderAll === 'function') {
      requestAnimationFrame(() => window.CanvasMiniPreview.renderAll(templates, container));
    }

    container.querySelectorAll('.sb-template-item').forEach(card => {
      card.addEventListener('click', () => {
        appState.selectedTemplateKey = card.getAttribute('data-template-key');
        openChangeTemplateModal();
      });
    });
  }

  // ========================================================
  // CHẾ ĐỘ CHUYỂN ĐỔI [NỘI DUNG MẪU | TRỐNG] TRÊN TOOLBAR STUDIO
  // ========================================================
  function isCurrentDataBlank() {
    const g = appState.generalData || {};
    const hasGeneralText = Object.values(g).some(v => typeof v === 'string' && v.trim().length > 0);
    if (hasGeneralText) return false;

    const secs = Array.isArray(appState.sectionsData) ? appState.sectionsData : [];
    for (const s of secs) {
      if (!s || !Array.isArray(s.items)) continue;
      for (const item of s.items) {
        if (item && typeof item === 'object' && Object.values(item).some(v => typeof v === 'string' && v.trim().length > 0)) {
          return false;
        }
      }
    }
    return true;
  }

  function syncDataModeSwitchUi() {
    const btnSample = document.getElementById('btnDataModeSample');
    const btnBlank = document.getElementById('btnDataModeBlank');
    if (!btnSample || !btnBlank) return;

    const isBlank = isCurrentDataBlank();
    btnSample.classList.toggle('active', !isBlank);
    btnBlank.classList.toggle('active', isBlank);
  }

  function buildBlankStructureForTemplate(targetTpl) {
    const blankGeneral = {
      fullName: '',
      jobTitle: '',
      email: '',
      phone: '',
      address: '',
      summary: ''
    };

    // Giữ đúng danh sách section của mẫu với 1 item rỗng mỗi mục để hiện khung Placeholder A4 chuẩn
    const sampleSectionsRaw = targetTpl?.sampleData?.sections;
    const normalizedSample = window.CanvasDataAdapter?.normalizeSectionsInput
      ? window.CanvasDataAdapter.normalizeSectionsInput(sampleSectionsRaw)
      : (Array.isArray(appState.sectionsData) ? appState.sectionsData : []);

    const blankSections = normalizedSample.map(sec => {
      const firstItem = Array.isArray(sec.items) && sec.items.length > 0 ? sec.items[0] : null;
      const emptyItem = {};
      if (firstItem && typeof firstItem === 'object') {
        Object.keys(firstItem).forEach(k => { emptyItem[k] = ''; });
      }
      return {
        id: sec.id,
        type: sec.type || sec.id,
        title: sec.title || sec.id,
        isVisible: sec.isVisible !== false,
        items: Object.keys(emptyItem).length > 0 ? [emptyItem] : []
      };
    });

    return { general: blankGeneral, sections: blankSections };
  }

  function switchCvDataMode(mode) {
    const registry = window.CanvasTemplatesRegistry;
    if (!registry) return;

    const currentKey = appState.metadata?.templateKey || 'modern-minimalist';
    const targetTpl = registry.getTemplate(currentKey) || registry.getTemplate('modern-minimalist');
    if (!targetTpl) return;

    const currentlyBlank = isCurrentDataBlank();
    if (mode === 'blank' && currentlyBlank) {
      syncDataModeSwitchUi();
      return;
    }

    // Lưu lịch sử Undo để người dùng có thể Ctrl+Z ngay lập tức
    pushUndoSnapshot();

    if (mode === 'blank') {
      // Bảo toàn bản nháp hiện tại trong bộ nhớ phiên phòng trường hợp bấm nhầm
      appState.sessionContentBackup = {
        general: JSON.parse(JSON.stringify(appState.generalData || {})),
        sections: JSON.parse(JSON.stringify(appState.sectionsData || []))
      };

      const blank = buildBlankStructureForTemplate(targetTpl);
      appState.generalData = blank.general;
      appState.sectionsData = blank.sections;
      appState.metadata = appState.metadata || {};
      appState.metadata.isSampleContent = false;
    } else {
      // Chế độ "Nội dung mẫu": nạp đầy đủ 100% sampleData của chính mẫu hiện tại
      if (targetTpl.sampleData && targetTpl.sampleData.general) {
        appState.generalData = JSON.parse(JSON.stringify(targetTpl.sampleData.general));
        appState.sectionsData = window.CanvasDataAdapter?.normalizeSectionsInput
          ? window.CanvasDataAdapter.normalizeSectionsInput(targetTpl.sampleData.sections)
          : [];
      } else if (appState.sessionContentBackup) {
        appState.generalData = JSON.parse(JSON.stringify(appState.sessionContentBackup.general || {}));
        appState.sectionsData = JSON.parse(JSON.stringify(appState.sessionContentBackup.sections || []));
      }
      appState.metadata = appState.metadata || {};
      appState.metadata.isSampleContent = true;
    }

    const layout = targetTpl.generateLayout(appState.generalData, appState.sectionsData, 3, appState.theme);
    if (layout && Array.isArray(layout.pages)) {
      const runtimeFromTpl = window.CanvasDataAdapter?.toRuntimeState
        ? window.CanvasDataAdapter.toRuntimeState({
            general: appState.generalData,
            sections: appState.sectionsData,
            metadata: appState.metadata,
            theme: appState.theme,
            designDocument: {
              width: 794,
              height: 1123,
              pages: layout.pages
            }
          })
        : null;

      appState.documentData = (runtimeFromTpl && runtimeFromTpl.documentData)
        ? runtimeFromTpl.documentData
        : {
            pageSize: { widthMm: 210, heightMm: 297, widthPx: 794, heightPx: 1123 },
            width: 794,
            height: 1123,
            unit: 'px',
            pages: layout.pages
          };
    }

    clearSelection();
    renderA4Pages();
    if (typeof Studio.measureAndReflowAllPages === 'function') {
      Studio.measureAndReflowAllPages();
    }
    setActivePage(appState.documentData?.pages?.[0]?.id || 'page-1');
    updatePageCounter();
    syncDataModeSwitchUi();
    setSaveStatus('dirty', mode === 'blank' ? 'Đã chuyển về khung trống' : 'Đã nạp nội dung mẫu');
  }

  function bindDataModeSwitch() {
    const btnSample = document.getElementById('btnDataModeSample');
    const btnBlank = document.getElementById('btnDataModeBlank');
    if (btnSample) {
      btnSample.addEventListener('click', () => switchCvDataMode('sample'));
    }
    if (btnBlank) {
      btnBlank.addEventListener('click', () => switchCvDataMode('blank'));
    }
    syncDataModeSwitchUi();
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
  // 16. CÔNG CỤ ADMIN AUTHORING: LINTER & XUẤT / LƯU MẪU JSON BLUEPRINT
  // ========================================================
  function bindAdminTemplateControls() {
    const btnOpen = document.getElementById('btnAdminExportTemplate');
    const modal = document.getElementById('modalAdminSaveTemplate');
    if (!btnOpen || !modal) return;

    const btnClose = document.getElementById('btnCloseAdminTplModal');
    const btnCancel = document.getElementById('btnCancelAdminTplModal');
    const btnRunLint = document.getElementById('btnAdminRunLinter');
    const btnDownloadJson = document.getElementById('btnAdminDownloadTemplateJson');
    const btnSaveServer = document.getElementById('btnAdminSaveTemplateServer');
    const lintReportBox = document.getElementById('adminLintReportBox');

    const inpKey = document.getElementById('adminTplKey');
    const inpName = document.getElementById('adminTplName');
    const inpCategory = document.getElementById('adminTplCategory');
    const inpLayout = document.getElementById('adminTplLayout');
    const inpBadge = document.getElementById('adminTplBadge');
    const inpDesc = document.getElementById('adminTplDesc');

    function renderLintStatus() {
      if (!lintReportBox) return true;
      const linter = window.CanvasLayoutLinter;
      if (!linter) {
        lintReportBox.innerHTML = '<div style="color:#f59e0b;">Chưa tải module CanvasLayoutLinter.</div>';
        return true;
      }

      const res = linter.lintDocument(appState.documentData);
      if (res.valid && res.warnings.length === 0) {
        lintReportBox.innerHTML = `<div style="color:#10b981;font-weight:600;"><i class="fa-solid fa-circle-check me-1"></i> Đạt chuẩn 100% (${res.stats.pageCount} trang, ${res.stats.elementCount} phần tử, 0 lỗi tràn lề/chồng chữ).</div>`;
        return true;
      }

      const itemsHtml = [
        ...res.errors.map(e => `<div style="color:#f87171;margin-top:4px;"><i class="fa-solid fa-circle-xmark me-1"></i> ${e.message}</div>`),
        ...res.warnings.map(w => `<div style="color:#fbbf24;margin-top:4px;"><i class="fa-solid fa-triangle-exclamation me-1"></i> ${w.message}</div>`)
      ].join('');
      lintReportBox.innerHTML = `<div><strong>Kết quả kiểm định:</strong> ${res.errors.length} lỗi, ${res.warnings.length} cảnh báo</div>${itemsHtml}`;
      return res.valid;
    }

    function openAdminModal() {
      const curKey = appState.metadata?.templateKey || 'custom-ats-template';
      const existingTpl = window.CanvasTemplatesRegistry?.getTemplate(curKey);
      if (inpKey) inpKey.value = curKey;
      if (inpName) inpName.value = existingTpl?.name || appState.title.replace(/^CV Canvas:\s*/i, '');
      if (inpCategory) inpCategory.value = existingTpl?.category || 'IT / Kỹ sư Phần mềm';
      if (inpLayout) inpLayout.value = existingTpl?.layoutType || 'single-column';
      if (inpBadge) inpBadge.value = existingTpl?.badge || 'Chuẩn ATS';
      if (inpDesc) inpDesc.value = existingTpl?.description || '';
      renderLintStatus();
      modal.style.display = 'flex';
    }

    function closeAdminModal() {
      modal.style.display = 'none';
    }

    btnOpen.addEventListener('click', openAdminModal);
    if (btnClose) btnClose.addEventListener('click', closeAdminModal);
    if (btnCancel) btnCancel.addEventListener('click', closeAdminModal);
    if (btnRunLint) btnRunLint.addEventListener('click', renderLintStatus);

    function buildBlueprintExportPayload() {
      const registry = window.CanvasTemplatesRegistry;
      const blueprintObj = registry?.serializeCanvasToBlueprint
        ? registry.serializeCanvasToBlueprint(appState.documentData, appState.theme)
        : appState.documentData;
      const themeObj = registry?.normalizeTheme
        ? registry.normalizeTheme(appState.theme)
        : (appState.theme || {});
      const sampleObj = {
        general: appState.generalData || {},
        sections: appState.sectionsData || []
      };
      return {
        templateKey: (inpKey?.value || 'custom-ats-template').trim().toLowerCase(),
        templateName: (inpName?.value || 'Mẫu Canvas Mới').trim(),
        industryCategory: (inpCategory?.value || 'Đa ngành nghề').trim(),
        layoutType: inpLayout?.value || 'single-column',
        badge: (inpBadge?.value || 'Chuẩn ATS').trim(),
        description: (inpDesc?.value || '').trim(),
        primaryFont: themeObj.headingFont || 'Inter, sans-serif',
        accentColor: themeObj.primaryColor || '#2563eb',
        themeObj,
        sampleObj,
        blueprintObj
      };
    }

    if (btnDownloadJson) {
      btnDownloadJson.addEventListener('click', () => {
        if (!renderLintStatus()) {
          if (!confirm('Bố cục hiện có cảnh báo lỗi hình học A4. Bạn vẫn muốn tải file JSON về để chỉnh sửa?')) return;
        }
        const pkg = buildBlueprintExportPayload();
        const fullJson = {
          schemaVersion: 2,
          metadata: {
            templateKey: pkg.templateKey,
            templateName: pkg.templateName,
            industryCategory: pkg.industryCategory,
            layoutType: pkg.layoutType,
            badge: pkg.badge,
            description: pkg.description,
            primaryFont: pkg.primaryFont,
            accentColor: pkg.accentColor,
            isPremium: false,
            sortOrder: 10,
            features: ['Thiết kế chuẩn A4', 'Tương thích ATS', 'Đổi màu 1-click']
          },
          theme: pkg.themeObj,
          sampleData: pkg.sampleObj,
          blueprint: pkg.blueprintObj
        };
        const blob = new Blob([JSON.stringify(fullJson, null, 2)], { type: 'application/json' });
        const url = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = `${pkg.templateKey}.json`;
        document.body.appendChild(a);
        a.click();
        a.remove();
        URL.revokeObjectURL(url);
      });
    }

    if (btnSaveServer) {
      btnSaveServer.addEventListener('click', async () => {
        if (!renderLintStatus()) {
          alert('Vui lòng khắc phục các lỗi tràn lề / chồng chữ được báo đỏ trong Layout Linter trước khi lưu mẫu chính thức vào Kho mẫu.');
          return;
        }
        const pkg = buildBlueprintExportPayload();
        const csrfToken = document.querySelector('meta[name="csrf-token"]')?.getAttribute('content') || '';
        btnSaveServer.disabled = true;
        try {
          const res = await fetch('/api/canvas-studio/templates/save-blueprint', {
            method: 'POST',
            headers: {
              'Content-Type': 'application/json',
              'RequestVerificationToken': csrfToken
            },
            body: JSON.stringify({
              templateKey: pkg.templateKey,
              templateName: pkg.templateName,
              industryCategory: pkg.industryCategory,
              layoutType: pkg.layoutType,
              badge: pkg.badge,
              description: pkg.description,
              primaryFont: pkg.primaryFont,
              accentColor: pkg.accentColor,
              themeJson: JSON.stringify(pkg.themeObj),
              sampleDataJson: JSON.stringify(pkg.sampleObj),
              blueprintJson: JSON.stringify(pkg.blueprintObj)
            })
          });
          const data = await res.json().catch(() => ({}));
          if (res.ok && data.success) {
            await window.CanvasTemplatesRegistry?.syncTemplatesFromServer();
            renderSidebarTemplates();
            alert(data.message || 'Đã lưu mẫu vào CSDL & thư mục Data/CanvasTemplates thành công!');
            closeAdminModal();
          } else {
            alert('Không thể lưu mẫu: ' + (data.message || `HTTP ${res.status}`));
          }
        } catch (err) {
          alert('Lỗi kết nối khi lưu mẫu: ' + err.message);
        } finally {
          btnSaveServer.disabled = false;
        }
      });
    }
  }


  Object.assign(Studio, {
    bindTemplateModalControls,
    openChangeTemplateModal,
    closeChangeTemplateModal,
    renderTemplateCards,
    applySelectedTemplate,
    bindUnplacedItemsControls,
    showUnplacedItemsWarning,
    hideUnplacedItemsWarning,
    addNewPageWithUnplacedItems,
    bindHeaderEvents,
    bindRibbonTabs,
    bindZoomControls,
    bindRibbonToolbarControls,
    applyFormattingToSelected,
    syncRibbonWithSelectedElement,
    bindRightResourcePanel,
    bindSidebarLeft,
    renderSidebarTemplates,
    bindDataModeSwitch,
    syncDataModeSwitchUi,
    switchCvDataMode,
    renderRightPanelContent,
    renderLayersTree,
    moveLayer,
    highlightLayerItem,
    syncInspectorWithSelectedElement,
    bindInspectorEvents,
    bindAdminTemplateControls
  });
})(window.CanvasStudio = window.CanvasStudio || {});
