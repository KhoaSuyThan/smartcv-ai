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
      grid.innerHTML = '<div style="color:#dc2626;">Chưa tải CanvasTemplatesRegistry module.</div>';
      return;
    }

    const currentKey = appState.metadata.templateKey || 'modern-minimalist';
    const targetKey = appState.selectedTemplateKey || currentKey;
    appState.selectedTemplateKey = targetKey;

    const templates = registry.getAllTemplates();
    const targetTpl = registry.getTemplate(targetKey) || templates[0];
    if (!targetTpl) return;

    const isCurrent = targetTpl.key === currentKey;
    grid.innerHTML = `
      <div style="padding:10px;border-radius:12px;background:#f3f4f6;border:1px solid #e5e7eb;">
        <div class="sb-template-a4-frame" data-a4-preview-key="${targetTpl.key}" style="border-radius:6px;overflow:hidden;box-shadow:0 6px 18px rgba(15,23,42,0.1);"></div>
      </div>
    `;

    const metaBox = document.getElementById('templatePreviewMeta');
    if (metaBox) {
      metaBox.innerHTML = `
        <div style="display:flex;align-items:center;gap:8px;flex-wrap:wrap;margin-bottom:6px;">
          <h4 class="tpl-meta-title">${targetTpl.name}</h4>
          ${isCurrent ? '<span class="tpl-meta-badge">Đang sử dụng</span>' : ''}
        </div>
        <p class="tpl-meta-desc">
          ${targetTpl.description || 'Bố cục CV chuẩn A4 hiện đại, tự động ánh xạ toàn bộ nội dung của bạn.'}
        </p>
      `;
    }

    // Dựng Live Mini A4 phóng to rõ nét cho đúng mẫu đang xem trước
    if (window.CanvasMiniPreview && typeof window.CanvasMiniPreview.renderAll === 'function') {
      requestAnimationFrame(() => window.CanvasMiniPreview.renderAll([targetTpl], grid));
    }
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
  // Đặt tên CV thông minh: chưa đủ thông tin -> "Thiết kế không tên"; đủ Vị trí + Họ tên -> "Vị trí_Họ và tên"
  function syncSmartCvTitle(forceAuto = false) {
    const titleInput = document.getElementById('docTitleInput');
    if (!appState.metadata) appState.metadata = {};
    if (appState.metadata.isCustomTitle && !forceAuto) return;

    const decodeEntities = (s) => String(s || '')
      .replace(/&amp;/g, '&')
      .replace(/&lt;/g, '<')
      .replace(/&gt;/g, '>')
      .replace(/&quot;/g, '"')
      .replace(/&#39;/g, "'")
      .replace(/\s+/g, ' ')
      .trim();

    const g = appState.generalData || {};
    let fullName = decodeEntities(g.fullName);
    let jobTitle = decodeEntities(g.jobTitle);

    // Fallback đọc từ các phần tử có binding trên trang nếu generalData chưa đồng bộ
    if ((!fullName || !jobTitle) && appState.documentData?.pages) {
      for (const pg of appState.documentData.pages) {
        for (const el of (pg.elements || [])) {
          if (el.type !== 'text' || el.isPlaceholder) continue;
          const target = el.binding?.target;
          if (!fullName && target === 'general.fullName' && el.text) {
            fullName = decodeEntities(el.text);
          }
          if (!jobTitle && target === 'general.jobTitle' && el.text) {
            jobTitle = decodeEntities(el.text);
          }
        }
      }
    }

    // Đối chiếu với dữ liệu mẫu gốc của template: chỉ ghép "Vị trí_Họ và tên" khi CẢ 2 đã là thông tin thật
    const currentTplKey = appState.metadata?.templateKey || 'modern-minimalist';
    const sampleG = window.CanvasTemplatesRegistry?.getTemplate?.(currentTplKey)?.sampleData?.general || {};
    const sampleNameLow = decodeEntities(sampleG.fullName).toLowerCase();
    const sampleJobLow = decodeEntities(sampleG.jobTitle).toLowerCase();
    const nameLow = fullName.toLowerCase();
    const jobLow = jobTitle.toLowerCase();
    const isNameSample = !nameLow || (sampleNameLow && (nameLow === sampleNameLow || (sampleNameLow.length >= 6 && nameLow.includes(sampleNameLow) && Math.abs(nameLow.length - sampleNameLow.length) <= 4)));
    const isJobSample = !jobLow || (sampleJobLow && (jobLow === sampleJobLow || (sampleJobLow.length >= 6 && jobLow.includes(sampleJobLow) && Math.abs(jobLow.length - sampleJobLow.length) <= 4)));

    const isBlank = isCurrentDataBlank();
    let nextTitle = 'Thiết kế không tên';
    if (!isBlank && !isNameSample && !isJobSample) {
      nextTitle = `${jobTitle}_${fullName}`;
    }

    if (appState.title !== nextTitle) {
      appState.title = nextTitle;
      if (titleInput) titleInput.value = nextTitle;
    } else if (titleInput && titleInput.value !== nextTitle) {
      titleInput.value = nextTitle;
    }
  }

  function bindHeaderEvents() {
    const titleInput = document.getElementById('docTitleInput');
    if (titleInput) {
      // Nếu CV mới vào chưa điền gì hoặc tên còn trống/mặc định -> đồng bộ tên thông minh
      const initialTitle = (appState.title || '').trim();
      const isDefaultGeneric = !initialTitle || initialTitle === 'Thiết kế không tên' || initialTitle.startsWith('CV chưa đặt tên') || initialTitle.startsWith('CV ');
      if (isDefaultGeneric && !appState.metadata?.isCustomTitle) {
        syncSmartCvTitle(false);
      } else {
        titleInput.value = appState.title;
      }

      titleInput.addEventListener('input', (e) => {
        const val = e.target.value;
        appState.title = val;
        if (!appState.metadata) appState.metadata = {};
        // Nếu người dùng xóa rỗng hoàn toàn thì bật lại chế độ tự đặt tên, ngược lại giữ tên người dùng tự gõ
        appState.metadata.isCustomTitle = val.trim().length > 0 && val.trim() !== 'Thiết kế không tên';
        setSaveStatus('dirty');
      });

      titleInput.addEventListener('blur', () => {
        if (!titleInput.value.trim()) {
          if (appState.metadata) appState.metadata.isCustomTitle = false;
          syncSmartCvTitle(true);
        }
      });
    }

    // Đánh dấu CV đã xuất PDF (IsDraft = false) để chốt lưu vĩnh viễn trên Server (kèm CSRF Token)
    let hasLoggedExportInSession = false;
    async function markCanvasAsExported() {
      if (!appState.documentId) return;
      if (appState.saveStatus === 'dirty' && typeof saveDocumentToServer === 'function') {
        await saveDocumentToServer(false);
      }
      if (hasLoggedExportInSession) return;
      hasLoggedExportInSession = true;
      try {
        const csrfToken = document.querySelector('meta[name="csrf-token"]')?.getAttribute('content') || '';
        const res = await fetch(`/Resume/LogExport?resumeId=${encodeURIComponent(appState.documentId)}`, {
          method: 'POST',
          credentials: 'same-origin',
          headers: {
            'RequestVerificationToken': csrfToken
          }
        });
        if (!res.ok) hasLoggedExportInSession = false;
      } catch (err) {
        hasLoggedExportInSession = false;
      }
    }

    // Helper chuẩn hóa tên file xuất gợi ý (giải mã HTML entities, khử dấu tiếng Việt chuẩn và lọc ký tự an toàn)
    function sanitizeDocTitleForPrint(fullName, jobTitle) {
      const cleanStr = (str) => {
        if (!str || typeof str !== 'string') return '';
        return str
          .replace(/&amp;/g, ' ')
          .replace(/&lt;|&gt;|&quot;|&#39;/g, ' ')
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

      // 3. Lưu lại title ban đầu và gợi ý tên file PDF sạch chuẩn ATS (ưu tiên tên tùy chỉnh từ Modal Xuất PDF)
      originalDocumentTitleBeforePrint = document.title;
      const customPrintTitle = window.__SMARTCV_CUSTOM_PRINT_TITLE;
      const printTitle = (customPrintTitle && customPrintTitle.trim())
        ? customPrintTitle.trim()
        : sanitizeDocTitleForPrint(appState.generalData?.fullName, appState.generalData?.jobTitle);
      document.title = printTitle;
    });

    window.addEventListener('afterprint', () => {
      // 4. Gỡ bỏ class is-printing & khôi phục toàn bộ các trang từng ẩn khi in chọn lọc
      document.body.classList.remove('is-printing');
      window.__SMARTCV_CUSTOM_PRINT_TITLE = null;
      if (typeof Studio.restorePrintPageFilters === 'function') {
        Studio.restorePrintPageFilters();
      }

      // 5. Khôi phục lại document.title ngay sau khi hoàn tất hoặc đóng hộp thoại in
      if (originalDocumentTitleBeforePrint !== null) {
        document.title = originalDocumentTitleBeforePrint;
        originalDocumentTitleBeforePrint = null;
      }

      // 6. Chốt lưu vĩnh viễn CV đã mở hộp thoại xuất PDF (IsDraft = false)
      markCanvasAsExported();
    });

    // Export markCanvasAsExported cho Modal Xuất PDF thông minh
    Studio.markCanvasAsExported = markCanvasAsExported;
    Studio.sanitizeDocTitleForPrint = sanitizeDocTitleForPrint;

    const printBtn = document.getElementById('btnPrintDoc');
    if (printBtn) {
      printBtn.addEventListener('click', () => {
        if (typeof Studio.openExportPdfModal === 'function') {
          Studio.openExportPdfModal();
        } else {
          window.print();
        }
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

    Studio.applyZoom = applyZoom;

    // Cho phép giữ Ctrl + Lăn chuột trong vùng Live Preview để thu phóng CV mà KHÔNG zoom Chrome
    const canvasVp = document.getElementById('canvasViewport');
    if (canvasVp && !canvasVp.dataset.wheelZoomBound) {
      canvasVp.dataset.wheelZoomBound = '1';
      canvasVp.addEventListener('wheel', (e) => {
        if (!e.ctrlKey && !e.metaKey) return;
        e.preventDefault();
        const curPct = Math.round((appState.zoom || 1) * 100);
        const step = e.deltaY < 0 ? 10 : -10;
        const nextPct = Math.max(50, Math.min(200, curPct + step));
        if (nextPct !== curPct) {
          applyZoom(nextPct);
        }
      }, { passive: false });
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

    // Helper lấy toàn bộ các phần tử đang chọn (hỗ trợ đa lựa chọn từ Marquee / Ctrl+Click / Shift+Click)
    function getEditableSelectedElements(filterType = null) {
      if (!appState.selectedPageId || !appState.documentData) return [];
      const page = appState.documentData.pages.find(p => p.id === appState.selectedPageId);
      if (!page || page.isLocked || !Array.isArray(page.elements)) return [];
      const ids = (Array.isArray(appState.selectedElementIds) && appState.selectedElementIds.length > 0)
        ? appState.selectedElementIds
        : (appState.selectedElementId ? [appState.selectedElementId] : []);
      if (ids.length === 0) return [];
      return page.elements.filter(el => ids.includes(el.id) && !el.isLocked && (!filterType || el.type === filterType));
    }

    // Ngăn các nút định dạng văn bản làm mất vùng bôi đen khi đang sửa chữ inline (contenteditable)
    ['btnBold', 'btnItalic', 'btnUnderline', 'btnToggleTextCase', 'btnFontSizeDec', 'btnFontSizeInc', 'btnOpenTextColorPopover'].forEach(btnId => {
      const b = document.getElementById(btnId);
      if (b) {
        b.addEventListener('mousedown', (e) => {
          if (typeof Studio.getActiveInlineRange === 'function' && Studio.getActiveInlineRange()) {
            e.preventDefault();
          }
        });
      }
    });

    ['toolbarColorPopover', 'colorToolbarPopover'].forEach(popId => {
      const pop = document.getElementById(popId);
      if (pop) {
        pop.addEventListener('mousedown', (e) => {
          if (e.target && (e.target.id === 'toolbarColorHexInput' || e.target.id === 'colorPopoverHexInput')) return;
          if (typeof Studio.getActiveInlineRange === 'function' && Studio.getActiveInlineRange()) {
            e.preventDefault();
          }
        });
      }
    });

    // 2. Định dạng Văn bản (Hỗ trợ cả vùng bôi đen cục bộ trong đoạn lẫn Bulk Edit cho đa lựa chọn): Bold, Italic, Underline, Chữ hoa/thường
    const btnBold = document.getElementById('btnBold');
    if (btnBold) {
      btnBold.addEventListener('click', () => {
        if (typeof Studio.applyInlineRangeAction === 'function' && Studio.applyInlineRangeAction('toggle', 'fontWeight')) {
          return;
        }
        const texts = getEditableSelectedElements('text');
        if (texts.length === 0) return;
        const allBold = texts.every(el => el.fontWeight === 'bold' || el.fontWeight === '700');
        applyFormattingToSelected('fontWeight', allBold ? 'normal' : 'bold');
      });
    }

    const btnItalic = document.getElementById('btnItalic');
    if (btnItalic) {
      btnItalic.addEventListener('click', () => {
        if (typeof Studio.applyInlineRangeAction === 'function' && Studio.applyInlineRangeAction('toggle', 'fontStyle')) {
          return;
        }
        const texts = getEditableSelectedElements('text');
        if (texts.length === 0) return;
        const allItalic = texts.every(el => el.fontStyle === 'italic');
        applyFormattingToSelected('fontStyle', allItalic ? 'normal' : 'italic');
      });
    }

    const btnUnderline = document.getElementById('btnUnderline');
    if (btnUnderline) {
      btnUnderline.addEventListener('click', () => {
        if (typeof Studio.applyInlineRangeAction === 'function' && Studio.applyInlineRangeAction('toggle', 'textDecoration')) {
          return;
        }
        const texts = getEditableSelectedElements('text');
        if (texts.length === 0) return;
        const allUnder = texts.every(el => el.textDecoration === 'underline');
        applyFormattingToSelected('textDecoration', allUnder ? 'none' : 'underline');
      });
    }

    // 2.1. Chuyển đổi chữ HOA / Viết Hoa Đầu Từ / Câu thường (Aa — hỗ trợ đoạn bôi đen cục bộ, 1 & nhiều text)
    const btnToggleCase = document.getElementById('btnToggleTextCase');
    if (btnToggleCase) {
      btnToggleCase.addEventListener('click', () => {
        if (typeof Studio.applyInlineRangeAction === 'function' && Studio.applyInlineRangeAction('case')) {
          return;
        }
        const texts = getEditableSelectedElements('text').filter(el => (el.text || '').trim().length > 0);
        if (texts.length === 0) return;

        const beforeSnap = takeSnapshot();
        const rt = window.StudioRichText;
        const toTitleCase = (s) => s.replace(/(^|[\s\n•\-])(\S)/g, (m, p1, p2) => p1 + p2.toUpperCase());
        const toSentenceCase = (s) => {
          const lower = s.toLowerCase();
          return lower.replace(/(^\s*|[.!?]\s+|\n\s*•?\s*)(\S)/g, (m, p1, p2) => p1 + p2.toUpperCase());
        };

        texts.forEach(el => {
          const raw = el.text || '';
          if (rt && typeof rt.hasValidRuns === 'function' && rt.hasValidRuns(el) && typeof rt.transformCaseInRange === 'function') {
            rt.transformCaseInRange(el, 0, raw.length);
          } else {
            const isAllUpper = raw === raw.toUpperCase() && raw !== raw.toLowerCase();
            let nextText;
            if (!isAllUpper && raw !== toTitleCase(raw.toLowerCase())) {
              nextText = raw.toUpperCase();
            } else if (isAllUpper) {
              nextText = toTitleCase(raw.toLowerCase());
            } else {
              nextText = toSentenceCase(raw);
            }
            el.text = nextText;
          }

          el.isPlaceholder = false;
          const node = document.getElementById(`node_${el.id}`);
          if (node) {
            if (rt && typeof rt.renderElementContent === 'function') {
              rt.renderElementContent(node, el);
            } else {
              node.textContent = el.text;
            }
            node.classList.remove('is-placeholder-node');
          }
          if (el.binding?.target && window.CanvasDataAdapter?.setNestedValue) {
            const wrapper = { general: appState.generalData, sections: appState.sectionsData };
            window.CanvasDataAdapter.setNestedValue(wrapper, el.binding.target, el.text);
            appState.generalData = wrapper.general;
            appState.sectionsData = wrapper.sections;
          }
          if (typeof Studio.measureAndReflow === 'function') {
            Studio.measureAndReflow(appState.selectedPageId || appState.activePageId, el.id);
          }
        });
        pushUndoSnapshot(beforeSnap);
        setSaveStatus('dirty');
      });
    }

    // 3. Căn lề văn bản: Left, Center, Right, Justify (Bulk Edit)
    ['Left', 'Center', 'Right', 'Justify'].forEach(align => {
      const btn = document.getElementById(`btnAlign${align}`);
      if (btn) {
        btn.addEventListener('click', () => {
          applyFormattingToSelected('textAlign', align.toLowerCase());
        });
      }
    });

    // 4. Màu chữ & Màu nền (Batching Undo + Bulk Edit cho đa lựa chọn)
    const inputTextColor = document.getElementById('inputTextColor');
    const barTextColor = document.getElementById('barTextColor');
    let colorEditSnap = null;
    if (inputTextColor) {
      inputTextColor.addEventListener('focus', () => { if (!colorEditSnap) colorEditSnap = takeSnapshot(); });
      inputTextColor.addEventListener('input', (e) => {
        if (!colorEditSnap) colorEditSnap = takeSnapshot();
        const hasInline = typeof Studio.getActiveInlineRange === 'function' && !!Studio.getActiveInlineRange();
        if (hasInline && typeof Studio.applyInlineRangeAction === 'function') {
          const typingHex = document.activeElement &&
            (document.activeElement.id === 'toolbarColorHexInput' || document.activeElement.id === 'colorPopoverHexInput');
          Studio.applyInlineRangeAction('style', 'color', e.target.value, { skipUndo: true, keepExternalFocus: typingHex });
        } else {
          applyFormattingToSelected('color', e.target.value, { skipUndo: true });
        }
        if (barTextColor) barTextColor.style.background = e.target.value;
      });
      inputTextColor.addEventListener('change', () => {
        if (colorEditSnap) {
          pushUndoSnapshot(colorEditSnap);
          colorEditSnap = null;
          setSaveStatus('dirty');
        }
      });
    }

    const inputBgColor = document.getElementById('inputBgColor');
    const barBgColor = document.getElementById('barBgColor');
    let bgEditSnap = null;
    if (inputBgColor) {
      inputBgColor.addEventListener('focus', () => { if (!bgEditSnap) bgEditSnap = takeSnapshot(); });
      inputBgColor.addEventListener('input', (e) => {
        const targets = getEditableSelectedElements();
        if (barBgColor) {
          barBgColor.style.background = e.target.value;
          barBgColor.classList.remove('is-transparent-bar');
        }
        if (targets.length === 0) return;
        if (!bgEditSnap) bgEditSnap = takeSnapshot();
        applyFormattingToSelected('fillOrBg', e.target.value, { skipUndo: true });
      });
      inputBgColor.addEventListener('change', () => {
        if (bgEditSnap) {
          pushUndoSnapshot(bgEditSnap);
          bgEditSnap = null;
          setSaveStatus('dirty');
        }
      });
    }

    const btnClearBgColor = document.getElementById('btnClearBgColor');
    if (btnClearBgColor) {
      btnClearBgColor.addEventListener('click', () => {
        const targets = getEditableSelectedElements();
        if (targets.length === 0) return;
        applyFormattingToSelected('fillOrBg', 'transparent');
        if (barBgColor) {
          barBgColor.style.background = 'transparent';
          barBgColor.classList.add('is-transparent-bar');
        }
      });
    }

    // 4.1. Danh sách đa kiểu (xoay vòng 3 cấp: • -> 1. -> – -> bỏ + bảng chọn 12 ký hiệu Canva & Word)
    const LIST_PREFIX_MAP = {
      bullet: '• ',
      ordered: '1. ',
      star: '* ',
      plus: '+ ',
      dash: '– ',
      equal: '= ',
      arrow: '> ',
      heart: '♥ ',
      hollow: '◦ ',
      square: '▪ ',
      diamond: '❖ ',
      check: '✓ '
    };
    const LIST_CYCLE_ORDER = ['bullet', 'ordered', 'dash', 'none'];
    const STRIP_LIST_REGEX = /^(?:\d+[\.\)]\s+|[•\-\–\—\*\+\=\>\♥\◦\▪\❖\✓]\s+)/;

    function detectCurrentListStyle(text) {
      const nonEmpty = (text || '').split('\n').map(l => l.trim()).filter(Boolean);
      if (nonEmpty.length === 0) return 'none';
      if (nonEmpty.every(l => /^\d+[\.\)]\s+/.test(l))) return 'ordered';
      if (nonEmpty.every(l => /^•\s+/.test(l))) return 'bullet';
      if (nonEmpty.every(l => /^\*\s+/.test(l))) return 'star';
      if (nonEmpty.every(l => /^\+\s+/.test(l))) return 'plus';
      if (nonEmpty.every(l => /^[\–\-\—]\s+/.test(l))) return 'dash';
      if (nonEmpty.every(l => /^=\s+/.test(l))) return 'equal';
      if (nonEmpty.every(l => /^>\s+/.test(l))) return 'arrow';
      if (nonEmpty.every(l => /^♥\s+/.test(l))) return 'heart';
      if (nonEmpty.every(l => /^◦\s+/.test(l))) return 'hollow';
      if (nonEmpty.every(l => /^▪\s+/.test(l))) return 'square';
      if (nonEmpty.every(l => /^❖\s+/.test(l))) return 'diamond';
      if (nonEmpty.every(l => /^✓\s+/.test(l))) return 'check';
      return 'none';
    }

    function applyListFormatting(listKind, allowToggleOff = true) {
      const normalizedKind = listKind === 'unordered' ? 'bullet' : listKind;
      const texts = getEditableSelectedElements('text');
      if (texts.length === 0) return;
      const beforeSnap = takeSnapshot();

      texts.forEach(el => {
        const currentStyle = detectCurrentListStyle(el.text || '');
        const targetStyle = (allowToggleOff && normalizedKind !== 'none' && currentStyle === normalizedKind)
          ? 'none'
          : normalizedKind;

        const lines = (el.text || '').split('\n');
        let counter = 1;
        const newText = lines.map(line => {
          if (!line.trim()) return line;
          const stripped = line.trim().replace(STRIP_LIST_REGEX, '');
          if (targetStyle === 'none') return stripped;
          if (targetStyle === 'ordered') return `${counter++}. ${stripped}`;
          const prefix = LIST_PREFIX_MAP[targetStyle] || '• ';
          return `${prefix}${stripped}`;
        }).join('\n');

        el.text = newText;
        el.isPlaceholder = false;
        const node = document.getElementById(`node_${el.id}`);
        if (node) {
          node.textContent = newText;
          node.classList.remove('is-placeholder-node');
        }
        if (el.binding?.target && window.CanvasDataAdapter?.setNestedValue) {
          const wrapper = { general: appState.generalData, sections: appState.sectionsData };
          window.CanvasDataAdapter.setNestedValue(wrapper, el.binding.target, newText);
          appState.generalData = wrapper.general;
          appState.sectionsData = wrapper.sections;
        }
        if (typeof Studio.measureAndReflow === 'function') {
          Studio.measureAndReflow(appState.selectedPageId || appState.activePageId, el.id);
        }
      });
      pushUndoSnapshot(beforeSnap);
      setSaveStatus('dirty');
      syncRibbonWithSelectedElement();
    }

    // Helper mở popover nổi trên thanh định dạng Hàng 2 (tự đóng mọi popover khác, không bao giờ kẹt mở)
    function closeAllToolbarFloatingPopovers() {
      document.querySelectorAll('.toolbar-floating-popover').forEach(el => {
        el.style.display = 'none';
      });
    }
    function toggleToolbarFloatingPopover(triggerBtn, popoverEl) {
      if (!triggerBtn || !popoverEl) return;
      const wasOpen = popoverEl.style.display === 'block';
      closeAllToolbarFloatingPopovers();
      if (wasOpen) return;
      popoverEl.style.display = 'block';
      const rect = triggerBtn.getBoundingClientRect();
      const popW = popoverEl.offsetWidth || 220;
      const left = Math.max(12, Math.min(rect.left, window.innerWidth - popW - 16));
      popoverEl.style.left = `${Math.round(left)}px`;
      popoverEl.style.top = `${Math.round(rect.bottom + 8)}px`;
    }

    document.addEventListener('click', (e) => {
      if (!e.target.closest('.toolbar-floating-popover') &&
          !e.target.closest('#btnOpenOpacityPopover') &&
          !e.target.closest('#btnOpenListPopover') &&
          !e.target.closest('#btnOpenTextColorPopover') &&
          !e.target.closest('#btnOpenBgColorPopover') &&
          !e.target.closest('#btnOpenStrokeColorPopover') &&
          !e.target.closest('#btnOpenBorderStylePopover') &&
          !e.target.closest('#btnOpenBorderRadiusPopover')) {
        closeAllToolbarFloatingPopovers();
      }
    });

    // Popover chọn Màu chữ, Màu nền & Màu viền riêng biệt chuẩn Canva (1 chạm đổi ngay, kèm HEX & màu tự do)
    let activeToolbarColorMode = 'text'; // 'text' | 'bg' | 'stroke'
    const btnOpenTextColor = document.getElementById('btnOpenTextColorPopover');
    const btnOpenBgColor = document.getElementById('btnOpenBgColorPopover');
    const btnOpenStrokeColor = document.getElementById('btnOpenStrokeColorPopover');
    const inputStrokeColor = document.getElementById('inputStrokeColor');
    const barStrokeColor = document.getElementById('barStrokeColor');
    const colorPopover = document.getElementById('toolbarColorPopover');
    const colorPopTitle = document.getElementById('toolbarColorPopTitle');
    const colorHexInput = document.getElementById('toolbarColorHexInput');
    const btnColorNative = document.getElementById('btnToolbarColorNative');
    const btnColorTransparent = document.getElementById('btnToolbarColorTransparent');
    const btnUseThemeColorInPop = document.getElementById('btnUseThemeColorInPop');

    // Áp dụng thuộc tính viền/bo góc cho toàn bộ phần tử đang chọn (shape, icon, image, text)
    function applyBorderPropsToSelected(mutator, recordUndo = true) {
      const targets = getEditableSelectedElements();
      if (targets.length === 0) return;
      if (recordUndo) pushUndoSnapshot(takeSnapshot());
      targets.forEach(el => mutator(el));
      renderAllPages();
      syncRibbonWithSelectedElement();
      syncInspectorWithSelectedElement();
      scheduleAutoSave();
    }

    function applyStrokeColorValue(hex) {
      const isTransparent = !hex || hex === 'transparent';
      applyBorderPropsToSelected(el => {
        if (isTransparent) {
          el.stroke = 'transparent';
          el.strokeWidth = 0;
        } else {
          el.stroke = hex;
          if (!el.strokeWidth || el.strokeWidth <= 0) el.strokeWidth = 2;
          if (!el.strokeStyle || el.strokeStyle === 'none') el.strokeStyle = 'solid';
        }
      }, true);
      if (barStrokeColor) {
        barStrokeColor.style.borderColor = isTransparent ? '#94a3b8' : hex;
        barStrokeColor.classList.toggle('is-no-stroke', isTransparent);
      }
      if (inputStrokeColor && !isTransparent) inputStrokeColor.value = hex;
    }

    if (inputStrokeColor) {
      inputStrokeColor.addEventListener('input', (e) => {
        applyStrokeColorValue(e.target.value);
      });
    }

    function applyToolbarPopoverColor(hex) {
      if (activeToolbarColorMode === 'stroke') {
        applyStrokeColorValue(hex);
        if (colorHexInput) colorHexInput.value = hex.toUpperCase();
        colorPopover?.querySelectorAll('.canva-color-dot').forEach(dot => {
          dot.classList.toggle('active', (dot.dataset.color || '').toLowerCase() === hex.toLowerCase());
        });
        return;
      }
      const targetInput = activeToolbarColorMode === 'bg'
        ? document.getElementById('inputBgColor')
        : document.getElementById('inputTextColor');
      if (!targetInput) return;
      targetInput.value = hex;
      targetInput.dispatchEvent(new Event('focus'));
      targetInput.dispatchEvent(new Event('input', { bubbles: true }));
      targetInput.dispatchEvent(new Event('change', { bubbles: true }));
      if (colorHexInput) colorHexInput.value = hex.toUpperCase();
      colorPopover?.querySelectorAll('.canva-color-dot').forEach(dot => {
        dot.classList.toggle('active', (dot.dataset.color || '').toLowerCase() === hex.toLowerCase());
      });
    }

    function openToolbarColorPopover(mode, triggerBtn) {
      if (!colorPopover) return;
      const wasSameOpen = colorPopover.style.display === 'block' && activeToolbarColorMode === mode;
      activeToolbarColorMode = mode;
      if (wasSameOpen) {
        closeAllToolbarFloatingPopovers();
        return;
      }
      if (colorPopTitle) {
        colorPopTitle.textContent = mode === 'bg'
          ? 'Màu nền bên trong'
          : mode === 'stroke'
            ? 'Màu viền (độc lập)'
            : 'Màu chữ / Biểu tượng';
      }
      if (btnColorTransparent) {
        btnColorTransparent.style.display = (mode === 'bg' || mode === 'stroke') ? 'block' : 'none';
      }

      const targetInput = mode === 'bg'
        ? document.getElementById('inputBgColor')
        : mode === 'stroke'
          ? inputStrokeColor
          : document.getElementById('inputTextColor');
      const curHex = (targetInput?.value || '#0f172a').toLowerCase();
      if (colorHexInput) colorHexInput.value = curHex.toUpperCase();
      colorPopover.querySelectorAll('.canva-color-dot').forEach(dot => {
        dot.classList.toggle('active', (dot.dataset.color || '').toLowerCase() === curHex);
      });

      closeAllToolbarFloatingPopovers();
      toggleToolbarFloatingPopover(triggerBtn, colorPopover);
    }

    if (btnOpenTextColor) {
      btnOpenTextColor.addEventListener('click', (e) => {
        e.stopPropagation();
        openToolbarColorPopover('text', btnOpenTextColor);
      });
    }
    if (btnOpenBgColor) {
      btnOpenBgColor.addEventListener('click', (e) => {
        e.stopPropagation();
        openToolbarColorPopover('bg', btnOpenBgColor);
      });
    }
    if (btnOpenStrokeColor) {
      btnOpenStrokeColor.addEventListener('click', (e) => {
        e.stopPropagation();
        openToolbarColorPopover('stroke', btnOpenStrokeColor);
      });
    }
    if (colorPopover) {
      colorPopover.querySelectorAll('.canva-color-dot').forEach(dot => {
        dot.addEventListener('click', (e) => {
          e.stopPropagation();
          applyToolbarPopoverColor(dot.dataset.color || '#0f172a');
          closeAllToolbarFloatingPopovers();
        });
      });
    }
    if (btnUseThemeColorInPop) {
      btnUseThemeColorInPop.addEventListener('click', (e) => {
        e.stopPropagation();
        applyToolbarPopoverColor(appState.theme?.primaryColor || '#2563eb');
        closeAllToolbarFloatingPopovers();
      });
    }
    if (colorHexInput) {
      colorHexInput.addEventListener('input', (e) => {
        let v = e.target.value.trim();
        if (v && !v.startsWith('#')) v = '#' + v;
        if (/^#[0-9a-fA-F]{6}$/.test(v)) {
          applyToolbarPopoverColor(v);
        }
      });
    }
    if (btnColorNative) {
      btnColorNative.addEventListener('click', (e) => {
        e.stopPropagation();
        const targetInput = activeToolbarColorMode === 'bg'
          ? document.getElementById('inputBgColor')
          : activeToolbarColorMode === 'stroke'
            ? inputStrokeColor
            : document.getElementById('inputTextColor');
        if (targetInput) targetInput.click();
      });
    }
    if (btnColorTransparent) {
      btnColorTransparent.addEventListener('click', (e) => {
        e.stopPropagation();
        if (activeToolbarColorMode === 'stroke') {
          applyStrokeColorValue('transparent');
        } else {
          document.getElementById('btnClearBgColor')?.click();
        }
        closeAllToolbarFloatingPopovers();
      });
    }

    // Popover chỉnh Kiểu viền & Độ dày viền (cho Hình dạng, Biểu tượng, Ảnh, Khung chữ)
    const btnOpenBorderStyle = document.getElementById('btnOpenBorderStylePopover');
    const borderStylePopover = document.getElementById('borderStyleToolbarPopover');
    const strokeWidthSlider = document.getElementById('toolbarStrokeWidthSlider');
    const strokeWidthVal = document.getElementById('toolbarStrokeWidthVal');
    let borderSnapBefore = null;

    if (btnOpenBorderStyle && borderStylePopover) {
      btnOpenBorderStyle.addEventListener('click', (e) => {
        e.stopPropagation();
        const el = getSelectedElement();
        const sw = (el && el.strokeWidth) ? el.strokeWidth : 0;
        const st = sw <= 0 ? 'none' : (el?.strokeStyle || 'solid');
        if (strokeWidthSlider) strokeWidthSlider.value = sw;
        if (strokeWidthVal) strokeWidthVal.textContent = String(sw);
        borderStylePopover.querySelectorAll('.canva-border-style-btn').forEach(b => {
          b.classList.toggle('active', b.dataset.borderStyle === st);
        });
        toggleToolbarFloatingPopover(btnOpenBorderStyle, borderStylePopover);
      });

      borderStylePopover.querySelectorAll('.canva-border-style-btn').forEach(btn => {
        btn.addEventListener('click', (e) => {
          e.stopPropagation();
          const chosen = btn.dataset.borderStyle || 'solid';
          applyBorderPropsToSelected(el => {
            if (chosen === 'none') {
              el.strokeWidth = 0;
            } else {
              el.strokeStyle = chosen;
              if (!el.strokeWidth || el.strokeWidth <= 0) el.strokeWidth = 2;
              if (!el.stroke || el.stroke === 'transparent') {
                el.stroke = appState.theme?.primaryColor || '#2563eb';
              }
            }
          }, true);
          const curSw = chosen === 'none' ? 0 : Math.max(1, Number(strokeWidthSlider?.value) || 2);
          if (strokeWidthSlider) strokeWidthSlider.value = curSw;
          if (strokeWidthVal) strokeWidthVal.textContent = String(curSw);
          borderStylePopover.querySelectorAll('.canva-border-style-btn').forEach(b => {
            b.classList.toggle('active', b === btn);
          });
        });
      });
    }

    if (strokeWidthSlider) {
      strokeWidthSlider.addEventListener('pointerdown', () => {
        borderSnapBefore = takeSnapshot();
      });
      strokeWidthSlider.addEventListener('input', (e) => {
        const v = parseInt(e.target.value, 10) || 0;
        if (strokeWidthVal) strokeWidthVal.textContent = String(v);
        applyBorderPropsToSelected(el => {
          el.strokeWidth = v;
          if (v > 0) {
            if (!el.stroke || el.stroke === 'transparent') el.stroke = appState.theme?.primaryColor || '#2563eb';
            if (!el.strokeStyle || el.strokeStyle === 'none') el.strokeStyle = 'solid';
          }
        }, false);
      });
      strokeWidthSlider.addEventListener('change', () => {
        if (borderSnapBefore) {
          pushUndoSnapshot(borderSnapBefore);
          borderSnapBefore = null;
        }
      });
    }

    // Popover chỉnh Bo tròn góc (cho Hình dạng, Biểu tượng, Ảnh, Khung chữ)
    const btnOpenBorderRadius = document.getElementById('btnOpenBorderRadiusPopover');
    const borderRadiusPopover = document.getElementById('borderRadiusToolbarPopover');
    const radiusSlider = document.getElementById('toolbarBorderRadiusSlider');
    const radiusVal = document.getElementById('toolbarBorderRadiusVal');
    let radiusSnapBefore = null;

    if (btnOpenBorderRadius && borderRadiusPopover) {
      btnOpenBorderRadius.addEventListener('click', (e) => {
        e.stopPropagation();
        const el = getSelectedElement();
        const curRad = (el && el.borderRadius) ? el.borderRadius : 0;
        if (radiusSlider) radiusSlider.value = Math.min(60, curRad);
        if (radiusVal) radiusVal.textContent = curRad >= 500 ? '50%' : String(curRad);
        borderRadiusPopover.querySelectorAll('.canva-radius-preset-btn').forEach(b => {
          b.classList.toggle('active', parseInt(b.dataset.radius, 10) === curRad);
        });
        toggleToolbarFloatingPopover(btnOpenBorderRadius, borderRadiusPopover);
      });

      borderRadiusPopover.querySelectorAll('.canva-radius-preset-btn').forEach(btn => {
        btn.addEventListener('click', (e) => {
          e.stopPropagation();
          const rad = parseInt(btn.dataset.radius, 10) || 0;
          applyBorderPropsToSelected(el => {
            el.borderRadius = rad;
          }, true);
          if (radiusSlider) radiusSlider.value = Math.min(60, rad);
          if (radiusVal) radiusVal.textContent = rad >= 500 ? '50%' : String(rad);
          borderRadiusPopover.querySelectorAll('.canva-radius-preset-btn').forEach(b => {
            b.classList.toggle('active', b === btn);
          });
        });
      });
    }

    if (radiusSlider) {
      radiusSlider.addEventListener('pointerdown', () => {
        radiusSnapBefore = takeSnapshot();
      });
      radiusSlider.addEventListener('input', (e) => {
        const v = parseInt(e.target.value, 10) || 0;
        if (radiusVal) radiusVal.textContent = String(v);
        applyBorderPropsToSelected(el => {
          el.borderRadius = v;
        }, false);
      });
      radiusSlider.addEventListener('change', () => {
        if (radiusSnapBefore) {
          pushUndoSnapshot(radiusSnapBefore);
          radiusSnapBefore = null;
        }
      });
    }

    // Nút xoay vòng 4 lớp danh sách (• -> 1. -> – -> > -> bỏ)
    const btnListCycle = document.getElementById('btnListCycle');
    if (btnListCycle) {
      btnListCycle.addEventListener('click', () => {
        const texts = getEditableSelectedElements('text');
        if (texts.length === 0) return;
        const currentStyle = detectCurrentListStyle(texts[0].text || '');
        const idx = LIST_CYCLE_ORDER.indexOf(currentStyle);
        const nextStyle = idx === -1 ? 'bullet' : LIST_CYCLE_ORDER[(idx + 1) % LIST_CYCLE_ORDER.length];
        applyListFormatting(nextStyle, false);
      });
    }

    // Nút mở popover chọn 8 ký hiệu danh sách chuẩn Canva
    const btnOpenListPopover = document.getElementById('btnOpenListPopover');
    const listPopover = document.getElementById('listStyleToolbarPopover');
    if (btnOpenListPopover && listPopover) {
      btnOpenListPopover.addEventListener('click', (e) => {
        e.stopPropagation();
        const texts = getEditableSelectedElements('text');
        const activeStyle = texts.length > 0 ? detectCurrentListStyle(texts[0].text || '') : 'none';
        listPopover.querySelectorAll('.canva-list-item').forEach(item => {
          item.classList.toggle('active', item.dataset.listStyle === activeStyle);
        });
        toggleToolbarFloatingPopover(btnOpenListPopover, listPopover);
      });
      listPopover.querySelectorAll('.canva-list-item').forEach(item => {
        item.addEventListener('click', (e) => {
          e.stopPropagation();
          applyListFormatting(item.dataset.listStyle || 'bullet', true);
          closeAllToolbarFloatingPopovers();
        });
      });
    }

    // Nút & Popover chỉnh Độ mờ (Opacity) cho ô / chữ / hình dạng / nhóm đang chọn
    const btnOpenOpacity = document.getElementById('btnOpenOpacityPopover');
    const opacityPopover = document.getElementById('opacityToolbarPopover');
    const toolbarOpacitySlider = document.getElementById('toolbarOpacitySlider');
    const toolbarOpacityVal = document.getElementById('toolbarOpacityVal');
    let opacityBeforeSnap = null;

    if (btnOpenOpacity && opacityPopover) {
      btnOpenOpacity.addEventListener('click', (e) => {
        e.stopPropagation();
        const el = getSelectedElement();
        const curOp = (el && el.opacity !== undefined && el.opacity !== null) ? el.opacity : 100;
        if (toolbarOpacitySlider) toolbarOpacitySlider.value = curOp;
        if (toolbarOpacityVal) toolbarOpacityVal.textContent = String(curOp);
        toggleToolbarFloatingPopover(btnOpenOpacity, opacityPopover);
      });
    }

    if (toolbarOpacitySlider) {
      toolbarOpacitySlider.addEventListener('pointerdown', () => {
        opacityBeforeSnap = takeSnapshot();
      });
      toolbarOpacitySlider.addEventListener('input', (e) => {
        const val = parseInt(e.target.value, 10) || 100;
        if (toolbarOpacityVal) toolbarOpacityVal.textContent = String(val);
        const targets = getEditableSelectedElements();
        if (targets.length === 0) return;
        targets.forEach(el => {
          el.opacity = val;
          const node = document.getElementById(`node_${el.id}`);
          if (node) node.style.opacity = val / 100;
        });
        const sideSlider = document.getElementById('propSliderOpacity');
        const sideText = document.getElementById('propTextOpacity');
        if (sideSlider) sideSlider.value = val;
        if (sideText) sideText.textContent = `${val}%`;
      });
      toolbarOpacitySlider.addEventListener('change', () => {
        if (opacityBeforeSnap) {
          pushUndoSnapshot(opacityBeforeSnap);
          opacityBeforeSnap = null;
        }
        setSaveStatus('dirty');
      });
    }

    const btnListOrdered = document.getElementById('btnListOrdered');
    if (btnListOrdered) {
      btnListOrdered.addEventListener('click', () => applyListFormatting('ordered'));
    }

    const btnListUnordered = document.getElementById('btnListUnordered');
    if (btnListUnordered) {
      btnListUnordered.addEventListener('click', () => applyListFormatting('bullet'));
    }

    const btnClearFormat = document.getElementById('btnClearFormatting');
    if (btnClearFormat) {
      btnClearFormat.addEventListener('click', () => {
        const texts = getEditableSelectedElements('text');
        if (texts.length === 0) return;
        const beforeSnap = takeSnapshot();
        const baseFont = appState.theme?.bodyFont || 'Inter, sans-serif';
        const baseColor = appState.theme?.textColor || '#334155';
        texts.forEach(el => {
          el.fontFamily = baseFont;
          el.fontWeight = 'normal';
          el.fontStyle = 'normal';
          el.textDecoration = 'none';
          el.fontSize = 12;
          el.lineHeight = 1.5;
          el.letterSpacing = 0;
          el.textAlign = 'left';
          el.color = baseColor;
          el.backgroundColor = 'transparent';
          delete el.runs;
          const node = document.getElementById(`node_${el.id}`);
          if (node) {
            node.textContent = el.text || '';
            node.style.fontFamily = baseFont;
            node.style.fontWeight = 'normal';
            node.style.fontStyle = 'normal';
            node.style.textDecoration = 'none';
            node.style.fontSize = '12px';
            node.style.lineHeight = '1.5';
            node.style.letterSpacing = '0px';
            node.style.textAlign = 'left';
            node.style.color = baseColor;
            node.style.background = '';
            node.style.backgroundColor = 'transparent';
          }
          if (typeof Studio.measureAndReflow === 'function') {
            Studio.measureAndReflow(appState.selectedPageId || appState.activePageId, el.id);
          }
        });
        pushUndoSnapshot(beforeSnap);
        setSaveStatus('dirty');
        syncRibbonWithSelectedElement();
      });
    }

    // 4.2. Nút AI SCAN trên Toolbar -> Chạy động cơ chấm điểm ATS & Layout Linter thật
    const btnAiScan = document.getElementById('btnAiScanToolbar');
    if (btnAiScan) {
      btnAiScan.addEventListener('click', () => {
        if (typeof Studio.runAiScanAction === 'function') {
          Studio.runAiScanAction();
        } else {
          document.querySelector('.rail-btn[data-sidebar-tab="ai"]')?.click();
        }
      });
    }

    // 5. Nhóm / Bỏ nhóm (Loose Grouping Phase 2)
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

    // 6. Các nút chèn nhanh tương thích ngược cho bộ kiểm thử (ẩn trên UI) + Đoạn văn (chỉ gắn 1 lần duy nhất)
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

    // 7. Tab Bố cục: Bật/Tắt Lưới Căn Chỉnh & Lề In An Toàn (12mm)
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

    const btnToggleMargins = document.getElementById('btnTogglePrintMargins');
    if (btnToggleMargins) {
      btnToggleMargins.addEventListener('click', () => {
        appState.showPrintMargins = !appState.showPrintMargins;
        btnToggleMargins.classList.toggle('active', appState.showPrintMargins);
        document.querySelectorAll('.a4-page-surface').forEach(surface => {
          surface.classList.toggle('show-print-margins', appState.showPrintMargins);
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

  // Áp dụng thuộc tính định dạng đồng loạt cho 1 hoặc toàn bộ các phần tử đang đa chọn (Bulk Edit + 1 Undo duy nhất)
  function applyFormattingToSelected(property, value, options = {}) {
    const page = appState.documentData?.pages?.find(p => p.id === appState.selectedPageId);
    const selIds = (Array.isArray(appState.selectedElementIds) && appState.selectedElementIds.length > 0)
      ? appState.selectedElementIds
      : (appState.selectedElementId ? [appState.selectedElementId] : []);
    const targets = (page && !page.isLocked)
      ? page.elements.filter(item => selIds.includes(item.id) && !item.isLocked)
      : [];
    if (targets.length === 0) return;

    const textOnlyProps = ['fontFamily', 'fontSize', 'fontWeight', 'fontStyle', 'textDecoration', 'textAlign', 'lineHeight', 'letterSpacing'];
    const beforeSnap = options.skipUndo ? null : takeSnapshot();
    let changedAny = false;

    targets.forEach(el => {
      if (textOnlyProps.includes(property) && el.type !== 'text') return;
      if (property === 'color' && el.type !== 'text' && el.type !== 'icon') return;

      let actualProp = property;
      if (property === 'fillOrBg') {
        if (el.type === 'shape') actualProp = 'fill';
        else if (el.type === 'text') actualProp = 'backgroundColor';
        else return;
      }

      el[actualProp] = value;
      changedAny = true;

      // Khi chỉnh định dạng cho CẢ KHUNG chữ -> xóa override cùng thuộc tính trong el.runs (giữ các thuộc tính cục bộ khác)
      const rt = window.StudioRichText;
      const clearedInlineOverride = el.type === 'text' && Array.isArray(el.runs) && el.runs.length > 0 &&
        ['fontFamily', 'fontSize', 'fontWeight', 'fontStyle', 'textDecoration', 'color'].includes(actualProp);
      if (clearedInlineOverride && rt && typeof rt.clearStyleOverrideInRuns === 'function') {
        rt.clearStyleOverrideInRuns(el, actualProp);
      }

      const node = document.getElementById(`node_${el.id}`);
      if (node) {
        if (actualProp === 'fontFamily') node.style.fontFamily = value;
        if (actualProp === 'fontSize') node.style.fontSize = `${value}px`;
        if (actualProp === 'fontWeight') node.style.fontWeight = value;
        if (actualProp === 'fontStyle') node.style.fontStyle = value;
        if (actualProp === 'textDecoration') node.style.textDecoration = value;
        if (actualProp === 'textAlign') node.style.textAlign = value;
        if (actualProp === 'lineHeight') node.style.lineHeight = value;
        if (actualProp === 'letterSpacing') node.style.letterSpacing = `${value}px`;
        if (actualProp === 'color') {
          node.style.color = value;
          if (el.type === 'icon') {
            const iconEl = node.querySelector('i');
            if (iconEl) iconEl.style.color = value;
          }
        }
        if (clearedInlineOverride && rt && typeof rt.renderElementContent === 'function') {
          rt.renderElementContent(node, el);
        }
        if (actualProp === 'fill' || actualProp === 'backgroundColor') {
          const isGrad = typeof value === 'string' && value.includes('gradient(');
          const poly = node.querySelector('svg polygon');
          if (poly && actualProp === 'fill') {
            const hexMatch = isGrad ? value.match(/#[0-9a-fA-F]{3,8}/) : null;
            poly.setAttribute('fill', hexMatch ? hexMatch[0] : (value || 'transparent'));
          } else if (isGrad) {
            node.style.background = value;
          } else {
            node.style.background = '';
            node.style.backgroundColor = value;
          }
        }
      }

      if (['fontFamily', 'fontSize', 'fontWeight', 'lineHeight', 'letterSpacing'].includes(actualProp) &&
          el.type === 'text' && typeof Studio.measureAndReflow === 'function') {
        Studio.measureAndReflow(appState.selectedPageId || appState.activePageId, el.id);
      }
    });

    if (!changedAny) return;
    if (!options.skipUndo) {
      pushUndoSnapshot(beforeSnap);
      window.cycleMockSaveState('dirty');
    }
    refreshBoundingBox();
    syncRibbonWithSelectedElement();
  }

  // Đồng bộ trạng thái của Format Bar theo phần tử đang chọn (đồng bộ đủ B/I/U, 4 nút Căn lề & Trạng thái chưa chọn)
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
    const alignBtns = {
      left: document.getElementById('btnAlignLeft'),
      center: document.getElementById('btnAlignCenter'),
      right: document.getElementById('btnAlignRight'),
      justify: document.getElementById('btnAlignJustify')
    };
    const formatLeft = document.querySelector('.format-bar-left');
    const barTextColor = document.getElementById('barTextColor');
    const inputTextColor = document.getElementById('inputTextColor');
    const barBgColor = document.getElementById('barBgColor');
    const inputBgColor = document.getElementById('inputBgColor');
    const scopeHint = document.getElementById('designScopeHint');

    if (scopeHint) {
      const span = scopeHint.querySelector('span');
      if (span) {
        span.textContent = el
          ? 'Đang chỉnh định dạng riêng cho phần tử đã chọn'
          : 'Áp dụng toàn cục cho cả CV (bấm vào chữ để chỉnh riêng)';
      }
    }

    if (!el) {
      if (formatLeft) formatLeft.classList.add('is-no-selection');
      [btnBold, btnItalic, btnUnderline, ...Object.values(alignBtns)].forEach(b => b?.classList.remove('active'));
      if (barBgColor) {
        barBgColor.style.background = 'transparent';
        barBgColor.classList.add('is-transparent-bar');
      }
      return;
    }

    if (formatLeft) formatLeft.classList.remove('is-no-selection');

    // Đồng bộ nút Độ mờ, Màu viền, Độ dày viền & Bo tròn góc trên thanh định dạng theo phần tử đang chọn
    const curOpacity = (el.opacity !== undefined && el.opacity !== null) ? el.opacity : 100;
    const tbOpSlider = document.getElementById('toolbarOpacitySlider');
    const tbOpVal = document.getElementById('toolbarOpacityVal');
    if (tbOpSlider) tbOpSlider.value = curOpacity;
    if (tbOpVal) tbOpVal.textContent = String(curOpacity);

    const barStroke = document.getElementById('barStrokeColor');
    const inputStroke = document.getElementById('inputStrokeColor');
    const hasStroke = el.stroke && el.stroke !== 'transparent' && (el.strokeWidth || 0) > 0;
    if (barStroke) {
      barStroke.style.borderColor = hasStroke ? el.stroke : '#94a3b8';
      barStroke.classList.toggle('is-no-stroke', !hasStroke);
    }
    if (inputStroke && hasStroke && /^#[0-9a-fA-F]{6}$/.test(el.stroke)) {
      inputStroke.value = el.stroke;
    }

    const selectFontSidebar = document.getElementById('selectFontFamilySidebar');

    if (el.type === 'text') {
      // Nếu đang đặt con trỏ hoặc bôi đen bên trong đoạn văn bản -> hiển thị định dạng tại đúng vị trí đó
      const rt = window.StudioRichText;
      const inlineSel = appState.inlineSelection && appState.inlineSelection.elementId === el.id
        ? appState.inlineSelection
        : null;
      const rangeFmt = (inlineSel && rt && typeof rt.getRangeFormatState === 'function')
        ? rt.getRangeFormatState(el, inlineSel.start, inlineSel.end)
        : null;

      const displayFont = rangeFmt?.fontFamily || el.fontFamily;
      if (selectFont && displayFont) selectFont.value = displayFont;

      const fs = rangeFmt?.fontSize || el.fontSize || 12;
      if (selectSize) {
        const fsStr = Math.round(fs).toString();
        let hasOpt = Array.from(selectSize.options).some(o => o.value === fsStr);
        if (!hasOpt) {
          let dynOpt = selectSize.querySelector('option[data-dynamic="true"]');
          if (!dynOpt) {
            dynOpt = document.createElement('option');
            dynOpt.setAttribute('data-dynamic', 'true');
            selectSize.appendChild(dynOpt);
          }
          dynOpt.value = fsStr;
          dynOpt.textContent = fsStr;
        }
        selectSize.value = fsStr;
      }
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

      if (btnBold) btnBold.classList.toggle('active', rangeFmt ? rangeFmt.isBold : (el.fontWeight === 'bold' || el.fontWeight === '700'));
      if (btnItalic) btnItalic.classList.toggle('active', rangeFmt ? rangeFmt.isItalic : (el.fontStyle === 'italic'));
      if (btnUnderline) btnUnderline.classList.toggle('active', rangeFmt ? rangeFmt.isUnderline : (el.textDecoration === 'underline'));

      const curAlign = (el.textAlign || 'left').toLowerCase();
      Object.entries(alignBtns).forEach(([k, b]) => {
        if (b) b.classList.toggle('active', k === curAlign);
      });

      const displayColor = rangeFmt?.color || el.color;
      if (displayColor && displayColor.startsWith('#')) {
        if (barTextColor) barTextColor.style.background = displayColor;
        if (inputTextColor) inputTextColor.value = displayColor;
      }
      if (el.backgroundColor && el.backgroundColor !== 'transparent') {
        if (barBgColor) {
          barBgColor.style.background = el.backgroundColor;
          barBgColor.classList.remove('is-transparent-bar');
        }
        if (inputBgColor && el.backgroundColor.startsWith('#')) inputBgColor.value = el.backgroundColor;
      } else if (barBgColor) {
        barBgColor.style.background = 'transparent';
        barBgColor.classList.add('is-transparent-bar');
      }
    } else {
      [btnBold, btnItalic, btnUnderline, ...Object.values(alignBtns)].forEach(b => b?.classList.remove('active'));
      if (el.type === 'shape') {
        if (el.fill && el.fill !== 'transparent') {
          if (barBgColor) {
            barBgColor.style.background = el.fill;
            barBgColor.classList.remove('is-transparent-bar');
          }
          if (inputBgColor && el.fill.startsWith('#')) inputBgColor.value = el.fill;
        } else if (barBgColor) {
          barBgColor.style.background = 'transparent';
          barBgColor.classList.add('is-transparent-bar');
        }
      } else if (el.type === 'icon' && el.color && el.color.startsWith('#')) {
        if (barTextColor) barTextColor.style.background = el.color;
        if (inputTextColor) inputTextColor.value = el.color;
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

        // Nếu đang xem trước màu chủ đề mà chưa bấm Áp dụng -> tự hoàn nguyên trước khi rời Tab Thiết kế
        if (tabTarget !== 'design' && typeof Studio.cancelPendingThemeColor === 'function') {
          Studio.cancelPendingThemeColor();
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
      vault: 'Kho cá nhân',
      layers: 'Thuộc tính phần tử'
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

        // Mở rộng sidebar nếu đang thu gọn và đồng bộ lại tooltip/icon
        if (sidebarLeft.classList.contains('collapsed')) {
          sidebarLeft.classList.remove('collapsed');
          const toggleIcon = document.getElementById('iconSidebarToggle');
          if (toggleIcon) toggleIcon.className = 'fa-solid fa-chevron-left';
          const btnToggleRef = document.getElementById('btnCollapseSidebar');
          if (btnToggleRef) {
            btnToggleRef.title = 'Thu gọn bảng công cụ';
            btnToggleRef.setAttribute('aria-expanded', 'true');
          }
        }

        // Nếu đang xem trước màu chủ đề mà chưa bấm Áp dụng -> tự hoàn nguyên trước khi rời Tab Thiết kế
        if (tabTarget !== 'design' && typeof Studio.cancelPendingThemeColor === 'function') {
          Studio.cancelPendingThemeColor();
        }

        if (tabTarget === 'layers') {
          renderLayersTree();
          syncInspectorWithSelectedElement();
        } else if (tabTarget === 'templates') {
          renderSidebarTemplates();
        } else if (tabTarget === 'vault' && typeof Studio.refreshVaultTab === 'function') {
          Studio.refreshVaultTab();
        }
      });
    });

    // Đồng bộ trạng thái ẩn/hiện tab Thuộc tính ngay khi khởi tạo thanh bên
    togglePropertiesTabVisibility(Boolean(getSelectedElement()));

    // 2. Nút Thu gọn / Mở rộng panel (đồng bộ hoàn toàn giữa <, > và Rail tabs chuẩn Canva)
    const btnToggle = document.getElementById('btnCollapseSidebar');
    const btnExpandRail = document.getElementById('btnExpandSidebarRail');
    const toggleIcon = document.getElementById('iconSidebarToggle');

    function setSidebarCollapsed(collapsed) {
      sidebarLeft.classList.toggle('collapsed', collapsed);
      if (toggleIcon) {
        toggleIcon.className = collapsed ? 'fa-solid fa-chevron-right' : 'fa-solid fa-chevron-left';
      }
      if (btnToggle) {
        btnToggle.title = collapsed ? 'Mở rộng bảng công cụ' : 'Thu gọn bảng công cụ';
        btnToggle.setAttribute('aria-expanded', collapsed ? 'false' : 'true');
      }
      if (collapsed) {
        railBtns.forEach(b => b.classList.remove('active'));
      } else {
        const activePane = document.querySelector('.sidebar-panel-body .sidebar-pane.active');
        const activeKey = activePane ? activePane.id.replace('sidebarPane_', '') : 'design';
        railBtns.forEach(b => b.classList.toggle('active', b.dataset.sidebarTab === activeKey));
      }
    }

    if (btnToggle) {
      btnToggle.addEventListener('click', () => {
        setSidebarCollapsed(!sidebarLeft.classList.contains('collapsed'));
      });
    }

    if (btnExpandRail) {
      btnExpandRail.addEventListener('click', () => {
        setSidebarCollapsed(false);
      });
    }

    // 2.1. Thanh kéo thay đổi độ rộng Sidebar trái (tối đa 1/3 màn hình, bù chính xác html { zoom: 80% })
    const resizeHandle = document.getElementById('sidebarResizeHandle');
    const designerApp = document.querySelector('.designer-app');
    const SIDEBAR_WIDTH_STORAGE_KEY = 'smartcv_studio_sidebar_width';
    const SIDEBAR_MIN_W = 330;
    const SIDEBAR_DEFAULT_W = 384;

    function getRootCssZoom() {
      const z = parseFloat(window.getComputedStyle(document.documentElement).zoom);
      return (!isNaN(z) && z > 0) ? z : 1;
    }

    function getMaxAllowedSidebarWidth() {
      const rootZoom = getRootCssZoom();
      const containerCssWidth = designerApp && designerApp.clientWidth > 0
        ? designerApp.clientWidth
        : Math.round(window.innerWidth / rootZoom);
      return Math.max(SIDEBAR_MIN_W, Math.floor(containerCssWidth / 3));
    }

    function applySidebarWidth(rawWidth, persist = false) {
      const clamped = Math.min(getMaxAllowedSidebarWidth(), Math.max(SIDEBAR_MIN_W, Math.round(rawWidth)));
      sidebarLeft.style.setProperty('--studio-sidebar-w', `${clamped}px`);
      if (persist) {
        try { window.localStorage.setItem(SIDEBAR_WIDTH_STORAGE_KEY, String(clamped)); } catch { }
      }
      return clamped;
    }

    // Khôi phục độ rộng đã lưu từ phiên trước (luôn kẹp <= 1/3 màn hình)
    try {
      const savedW = parseInt(window.localStorage.getItem(SIDEBAR_WIDTH_STORAGE_KEY) || '', 10);
      if (!isNaN(savedW) && savedW >= SIDEBAR_MIN_W) {
        applySidebarWidth(savedW, false);
      } else {
        applySidebarWidth(SIDEBAR_DEFAULT_W, false);
      }
    } catch {
      applySidebarWidth(SIDEBAR_DEFAULT_W, false);
    }

    if (resizeHandle && !resizeHandle.dataset.resizeBound) {
      resizeHandle.dataset.resizeBound = '1';
      let isResizingSidebar = false;
      let dragStartX = 0;
      let dragStartWidth = SIDEBAR_DEFAULT_W;
      let activeRootZoom = 1;
      let lastAppliedWidth = SIDEBAR_DEFAULT_W;

      resizeHandle.addEventListener('mousedown', (e) => {
        if (e.button !== 0 || sidebarLeft.classList.contains('collapsed')) return;
        e.preventDefault();
        isResizingSidebar = true;
        dragStartX = e.clientX;
        dragStartWidth = sidebarLeft.offsetWidth || SIDEBAR_DEFAULT_W;
        activeRootZoom = getRootCssZoom();
        lastAppliedWidth = dragStartWidth;
        sidebarLeft.classList.add('is-resizing');
        document.body.style.cursor = 'col-resize';
      });

      window.addEventListener('mousemove', (e) => {
        if (!isResizingSidebar) return;
        const deltaCssPx = (e.clientX - dragStartX) / activeRootZoom;
        lastAppliedWidth = applySidebarWidth(dragStartWidth + deltaCssPx, false);
        refreshBoundingBox();
      });

      window.addEventListener('mouseup', () => {
        if (!isResizingSidebar) return;
        isResizingSidebar = false;
        sidebarLeft.classList.remove('is-resizing');
        document.body.style.cursor = '';
        applySidebarWidth(lastAppliedWidth, true);
        refreshBoundingBox();
        // Dựng lại tỷ lệ Live Mini A4 nếu đang mở tab Đổi mẫu
        const tplPane = document.getElementById('sidebarPane_templates');
        if (tplPane && tplPane.classList.contains('active')) {
          renderSidebarTemplates();
        }
      });

      // Nhấp đúp vào thanh kéo để đặt lại chiều rộng mặc định 384px
      resizeHandle.addEventListener('dblclick', (e) => {
        e.preventDefault();
        applySidebarWidth(SIDEBAR_DEFAULT_W, true);
        refreshBoundingBox();
      });
    }

    // Tự động kẹp lại không vượt quá 1/3 màn hình khi người dùng thu nhỏ cửa sổ trình duyệt
    window.addEventListener('resize', () => {
      if (sidebarLeft.classList.contains('collapsed')) return;
      const currentVar = parseInt(sidebarLeft.style.getPropertyValue('--studio-sidebar-w') || '', 10);
      if (!isNaN(currentVar) && currentVar > 0) {
        applySidebarWidth(currentVar, false);
      }
    });

    // 2.2. Mật độ bố cục nhanh & Gói gọn 1 trang (Compact / Standard / Spacious — hỗ trợ Ctrl+Z, không trôi sai số)
    const densityPresetsWrap = document.getElementById('sbDensityPresets');
    if (densityPresetsWrap && !densityPresetsWrap.dataset.densityBound) {
      densityPresetsWrap.dataset.densityBound = '1';
      const DENSITY_CONFIG = {
        compact:  { scale: 0.91, lineHeight: 1.32, label: 'Đã áp dụng mật độ Gọn 1 trang' },
        standard: { scale: 1.00, lineHeight: 1.48, label: 'Đã khôi phục mật độ Tiêu chuẩn' },
        spacious: { scale: 1.07, lineHeight: 1.62, label: 'Đã áp dụng mật độ Thoáng' }
      };

      densityPresetsWrap.querySelectorAll('.sb-density-btn[data-density]').forEach(btn => {
        btn.addEventListener('click', () => {
          const mode = btn.dataset.density || 'standard';
          const cfg = DENSITY_CONFIG[mode] || DENSITY_CONFIG.standard;
          const pages = appState.documentData?.pages || [];
          if (pages.length === 0) return;

          const beforeSnap = takeSnapshot();
          pages.forEach(pg => {
            if (pg.isLocked) return;
            (pg.elements || []).forEach(el => {
              if (el.type !== 'text' || el.isLocked) return;
              // Neo cỡ chữ gốc lần đầu tiên để bấm qua lại giữa 3 mức không bị cộng dồn sai số làm tròn
              if (typeof el._baseFontSize !== 'number' || el._baseFontSize <= 0) {
                el._baseFontSize = Number(el.fontSize) || 12;
              }
              const scaledFs = Math.max(9.5, Math.min(48, Math.round(el._baseFontSize * cfg.scale * 2) / 2));
              el.fontSize = scaledFs;
              el.lineHeight = cfg.lineHeight;
              if (Array.isArray(el.runs) && el.runs.length > 0) {
                el.runs.forEach(r => {
                  if (r && typeof r === 'object' && r.fontSize) {
                    if (typeof r._baseFontSize !== 'number') r._baseFontSize = Number(r.fontSize) || el._baseFontSize;
                    r.fontSize = Math.max(9.5, Math.min(48, Math.round(r._baseFontSize * cfg.scale * 2) / 2));
                  }
                });
              }
            });
          });

          densityPresetsWrap.querySelectorAll('.sb-density-btn').forEach(b => b.classList.toggle('active', b === btn));
          renderA4Pages();
          if (typeof Studio.measureAndReflowAllPages === 'function') {
            Studio.measureAndReflowAllPages();
          }
          refreshBoundingBox();
          pushUndoSnapshot(beforeSnap);
          setSaveStatus('dirty', cfg.label);
        });
      });
    }

    // 3. Tab Thiết kế & Font (Phông chữ, Cỡ chữ, Giãn chữ, Giãn dòng: Hỗ trợ cả Toàn cục CV lẫn Phần tử đang chọn + Batching Undo)
    // 3.1. Danh mục 24 kiểu chữ hỗ trợ tiếng Việt dùng chung 100% giữa Cột trái (Toàn CV) & Thanh trên (Đơn/Nhóm)
    const STUDIO_FONT_CATALOG = [
      { label: 'Inter', value: 'Inter, sans-serif', cat: 'Không chân' },
      { label: 'Be Vietnam Pro', value: "'Be Vietnam Pro', sans-serif", cat: 'Không chân' },
      { label: 'Roboto', value: 'Roboto, sans-serif', cat: 'Không chân' },
      { label: 'Open Sans', value: "'Open Sans', sans-serif", cat: 'Không chân' },
      { label: 'Montserrat', value: 'Montserrat, sans-serif', cat: 'Không chân' },
      { label: 'Plus Jakarta Sans', value: "'Plus Jakarta Sans', sans-serif", cat: 'Không chân' },
      { label: 'Lexend', value: 'Lexend, sans-serif', cat: 'Không chân' },
      { label: 'Manrope', value: 'Manrope, sans-serif', cat: 'Không chân' },
      { label: 'Nunito', value: 'Nunito, sans-serif', cat: 'Không chân' },
      { label: 'Quicksand', value: 'Quicksand, sans-serif', cat: 'Không chân' },
      { label: 'Mulish', value: 'Mulish, sans-serif', cat: 'Không chân' },
      { label: 'Work Sans', value: "'Work Sans', sans-serif", cat: 'Không chân' },
      { label: 'Raleway', value: 'Raleway, sans-serif', cat: 'Không chân' },
      { label: 'Barlow', value: 'Barlow, sans-serif', cat: 'Không chân' },
      { label: 'Playfair Display', value: "'Playfair Display', serif", cat: 'Có chân' },
      { label: 'Merriweather', value: 'Merriweather, serif', cat: 'Có chân' },
      { label: 'Lora', value: 'Lora, serif', cat: 'Có chân' },
      { label: 'Noto Serif', value: "'Noto Serif', serif", cat: 'Có chân' },
      { label: 'EB Garamond', value: "'EB Garamond', serif", cat: 'Có chân' },
      { label: 'Source Serif 4', value: "'Source Serif 4', serif", cat: 'Có chân' },
      { label: 'Oswald', value: 'Oswald, sans-serif', cat: 'Tiêu đề' },
      { label: 'Anton', value: 'Anton, sans-serif', cat: 'Tiêu đề' },
      { label: 'JetBrains Mono', value: "'JetBrains Mono', monospace", cat: 'Kỹ thuật' },
      { label: 'IBM Plex Mono', value: "'IBM Plex Mono', monospace", cat: 'Kỹ thuật' }
    ];

    const fontSidebar = document.getElementById('selectFontFamilySidebar');
    const fontToolbar = document.getElementById('selectFontFamily');

    // Đổ đúng cùng 24 kiểu chữ vào cả 2 select để không bao giờ lệch số lượng
    function populateFontSelects() {
      [fontSidebar, fontToolbar].forEach(sel => {
        if (!sel) return;
        const prev = sel.value;
        sel.innerHTML = '';
        STUDIO_FONT_CATALOG.forEach(item => {
          const opt = document.createElement('option');
          opt.value = item.value;
          opt.textContent = item.label;
          opt.dataset.cat = item.cat;
          sel.appendChild(opt);
        });
        if (prev && Array.from(sel.options).some(o => o.value === prev)) {
          sel.value = prev;
        }
      });
    }
    populateFontSelects();

    // CỘT TRÁI: Luôn chỉnh phông chữ cho TOÀN BỘ trang CV
    function applyGlobalFontChange(newFont) {
      if (window.CanvasTemplatesRegistry?.applyDocumentTheme && appState.documentData) {
        const beforeSnap = takeSnapshot();
        appState.theme = window.CanvasTemplatesRegistry.applyDocumentTheme(
          appState.documentData,
          appState.theme,
          { headingFont: newFont, bodyFont: newFont }
        );
        // Bảo đảm mọi phần tử text (kể cả phần tử tự thêm & runs cục bộ) đều đồng bộ theo font toàn CV
        const rt = window.StudioRichText;
        (appState.documentData.pages || []).forEach(pg => {
          (pg.elements || []).forEach(el => {
            if (el.type === 'text') {
              el.fontFamily = newFont;
              if (rt && typeof rt.clearStyleOverrideInRuns === 'function') {
                rt.clearStyleOverrideInRuns(el, 'fontFamily');
              }
            }
          });
        });
        renderA4Pages();
        if (typeof Studio.measureAndReflowAllPages === 'function') {
          Studio.measureAndReflowAllPages();
        }
        pushUndoSnapshot(beforeSnap);
        setSaveStatus('dirty');
      }
      if (fontSidebar) fontSidebar.value = newFont;
      if (fontToolbar) fontToolbar.value = newFont;
      syncCanvaFontPickerUi(newFont);
    }

    // THANH TRÊN (NAVBAR FORMAT): Ưu tiên vùng đang bôi đen cục bộ; nếu không thì chỉnh phần tử/nhóm đang chọn (hoặc toàn CV)
    function applyContextualFontChange(newFont) {
      if (typeof Studio.applyInlineRangeAction === 'function' && Studio.applyInlineRangeAction('style', 'fontFamily', newFont)) {
        if (fontToolbar) fontToolbar.value = newFont;
        return;
      }
      const selIds = Array.isArray(appState.selectedElementIds) ? appState.selectedElementIds : [];
      const selected = getSelectedElement();
      if (selected || selIds.length > 0) {
        applyFormattingToSelected('fontFamily', newFont);
        if (fontToolbar) fontToolbar.value = newFont;
      } else {
        applyGlobalFontChange(newFont);
      }
    }

    // Custom Font Picker chuẩn Canva (xem trước mặt chữ thật + tìm nhanh)
    const btnFontPicker = document.getElementById('btnCanvaFontPicker');
    const lblFontPicker = document.getElementById('canvaFontPickerLabel');
    const ddFontPicker = document.getElementById('canvaFontDropdown');
    const listFontPicker = document.getElementById('canvaFontList');
    const searchFontPicker = document.getElementById('inputSearchFontPicker');

    function syncCanvaFontPickerUi(fontVal) {
      if (!fontSidebar) return;
      const opt = Array.from(fontSidebar.options).find(o => o.value === fontVal) || fontSidebar.options[0];
      if (lblFontPicker && opt) {
        lblFontPicker.textContent = opt.textContent;
        lblFontPicker.style.fontFamily = opt.value;
      }
      if (listFontPicker) {
        listFontPicker.querySelectorAll('.canva-font-option').forEach(btn => {
          btn.classList.toggle('active', btn.dataset.fontValue === (opt ? opt.value : fontVal));
        });
      }
    }

    function renderCanvaFontOptions(filterText = '') {
      if (!listFontPicker || !fontSidebar) return;
      const q = filterText.trim().toLowerCase();
      const curVal = fontSidebar.value;
      listFontPicker.innerHTML = '';
      Array.from(fontSidebar.options).forEach(opt => {
        const name = opt.textContent || '';
        const cat = opt.dataset.cat || '';
        if (q && !name.toLowerCase().includes(q) && !cat.toLowerCase().includes(q)) return;
        const btn = document.createElement('button');
        btn.type = 'button';
        btn.className = 'canva-font-option' + (opt.value === curVal ? ' active' : '');
        btn.dataset.fontValue = opt.value;
        btn.innerHTML = `<span style="font-family: ${opt.value}; font-size: 14px; font-weight: 500;">${name}</span><span class="canva-font-cat">${cat}</span>`;
        btn.addEventListener('click', () => {
          applyGlobalFontChange(opt.value);
          if (ddFontPicker) ddFontPicker.style.display = 'none';
          if (btnFontPicker) btnFontPicker.classList.remove('open');
        });
        listFontPicker.appendChild(btn);
      });
    }

    if (btnFontPicker && ddFontPicker) {
      renderCanvaFontOptions('');
      syncCanvaFontPickerUi(fontSidebar ? fontSidebar.value : 'Inter, sans-serif');
      btnFontPicker.addEventListener('click', (e) => {
        e.stopPropagation();
        const willOpen = ddFontPicker.style.display !== 'block';
        ddFontPicker.style.display = willOpen ? 'block' : 'none';
        btnFontPicker.classList.toggle('open', willOpen);
        if (willOpen) {
          renderCanvaFontOptions('');
          if (searchFontPicker) { searchFontPicker.value = ''; searchFontPicker.focus(); }
        }
      });
      if (searchFontPicker) {
        searchFontPicker.addEventListener('input', (e) => renderCanvaFontOptions(e.target.value));
        searchFontPicker.addEventListener('click', (e) => e.stopPropagation());
      }
      document.addEventListener('click', (e) => {
        if (!ddFontPicker.contains(e.target) && !btnFontPicker.contains(e.target)) {
          ddFontPicker.style.display = 'none';
          btnFontPicker.classList.remove('open');
        }
      });
    }

    if (fontSidebar) {
      fontSidebar.addEventListener('change', (e) => applyGlobalFontChange(e.target.value));
    }
    if (fontToolbar) {
      fontToolbar.addEventListener('change', (e) => applyContextualFontChange(e.target.value));
    }

    // Helper cập nhật thuộc tính typography toàn cục cho mọi phần tử văn bản khi chưa chọn phần tử cụ thể
    let globalTypoSnap = null;
    function beginTypoBatch() {
      if (!globalTypoSnap) globalTypoSnap = takeSnapshot();
    }
    function commitTypoBatch() {
      if (globalTypoSnap) {
        pushUndoSnapshot(globalTypoSnap);
        globalTypoSnap = null;
        if (typeof Studio.measureAndReflowAllPages === 'function') {
          Studio.measureAndReflowAllPages();
        }
        setSaveStatus('dirty');
      }
    }

    function applyGlobalOrSelectedTypography(prop, val, isFromSliderInput) {
      // Nếu đang bôi đen 1 phần văn bản và chỉnh cỡ chữ -> chỉ áp dụng đúng cho đoạn bôi đen đó
      if (prop === 'fontSize' && typeof Studio.getActiveInlineRange === 'function' && Studio.getActiveInlineRange()) {
        if (isFromSliderInput) {
          beginTypoBatch();
          Studio.applyInlineRangeAction('style', 'fontSize', val, { skipUndo: true, keepExternalFocus: true });
        } else {
          Studio.applyInlineRangeAction('style', 'fontSize', val);
        }
        return;
      }

      const selIds = Array.isArray(appState.selectedElementIds) ? appState.selectedElementIds : [];
      const hasSelection = selIds.length > 0 || !!getSelectedElement();
      if (hasSelection) {
        if (isFromSliderInput) {
          beginTypoBatch();
          applyFormattingToSelected(prop, val, { skipUndo: true });
        } else {
          applyFormattingToSelected(prop, val);
        }
        return;
      }

      // Chưa chọn phần tử nào -> áp dụng toàn cục cho tất cả văn bản trên CV (chuẩn TopCV)
      if (!appState.documentData || !Array.isArray(appState.documentData.pages)) return;
      if (isFromSliderInput) {
        beginTypoBatch();
      } else if (!globalTypoSnap) {
        globalTypoSnap = takeSnapshot();
      }

      appState.documentData.pages.forEach(pg => {
        if (pg.isLocked) return;
        (pg.elements || []).forEach(el => {
          if (el.type !== 'text' || el.isLocked) return;
          if (prop === 'fontSize') {
            // Điều chỉnh cỡ chữ nội dung cơ bản (chỉ thay đổi các đoạn chữ body <= 15px, giữ nguyên tỷ lệ tiêu đề lớn)
            const cur = Number(el.fontSize) || 12;
            if (cur <= 15 || el.fontRole === 'body') {
              el.fontSize = val;
              const node = document.getElementById(`node_${el.id}`);
              if (node) node.style.fontSize = `${val}px`;
            }
          } else {
            el[prop] = val;
            const node = document.getElementById(`node_${el.id}`);
            if (node) {
              if (prop === 'letterSpacing') node.style.letterSpacing = `${val}px`;
              if (prop === 'lineHeight') node.style.lineHeight = String(val);
            }
          }
        });
      });

      if (!isFromSliderInput) {
        commitTypoBatch();
      }
    }

    // 3.2. Cỡ chữ đồng nhất (10 - 48): Thanh ngang chọn sẵn, Thanh trái vừa kéo vừa nhập tùy ý (không tràn Undo)
    const sliderSize = document.getElementById('sliderFontSize');
    const inputSizeNum = document.getElementById('inputFontSizeNum');
    const selectSize = document.getElementById('selectFontSize');

    function syncFontSizeControls(clamped) {
      if (sliderSize) sliderSize.value = clamped;
      if (inputSizeNum) inputSizeNum.value = clamped;
      if (selectSize) {
        const fsStr = clamped.toString();
        if (!Array.from(selectSize.options).some(o => o.value === fsStr)) {
          let dynOpt = selectSize.querySelector('option[data-dynamic="true"]');
          if (!dynOpt) {
            dynOpt = document.createElement('option');
            dynOpt.setAttribute('data-dynamic', 'true');
            selectSize.appendChild(dynOpt);
          }
          dynOpt.value = fsStr;
          dynOpt.textContent = fsStr;
        }
        selectSize.value = fsStr;
      }
    }

    function updateFontSizeAll(val, isFromSlider = false) {
      const clamped = Math.max(10, Math.min(48, Math.round(val)));
      syncFontSizeControls(clamped);
      applyGlobalOrSelectedTypography('fontSize', clamped, isFromSlider);
    }

    if (sliderSize) {
      sliderSize.addEventListener('mousedown', beginTypoBatch);
      sliderSize.addEventListener('input', (e) => updateFontSizeAll(parseInt(e.target.value, 10), true));
      sliderSize.addEventListener('change', commitTypoBatch);
    }

    if (inputSizeNum) {
      inputSizeNum.addEventListener('focus', beginTypoBatch);
      inputSizeNum.addEventListener('input', (e) => {
        const parsed = parseInt(e.target.value, 10);
        if (!isNaN(parsed)) updateFontSizeAll(parsed, true);
      });
      inputSizeNum.addEventListener('change', commitTypoBatch);
      inputSizeNum.addEventListener('blur', (e) => {
        const parsed = parseInt(e.target.value, 10);
        const clamped = isNaN(parsed) ? 12 : Math.max(10, Math.min(48, parsed));
        inputSizeNum.value = clamped;
        commitTypoBatch();
      });
    }

    if (selectSize) {
      selectSize.addEventListener('change', (e) => {
        updateFontSizeAll(parseInt(e.target.value, 10), false);
      });
    }

    // Nút tăng / giảm cỡ chữ (- / +) trên Format Bar (chuẩn Canva)
    const btnFsDec = document.getElementById('btnFontSizeDec');
    const btnFsInc = document.getElementById('btnFontSizeInc');
    if (btnFsDec) {
      btnFsDec.addEventListener('click', () => {
        const cur = parseInt(selectSize?.value || inputSizeNum?.value || '12', 10) || 12;
        updateFontSizeAll(cur - 1, false);
      });
    }
    if (btnFsInc) {
      btnFsInc.addEventListener('click', () => {
        const cur = parseInt(selectSize?.value || inputSizeNum?.value || '12', 10) || 12;
        updateFontSizeAll(cur + 1, false);
      });
    }

    // Popover Giãn cách chữ & dòng (Canva Spacing) gắn đúng vị trí dưới nút, tự bù html { zoom: 80% }
    const btnSpacingPop = document.getElementById('btnOpenSpacingPopover');
    const spacingPop = document.getElementById('spacingToolbarPopover');
    const btnCloseSpacingPop = document.getElementById('btnCloseSpacingPopover');
    if (btnSpacingPop && spacingPop) {
      btnSpacingPop.addEventListener('click', (e) => {
        e.stopPropagation();
        const isHidden = spacingPop.style.display === 'none' || !spacingPop.style.display;
        if (isHidden) {
          const rect = btnSpacingPop.getBoundingClientRect();
          const rootZoom = parseFloat(window.getComputedStyle(document.documentElement).zoom) || 1;
          const fixedViewportW = window.innerWidth / rootZoom;
          const topPos = (rect.bottom / rootZoom) + 6;
          const leftPos = Math.max(12, Math.min(fixedViewportW - 270, rect.left / rootZoom));
          spacingPop.style.top = `${Math.round(topPos)}px`;
          spacingPop.style.left = `${Math.round(leftPos)}px`;
          spacingPop.style.display = 'block';
          btnSpacingPop.classList.add('active');
        } else {
          spacingPop.style.display = 'none';
          btnSpacingPop.classList.remove('active');
        }
      });
    }
    if (btnCloseSpacingPop && spacingPop) {
      btnCloseSpacingPop.addEventListener('click', () => {
        spacingPop.style.display = 'none';
        btnSpacingPop?.classList.remove('active');
      });
    }

    // Giãn cách chữ (Letter Spacing — batching Undo + hỗ trợ toàn cục)
    const sliderLetterS = document.getElementById('sliderLetterSpacing');
    const inputLetterSNum = document.getElementById('inputLetterSpacingNum');

    function updateLetterSpacingAll(val, isFromSlider = false) {
      const clamped = Math.max(-2, Math.min(10, parseFloat(val)));
      if (sliderLetterS) sliderLetterS.value = clamped;
      if (inputLetterSNum) inputLetterSNum.value = clamped;
      applyGlobalOrSelectedTypography('letterSpacing', clamped, isFromSlider);
    }

    if (sliderLetterS) {
      sliderLetterS.addEventListener('mousedown', beginTypoBatch);
      sliderLetterS.addEventListener('input', (e) => updateLetterSpacingAll(e.target.value, true));
      sliderLetterS.addEventListener('change', commitTypoBatch);
    }

    if (inputLetterSNum) {
      inputLetterSNum.addEventListener('focus', beginTypoBatch);
      inputLetterSNum.addEventListener('input', (e) => {
        const parsed = parseFloat(e.target.value);
        if (!isNaN(parsed)) updateLetterSpacingAll(parsed, true);
      });
      inputLetterSNum.addEventListener('change', commitTypoBatch);
      inputLetterSNum.addEventListener('blur', commitTypoBatch);
    }

    // Khoảng cách dòng (Line Height — batching Undo + hỗ trợ toàn cục)
    const sliderLineH = document.getElementById('sliderLineHeight');
    const inputLineHNum = document.getElementById('inputLineHeightNum');

    function updateLineHeightAll(val, isFromSlider = false) {
      const clamped = Math.max(1.0, Math.min(2.5, parseFloat(val)));
      if (sliderLineH) sliderLineH.value = clamped;
      if (inputLineHNum) inputLineHNum.value = clamped.toFixed(1);
      applyGlobalOrSelectedTypography('lineHeight', clamped, isFromSlider);
    }

    if (sliderLineH) {
      sliderLineH.addEventListener('mousedown', beginTypoBatch);
      sliderLineH.addEventListener('input', (e) => updateLineHeightAll(e.target.value, true));
      sliderLineH.addEventListener('change', commitTypoBatch);
    }

    if (inputLineHNum) {
      inputLineHNum.addEventListener('focus', beginTypoBatch);
      inputLineHNum.addEventListener('input', (e) => {
        const parsed = parseFloat(e.target.value);
        if (!isNaN(parsed)) updateLineHeightAll(parsed, true);
      });
      inputLineHNum.addEventListener('change', commitTypoBatch);
      inputLineHNum.addEventListener('blur', commitTypoBatch);
    }

    // 3.4. Màu chủ đề (Canva Style Popover - Tham khảo ảnh 3)
    const btnOpenColorPop = document.getElementById('btnOpenThemeColorPopover');
    const btnQuickEye = document.getElementById('btnQuickEyedropper');
    const colorPopover = document.getElementById('themeColorPopover');
    const btnCloseColorPop = document.getElementById('btnCloseColorPopover');
    const tabSolid = document.getElementById('tabSolidColor');
    const btnToggleInlinePicker = document.getElementById('btnToggleInlinePicker');
    const hueSlider = document.getElementById('popoverHueSlider');
    const gradientBox = document.getElementById('popoverGradientBox');
    const gradientPointer = document.getElementById('gradientPointer');
    const inputHex = document.getElementById('inputCustomThemeColorHex');
    const previewDot = document.getElementById('canvaCurrentColorSwatch');
    const paletteDots = document.querySelectorAll('#sbColorPalette .color-swatch-dot');

    function toggleColorPopover(e) {
      if (e) e.stopPropagation();
      if (!colorPopover) return;
      const isHidden = colorPopover.style.display === 'none' || !colorPopover.style.display;
      colorPopover.style.display = isHidden ? 'block' : 'none';
      if (btnToggleInlinePicker) btnToggleInlinePicker.classList.toggle('active', isHidden);
    }

    if (btnOpenColorPop) btnOpenColorPop.addEventListener('click', toggleColorPopover);
    if (btnToggleInlinePicker) btnToggleInlinePicker.addEventListener('click', toggleColorPopover);

    // Áp dụng màu chủ đề 1 chạm chuẩn TopCV + Canva (không cần thanh xác nhận rườm rà; hỗ trợ Undo)
    let dragColorBeforeSnap = null;

    function applyCanvaColor(hex, opts = {}) {
      let cleanHex = String(hex || '').trim();
      if (!cleanHex.startsWith('#')) cleanHex = '#' + cleanHex;
      cleanHex = cleanHex.toUpperCase();
      if (!/^#[0-9A-F]{6}$/.test(cleanHex)) return;

      if (inputHex) inputHex.value = cleanHex.replace('#', '');
      if (previewDot) previewDot.style.background = cleanHex;

      paletteDots.forEach(d => {
        d.classList.toggle('active', (d.dataset.color || '').toUpperCase() === cleanHex);
      });

      const isLiveDrag = opts.isLiveDrag === true;
      const beforeSnap = isLiveDrag ? null : takeSnapshot();

      const selIds = Array.isArray(appState.selectedElementIds) ? appState.selectedElementIds : [];
      const el = getSelectedElement();
      if (el || selIds.length > 0) {
        if (el && el.type === 'shape' && selIds.length <= 1) {
          applyFormattingToSelected('fill', cleanHex, { skipUndo: isLiveDrag });
        } else {
          applyFormattingToSelected('color', cleanHex, { skipUndo: isLiveDrag });
        }
      } else if (window.CanvasTemplatesRegistry?.applyDocumentTheme && appState.documentData) {
        appState.theme = window.CanvasTemplatesRegistry.applyDocumentTheme(
          appState.documentData,
          appState.theme,
          { primaryColor: cleanHex }
        );
        renderA4Pages();
        if (!isLiveDrag && beforeSnap) {
          pushUndoSnapshot(beforeSnap);
          setSaveStatus('dirty');
        }
      }
    }

    Studio.cancelPendingThemeColor = function () {};

    let isDraggingGradient = false;
    function pickFromGradient(e) {
      if (!gradientBox) return;
      const rect = gradientBox.getBoundingClientRect();
      if (rect.width <= 0 || rect.height <= 0) return;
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
      applyCanvaColor(hex, { isLiveDrag: true });
    }

    if (gradientBox) {
      gradientBox.addEventListener('mousedown', (e) => {
        isDraggingGradient = true;
        dragColorBeforeSnap = takeSnapshot();
        pickFromGradient(e);
      });
      window.addEventListener('mousemove', (e) => {
        if (isDraggingGradient) pickFromGradient(e);
      });
      window.addEventListener('mouseup', () => {
        if (isDraggingGradient) {
          isDraggingGradient = false;
          if (dragColorBeforeSnap) {
            pushUndoSnapshot(dragColorBeforeSnap);
            dragColorBeforeSnap = null;
            setSaveStatus('dirty');
          }
        }
      });
    }

    if (hueSlider && gradientBox) {
      hueSlider.addEventListener('mousedown', () => {
        dragColorBeforeSnap = takeSnapshot();
      });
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
      hueSlider.addEventListener('change', () => {
        if (dragColorBeforeSnap) {
          pushUndoSnapshot(dragColorBeforeSnap);
          dragColorBeforeSnap = null;
          setSaveStatus('dirty');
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

    // 3.5. Hình nền trang CV (hỗ trợ màu phẳng, CSS Mesh Gradient & SVG Vector)
    const bgPresetBoxes = document.querySelectorAll('.sb-bg-presets .bg-preset-box');
    bgPresetBoxes.forEach(box => {
      box.addEventListener('click', () => {
        bgPresetBoxes.forEach(b => b.classList.remove('active'));
        box.classList.add('active');
        const bg = box.dataset.bg || '#ffffff';
        const pages = appState.documentData?.pages || [];
        const applyAll = document.getElementById('chkBgApplyAllPages')?.checked !== false;
        const targetPages = applyAll
          ? pages
          : pages.filter(p => p.id === appState.activePageId);

        if (targetPages.length > 0) {
          const beforeSnap = takeSnapshot();
          targetPages.forEach(pg => {
            pg.background = bg;
            const surface = document.getElementById(`surface_${pg.id}`);
            if (surface) surface.style.background = bg;
          });
          if (appState.theme) appState.theme.backgroundColor = bg;
          pushUndoSnapshot(beforeSnap);
          setSaveStatus('dirty');
        }
      });
    });

    // 4. Tab Thêm mục: Tìm kiếm mục CV (lọc đồng thời cả nhóm Chưa sử dụng & Đã sử dụng)
    const searchBlocksSidebar = document.getElementById('inputSearchBlocksSidebar');
    if (searchBlocksSidebar) {
      searchBlocksSidebar.addEventListener('input', (e) => {
        const raw = (e.target.value || '').toLowerCase().trim();
        const normQuery = raw.normalize('NFD').replace(/[\u0300-\u036f]/g, '');
        const cards = document.querySelectorAll('#blocksCatalogList .topcv-block-card, #blocksUsedCatalogList .topcv-block-card, #blocksCatalogList .block-card-compact');
        cards.forEach(card => {
          const title = (card.querySelector('.topcv-block-title, .block-compact-title, .block-card-title')?.textContent || '').toLowerCase();
          const normTitle = title.normalize('NFD').replace(/[\u0300-\u036f]/g, '');
          const matched = !normQuery || title.includes(raw) || normTitle.includes(normQuery);
          card.style.display = matched ? 'flex' : 'none';
        });
      });
    }

    // Helper tạo ảnh kéo trong suốt 1x1 để Live Drag Ghost Preview trên trang A4 hiển thị sắc nét không bị đè
    let blankDragImg = null;
    function getTransparentDragImage() {
      if (!blankDragImg && typeof document !== 'undefined') {
        const c = document.createElement('canvas');
        c.width = 1;
        c.height = 1;
        blankDragImg = c;
      }
      return blankDragImg;
    }

    function prepareStudioDragStart(e, payload, onStarted) {
      window.__SMARTCV_ACTIVE_DRAG = payload;
      try {
        e.dataTransfer.setData('application/json', JSON.stringify(payload));
        e.dataTransfer.effectAllowed = 'copy';
        const img = getTransparentDragImage();
        if (img && typeof e.dataTransfer.setDragImage === 'function') {
          e.dataTransfer.setDragImage(img, 0, 0);
        }
      } catch (err) {}
      if (typeof onStarted === 'function') {
        requestAnimationFrame(onStarted);
      }
    }
    window.__SMARTCV_PREPARE_DRAG = prepareStudioDragStart;

    // 4.1. Dropdown Tiêu đề H1-H6 (hỗ trợ cả click lẫn kéo thả trực tiếp kèm Live Preview)
    const btnHeadingDropdown = document.getElementById('btnRibbonInsertHeading') || document.getElementById('btnDropdownHeading');
    // Helper đóng toàn bộ popover đồ họa (Tiêu đề / Hình dạng / Đường kẻ) trước khi mở menu mới
    const graphicsPopoverMenus = ['headingLevelMenu', 'canvaShapesMenu', 'canvaLinesMenu'];
    function closeAllGraphicsPopovers() {
      graphicsPopoverMenus.forEach(id => {
        const m = document.getElementById(id);
        if (m) {
          m.style.display = 'none';
          m.classList.remove('is-floating-popover');
        }
      });
    }

    // Mở popover dạng position:fixed theo tọa độ nút bấm để thoải mái tràn ra ngoài mép sidebar, không bị cắt
    function toggleGraphicsPopover(triggerBtn, menuEl) {
      if (!triggerBtn || !menuEl) return;
      const wasVisible = menuEl.style.display === 'block';
      closeAllGraphicsPopovers();
      if (wasVisible) return;

      menuEl.classList.add('is-floating-popover');
      menuEl.style.display = 'block';
      const rect = triggerBtn.getBoundingClientRect();
      const menuW = menuEl.offsetWidth || 268;
      const menuH = menuEl.offsetHeight || 220;
      const left = Math.max(12, Math.min(rect.left, window.innerWidth - menuW - 16));
      let top = rect.bottom + 8;
      if (top + menuH > window.innerHeight - 16) {
        top = Math.max(72, rect.top - menuH - 8);
      }
      menuEl.style.left = `${Math.round(left)}px`;
      menuEl.style.top = `${Math.round(top)}px`;
    }

    // Tự động đóng popover khi cuộn sidebar
    const sidebarBodyForPopover = document.querySelector('.sidebar-panel-body');
    if (sidebarBodyForPopover) {
      sidebarBodyForPopover.addEventListener('scroll', closeAllGraphicsPopovers, { passive: true });
    }

    const headingMenu = document.getElementById('headingLevelMenu');
    if (btnHeadingDropdown && headingMenu) {
      btnHeadingDropdown.addEventListener('click', (e) => {
        e.stopPropagation();
        toggleGraphicsPopover(btnHeadingDropdown, headingMenu);
      });
      btnHeadingDropdown.addEventListener('dragstart', (e) => {
        prepareStudioDragStart(e, { kind: 'preset-heading-level', level: 'h2', fontSize: 22, fontWeight: 'bold' }, closeAllGraphicsPopovers);
      });
    }

    const headingChoices = document.querySelectorAll('.btn-heading-choice');
    headingChoices.forEach(btn => {
      btn.addEventListener('dragstart', (e) => {
        e.stopPropagation();
        prepareStudioDragStart(e, {
          kind: 'preset-heading-level',
          level: btn.dataset.level || 'h2',
          fontSize: parseInt(btn.dataset.size, 10) || 22,
          fontWeight: btn.dataset.weight || 'bold'
        }, () => {
          if (headingMenu) headingMenu.style.display = 'none';
        });
      });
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

    // Kéo thả thẻ Đoạn văn vào trang A4 kèm Live Preview
    const btnParagraphCard = document.getElementById('btnRibbonInsertParagraph');
    if (btnParagraphCard) {
      btnParagraphCard.addEventListener('dragstart', (e) => {
        prepareStudioDragStart(e, { kind: 'preset-text', presetKey: 'body' });
      });
    }

    // 4.2. Hình dạng & Đường kẻ: mở màn hình chi tiết Full Panel kiểu Canva (tách riêng Đường kẻ & Hình dạng)
    const btnShapesDropdown = document.getElementById('btnDropdownShapes');
    if (btnShapesDropdown) {
      btnShapesDropdown.addEventListener('click', (e) => {
        e.stopPropagation();
        closeAllGraphicsPopovers();
        openGraphicsLibrary('shapes');
      });
      btnShapesDropdown.addEventListener('dragstart', (e) => {
        prepareStudioDragStart(e, { kind: 'preset-shape-kind', shapeKind: 'rectangle' }, closeAllGraphicsPopovers);
      });
    }

    const btnLinesDropdown = document.getElementById('btnDropdownLines');
    if (btnLinesDropdown) {
      btnLinesDropdown.addEventListener('click', (e) => {
        e.stopPropagation();
        closeAllGraphicsPopovers();
        openGraphicsLibrary('lines');
      });
      btnLinesDropdown.addEventListener('dragstart', (e) => {
        prepareStudioDragStart(e, { kind: 'preset-line-style', lineStyle: 'solid', strokeWidth: 2 }, closeAllGraphicsPopovers);
      });
    }

    // (Đoạn văn đã gắn duy nhất 1 lần ở bindRibbonToolbarControls; Tải ảnh đã gắn duy nhất 1 lần ở studio-io.js)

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
      const shapesMenuEl = document.getElementById('canvaShapesMenu');
      const linesMenuEl = document.getElementById('canvaLinesMenu');
      if (shapesMenuEl && !shapesMenuEl.contains(e.target) && (!btnShapesDropdown || !btnShapesDropdown.contains(e.target))) {
        shapesMenuEl.style.display = 'none';
      }
      if (linesMenuEl && !linesMenuEl.contains(e.target) && (!btnLinesDropdown || !btnLinesDropdown.contains(e.target))) {
        linesMenuEl.style.display = 'none';
      }
      if (spacingPop && !spacingPop.contains(e.target) && (!btnSpacingPop || !btnSpacingPop.contains(e.target))) {
        spacingPop.style.display = 'none';
        btnSpacingPop?.classList.remove('active');
      }
    });

    // 5. Tab Bố cục & Quản lý Trang: Khay trang thu nhỏ
    const btnSbToggleThumb = document.getElementById('btnSbToggleThumbnails');
    if (btnSbToggleThumb) btnSbToggleThumb.addEventListener('click', () => toggleThumbnailsDrawer());

    // 6. Tab Đổi mẫu CV
    const btnOpenTplModal = document.getElementById('btnOpenFullTemplateModal');
    if (btnOpenTplModal) btnOpenTplModal.addEventListener('click', openChangeTemplateModal);

    // 7. Tab Trợ lý AI: Gọi thẳng hàm công khai openAiRewriteModal (tự xử lý cả trường hợp chưa chọn text)
    const btnSbAiRewrite = document.getElementById('btnSbAiRewriteBullet');
    if (btnSbAiRewrite) {
      btnSbAiRewrite.addEventListener('click', () => {
        if (typeof Studio.openAiRewriteModal === 'function') {
          Studio.openAiRewriteModal();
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
    const countBadge = document.getElementById('sbTemplatesCountBadge');
    if (countBadge) countBadge.textContent = `${templates.length} mẫu`;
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

    // Bảo vệ chống mất dữ liệu thật khi bấm nhầm nút "Nội dung mẫu" lúc đã chỉnh sửa CV cá nhân
    if (mode === 'sample' && !currentlyBlank && appState.metadata?.isSampleContent === false) {
      const ok = confirm('CV đang chứa nội dung bạn đã nhập. Bạn có chắc muốn nạp lại dữ liệu mẫu mặc định không? (Vẫn có thể hoàn tác bằng Ctrl+Z)');
      if (!ok) {
        syncDataModeSwitchUi();
        return;
      }
    }

    // Lưu lịch sử Undo để người dùng có thể Ctrl+Z ngay lập tức
    pushUndoSnapshot();

    if (mode === 'blank') {
      // Bảo toàn bản nháp hiện tại trong bộ nhớ phiên phòng trường hợp bấm nhầm
      appState.sessionContentBackup = {
        general: JSON.parse(JSON.stringify(appState.generalData || {})),
        sections: JSON.parse(JSON.stringify(appState.sectionsData || [])),
        wasSample: appState.metadata?.isSampleContent !== false
      };

      const blank = buildBlankStructureForTemplate(targetTpl);
      appState.generalData = blank.general;
      appState.sectionsData = blank.sections;
      appState.metadata = appState.metadata || {};
      appState.metadata.isSampleContent = false;
    } else {
      // Nếu vừa chuyển từ CV cá nhân sang Trống rồi bấm quay lại, ưu tiên khôi phục bản nháp phiên của người dùng
      if (currentlyBlank && appState.sessionContentBackup && appState.sessionContentBackup.wasSample === false) {
        appState.generalData = JSON.parse(JSON.stringify(appState.sessionContentBackup.general || {}));
        appState.sectionsData = JSON.parse(JSON.stringify(appState.sessionContentBackup.sections || []));
        appState.metadata = appState.metadata || {};
        appState.metadata.isSampleContent = false;
      } else if (targetTpl.sampleData && targetTpl.sampleData.general) {
        appState.generalData = JSON.parse(JSON.stringify(targetTpl.sampleData.general));
        appState.sectionsData = window.CanvasDataAdapter?.normalizeSectionsInput
          ? window.CanvasDataAdapter.normalizeSectionsInput(targetTpl.sampleData.sections)
          : [];
        appState.metadata = appState.metadata || {};
        appState.metadata.isSampleContent = true;
      } else if (appState.sessionContentBackup) {
        appState.generalData = JSON.parse(JSON.stringify(appState.sessionContentBackup.general || {}));
        appState.sectionsData = JSON.parse(JSON.stringify(appState.sessionContentBackup.sections || []));
      }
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
    syncSmartCvTitle(false);
    renderBlocksCatalog();
    if (typeof Studio.evaluateCvCompleteness === 'function') Studio.evaluateCvCompleteness();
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

  // Kiểm tra tập các mục CV đã tồn tại trên các trang hiện tại để lọc đúng "Mục chưa sử dụng"
  let showAllBlocksMode = false;
  function detectUsedBlockKeys() {
    const used = new Set();
    const pages = appState.documentData?.pages || [];
    const headingTexts = [];
    pages.forEach(p => {
      (p.elements || []).forEach(el => {
        if (el.isHidden) return;
        const target = (el.binding?.target || '').toLowerCase();
        if (target.startsWith('general.fullname') || target.startsWith('general.jobtitle')) used.add('header');
        if (target === 'general.summary') used.add('summary');
        if (target.includes('experience') || target.includes('work')) used.add('experience');
        if (target.includes('education')) used.add('education');
        if (target.includes('skill')) used.add('skills');
        if (target.includes('project')) used.add('projects');
        if (target.includes('cert')) used.add('certificates');
        if (target.includes('award')) used.add('awards');
        if (target.includes('activit')) used.add('activities');
        if (target.includes('lang')) used.add('languages');
        if (target.includes('ref')) used.add('references');
        if (target.includes('hobb') || target.includes('interest')) used.add('hobbies');

        // Chỉ quét fallback trên các phần tử tiêu đề mục (ngắn 1 dòng, không phải nội dung thân bài)
        // để tránh báo nhầm "Dự Án Nổi Bật: Đã có" khi thân bài Kinh nghiệm/Mục tiêu có chữ "dự án".
        if (el.type === 'text' && el.text && !target) {
          const clean = String(el.text).trim();
          const isShortSingleLine = clean.length >= 3 && clean.length <= 48 && !clean.includes('\n');
          const looksLikeHeading = el.fontRole === 'heading'
            || el.themeRole === 'primary'
            || String(el.fontWeight || '').toLowerCase() === 'bold'
            || Number(el.fontWeight) >= 600
            || clean === clean.toUpperCase();
          if (isShortSingleLine && looksLikeHeading) {
            headingTexts.push(clean.toLowerCase());
          }
        }
      });
    });

    const blob = headingTexts.join(' | ');
    if (/(mục tiêu|giới thiệu|tóm tắt|summary|objective)/i.test(blob)) used.add('summary');
    if (/(kinh nghiệm|experience|work history)/i.test(blob)) used.add('experience');
    if (/(học vấn|bằng cấp|education)/i.test(blob)) used.add('education');
    if (/(kỹ năng|skills)/i.test(blob)) used.add('skills');
    if (/(dự án|projects)/i.test(blob)) used.add('projects');
    if (/(chứng chỉ|certificates|certifications)/i.test(blob)) used.add('certificates');
    if (/(giải thưởng|danh hiệu|awards|honors)/i.test(blob)) used.add('awards');
    if (/(hoạt động|activities|volunteer)/i.test(blob)) used.add('activities');
    if (/(ngoại ngữ|languages)/i.test(blob)) used.add('languages');
    if (/(người tham chiếu|references)/i.test(blob)) used.add('references');
    if (/(sở thích|hobbies|interests)/i.test(blob)) used.add('hobbies');
    return used;
  }

  // Tạo thẻ mục CV phong cách TopCV (có tay nắm 6 chấm, hỗ trợ kéo thả & nhấp)
  function createTopCvBlockCard(template, isUsed) {
    const card = document.createElement('div');
    card.className = isUsed ? 'topcv-block-card is-used' : 'topcv-block-card';
    card.draggable = true;
    card.dataset.blockKey = template.key;
    card.title = isUsed
      ? `Mục ${template.name} đã có trên CV — nhấp hoặc kéo thả để chèn thêm bản sao`
      : `Nhấp hoặc kéo thả để thêm mục ${template.name}`;

    card.innerHTML = `
      <div class="topcv-block-icon"><i class="fa-solid ${template.icon}"></i></div>
      <div class="topcv-block-title">${template.name}</div>
      ${isUsed ? '<span class="topcv-used-badge">Đã có</span>' : ''}
      <span class="topcv-block-grip" aria-hidden="true"><i class="fa-solid fa-grip-vertical"></i></span>
    `;

    card.addEventListener('dragstart', (e) => {
      const payload = { kind: 'cv-block', templateKey: template.key };
      if (typeof window.__SMARTCV_PREPARE_DRAG === 'function') {
        window.__SMARTCV_PREPARE_DRAG(e, payload);
      } else {
        window.__SMARTCV_ACTIVE_DRAG = payload;
        e.dataTransfer.setData('application/json', JSON.stringify(payload));
        e.dataTransfer.effectAllowed = 'copy';
      }
    });

    card.addEventListener('click', () => {
      insertBlockIntoActivePage(template, null, null, appState.activePageId);
    });

    return card;
  }

  function renderBlocksCatalog() {
    const unusedList = document.getElementById('blocksCatalogList');
    const usedList = document.getElementById('blocksUsedCatalogList');
    const unusedCountEl = document.getElementById('blocksUnusedCount');
    const usedCountEl = document.getElementById('blocksUsedCount');
    if (!unusedList) return;

    const usedKeys = detectUsedBlockKeys();
    const unusedTemplates = cvBlockTemplates.filter(t => !usedKeys.has(t.key));
    const usedTemplates = cvBlockTemplates.filter(t => usedKeys.has(t.key));

    if (unusedCountEl) unusedCountEl.textContent = String(unusedTemplates.length);
    if (usedCountEl) usedCountEl.textContent = String(usedTemplates.length);

    // Render nhóm Mục chưa sử dụng
    unusedList.innerHTML = '';
    if (unusedTemplates.length === 0) {
      unusedList.innerHTML = '<div class="sb-icons-empty">CV của bạn đã có đầy đủ tất cả các mục chuẩn.</div>';
    } else {
      unusedTemplates.forEach(template => {
        unusedList.appendChild(createTopCvBlockCard(template, false));
      });
    }

    // Render nhóm Mục đã sử dụng
    if (usedList) {
      usedList.innerHTML = '';
      if (usedTemplates.length === 0) {
        usedList.innerHTML = '<div class="sb-icons-empty">Chưa có mục chuẩn nào được thêm vào trang CV.</div>';
      } else {
        usedTemplates.forEach(template => {
          usedList.appendChild(createTopCvBlockCard(template, true));
        });
      }
    }

    // Áp dụng lại từ khóa đang gõ nếu người dùng đang tìm kiếm
    const searchInput = document.getElementById('inputSearchBlocksSidebar');
    if (searchInput && searchInput.value.trim()) {
      searchInput.dispatchEvent(new Event('input'));
    }
  }

  // Trạng thái bộ lọc biểu tượng trong sub-tab Biểu tượng
  let activeIconCategory = 'all';

  // Render lưới biểu tượng có hỗ trợ lọc theo chủ đề & từ khóa tiếng Việt/Anh
  function renderIconsCatalog(category = activeIconCategory, query = '') {
    const iconsGrid = document.getElementById('sidebarSafeIconsGrid');
    if (!iconsGrid) return;

    const rawQuery = (query || '').toLowerCase().trim();
    const normQuery = rawQuery.normalize('NFD').replace(/[\u0300-\u036f]/g, '');

    const filtered = elementPresets.safeIcons.filter(item => {
      const catMatch = category === 'all' || item.cat === category;
      if (!catMatch) return false;
      if (!normQuery) return true;
      const haystack = `${item.label || ''} ${item.keywords || ''} ${item.iconClass || ''}`.toLowerCase();
      const normHaystack = haystack.normalize('NFD').replace(/[\u0300-\u036f]/g, '');
      return haystack.includes(rawQuery) || normHaystack.includes(normQuery);
    });

    iconsGrid.innerHTML = '';
    if (filtered.length === 0) {
      iconsGrid.innerHTML = '<div class="sb-icons-empty">Không tìm thấy biểu tượng phù hợp.</div>';
      return;
    }

    filtered.forEach(iconPreset => {
      const iconBtn = document.createElement('button');
      iconBtn.type = 'button';
      iconBtn.className = 'sb-icon-tile';
      iconBtn.draggable = true;
      iconBtn.title = `${iconPreset.label} — nhấp hoặc kéo thả vào CV`;
      iconBtn.setAttribute('aria-label', iconPreset.label);
      iconBtn.innerHTML = `<i class="${iconPreset.iconClass}"></i>`;

      iconBtn.addEventListener('dragstart', (e) => {
        const payload = { kind: 'preset-icon', iconClass: iconPreset.iconClass };
        if (typeof window.__SMARTCV_PREPARE_DRAG === 'function') {
          window.__SMARTCV_PREPARE_DRAG(e, payload);
        } else {
          window.__SMARTCV_ACTIVE_DRAG = payload;
          e.dataTransfer.setData('application/json', JSON.stringify(payload));
          e.dataTransfer.effectAllowed = 'copy';
        }
      });

      iconBtn.addEventListener('click', () => {
        insertIconPreset(iconPreset.iconClass, null, null, appState.activePageId);
        recordRecentIcon(iconPreset.iconClass, iconPreset.label);
      });

      iconsGrid.appendChild(iconBtn);
    });
  }

  // =========================================================================
  // LỊCH SỬ "SỬ DỤNG GẦN ĐÂY" (LƯU THEO TÀI KHOẢN QUA LOCALSTORAGE TRÊN MỌI CV)
  // =========================================================================
  const MAX_RECENT_ITEMS = 12;

  function getRecentStorageKey(bucket) {
    const uid = (typeof window !== 'undefined' && window.SMARTCV_CURRENT_USER_ID)
      ? String(window.SMARTCV_CURRENT_USER_ID)
      : 'guest';
    return `smartcv_recent_${bucket}_u${uid}`;
  }

  function loadRecentList(bucket) {
    try {
      const raw = window.localStorage.getItem(getRecentStorageKey(bucket));
      const parsed = raw ? JSON.parse(raw) : [];
      return Array.isArray(parsed) ? parsed : [];
    } catch {
      return [];
    }
  }

  function saveRecentList(bucket, items) {
    try {
      window.localStorage.setItem(getRecentStorageKey(bucket), JSON.stringify(items.slice(0, MAX_RECENT_ITEMS)));
    } catch { /* bỏ qua khi trình duyệt chặn storage */ }
  }

  function recordRecentGraphic(item) {
    if (!item || !item.kind) return;
    const key = item.kind === 'line'
      ? `line:${item.lineStyle || 'solid'}:${item.strokeWidth || 2}`
      : `shape:${item.shapeKind || 'rectangle'}`;
    const list = loadRecentList('graphics').filter(x => x && x.key !== key);
    list.unshift({ ...item, key });
    saveRecentList('graphics', list);
    renderRecentGraphics();
  }

  function recordRecentIcon(iconClass, label) {
    if (!iconClass) return;
    const matched = (Studio.safeIconsCatalog || []).find(i => i.iconClass === iconClass);
    const resolvedLabel = label || matched?.label || 'Biểu tượng';
    const list = loadRecentList('icons').filter(x => x && x.iconClass !== iconClass);
    list.unshift({ iconClass, label: resolvedLabel });
    saveRecentList('icons', list);
    renderRecentIcons();
  }

  function renderRecentGraphics() {
    const section = document.getElementById('recentGraphicsSection');
    const grid = document.getElementById('recentGraphicsGrid');
    const list = loadRecentList('graphics');

    if (section && grid) {
      if (list.length === 0) {
        section.style.display = 'none';
        grid.innerHTML = '';
      } else {
        section.style.display = 'block';
        grid.innerHTML = '';
        list.forEach(entry => grid.appendChild(createGraphicTileButton(entry, 'recent-graphic-tile', false)));
      }
    }

    const libView = document.getElementById('graphicsLibraryView');
    if (libView && libView.style.display !== 'none') {
      renderGraphicsLibrary();
    }
  }

  function createGraphicTileButton(entry, baseClass = 'graphics-tile', showLineLabel = false) {
    const tile = document.createElement('button');
    tile.type = 'button';
    tile.className = baseClass;
    tile.draggable = true;
    tile.title = `${entry.label || 'Đồ họa'} — nhấp hoặc kéo thả vào CV`;
    tile.setAttribute('aria-label', entry.label || 'Đồ họa');

    if (entry.kind === 'line') {
      tile.classList.add('is-line-tile');
      if (entry.lineStyle === 'vertical-line') tile.classList.add('is-vertical');
      const svgMarkup = typeof Studio.renderLineSvgMarkup === 'function'
        ? Studio.renderLineSvgMarkup(entry.lineStyle || 'solid', 'currentColor', entry.strokeWidth || 2, 220)
        : '<div class="line-sample solid-medium"></div>';
      tile.innerHTML = showLineLabel
        ? `${svgMarkup}<span class="graphics-line-label">${entry.label || ''}</span>`
        : svgMarkup;

      tile.addEventListener('dragstart', (e) => {
        const payload = { kind: 'preset-line-style', lineStyle: entry.lineStyle || 'solid', strokeWidth: entry.strokeWidth || 2 };
        if (typeof window.__SMARTCV_PREPARE_DRAG === 'function') window.__SMARTCV_PREPARE_DRAG(e, payload);
      });
      tile.addEventListener('click', () => {
        const linePreset = Studio.buildLinePresetByStyle(entry.lineStyle || 'solid', entry.strokeWidth || 2, appState.theme?.primaryColor || '#2563eb');
        insertShapePreset(linePreset, null, null, appState.activePageId);
        recordRecentGraphic({ kind: 'line', lineStyle: entry.lineStyle || 'solid', strokeWidth: entry.strokeWidth || 2, label: entry.label });
      });
    } else {
      const shapeKind = entry.shapeKind || entry.kind || 'rectangle';
      tile.innerHTML = typeof Studio.renderShapePreviewSvg === 'function'
        ? Studio.renderShapePreviewSvg(shapeKind)
        : '<i class="fa-solid fa-shapes"></i>';

      tile.addEventListener('dragstart', (e) => {
        const payload = { kind: 'preset-shape-kind', shapeKind };
        if (typeof window.__SMARTCV_PREPARE_DRAG === 'function') window.__SMARTCV_PREPARE_DRAG(e, payload);
      });
      tile.addEventListener('click', () => {
        const accentColor = appState.theme?.primaryColor || '#2563eb';
        const accentBg = appState.theme?.accentBgColor || '#eff6ff';
        const shapePreset = Studio.buildShapePresetByKind(shapeKind, accentColor, accentBg);
        insertShapePreset(shapePreset, null, null, appState.activePageId);
        recordRecentGraphic({ kind: 'shape', shapeKind, label: entry.label });
      });
    }

    return tile;
  }

  // =========================================================================
  // MÀN HÌNH CHI TIẾT FULL PANEL TÁCH RIÊNG: ĐƯỜNG KẺ | HÌNH DẠNG (+ DRILL-DOWN)
  // =========================================================================
  const graphicsLibState = {
    mode: 'shapes',
    activeGroupId: null,
    searchQuery: ''
  };

  const SHAPE_GROUPS_META = [
    { id: 'basic',   title: 'Hình dạng cơ bản' },
    { id: 'polygon', title: 'Đa giác & Khung thẻ' },
    { id: 'arrow',   title: 'Mũi tên & Tiến độ' },
    { id: 'star',    title: 'Ngôi sao & Huy hiệu' },
    { id: 'callout', title: 'Ghi chú & Bong bóng' },
    { id: 'decor',   title: 'Trang trí tinh tế' }
  ];

  const LINE_GROUPS_META = [
    { id: 'basic',     title: 'Đường kẻ cơ bản' },
    { id: 'decorated', title: 'Mũi tên & Điểm đầu cuối' },
    { id: 'divider',   title: 'Đường kẻ chia cột' }
  ];

  function openGraphicsLibrary(mode = 'shapes') {
    const overview = document.getElementById('graphicsOverviewView');
    const libView = document.getElementById('graphicsLibraryView');
    const subtabsNav = document.querySelector('#sidebarPane_blocks .blocks-subtabs-nav');
    if (!overview || !libView) return;

    graphicsLibState.mode = mode === 'lines' ? 'lines' : 'shapes';
    graphicsLibState.activeGroupId = null;
    graphicsLibState.searchQuery = '';

    const searchInput = document.getElementById('inputSearchGraphicsLib');
    if (searchInput) {
      searchInput.value = '';
      searchInput.placeholder = graphicsLibState.mode === 'lines'
        ? 'Tìm đường kẻ (VD: nét đứt, mũi tên, chấm tròn)...'
        : 'Tìm hình dạng (VD: sao, mũi tên, khung vòm, đám mây)...';
    }

    overview.style.display = 'none';
    libView.style.display = 'block';
    if (subtabsNav) subtabsNav.style.display = 'none';

    renderGraphicsLibrary();
  }

  function closeGraphicsLibrary() {
    if (graphicsLibState.activeGroupId) {
      graphicsLibState.activeGroupId = null;
      renderGraphicsLibrary();
      return;
    }
    const overview = document.getElementById('graphicsOverviewView');
    const libView = document.getElementById('graphicsLibraryView');
    const subtabsNav = document.querySelector('#sidebarPane_blocks .blocks-subtabs-nav');
    if (overview) overview.style.display = 'block';
    if (libView) libView.style.display = 'none';
    if (subtabsNav) subtabsNav.style.display = '';
  }

  function renderGraphicsLibrary() {
    const container = document.getElementById('graphicsLibrarySections');
    const titleEl = document.getElementById('graphicsLibraryTitle');
    if (!container) return;
    container.innerHTML = '';

    const q = (graphicsLibState.searchQuery || '').trim().toLowerCase();
    const isLinesMode = graphicsLibState.mode === 'lines';
    const activeGrpId = graphicsLibState.activeGroupId;

    const matchQuery = (item) => {
      if (!q) return true;
      const text = `${item.label || ''} ${item.keywords || ''} ${item.shapeKind || ''} ${item.lineStyle || ''}`.toLowerCase();
      return text.includes(q);
    };

    if (titleEl) {
      if (activeGrpId) {
        const metaList = isLinesMode ? LINE_GROUPS_META : SHAPE_GROUPS_META;
        const found = metaList.find(m => m.id === activeGrpId);
        titleEl.textContent = found ? found.title : (isLinesMode ? 'Đường kẻ' : 'Hình dạng');
      } else {
        titleEl.textContent = isLinesMode ? 'Đường kẻ' : 'Hình dạng';
      }
    }

    if (isLinesMode) {
      const linesAll = (Studio.linesCatalog || []).map(l => ({ ...l, kind: 'line' }));
      let rendered = 0;

      if (!q) {
        const recentLines = loadRecentList('graphics').filter(x => x.kind === 'line');
        if (recentLines.length > 0) {
          rendered++;
          appendGraphicsGroupSection(container, {
            id: 'recent-lines',
            title: 'Dùng gần đây',
            items: recentLines.slice(0, 4),
            isLineGroup: true,
            isRecent: true
          });
        }
      }

      LINE_GROUPS_META.forEach(meta => {
        const items = linesAll.filter(l => l.group === meta.id && matchQuery(l));
        if (items.length === 0) return;
        rendered++;
        appendGraphicsGroupSection(container, {
          id: meta.id,
          title: meta.title,
          items,
          isLineGroup: true
        });
      });

      if (rendered === 0) {
        container.innerHTML = '<div class="text-center text-muted small py-3">Không tìm thấy kiểu đường kẻ phù hợp.</div>';
      }
      return;
    }

    const shapesAll = (Studio.shapesCatalog || []).map(s => ({ ...s, shapeKind: s.kind, kind: 'shape' }));

    if (activeGrpId && !q) {
      const items = shapesAll.filter(s => s.group === activeGrpId);
      const grid = document.createElement('div');
      grid.className = 'graphics-shapes-grid is-detail-grid';
      items.forEach(item => grid.appendChild(createGraphicTileButton(item, 'graphics-tile', false)));
      container.appendChild(grid);
      return;
    }

    let rendered = 0;
    if (!q) {
      const recentShapes = loadRecentList('graphics').filter(x => x.kind !== 'line');
      if (recentShapes.length > 0) {
        rendered++;
        appendGraphicsGroupSection(container, {
          id: 'recent-shapes',
          title: 'Dùng gần đây',
          items: recentShapes.slice(0, 4),
          isLineGroup: false,
          isRecent: true
        });
      }
    }

    SHAPE_GROUPS_META.forEach(meta => {
      const items = shapesAll.filter(s => s.group === meta.id && matchQuery(s));
      if (items.length === 0) return;
      rendered++;
      appendGraphicsGroupSection(container, {
        id: meta.id,
        title: meta.title,
        items,
        isLineGroup: false,
        previewLimit: q ? items.length : 4,
        onSeeAll: (!q && items.length > 4) ? () => {
          graphicsLibState.activeGroupId = meta.id;
          renderGraphicsLibrary();
        } : null
      });
    });

    if (rendered === 0) {
      container.innerHTML = '<div class="text-center text-muted small py-3">Không tìm thấy hình dạng phù hợp.</div>';
    }
  }

  function appendGraphicsGroupSection(container, cfg) {
    const wrap = document.createElement('div');
    wrap.className = 'graphics-group';

    const head = document.createElement('div');
    head.className = 'graphics-group-head';

    const title = document.createElement('span');
    title.className = 'graphics-group-title';
    title.textContent = cfg.title;
    head.appendChild(title);

    if (cfg.isRecent) {
      const clearBtn = document.createElement('button');
      clearBtn.type = 'button';
      clearBtn.className = 'recent-clear-btn';
      clearBtn.textContent = 'Xóa';
      clearBtn.addEventListener('click', () => {
        const keep = loadRecentList('graphics').filter(x => cfg.isLineGroup ? x.kind !== 'line' : x.kind === 'line');
        saveRecentList('graphics', keep);
        renderRecentGraphics();
      });
      head.appendChild(clearBtn);
    } else if (typeof cfg.onSeeAll === 'function') {
      const seeAllBtn = document.createElement('button');
      seeAllBtn.type = 'button';
      seeAllBtn.className = 'graphics-see-all-btn';
      seeAllBtn.textContent = `Xem tất cả (${cfg.items.length})`;
      seeAllBtn.addEventListener('click', cfg.onSeeAll);
      head.appendChild(seeAllBtn);
    }

    wrap.appendChild(head);

    const grid = document.createElement('div');
    grid.className = cfg.isLineGroup ? 'graphics-lines-grid' : 'graphics-shapes-grid';
    const limit = cfg.previewLimit || cfg.items.length;
    cfg.items.slice(0, limit).forEach(item => {
      grid.appendChild(createGraphicTileButton(item, 'graphics-tile', !!cfg.isLineGroup));
    });

    wrap.appendChild(grid);
    container.appendChild(wrap);
  }

  function renderRecentIcons() {
    const section = document.getElementById('recentIconsSection');
    const grid = document.getElementById('recentIconsGrid');
    if (!section || !grid) return;

    const list = loadRecentList('icons');
    if (list.length === 0) {
      section.style.display = 'none';
      grid.innerHTML = '';
      return;
    }

    section.style.display = 'block';
    grid.innerHTML = '';

    list.forEach(entry => {
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = 'sb-icon-tile';
      btn.draggable = true;
      btn.title = `${entry.label || 'Biểu tượng'} — nhấp hoặc kéo thả vào CV`;
      btn.setAttribute('aria-label', entry.label || 'Biểu tượng');
      btn.innerHTML = `<i class="${entry.iconClass}"></i>`;

      btn.addEventListener('dragstart', (e) => {
        const payload = { kind: 'preset-icon', iconClass: entry.iconClass };
        if (typeof window.__SMARTCV_PREPARE_DRAG === 'function') window.__SMARTCV_PREPARE_DRAG(e, payload);
      });
      btn.addEventListener('click', () => {
        insertIconPreset(entry.iconClass, null, null, appState.activePageId);
        recordRecentIcon(entry.iconClass, entry.label);
      });

      grid.appendChild(btn);
    });
  }

  function bindGraphicsLibraryControls() {
    const btnBack = document.getElementById('btnBackGraphicsOverview');
    if (btnBack && !btnBack.dataset.bound) {
      btnBack.dataset.bound = '1';
      btnBack.addEventListener('click', () => closeGraphicsLibrary());
    }
    const searchInput = document.getElementById('inputSearchGraphicsLib');
    if (searchInput && !searchInput.dataset.bound) {
      searchInput.dataset.bound = '1';
      searchInput.addEventListener('input', (e) => {
        graphicsLibState.searchQuery = e.target.value || '';
        renderGraphicsLibrary();
      });
    }
  }

  function bindRecentUsedControls() {
    const btnClearGraphics = document.getElementById('btnClearRecentGraphics');
    if (btnClearGraphics && !btnClearGraphics.dataset.bound) {
      btnClearGraphics.dataset.bound = '1';
      btnClearGraphics.addEventListener('click', () => {
        saveRecentList('graphics', []);
        renderRecentGraphics();
      });
    }
    const btnClearIcons = document.getElementById('btnClearRecentIcons');
    if (btnClearIcons && !btnClearIcons.dataset.bound) {
      btnClearIcons.dataset.bound = '1';
      btnClearIcons.addEventListener('click', () => {
        saveRecentList('icons', []);
        renderRecentIcons();
      });
    }
    renderRecentGraphics();
    renderRecentIcons();
    bindGraphicsLibraryControls();
  }

  // Gắn sự kiện chuyển 3 sub-tab (Mục CV / Đồ họa / Biểu tượng) và bộ lọc biểu tượng (chạy 1 lần)
  function bindBlocksSubtabsAndIconFilters() {
    const pane = document.getElementById('sidebarPane_blocks');
    if (!pane || pane.dataset.subtabsBound) return;
    pane.dataset.subtabsBound = '1';
    bindRecentUsedControls();

    const subtabBtns = pane.querySelectorAll('.blocks-subtab-btn[data-blocks-subtab]');
    subtabBtns.forEach(btn => {
      btn.addEventListener('click', () => {
        const target = btn.dataset.blocksSubtab;
        subtabBtns.forEach(b => {
          const isActive = b === btn;
          b.classList.toggle('active', isActive);
          b.setAttribute('aria-selected', isActive ? 'true' : 'false');
        });
        pane.querySelectorAll('.blocks-subpane').forEach(sp => {
          sp.classList.toggle('active', sp.id === `blocksSubpane_${target}`);
        });
      });
    });

    // Chip lọc chủ đề biểu tượng
    const chipContainer = document.getElementById('iconCategoryChips');
    const iconSearchInput = document.getElementById('inputSearchIconsSidebar');
    if (chipContainer) {
      chipContainer.querySelectorAll('.icon-cat-chip').forEach(chip => {
        chip.addEventListener('click', () => {
          activeIconCategory = chip.dataset.iconCat || 'all';
          chipContainer.querySelectorAll('.icon-cat-chip').forEach(c => c.classList.toggle('active', c === chip));
          renderIconsCatalog(activeIconCategory, iconSearchInput ? iconSearchInput.value : '');
        });
      });
    }

    // Ô tìm kiếm biểu tượng
    if (iconSearchInput) {
      iconSearchInput.addEventListener('input', (e) => {
        renderIconsCatalog(activeIconCategory, e.target.value);
      });
    }
  }

  // Render nội dung Tab Thêm mục (Khối CV TopCV + 48 Biểu tượng có phân nhóm)
  function renderRightPanelContent() {
    bindBlocksSubtabsAndIconFilters();
    renderBlocksCatalog();
    const iconSearchInput = document.getElementById('inputSearchIconsSidebar');
    renderIconsCatalog(activeIconCategory, iconSearchInput ? iconSearchInput.value : '');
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
  // Ẩn nút tab "Thuộc tính" trên rail trái khi không chọn khung nào; tự quay về tab Thiết kế nếu đang mở
  function togglePropertiesTabVisibility(hasSelection) {
    const layersBtn = document.querySelector('.sidebar-rail .rail-btn[data-sidebar-tab="layers"]');
    if (!layersBtn) return;

    layersBtn.classList.toggle('d-none', !hasSelection);
    if (!hasSelection && layersBtn.classList.contains('active')) {
      const fallbackBtn = document.querySelector('.sidebar-rail .rail-btn[data-sidebar-tab="design"]');
      if (fallbackBtn) {
        fallbackBtn.click();
      }
    }
  }

  function syncInspectorWithSelectedElement() {
    const el = getSelectedElement();
    togglePropertiesTabVisibility(Boolean(el));

    const emptyState = document.getElementById('inspectorEmptyState');
    const content = document.getElementById('inspectorContent');
    if (!emptyState || !content) return;

    if (!el) {
      emptyState.style.display = 'block';
      content.style.display = 'none';
      return;
    }

    emptyState.style.display = 'none';
    content.style.display = 'block';

    // Cập nhật nhãn nhận diện phần tử đang chọn (Văn bản / Hình dạng / Đường kẻ / Hình ảnh / Biểu tượng)
    const badgeEl = document.getElementById('inspectorSelectedBadge');
    if (badgeEl) {
      let typeIcon = 'fa-vector-square';
      let typeLabel = 'Phần tử';
      if (el.type === 'text') {
        typeIcon = 'fa-font';
        const snippet = String(el.text || '').replace(/\s+/g, ' ').trim();
        typeLabel = snippet ? `Văn bản: ${snippet.slice(0, 18)}${snippet.length > 18 ? '…' : ''}` : 'Ô văn bản';
      } else if (el.type === 'shape') {
        const isLine = (el.shapeType || '').toLowerCase() === 'line';
        typeIcon = isLine ? 'fa-minus' : 'fa-shapes';
        typeLabel = isLine ? 'Đường kẻ' : 'Hình dạng';
      } else if (el.type === 'image') {
        typeIcon = 'fa-image';
        typeLabel = 'Hình ảnh';
      } else if (el.type === 'icon') {
        typeIcon = 'fa-icons';
        typeLabel = 'Biểu tượng';
      }
      badgeEl.innerHTML = `<i class="fa-solid ${typeIcon} text-primary me-1"></i> ${typeLabel.replace(/</g, '&lt;').replace(/>/g, '&gt;')}`;
    }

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

    // Phần định dạng hình khối (mọi shape: rectangle, circle, line, triangle, diamond, star)
    const shapeSection = document.getElementById('inspectorShapeStyles');
    if (shapeSection) {
      if (el.type === 'shape') {
        shapeSection.style.display = 'block';
        const inputRad = document.getElementById('propInputRadius');
        const inputStroke = document.getElementById('propInputStrokeWidth');
        const inputStrokeCol = document.getElementById('propInputStrokeColor');
        const textStrokeCol = document.getElementById('propTextStrokeColor');
        if (inputRad) {
          inputRad.value = el.borderRadius || 0;
          inputRad.disabled = isLocked;
        }
        if (inputStroke) {
          inputStroke.value = el.strokeWidth !== undefined ? el.strokeWidth : 1;
          inputStroke.disabled = isLocked;
        }
        const safeStroke = (el.stroke && el.stroke.startsWith('#')) ? el.stroke : '#94a3b8';
        if (inputStrokeCol) {
          inputStrokeCol.value = safeStroke;
          inputStrokeCol.disabled = isLocked;
        }
        if (textStrokeCol) textStrokeCol.textContent = safeStroke.toUpperCase();
      } else {
        shapeSection.style.display = 'none';
      }
    }

    // Phần định dạng ảnh (Avatar tròn / Bo góc / Object-Fit / Căn tâm chân dung / Viền / Thay ảnh)
    const imgSection = document.getElementById('inspectorImageStyles');
    if (imgSection) {
      if (el.type === 'image') {
        imgSection.style.display = 'block';
        const imgRad = document.getElementById('propImgRadius');
        const imgFit = document.getElementById('propImgObjectFit');
        const imgSW = document.getElementById('propImgStrokeWidth');
        const imgSC = document.getElementById('propImgStrokeColor');
        if (imgRad) { imgRad.value = el.borderRadius || 0; imgRad.disabled = isLocked; }
        if (imgFit) { imgFit.value = el.objectFit || 'cover'; imgFit.disabled = isLocked; }
        if (imgSW) { imgSW.value = el.strokeWidth || 0; imgSW.disabled = isLocked; }
        if (imgSC) { imgSC.value = (el.stroke && el.stroke.startsWith('#')) ? el.stroke : '#2563eb'; imgSC.disabled = isLocked; }
        const curPos = (el.objectPosition || '50% 50%').trim();
        document.querySelectorAll('#inspectorImgFocusGroup .btn-img-focus').forEach(b => {
          b.disabled = isLocked;
          b.classList.toggle('active', (b.dataset.imgPos || '') === curPos);
        });
      } else {
        imgSection.style.display = 'none';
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
        if (node) {
          const poly = node.querySelector('svg polygon');
          if (poly) {
            poly.setAttribute('stroke-width', String(el.strokeWidth * 1.5));
          } else if (el.shapeType === 'line') {
            const bar = node.firstElementChild;
            if (bar) bar.style.borderTopWidth = `${Math.max(1, el.strokeWidth)}px`;
          } else {
            node.style.borderWidth = `${el.strokeWidth}px`;
          }
        }
      }
    });

    // Màu viền hình khối (Shape Stroke Color)
    const inpStrokeCol = document.getElementById('propInputStrokeColor');
    const txtStrokeCol = document.getElementById('propTextStrokeColor');
    if (inpStrokeCol) {
      inpStrokeCol.addEventListener('focus', startPropertyEdit);
      inpStrokeCol.addEventListener('input', (e) => {
        const el = getSelectedElement();
        if (!el || el.type !== 'shape' || el.isLocked || isPageLocked(appState.selectedPageId)) return;
        const col = e.target.value;
        el.stroke = col;
        if (txtStrokeCol) txtStrokeCol.textContent = col.toUpperCase();
        const node = document.getElementById(`node_${el.id}`);
        if (node) {
          const poly = node.querySelector('svg polygon');
          if (poly) {
            poly.setAttribute('stroke', col);
          } else if (el.shapeType === 'line') {
            const bar = node.firstElementChild;
            if (bar) bar.style.borderTopColor = col;
          } else {
            node.style.borderColor = col;
          }
        }
      });
      inpStrokeCol.addEventListener('change', commitPropertyEdit);
    }

    // Các nút Căn chỉnh & Phân bố đối tượng (Align & Distribute)
    document.querySelectorAll('.btn-align-tool').forEach(btn => {
      btn.addEventListener('click', () => {
        const mode = btn.dataset.align;
        if (mode && typeof Studio.alignSelectedElements === 'function') {
          Studio.alignSelectedElements(mode);
        }
      });
    });

    // Thuộc tính Ảnh (Avatar tròn / Bo góc / Object-Fit / Viền / Thay ảnh)
    attachField('propImgRadius', (el, val) => {
      if (el.type === 'image') {
        el.borderRadius = Math.max(0, val);
        const img = document.querySelector(`#node_${el.id} img`);
        if (img) img.style.borderRadius = `${el.borderRadius}px`;
      }
    });
    attachField('propImgStrokeWidth', (el, val) => {
      if (el.type === 'image') {
        el.strokeWidth = Math.max(0, val);
        if (!el.stroke) el.stroke = '#2563eb';
        const img = document.querySelector(`#node_${el.id} img`);
        if (img) img.style.border = el.strokeWidth > 0 ? `${el.strokeWidth}px solid ${el.stroke}` : 'none';
      }
    });
    const selImgFit = document.getElementById('propImgObjectFit');
    if (selImgFit) {
      selImgFit.addEventListener('change', (e) => {
        const el = getSelectedElement();
        if (!el || el.type !== 'image' || el.isLocked) return;
        const beforeSnap = takeSnapshot();
        el.objectFit = e.target.value;
        const img = document.querySelector(`#node_${el.id} img`);
        if (img) img.style.objectFit = el.objectFit;
        pushUndoSnapshot(beforeSnap);
        setSaveStatus('dirty');
      });
    }
    const inpImgStrokeCol = document.getElementById('propImgStrokeColor');
    if (inpImgStrokeCol) {
      inpImgStrokeCol.addEventListener('focus', startPropertyEdit);
      inpImgStrokeCol.addEventListener('input', (e) => {
        const el = getSelectedElement();
        if (!el || el.type !== 'image' || el.isLocked) return;
        el.stroke = e.target.value;
        const img = document.querySelector(`#node_${el.id} img`);
        if (img && (el.strokeWidth || 0) > 0) img.style.borderColor = el.stroke;
      });
      inpImgStrokeCol.addEventListener('change', commitPropertyEdit);
    }
    const btnMakeCircle = document.getElementById('btnImgMakeCircle');
    if (btnMakeCircle) {
      btnMakeCircle.addEventListener('click', () => {
        const el = getSelectedElement();
        if (!el || el.type !== 'image' || el.isLocked) return;
        const beforeSnap = takeSnapshot();
        const side = Math.min(el.width, el.height);
        el.width = side;
        el.height = side;
        el.borderRadius = Math.round(side / 2);
        pushUndoSnapshot(beforeSnap);
        renderA4Pages();
        selectElement(el.id, appState.selectedPageId);
        setSaveStatus('dirty');
      });
    }
    const btnInspReplaceImg = document.getElementById('btnInspectorReplaceImg');
    if (btnInspReplaceImg) {
      btnInspReplaceImg.addEventListener('click', () => {
        const el = getSelectedElement();
        const fileInput = document.getElementById('assetImageUploadInput');
        if (el && el.type === 'image' && !el.isLocked && fileInput) {
          appState.pendingReplaceImageId = el.id;
          fileInput.value = '';
          fileInput.click();
        }
      });
    }

    // Các nút Căn tâm khung ảnh chân dung (Trên / Giữa / Dưới / Trái / Phải)
    document.querySelectorAll('#inspectorImgFocusGroup .btn-img-focus').forEach(btn => {
      btn.addEventListener('click', () => {
        const el = getSelectedElement();
        if (!el || el.type !== 'image' || el.isLocked || isPageLocked(appState.selectedPageId)) return;
        const pos = btn.dataset.imgPos || '50% 50%';
        const beforeSnap = takeSnapshot();
        el.objectPosition = pos;
        const img = document.querySelector(`#node_${el.id} img`);
        if (img) img.style.objectPosition = pos;
        document.querySelectorAll('#inspectorImgFocusGroup .btn-img-focus').forEach(b => {
          b.classList.toggle('active', b === btn);
        });
        pushUndoSnapshot(beforeSnap);
        setSaveStatus('dirty');
      });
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


  // ========================================================
  // 17. TÍNH NĂNG CHUẨN TOPCV & CANVA: XEM TRƯỚC A4, PHÍM TẮT, NHÂN BẢN THEO JD
  // ========================================================
  function togglePreviewMode(forceState = null) {
    const next = forceState !== null ? !!forceState : !appState.isPreviewMode;
    appState.isPreviewMode = next;
    document.body.classList.toggle('studio-preview-mode', next);
    const exitBar = document.getElementById('previewModeExitBar');
    if (exitBar) exitBar.style.display = next ? 'flex' : 'none';
    if (next) {
      clearSelection();
    }
  }

  function bindStudioExtras() {
    // 1. Chế độ Xem trước A4 sạch (Preview Mode)
    const btnPreview = document.getElementById('btnTogglePreviewMode');
    const btnExitPreview = document.getElementById('btnExitPreviewMode');
    const btnPreviewPrint = document.getElementById('btnPreviewPrintNow');
    if (btnPreview) btnPreview.addEventListener('click', () => togglePreviewMode(true));
    if (btnExitPreview) btnExitPreview.addEventListener('click', () => togglePreviewMode(false));
    if (btnPreviewPrint) {
      btnPreviewPrint.addEventListener('click', () => {
        if (typeof Studio.openExportPdfModal === 'function') {
          Studio.openExportPdfModal();
        } else {
          window.print();
        }
      });
    }

    // 1.1. Modal Xuất PDF chuẩn Canva (chọn trang xuất thẳng qua Playwright Server, không dùng window.print)
    const modalExport = document.getElementById('modalExportPdfStudio');
    const modalFullPreview = document.getElementById('modalPdfFullPreview');
    const btnCloseExport = document.getElementById('btnCloseExportPdfModal');
    const btnCloseFullPreview = document.getElementById('btnClosePdfFullPreview');
    const btnDownloadFromFullPreview = document.getElementById('btnDownloadFromFullPreview');
    const btnServerExport = document.getElementById('btnServerExportPdf');
    const btnTogglePreview = document.getElementById('btnToggleExportPreview');
    const exportPreviewViewport = document.getElementById('exportPreviewViewport');
    const exportPreviewIndicator = document.getElementById('exportPreviewPageIndicator');
    const pdfSinglePageNav = document.getElementById('pdfSinglePageNav');
    const btnPdfPrevPage = document.getElementById('btnPdfPrevPage');
    const btnPdfNextPage = document.getElementById('btnPdfNextPage');
    const btnPdfViewAllSelected = document.getElementById('btnPdfViewAllSelected');
    const btnPdfZoomOut = document.getElementById('btnPdfPreviewZoomOut');
    const btnPdfZoomIn = document.getElementById('btnPdfPreviewZoomIn');
    const pdfZoomValEl = document.getElementById('pdfPreviewZoomVal');
    const pagesGrid = document.getElementById('exportPagesCheckGrid');
    const filenameInput = document.getElementById('inputExportPdfFilename');
    const summaryEl = document.getElementById('exportSelectedSummary');
    const currentPageLabel = document.getElementById('exportCurrentPageLabel');
    let previewScale = 1.0;
    let previewFocusPageNum = null; // null = xem tất cả trang đang tích; số >= 1 = xem đúng trang vừa click

    function cloneCleanA4Surface(pageId, scale) {
      const surfaceEl = document.getElementById(`surface_${pageId}`);
      if (!surfaceEl) return null;
      const cloned = surfaceEl.cloneNode(true);
      cloned.removeAttribute('id');
      cloned.classList.remove('show-grid', 'show-print-margins');
      cloned.style.position = 'relative';
      cloned.style.width = '794px';
      cloned.style.height = '1123px';
      cloned.style.transformOrigin = 'top left';
      cloned.style.transform = `scale(${scale})`;
      cloned.style.pointerEvents = 'none';
      // Gỡ khung chọn/tay cầm biên tập nhưng giữ nguyên nội dung hiển thị khớp 100% với bản PDF in
      cloned.querySelectorAll('.canvas-element.selected').forEach(n => n.classList.remove('selected'));
      cloned.querySelectorAll('.resize-handle, .rotate-handle, .element-floating-bar, .marquee-selection-box').forEach(n => n.remove());
      cloned.querySelectorAll('[contenteditable]').forEach(n => n.removeAttribute('contenteditable'));
      return cloned;
    }

    function renderExportPdfPreview() {
      if (!exportPreviewViewport || !modalFullPreview || modalFullPreview.style.display !== 'flex') return;
      const pages = appState.documentData?.pages || [];
      let targetPages = [];

      if (previewFocusPageNum && previewFocusPageNum >= 1 && previewFocusPageNum <= pages.length) {
        targetPages = [{ pageNum: previewFocusPageNum, page: pages[previewFocusPageNum - 1] }];
        if (pdfSinglePageNav) pdfSinglePageNav.classList.toggle('is-active', pages.length > 1);
        if (btnPdfPrevPage) btnPdfPrevPage.disabled = previewFocusPageNum <= 1;
        if (btnPdfNextPage) btnPdfNextPage.disabled = previewFocusPageNum >= pages.length;
      } else {
        previewFocusPageNum = null;
        if (pdfSinglePageNav) pdfSinglePageNav.classList.remove('is-active');
        const selectedNums = getSelectedExportPageNumbers() || [];
        targetPages = selectedNums
          .map(num => ({ pageNum: num, page: pages[num - 1] }))
          .filter(item => !!item.page);
      }

      exportPreviewViewport.innerHTML = '';
      if (pdfZoomValEl) pdfZoomValEl.textContent = `${Math.round(previewScale * 100)}%`;

      if (targetPages.length === 0) {
        if (exportPreviewIndicator) exportPreviewIndicator.textContent = '0 trang';
        exportPreviewViewport.innerHTML = '<div style="color:#94a3b8;font-size:14px;padding:48px 16px;text-align:center;">Chọn ít nhất 1 trang để xem trước bản in A4.</div>';
        return;
      }

      if (exportPreviewIndicator) {
        exportPreviewIndicator.textContent = previewFocusPageNum
          ? `Trang ${previewFocusPageNum} / ${pages.length}`
          : `${targetPages.length} trang`;
      }

      const scaledW = Math.round(794 * previewScale);
      const scaledH = Math.round(1123 * previewScale);

      targetPages.forEach(item => {
        const wrap = document.createElement('div');
        wrap.className = 'pdf-preview-page-wrap';

        const tag = document.createElement('div');
        tag.className = 'pdf-preview-page-tag';
        tag.textContent = `Trang ${item.pageNum} (A4 · 210 × 297 mm)`;
        wrap.appendChild(tag);

        const slot = document.createElement('div');
        slot.className = 'pdf-preview-a4-slot force-light-card';
        slot.style.width = `${scaledW}px`;
        slot.style.height = `${scaledH}px`;

        const cloned = cloneCleanA4Surface(item.page.id, previewScale);
        if (cloned) slot.appendChild(cloned);

        wrap.appendChild(slot);
        exportPreviewViewport.appendChild(wrap);
      });
    }

    function openFullExportPreview(focusPageNum = null) {
      if (!modalFullPreview) return;
      previewFocusPageNum = (typeof focusPageNum === 'number' && focusPageNum >= 1) ? focusPageNum : null;
      modalFullPreview.style.display = 'flex';
      exportPreviewViewport.scrollTop = 0;
      renderExportPdfPreview();
    }

    function closeFullExportPreview() {
      if (modalFullPreview) modalFullPreview.style.display = 'none';
    }

    function closeExportPdfModal() {
      if (modalExport) modalExport.style.display = 'none';
      closeFullExportPreview();
    }
    Studio.closeExportPdfModal = closeExportPdfModal;

    function getSelectedExportPageNumbers() {
      if (!pagesGrid) return null;
      const checked = Array.from(pagesGrid.querySelectorAll('input[type="checkbox"]:checked'));
      return checked.map(c => parseInt(c.dataset.pageNum || '0', 10)).filter(n => n > 0);
    }
    Studio.getSelectedExportPageNumbers = getSelectedExportPageNumbers;

    function restorePrintPageFilters() {
      const slots = Array.from(document.querySelectorAll('.a4-page-card-slot'));
      slots.forEach((slot, idx) => {
        slot.classList.remove('print-excluded');
        const isLast = idx === slots.length - 1;
        slot.classList.toggle('is-last-page', isLast);
        const card = slot.querySelector('.a4-page-card');
        if (card) card.classList.toggle('is-last-page', isLast);
      });
      document.querySelectorAll('.page-insert-divider').forEach(d => d.classList.remove('print-excluded'));
    }
    Studio.restorePrintPageFilters = restorePrintPageFilters;

    function updateExportSummary() {
      if (!pagesGrid || !summaryEl) return;
      const checked = pagesGrid.querySelectorAll('input[type="checkbox"]:checked');
      const total = pagesGrid.querySelectorAll('input[type="checkbox"]').length;
      if (checked.length === 0) {
        summaryEl.textContent = 'Vui lòng chọn ít nhất 1 trang';
        if (btnServerExport) btnServerExport.disabled = true;
      } else if (checked.length === total) {
        summaryEl.textContent = `Tất cả ${total} trang`;
        if (btnServerExport) btnServerExport.disabled = false;
      } else {
        const nums = Array.from(checked).map(c => c.dataset.pageNum).join(', ');
        summaryEl.textContent = `Đã chọn ${checked.length}/${total} trang (Trang ${nums})`;
        if (btnServerExport) btnServerExport.disabled = false;
      }
      renderExportPdfPreview();
    }

    function syncCheckboxesByScope(scope) {
      if (!pagesGrid) return;
      pagesGrid.querySelectorAll('.export-page-tile').forEach(tile => {
        const cb = tile.querySelector('input[type="checkbox"]');
        if (!cb) return;
        if (scope === 'all') cb.checked = true;
        else if (scope === 'current') cb.checked = (cb.value === appState.activePageId);
        tile.classList.toggle('checked', cb.checked);
      });
      updateExportSummary();
    }

    function renderExportPagesGrid() {
      if (!pagesGrid) return;
      const pages = appState.documentData?.pages || [];
      const activeIdx = Math.max(0, pages.findIndex(p => p.id === appState.activePageId));
      if (currentPageLabel) currentPageLabel.textContent = `Trang hiện tại (Trang ${activeIdx + 1})`;

      pagesGrid.innerHTML = '';
      const thumbW = 120;
      const thumbH = 170;
      const thumbScale = thumbW / 794;
      const scaleX = thumbW / 794;
      const scaleY = thumbH / 1123;

      pages.forEach((pg, idx) => {
        const pageNum = idx + 1;
        const cbId = `exportPageCb_${pageNum}`;
        const tile = document.createElement('div');
        tile.className = 'export-page-tile checked';

        const cb = document.createElement('input');
        cb.type = 'checkbox';
        cb.id = cbId;
        cb.value = pg.id;
        cb.dataset.pageNum = String(pageNum);
        cb.checked = true;
        cb.title = `Chọn xuất Trang ${pageNum}`;

        // Khung Live Preview thu nhỏ thực tế của trang CV — click để xem toàn bộ trang đó
        const mini = document.createElement('div');
        mini.className = 'export-page-mini force-light-card';
        mini.style.backgroundColor = pg.background || '#ffffff';
        mini.title = `Nhấn để xem toàn bộ Trang ${pageNum}`;

        const clonedLive = cloneCleanA4Surface(pg.id, thumbScale);
        if (clonedLive) {
          mini.appendChild(clonedLive);
        } else {
          // Fallback nhẹ nếu DOM trang chưa kịp dựng
          (pg.elements || []).forEach(el => {
            if (el.isHidden) return;
            const m = document.createElement('div');
            m.style.position = 'absolute';
            m.style.left = `${Math.round((el.x || 0) * scaleX)}px`;
            m.style.top = `${Math.round((el.y || 0) * scaleY)}px`;
            m.style.width = `${Math.max(2, Math.round((el.width || 20) * scaleX))}px`;
            m.style.height = `${Math.max(1, Math.round((el.height || 8) * scaleY))}px`;
            m.style.backgroundColor = el.type === 'shape' ? (el.fill && el.fill !== 'transparent' ? el.fill : (el.stroke || '#cbd5e1')) : (el.color || '#64748b');
            m.style.opacity = '0.75';
            mini.appendChild(m);
          });
        }

        const overlay = document.createElement('div');
        overlay.className = 'export-page-zoom-overlay';
        overlay.innerHTML = '<span class="export-page-zoom-pill"><i class="fa-solid fa-magnifying-glass-plus"></i> Xem trang</span>';
        mini.appendChild(overlay);

        mini.addEventListener('click', (e) => {
          e.stopPropagation();
          openFullExportPreview(pageNum);
        });

        const lbl = document.createElement('label');
        lbl.className = 'export-page-label';
        lbl.htmlFor = cbId;
        lbl.textContent = `Trang ${pageNum}`;

        cb.addEventListener('change', () => {
          tile.classList.toggle('checked', cb.checked);
          const customRadio = document.querySelector('input[name="exportPageScope"][value="custom"]');
          if (customRadio) customRadio.checked = true;
          updateExportSummary();
        });

        tile.appendChild(cb);
        tile.appendChild(mini);
        tile.appendChild(lbl);
        pagesGrid.appendChild(tile);
      });

      const allRadio = document.querySelector('input[name="exportPageScope"][value="all"]');
      if (allRadio) allRadio.checked = true;
      updateExportSummary();
    }

    async function loadMyCanvasResumesForExport() {
      if (!myCvsList) return;
      myCvsList.innerHTML = '<div class="text-center py-4 text-muted" style="font-size: 13px;"><i class="fa-solid fa-spinner fa-spin me-1"></i> Đang tải danh sách CV của bạn...</div>';
      try {
        const res = await fetch('/api/canvas-studio/my-list');
        const data = await res.json();
        if (!res.ok || !data.success || !Array.isArray(data.items) || data.items.length === 0) {
          myCvsList.innerHTML = '<div class="text-center py-4 text-muted" style="font-size: 13px;">Chưa có bản CV Canvas nào khác trong tài khoản.</div>';
          return;
        }
        myCvsList.innerHTML = '';
        data.items.forEach(cv => {
          const isCur = Number(cv.resumeId) === Number(appState.documentId || appState.resumeId);
          const row = document.createElement('div');
          row.className = `export-cv-row${isCur ? ' is-current' : ''}`;

          const info = document.createElement('div');
          info.className = 'export-cv-info';
          const titleDiv = document.createElement('div');
          titleDiv.className = 'export-cv-title';
          titleDiv.textContent = cv.title + (isCur ? ' (Đang mở)' : '');
          const metaDiv = document.createElement('div');
          metaDiv.className = 'export-cv-meta';
          const decodeEnt = (s) => String(s || '').replace(/&amp;/g, '&').replace(/&lt;/g, '<').replace(/&gt;/g, '>').replace(/&quot;/g, '"').replace(/&#39;/g, "'");
          const parts = [];
          if (cv.jobTitle) parts.push(decodeEnt(cv.jobTitle));
          if (cv.targetCompanyName) parts.push(decodeEnt(cv.targetCompanyName));
          parts.push(`${cv.pageCount || 1} trang`);
          metaDiv.textContent = parts.join(' • ');
          info.appendChild(titleDiv);
          info.appendChild(metaDiv);

          const acts = document.createElement('div');
          acts.className = 'export-cv-actions';
          if (isCur) {
            const btnThisPrint = document.createElement('button');
            btnThisPrint.type = 'button';
            btnThisPrint.className = 'btn-export-cv-act primary';
            btnThisPrint.innerHTML = '<i class="fa-solid fa-print"></i> Chọn trang in';
            btnThisPrint.addEventListener('click', () => {
              document.getElementById('btnExportTabPages')?.click();
            });
            acts.appendChild(btnThisPrint);
          } else {
            const linkEdit = document.createElement('a');
            linkEdit.href = `/Resume/Studio/${cv.resumeId}`;
            linkEdit.className = 'btn-export-cv-act';
            linkEdit.innerHTML = '<i class="fa-solid fa-pen"></i> Mở sửa';
            const linkPrint = document.createElement('a');
            linkPrint.href = `/Resume/Studio/${cv.resumeId}?autoprint=1`;
            linkPrint.target = '_blank';
            linkPrint.className = 'btn-export-cv-act primary';
            linkPrint.innerHTML = '<i class="fa-solid fa-print"></i> In nhanh';
            acts.appendChild(linkEdit);
            acts.appendChild(linkPrint);
          }

          row.appendChild(info);
          row.appendChild(acts);
          myCvsList.appendChild(row);
        });
      } catch (err) {
        myCvsList.innerHTML = '<div class="text-center py-4 text-danger" style="font-size: 13px;">Không thể tải danh sách CV. Vui lòng thử lại.</div>';
      }
    }

    function openExportPdfModal() {
      if (!modalExport) return;
      renderExportPagesGrid();
      if (filenameInput) {
        const defaultName = typeof Studio.sanitizeDocTitleForPrint === 'function'
          ? Studio.sanitizeDocTitleForPrint(appState.generalData?.fullName, appState.generalData?.jobTitle)
          : (appState.title || 'SmartCV');
        filenameInput.value = defaultName;
      }
      modalExport.style.display = 'flex';
    }
    Studio.openExportPdfModal = openExportPdfModal;

    document.querySelectorAll('input[name="exportPageScope"]').forEach(r => {
      r.addEventListener('change', (e) => syncCheckboxesByScope(e.target.value));
    });

    if (btnTogglePreview) {
      btnTogglePreview.addEventListener('click', () => openFullExportPreview(null));
    }
    if (btnPdfPrevPage) {
      btnPdfPrevPage.addEventListener('click', () => {
        if (previewFocusPageNum && previewFocusPageNum > 1) {
          previewFocusPageNum--;
          renderExportPdfPreview();
        }
      });
    }
    if (btnPdfNextPage) {
      btnPdfNextPage.addEventListener('click', () => {
        const total = (appState.documentData?.pages || []).length;
        if (previewFocusPageNum && previewFocusPageNum < total) {
          previewFocusPageNum++;
          renderExportPdfPreview();
        }
      });
    }
    if (btnPdfViewAllSelected) {
      btnPdfViewAllSelected.addEventListener('click', () => {
        previewFocusPageNum = null;
        renderExportPdfPreview();
      });
    }
    if (btnCloseFullPreview) {
      btnCloseFullPreview.addEventListener('click', closeFullExportPreview);
    }
    if (modalFullPreview) {
      modalFullPreview.addEventListener('click', (e) => {
        if (e.target === modalFullPreview) closeFullExportPreview();
      });
    }
    if (btnPdfZoomOut) {
      btnPdfZoomOut.addEventListener('click', () => {
        previewScale = Math.max(0.6, +(previewScale - 0.1).toFixed(2));
        renderExportPdfPreview();
      });
    }
    if (btnPdfZoomIn) {
      btnPdfZoomIn.addEventListener('click', () => {
        previewScale = Math.min(1.5, +(previewScale + 0.1).toFixed(2));
        renderExportPdfPreview();
      });
    }
    if (btnDownloadFromFullPreview && btnServerExport) {
      btnDownloadFromFullPreview.addEventListener('click', () => {
        closeFullExportPreview();
        btnServerExport.click();
      });
    }

    if (btnCloseExport) btnCloseExport.addEventListener('click', closeExportPdfModal);
    if (modalExport) {
      modalExport.addEventListener('click', (e) => {
        if (e.target === modalExport) closeExportPdfModal();
      });
    }

    // Kích hoạt nút "Tải xuống PDF" gọi API Playwright Server-side (/api/canvas-studio/export-pdf/{id})
    const exportProgressBox = document.getElementById('exportPdfProgressBox');
    if (btnServerExport) {
      btnServerExport.addEventListener('click', async () => {
        const selectedPages = getSelectedExportPageNumbers();
        if (!selectedPages || selectedPages.length === 0) {
          alert('Vui lòng chọn ít nhất 1 trang để xuất PDF.');
          return;
        }

        const resumeId = appState.documentId || appState.resumeId || window.CANVAS_STUDIO_CONFIG?.resumeId;
        if (!resumeId) {
          alert('Không xác định được mã hồ sơ CV.');
          return;
        }

        const rawName = (filenameInput?.value || '').trim() || 'SmartCV';
        const safeFileName = rawName.replace(/[\\/:*?"<>|]+/g, '_').replace(/\.pdf$/i, '') || 'SmartCV';

        btnServerExport.disabled = true;
        if (exportProgressBox) exportProgressBox.style.display = 'flex';

        try {
          // Tự động đồng bộ thay đổi chưa lưu lên server trước khi Playwright render PrintRender
          if (appState.saveStatus === 'dirty' && typeof saveDocumentToServer === 'function') {
            await saveDocumentToServer(false);
          }

          const csrfToken = document.querySelector('meta[name="csrf-token"]')?.getAttribute('content')
            || document.querySelector('input[name="__RequestVerificationToken"]')?.value
            || '';

          const res = await fetch(`/api/canvas-studio/export-pdf/${resumeId}`, {
            method: 'POST',
            headers: {
              'Content-Type': 'application/json',
              'RequestVerificationToken': csrfToken
            },
            body: JSON.stringify({
              selectedPages: selectedPages,
              fileName: safeFileName
            })
          });

          const contentType = res.headers.get('content-type') || '';
          if (!res.ok || !contentType.includes('application/pdf')) {
            const errJson = await res.json().catch(() => null);
            throw new Error(errJson?.message || `Xuất PDF thất bại (HTTP ${res.status}).`);
          }

          const blob = await res.blob();
          const blobUrl = URL.createObjectURL(blob);
          const link = document.createElement('a');
          link.href = blobUrl;
          link.download = `${safeFileName}.pdf`;
          document.body.appendChild(link);
          link.click();
          link.remove();
          setTimeout(() => URL.revokeObjectURL(blobUrl), 2500);

          if (typeof Studio.markCanvasAsExported === 'function') {
            await Studio.markCanvasAsExported();
          }
          closeExportPdfModal();
        } catch (err) {
          console.error('[CanvasStudio] Lỗi xuất PDF server:', err);
          alert(err?.message || 'Không thể tải xuống PDF. Vui lòng thử lại.');
        } finally {
          if (exportProgressBox) exportProgressBox.style.display = 'none';
          btnServerExport.disabled = false;
        }
      });
    }

    // 2. Bảng hướng dẫn Phím tắt (?)
    const btnShortcuts = document.getElementById('btnOpenShortcutsModal');
    const modalShortcuts = document.getElementById('modalShortcutsStudio');
    const btnCloseShortcuts = document.getElementById('btnCloseShortcutsModal');
    if (btnShortcuts && modalShortcuts) {
      btnShortcuts.addEventListener('click', () => { modalShortcuts.style.display = 'flex'; });
      modalShortcuts.addEventListener('click', (e) => {
        if (e.target === modalShortcuts) modalShortcuts.style.display = 'none';
      });
    }
    if (btnCloseShortcuts && modalShortcuts) {
      btnCloseShortcuts.addEventListener('click', () => { modalShortcuts.style.display = 'none'; });
    }

    // 3. Nhân bản CV 2 chế độ (Tạo bản CV mới hoặc Trang tiếp theo — /api/canvas-studio/ai/tailor-clone)
    const btnTailor = document.getElementById('btnSbTailorForJob');
    const modalTailor = document.getElementById('modalTailorJdStudio');
    const btnCloseTailor = document.getElementById('btnCloseTailorModal');
    const btnCancelTailor = document.getElementById('btnCancelTailorModal');
    const btnSubmitTailor = document.getElementById('btnSubmitTailorModal');
    const jobSelect = document.getElementById('tailorJobSelect');
    const roleInput = document.getElementById('tailorTargetRoleInput');
    const titleInput = document.getElementById('tailorVersionTitle');
    const titleWrap = document.getElementById('tailorTitleWrap');
    const useAiSwitch = document.getElementById('tailorUseAiSwitch');
    const newInfoWrap = document.getElementById('tailorNewInfoWrap');
    const newInfoInput = document.getElementById('tailorNewInfoNotes');
    const loadingBox = document.getElementById('tailorLoadingBox');
    const errBox = document.getElementById('tailorErrorMsg');

    let loadedJobsCache = null;
    let tailorPageIndices = [0];

    const renderTailorPageScope = () => {
      if (typeof Studio.renderAiPageScopeBar === 'function') {
        Studio.renderAiPageScopeBar('tailorPageScopeBar', tailorPageIndices, (nextIndices) => {
          tailorPageIndices = nextIndices;
          renderTailorPageScope();
        }, { label: 'Trang nguồn:' });
      }
    };

    function closeTailorModal() {
      if (modalTailor) modalTailor.style.display = 'none';
      if (errBox) errBox.style.display = 'none';
      if (loadingBox) loadingBox.style.display = 'none';
    }

    if (btnCloseTailor) btnCloseTailor.addEventListener('click', closeTailorModal);
    if (btnCancelTailor) btnCancelTailor.addEventListener('click', closeTailorModal);
    if (modalTailor) {
      modalTailor.addEventListener('click', (e) => {
        if (e.target === modalTailor) closeTailorModal();
      });
    }

    function syncDestModeUi() {
      const dest = document.querySelector('input[name="tailorDestinationMode"]:checked')?.value || 'new_resume';
      if (titleWrap) titleWrap.style.display = dest === 'new_resume' ? 'block' : 'none';
      renderTailorPageScope();
    }
    document.querySelectorAll('input[name="tailorDestinationMode"]').forEach(r => {
      r.addEventListener('change', syncDestModeUi);
    });

    if (useAiSwitch && newInfoWrap) {
      useAiSwitch.addEventListener('change', () => {
        newInfoWrap.style.display = useAiSwitch.checked ? 'block' : 'none';
      });
    }

    if (jobSelect) {
      jobSelect.addEventListener('change', () => {
        const opt = jobSelect.options[jobSelect.selectedIndex];
        if (opt && opt.value) {
          const jTitle = opt.dataset.jobTitle || '';
          const cName = opt.dataset.companyName || '';
          if (roleInput) roleInput.value = jTitle;
          if (titleInput) titleInput.value = `CV ${jTitle}${cName ? ' - ' + cName : ''}`.slice(0, 120);
        }
      });
    }

    if (btnTailor && modalTailor) {
      btnTailor.addEventListener('click', async () => {
        if (errBox) errBox.style.display = 'none';
        if (titleInput) titleInput.value = `${(appState.title || 'CV Canvas').replace(/^CV Canvas:\s*/i, '')} (Phiên bản mới)`;
        tailorPageIndices = [typeof Studio.getActivePageIndex === 'function' ? Studio.getActivePageIndex() : 0];
        syncDestModeUi();
        modalTailor.style.display = 'flex';

        if (!loadedJobsCache && jobSelect) {
          jobSelect.innerHTML = '<option value="">-- Đang tải danh sách việc làm... --</option>';
          try {
            const res = await fetch('/Resume/GetAvailableJobs');
            const json = await res.json();
            loadedJobsCache = (json.success && Array.isArray(json.data)) ? json.data : [];
          } catch {
            loadedJobsCache = [];
          }
          jobSelect.innerHTML = '<option value="">-- Tự nhập vị trí mục tiêu --</option>';
          loadedJobsCache.forEach(j => {
            const opt = document.createElement('option');
            opt.value = j.jobId;
            opt.dataset.jobTitle = j.title || '';
            opt.dataset.companyName = j.companyName || '';
            opt.textContent = `${j.title} — ${j.companyName}`;
            jobSelect.appendChild(opt);
          });
        }
      });
    }

    if (btnSubmitTailor) {
      btnSubmitTailor.addEventListener('click', async () => {
        const destMode = document.querySelector('input[name="tailorDestinationMode"]:checked')?.value || 'new_resume';
        const useAi = useAiSwitch ? useAiSwitch.checked : true;
        const verTitle = (titleInput?.value || '').trim();
        const targetRole = (roleInput?.value || '').trim();
        const newNotes = (newInfoInput?.value || '').trim();

        if (destMode === 'new_resume' && !verTitle) {
          if (errBox) { errBox.textContent = 'Vui lòng nhập tên phiên bản CV mới.'; errBox.style.display = 'block'; }
          return;
        }
        if (useAi && !targetRole && !newNotes && !(jobSelect && jobSelect.value)) {
          if (errBox) { errBox.textContent = 'Hãy chọn việc làm, nhập vị trí mục tiêu mới hoặc nhập kỹ năng/dự án mới để AI điều chỉnh (hoặc tắt công tắc AI để sao chép nguyên mẫu).'; errBox.style.display = 'block'; }
          return;
        }

        if (errBox) errBox.style.display = 'none';
        if (loadingBox) loadingBox.style.display = 'block';
        btnSubmitTailor.disabled = true;

        try {
          if ((appState.saveStatus === 'dirty' || appState.isSaving) && typeof saveDocumentToServer === 'function') {
            await saveDocumentToServer(false);
          }

          const selOpt = jobSelect && jobSelect.value ? jobSelect.options[jobSelect.selectedIndex] : null;
          const cleanSelected = typeof Studio.normalizePageIndices === 'function'
            ? Studio.normalizePageIndices(tailorPageIndices)
            : tailorPageIndices;
          const totalPages = (appState.documentData?.pages || []).length;
          const targetDocId = appState.documentId || appState.resumeId;
          const csrfToken = document.querySelector('meta[name="csrf-token"]')?.getAttribute('content') || '';

          const res = await fetch(`/api/canvas-studio/ai/tailor-clone/${targetDocId}`, {
            method: 'POST',
            headers: {
              'Content-Type': 'application/json',
              'RequestVerificationToken': csrfToken
            },
            body: JSON.stringify({
              destinationMode: destMode,
              newTitle: verTitle || null,
              targetRole: targetRole || null,
              targetJobId: selOpt && selOpt.value ? parseInt(selOpt.value, 10) : null,
              newInfoNotes: newNotes || null,
              useAiTailor: useAi,
              sourcePageIndex: cleanSelected[0] || 0,
              onlySelectedPage: destMode === 'new_resume' && cleanSelected.length < totalPages,
              selectedPageIndices: cleanSelected
            })
          });

          const data = await res.json().catch(() => ({}));
          if (!res.ok || !data.success) {
            throw new Error(data.message || 'Không thể tạo phiên bản CV mới.');
          }

          closeTailorModal();

          if (data.mode === 'new_resume' && data.redirectUrl) {
            window.location.href = data.redirectUrl;
            return;
          }

          const rawNewPages = Array.isArray(data.newPagesData) && data.newPagesData.length > 0
            ? data.newPagesData
            : (data.newPageData ? [data.newPageData] : []);

          if (data.mode === 'next_page' && rawNewPages.length > 0) {
            pushUndoSnapshot();
            appState.documentData = appState.documentData || { width: 794, height: 1123, pages: [] };

            let firstAddedPage = null;
            rawNewPages.forEach(rawPg => {
              let runtimeNewPage = rawPg;
              if (window.CanvasDataAdapter?.toRuntimeState) {
                const adapted = window.CanvasDataAdapter.toRuntimeState({
                  designDocument: { pages: [rawPg] },
                  general: {},
                  sections: []
                });
                if (adapted?.documentData?.pages?.[0]) {
                  runtimeNewPage = adapted.documentData.pages[0];
                }
              }
              runtimeNewPage.pageIndex = appState.documentData.pages.length + 1;
              appState.documentData.pages.push(runtimeNewPage);
              if (!firstAddedPage) firstAddedPage = runtimeNewPage;
            });

            if (firstAddedPage) {
              appState.activePageId = firstAddedPage.id;
              renderA4Pages();
              setActivePage(firstAddedPage.id);
              updatePageCounter();
              if (typeof window.cycleMockSaveState === 'function') window.cycleMockSaveState('dirty');
              if (typeof Studio.evaluateCvCompleteness === 'function') Studio.evaluateCvCompleteness();

              setTimeout(() => {
                const card = document.getElementById(`a4Card_${firstAddedPage.id}`) ||
                             document.querySelector(`.a4-page-card[data-page-id="${firstAddedPage.id}"]`);
                if (card && typeof card.scrollIntoView === 'function') {
                  card.scrollIntoView({ behavior: 'smooth', block: 'start' });
                }
              }, 80);

              if (typeof saveDocumentToServer === 'function') {
                await saveDocumentToServer(false);
              }
            }
          }
        } catch (err) {
          if (errBox) { errBox.textContent = err.message; errBox.style.display = 'block'; }
        } finally {
          if (loadingBox) loadingBox.style.display = 'none';
          btnSubmitTailor.disabled = false;
        }
      });
    }

    // 4. Hộp thoại Chia sẻ Link CV công khai & Sao lưu / Khôi phục tệp .json ngay trong Studio
    const btnShareBackup = document.getElementById('btnShareAndBackupStudio');
    const modalShareBackup = document.getElementById('modalShareBackupStudio');
    const btnCloseShareBackup = document.getElementById('btnCloseShareBackupModal');
    const chkSharePublic = document.getElementById('studioShareIsPublic');
    const inpShareSlug = document.getElementById('studioShareSlugInput');
    const chkShareIndex = document.getElementById('studioShareAllowIndexing');
    const btnCopyShareLink = document.getElementById('btnStudioCopyShareLink');
    const linkOpenShare = document.getElementById('studioShareOpenLink');
    const btnSaveShare = document.getElementById('btnStudioSaveShare');
    const btnQuickPublish = document.getElementById('btnStudioQuickPublish');
    const linkGoProfile = document.getElementById('studioShareGoProfileLink');
    const shareStatusMsg = document.getElementById('studioShareStatusMsg');
    const btnExportPersonalJson = document.getElementById('btnStudioExportPersonalJson');
    const btnImportPersonalJson = document.getElementById('btnStudioImportPersonalJson');
    const inpImportJsonFile = document.getElementById('inputStudioImportJsonFile');

    function buildAutoSlugFromTitle() {
      const titleInput = document.getElementById('studioDocTitleInput') || document.getElementById('docTitleInput');
      const raw = (appState.title || titleInput?.value || window.CANVAS_STUDIO_CONFIG?.title || 'cv-ung-tuyen').trim();
      const docId = appState.documentId || appState.resumeId || window.CANVAS_STUDIO_CONFIG?.resumeId || '';
      const clean = raw
        .normalize('NFD')
        .replace(/[\u0300-\u036f]/g, '')
        .replace(/đ/g, 'd').replace(/Đ/g, 'D')
        .toLowerCase()
        .replace(/[^a-z0-9]+/g, '-')
        .replace(/^-+|-+$/g, '')
        .slice(0, 64);
      const baseSlug = clean || 'cv-ung-tuyen';
      return docId ? `${baseSlug}-${docId}` : baseSlug;
    }

    function showStudioShareMsg(text, isError = false) {
      if (!shareStatusMsg) return;
      shareStatusMsg.textContent = text;
      shareStatusMsg.className = `small mt-2 fw-semibold ${isError ? 'text-danger' : 'text-success'}`;
      shareStatusMsg.style.display = 'block';
    }

    function syncStudioShareOpenLink() {
      const slug = (inpShareSlug?.value || '').trim();
      const isPub = !!(chkSharePublic && chkSharePublic.checked);
      if (linkOpenShare) {
        if (isPub && slug) {
          linkOpenShare.href = `/cv/p/${encodeURIComponent(slug)}`;
          linkOpenShare.style.display = 'inline-flex';
        } else {
          linkOpenShare.style.display = 'none';
        }
      }
      if (linkGoProfile) {
        linkGoProfile.style.display = isPub ? 'inline-flex' : 'none';
      }
      if (btnQuickPublish) {
        if (isPub) {
          btnQuickPublish.innerHTML = '<i class="fa-solid fa-circle-check me-1"></i>Đã có trên Hồ sơ';
          btnQuickPublish.classList.remove('btn-success');
          btnQuickPublish.classList.add('btn-outline-success');
        } else {
          btnQuickPublish.innerHTML = '<i class="fa-solid fa-rocket me-1"></i>Đưa lên Hồ sơ (1 chạm)';
          btnQuickPublish.classList.remove('btn-outline-success');
          btnQuickPublish.classList.add('btn-success');
        }
      }
    }

    async function saveStudioShareSettings(forcePublic = null, successText = 'Đã lưu cài đặt chia sẻ CV trực tuyến!') {
      const docId = appState.documentId || appState.resumeId || window.CANVAS_STUDIO_CONFIG?.resumeId;
      if (!docId) return;
      const targetPublic = forcePublic !== null ? !!forcePublic : !!(chkSharePublic && chkSharePublic.checked);
      if (targetPublic && inpShareSlug && !inpShareSlug.value.trim()) {
        inpShareSlug.value = buildAutoSlugFromTitle();
      }
      if (btnSaveShare) btnSaveShare.disabled = true;
      if (btnQuickPublish) btnQuickPublish.disabled = true;
      try {
        if (appState.saveStatus === 'dirty' && typeof saveDocumentToServer === 'function') {
          await saveDocumentToServer(false);
        }
        const csrfToken = document.querySelector('meta[name="csrf-token"]')?.getAttribute('content') || '';
        const res = await fetch('/Resume/UpdateShareSettings', {
          method: 'POST',
          headers: {
            'Content-Type': 'application/json',
            'RequestVerificationToken': csrfToken
          },
          body: JSON.stringify({
            resumeId: Number(docId),
            isPublic: targetPublic,
            slug: (inpShareSlug?.value || '').trim() || null,
            allowSearchIndexing: !!(chkShareIndex && chkShareIndex.checked),
            passcodeAction: 'keep'
          })
        });
        const data = await res.json().catch(() => ({}));
        if (!res.ok || data.success === false) {
          throw new Error(data.message || 'Không thể lưu cài đặt chia sẻ.');
        }
        const updated = data.data || data;
        if (inpShareSlug && updated.slug) inpShareSlug.value = updated.slug;
        if (chkSharePublic && typeof updated.isPublic === 'boolean') chkSharePublic.checked = updated.isPublic;
        else if (chkSharePublic) chkSharePublic.checked = targetPublic;
        syncStudioShareOpenLink();
        showStudioShareMsg(successText, false);
      } catch (err) {
        showStudioShareMsg(err.message || 'Có lỗi khi lưu cài đặt chia sẻ.', true);
      } finally {
        if (btnSaveShare) btnSaveShare.disabled = false;
        if (btnQuickPublish) btnQuickPublish.disabled = false;
      }
    }

    async function loadStudioShareSettings() {
      const docId = appState.documentId || appState.resumeId || window.CANVAS_STUDIO_CONFIG?.resumeId;
      if (!docId) return;
      if (shareStatusMsg) shareStatusMsg.style.display = 'none';
      try {
        const res = await fetch(`/Resume/GetShareSettings/${docId}`);
        const json = await res.json();
        const d = json?.data || json;
        if (res.ok && d) {
          if (chkSharePublic) chkSharePublic.checked = !!d.isPublic;
          if (inpShareSlug) inpShareSlug.value = d.slug || '';
          if (chkShareIndex) chkShareIndex.checked = !!d.allowSearchIndexing;
          syncStudioShareOpenLink();
        }
      } catch {
        showStudioShareMsg('Không thể tải trạng thái chia sẻ hiện tại.', true);
      }
    }

    if (btnShareBackup && modalShareBackup) {
      btnShareBackup.addEventListener('click', () => {
        modalShareBackup.style.display = 'flex';
        loadStudioShareSettings();
      });
      modalShareBackup.addEventListener('click', (e) => {
        if (e.target === modalShareBackup) modalShareBackup.style.display = 'none';
      });
    }
    if (btnCloseShareBackup && modalShareBackup) {
      btnCloseShareBackup.addEventListener('click', () => { modalShareBackup.style.display = 'none'; });
    }
    if (chkSharePublic) {
      chkSharePublic.addEventListener('change', () => {
        if (chkSharePublic.checked && inpShareSlug && !inpShareSlug.value.trim()) {
          inpShareSlug.value = buildAutoSlugFromTitle();
        }
        syncStudioShareOpenLink();
      });
    }
    if (inpShareSlug) inpShareSlug.addEventListener('input', syncStudioShareOpenLink);

    if (btnSaveShare) {
      btnSaveShare.addEventListener('click', () => saveStudioShareSettings(null, 'Đã lưu cài đặt chia sẻ CV trực tuyến!'));
    }
    if (btnQuickPublish) {
      btnQuickPublish.addEventListener('click', () => saveStudioShareSettings(true, 'Đã tự tạo đường dẫn và đưa CV lên Hồ sơ cá nhân (/Account/Profile?t=cv)!'));
    }

    if (btnCopyShareLink) {
      btnCopyShareLink.addEventListener('click', async () => {
        const slug = (inpShareSlug?.value || '').trim();
        if (!slug) {
          showStudioShareMsg('Hãy bật Công khai và bấm "Lưu cài đặt chia sẻ" để hệ thống cấp đường dẫn trước.', true);
          return;
        }
        const fullUrl = `${window.location.origin}/cv/p/${encodeURIComponent(slug)}`;
        try {
          await navigator.clipboard.writeText(fullUrl);
          showStudioShareMsg(chkSharePublic?.checked
            ? `Đã sao chép: ${fullUrl}`
            : `Đã sao chép link (lưu ý: hãy bật công tắc Công khai & Lưu để HR xem được).`, false);
        } catch {
          showStudioShareMsg(`Đường dẫn CV: ${fullUrl}`, false);
        }
      });
    }

    // 4.1. Sao lưu tệp .json cá nhân
    if (btnExportPersonalJson) {
      btnExportPersonalJson.addEventListener('click', () => {
        const adapter = window.CanvasDataAdapter;
        const envelope = adapter && typeof adapter.toPersistenceEnvelope === 'function'
          ? adapter.toPersistenceEnvelope(
              appState.documentData,
              appState.generalData,
              appState.sectionsData,
              appState.metadata,
              appState.theme,
              appState.unplacedItems
            )
          : {
              schemaVersion: 2,
              editor: 'canvas',
              general: appState.generalData || {},
              sections: appState.sectionsData || [],
              metadata: appState.metadata || {},
              theme: appState.theme || {},
              designDocument: appState.documentData || {}
            };

        const safeTitle = String(appState.title || 'SmartCV_Backup')
          .replace(/[\\/:*?"<>|]+/g, '_')
          .trim() || 'SmartCV_Backup';
        const blob = new Blob([JSON.stringify(envelope, null, 2)], { type: 'application/json' });
        const url = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = `${safeTitle}.smartcv.json`;
        document.body.appendChild(a);
        a.click();
        a.remove();
        setTimeout(() => URL.revokeObjectURL(url), 1500);
        showStudioShareMsg('Đã tải tệp sao lưu .json về máy!', false);
      });
    }

    // 4.2. Khôi phục bản thiết kế từ tệp .json cá nhân (hỗ trợ Ctrl+Z hoàn tác)
    if (btnImportPersonalJson && inpImportJsonFile) {
      btnImportPersonalJson.addEventListener('click', () => {
        inpImportJsonFile.value = '';
        inpImportJsonFile.click();
      });

      inpImportJsonFile.addEventListener('change', async (e) => {
        const file = e.target.files && e.target.files[0];
        if (!file) return;
        if (file.size > 5 * 1024 * 1024) {
          showStudioShareMsg('Tệp JSON vượt quá giới hạn 5MB.', true);
          return;
        }
        try {
          const rawText = await file.text();
          const parsed = JSON.parse(rawText);
          // Hỗ trợ cả định dạng sao lưu cá nhân (.smartcv.json) lẫn định dạng Blueprint mẫu
          const candidateEnvelope = parsed.designDocument || parsed.pages
            ? (parsed.designDocument ? parsed : { ...parsed, designDocument: { width: 794, height: 1123, pages: parsed.pages } })
            : (parsed.blueprint ? {
                general: parsed.sampleData?.general || appState.generalData || {},
                sections: parsed.sampleData?.sections || appState.sectionsData || [],
                theme: parsed.theme || appState.theme || {},
                metadata: { ...(appState.metadata || {}), ...(parsed.metadata || {}) },
                designDocument: parsed.blueprint
              } : null);

          if (!candidateEnvelope || !window.CanvasDataAdapter?.toRuntimeState) {
            throw new Error('Cấu trúc tệp JSON không đúng chuẩn SmartCV Canvas.');
          }

          const adapted = window.CanvasDataAdapter.toRuntimeState(candidateEnvelope);
          if (!adapted || !adapted.documentData || !Array.isArray(adapted.documentData.pages) || adapted.documentData.pages.length === 0) {
            throw new Error('Tệp JSON không chứa trang CV A4 hợp lệ.');
          }

          const beforeSnap = takeSnapshot();
          appState.documentData = adapted.documentData;
          if (adapted.general) appState.generalData = adapted.general;
          if (Array.isArray(adapted.sections)) appState.sectionsData = adapted.sections;
          if (adapted.theme) appState.theme = adapted.theme;
          if (adapted.metadata) appState.metadata = { ...(appState.metadata || {}), ...adapted.metadata };

          clearSelection();
          renderA4Pages();
          setActivePage(appState.documentData.pages[0].id);
          updatePageCounter();
          renderBlocksCatalog();
          pushUndoSnapshot(beforeSnap);
          setSaveStatus('dirty', 'Đã khôi phục từ tệp .json');
          showStudioShareMsg('Đã nạp thành công bản thiết kế từ tệp .json! (Bấm Ctrl+Z nếu muốn hoàn tác)', false);
        } catch (err) {
          showStudioShareMsg(err.message || 'Tệp JSON không hợp lệ.', true);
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
    syncSmartCvTitle,
    bindRightResourcePanel,
    bindSidebarLeft,
    renderSidebarTemplates,
    bindDataModeSwitch,
    syncDataModeSwitchUi,
    switchCvDataMode,
    renderBlocksCatalog,
    recordRecentGraphic,
    recordRecentIcon,
    renderRecentGraphics,
    renderRecentIcons,
    renderRightPanelContent,
    renderLayersTree,
    moveLayer,
    highlightLayerItem,
    togglePropertiesTabVisibility,
    syncInspectorWithSelectedElement,
    bindInspectorEvents,
    bindAdminTemplateControls,
    togglePreviewMode,
    bindStudioExtras
  });
})(window.CanvasStudio = window.CanvasStudio || {});
