/**
 * SmartCV Canvas Studio - Module: studio-interactions.js
 * Chức năng: Tương tác Kéo thả, Co giãn, Xoay, Smart Guides, Chèn khối & Phím tắt
 */
(function (Studio) {
  'use strict';
  const { appState, cvBlockTemplates, textPresets, elementPresets, activeBenchmark } = Studio;
  const takeSnapshot = (...args) => Studio.takeSnapshot(...args);
  const pushUndoSnapshot = (...args) => Studio.pushUndoSnapshot(...args);
  const normalizeStateAfterHistoryRestore = (...args) => Studio.normalizeStateAfterHistoryRestore(...args);
  const performUndo = (...args) => Studio.performUndo(...args);
  const performRedo = (...args) => Studio.performRedo(...args);
  const isPageLocked = (...args) => Studio.isPageLocked(...args);
  const getSelectedElement = (...args) => Studio.getSelectedElement(...args);
  const updatePageCounter = (...args) => Studio.updatePageCounter(...args);
  const setActivePage = (...args) => Studio.setActivePage(...args);
  const saveDocumentToServer = (...args) => Studio.saveDocumentToServer(...args);
  const renderThumbnailsDrawer = (...args) => Studio.renderThumbnailsDrawer(...args);
  const renderA4Pages = (...args) => Studio.renderA4Pages(...args);
  const selectElement = (...args) => Studio.selectElement(...args);
  const clearSelection = (...args) => Studio.clearSelection(...args);
  const refreshBoundingBox = (...args) => Studio.refreshBoundingBox(...args);
  const renderLayersTree = (...args) => Studio.renderLayersTree(...args);
  const syncInspectorWithSelectedElement = (...args) => Studio.syncInspectorWithSelectedElement(...args);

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

  // Xóa phần tử hoặc nhóm đa chọn đang chọn
  function deleteSelectedElement() {
    if (!appState.selectedElementId || !appState.selectedPageId) return;
    if (isPageLocked(appState.selectedPageId)) return;

    const page = appState.documentData.pages.find(p => p.id === appState.selectedPageId);
    if (!page || !page.elements) return;

    const targetIds = (Array.isArray(appState.selectedElementIds) && appState.selectedElementIds.length > 0)
      ? new Set(appState.selectedElementIds)
      : new Set([appState.selectedElementId]);

    const deletable = page.elements.filter(e => targetIds.has(e.id) && !e.isLocked);
    if (deletable.length === 0) return;

    const beforeSnap = takeSnapshot();
    const deleteSet = new Set(deletable.map(e => e.id));
    page.elements = page.elements.filter(e => !deleteSet.has(e.id));
    clearSelection();
    pushUndoSnapshot(beforeSnap);
    renderA4Pages();
    renderLayersTree();
    if (appState.thumbnailsDrawerOpen) renderThumbnailsDrawer();
    window.cycleMockSaveState('dirty');
  }

  // Nhóm các phần tử đang chọn thành một Loose Group (Ctrl+G)
  function groupSelectedElements() {
    if (!appState.selectedPageId || isPageLocked(appState.selectedPageId)) return false;
    const selectedIds = Array.isArray(appState.selectedElementIds) ? appState.selectedElementIds : [];
    if (selectedIds.length < 2) return false;

    const page = appState.documentData?.pages?.find(p => p.id === appState.selectedPageId);
    if (!page || !Array.isArray(page.elements)) return false;

    const idSet = new Set(selectedIds);
    const targets = page.elements.filter(e => idSet.has(e.id) && !e.isLocked);
    if (targets.length < 2) return false;

    const beforeSnap = takeSnapshot();
    const newGroupId = `grp-custom-${Date.now().toString(36)}`;
    targets.forEach(el => {
      el.groupId = newGroupId;
    });

    pushUndoSnapshot(beforeSnap);
    selectElement(targets[0].id, page.id);
    window.cycleMockSaveState('dirty');
    return newGroupId;
  }

  // Bỏ nhóm (Ungroup) các phần tử thuộc cùng Loose Group (Ctrl+Shift+G)
  function ungroupSelectedElements() {
    if (!appState.selectedPageId || isPageLocked(appState.selectedPageId)) return false;
    const page = appState.documentData?.pages?.find(p => p.id === appState.selectedPageId);
    if (!page || !Array.isArray(page.elements)) return false;

    const groupIdsToClear = new Set();
    const primaryEl = getSelectedElement();
    if (primaryEl && primaryEl.groupId) {
      groupIdsToClear.add(primaryEl.groupId);
    }
    (appState.selectedElementIds || []).forEach(id => {
      const found = page.elements.find(e => e.id === id);
      if (found && found.groupId) groupIdsToClear.add(found.groupId);
    });

    if (groupIdsToClear.size === 0) return false;

    const beforeSnap = takeSnapshot();
    page.elements.forEach(el => {
      if (el.groupId && groupIdsToClear.has(el.groupId)) {
        delete el.groupId;
      }
    });

    pushUndoSnapshot(beforeSnap);
    renderA4Pages();
    if (primaryEl) {
      selectElement(primaryEl.id, page.id);
    } else if (typeof Studio.updateGroupToolbarButtons === 'function') {
      Studio.updateGroupToolbarButtons();
    }
    window.cycleMockSaveState('dirty');
    return true;
  }

  // Di chuyển nhích phần tử hoặc Loose Group bằng phím mũi tên (Nudge)
  function nudgeSelectedElement(dx, dy) {
    if (!appState.selectedElementId || !appState.selectedPageId) return;
    if (isPageLocked(appState.selectedPageId)) return;

    const el = getSelectedElement();
    if (!el || el.isLocked) return;

    const movingEls = Studio.getEffectiveMovingElements
      ? Studio.getEffectiveMovingElements(el, appState.selectedPageId, false)
      : [el];
    if (movingEls.length === 0) return;

    const beforeSnap = takeSnapshot();
    movingEls.forEach(item => {
      item.x = Math.max(0, Math.min(item.x + dx, 794 - item.width));
      item.y = Math.max(0, Math.min(item.y + dy, 1123 - item.height));
      const node = document.getElementById(`node_${item.id}`);
      if (node) {
        node.style.left = `${item.x}px`;
        node.style.top = `${item.y}px`;
      }
    });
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

      // Ctrl+G: Nhóm phần tử / Ctrl+Shift+G: Bỏ nhóm phần tử (Loose Grouping Phase 2)
      if (isCtrlOrCmd && (e.key === 'g' || e.key === 'G')) {
        e.preventDefault();
        if (e.shiftKey) {
          ungroupSelectedElements();
        } else {
          groupSelectedElements();
        }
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


  // ========================================================
  // 7. DI CHUYỂN NHÓM LINH HOẠT & CĂN DÓNG BẮT DÍNH (LOOSE GROUP MOVE & SMART GUIDES)
  // ========================================================
  function initiateElementMove(startEvent, el, pageId) {
    const startMouseX = startEvent.clientX;
    const startMouseY = startEvent.clientY;
    const initialX = el.x;
    const initialY = el.y;
    const zoom = appState.zoom || 1.0;
    const altSingleOverride = !!startEvent.altKey;

    const movingEls = Studio.getEffectiveMovingElements
      ? Studio.getEffectiveMovingElements(el, pageId, altSingleOverride)
      : [el];
    if (movingEls.length === 0) return;

    const movingIdSet = new Set(movingEls.map(m => m.id));
    const initialPositions = movingEls.map(m => ({
      el: m,
      startX: m.x,
      startY: m.y,
      node: document.getElementById(`node_${m.id}`)
    }));

    const beforeSnapshot = takeSnapshot();
    let hasMoved = false;

    const page = appState.documentData.pages.find(p => p.id === pageId);
    const otherElements = page ? page.elements.filter(o => !movingIdSet.has(o.id)) : [];

    startInteractionBenchmark('Move');

    function onMouseMove(moveEvent) {
      const t0 = performance.now();
      const mathCore = window.CanvasMathCore;
      const dx = mathCore ? mathCore.normalizeZoomDelta(moveEvent.clientX - startMouseX, zoom) : ((moveEvent.clientX - startMouseX) / zoom);
      const dy = mathCore ? mathCore.normalizeZoomDelta(moveEvent.clientY - startMouseY, zoom) : ((moveEvent.clientY - startMouseY) / zoom);

      if (!hasMoved && (Math.abs(dx) > 2 || Math.abs(dy) > 2)) {
        hasMoved = true;
        initialPositions.forEach(item => {
          if (item.node) item.node.style.opacity = '0.85';
        });
      }

      if (hasMoved) {
        let targetX = Math.round(initialX + dx);
        let targetY = Math.round(initialY + dy);

        if (appState.showGrid) {
          targetX = Math.round(targetX / 10) * 10;
          targetY = Math.round(targetY / 10) * 10;
        }

        const snapped = applySmartSnapping(targetX, targetY, el.width, el.height, otherElements, pageId);
        const appliedDx = snapped.x - initialX;
        const appliedDy = snapped.y - initialY;

        initialPositions.forEach(item => {
          const nextX = item.startX + appliedDx;
          const nextY = item.startY + appliedDy;
          item.el.x = nextX;
          item.el.y = nextY;
          if (item.node) {
            item.node.style.left = `${nextX}px`;
            item.node.style.top = `${nextY}px`;
          }
        });

        refreshBoundingBox();

        const t1 = performance.now();
        recordActiveFrame(t1 - t0);
      }
    }

    function onMouseUp() {
      window.removeEventListener('mousemove', onMouseMove);
      window.removeEventListener('mouseup', onMouseUp);

      stopInteractionBenchmark();
      hideSmartGuides(pageId);

      initialPositions.forEach(item => {
        if (item.node) {
          const op = (item.el.opacity !== undefined && item.el.opacity !== null) ? (item.el.opacity / 100) : 1.0;
          item.node.style.opacity = String(op);
        }
      });

      if (hasMoved) {
        // Nếu người dùng giữ Alt kéo lẻ 1 phần tử ra khỏi luồng, đánh dấu autoFlow = false để tôn trọng bố cục tự do
        if (altSingleOverride) {
          el.autoFlow = false;
        }
        syncInspectorWithSelectedElement();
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
  // 10. SOẠN THẢO VĂN BẢN TRỰC TIẾP, PLACEHOLDER 3 TRẠNG THÁI & AUTO-REFLOW
  // ========================================================
  function startInlineTextEditing(node, el, pageId) {
    const targetPageId = pageId || appState.selectedPageId || appState.activePageId;
    const beforeSnapshot = takeSnapshot();
    const wasPlaceholder = el.isPlaceholder === true;
    const originalText = wasPlaceholder ? '' : (el.text || '');

    // Tự động xóa chữ gợi ý (Placeholder) ngay khi nhấp đúp để gõ nội dung thật
    if (wasPlaceholder) {
      node.textContent = '';
      node.classList.remove('is-placeholder-node');
    }

    node.setAttribute('contenteditable', 'true');
    node.focus();

    if (typeof document.createRange === 'function' && typeof window.getSelection === 'function') {
      const range = document.createRange();
      range.selectNodeContents(node);
      range.collapse(false);
      const sel = window.getSelection();
      if (sel) {
        sel.removeAllRanges();
        sel.addRange(range);
      }
    }

    node.addEventListener('compositionstart', () => {
      appState.isComposing = true;
    });

    node.addEventListener('compositionend', () => {
      appState.isComposing = false;
    });

    function onBlur() {
      node.removeAttribute('contenteditable');
      node.removeEventListener('blur', onBlur);

      const rawInput = (node.innerText !== undefined ? node.innerText : node.textContent || '')
        .replace(/\r/g, '')
        .trim();
      const adapter = window.CanvasDataAdapter;
      const targetPath = el.binding?.target || '';
      const resolvedPlaceholder = adapter?.getPlaceholderForBinding
        ? adapter.getPlaceholderForBinding(targetPath, el.placeholder)
        : (el.placeholder || '');

      let stateChanged = false;

      if (rawInput === '') {
        if (resolvedPlaceholder) {
          el.text = resolvedPlaceholder;
          el.isPlaceholder = true;
          node.textContent = resolvedPlaceholder;
          node.classList.add('is-placeholder-node');
        } else {
          el.text = '';
          el.isPlaceholder = false;
          node.textContent = '';
          node.classList.remove('is-placeholder-node');
        }

        if (targetPath && adapter?.setNestedValue) {
          const wrapper = { general: appState.generalData, sections: appState.sectionsData };
          adapter.setNestedValue(wrapper, targetPath, '');
          appState.generalData = wrapper.general;
          appState.sectionsData = wrapper.sections;
        }
        stateChanged = !wasPlaceholder || originalText !== '';
      } else {
        el.text = rawInput;
        el.isPlaceholder = false;
        node.textContent = rawInput;
        node.classList.remove('is-placeholder-node');

        if (targetPath && adapter?.setNestedValue) {
          const wrapper = { general: appState.generalData, sections: appState.sectionsData };
          adapter.setNestedValue(wrapper, targetPath, rawInput);
          appState.generalData = wrapper.general;
          appState.sectionsData = wrapper.sections;
        }
        stateChanged = wasPlaceholder || rawInput !== originalText;
      }

      if (typeof Studio.measureAndReflow === 'function') {
        Studio.measureAndReflow(targetPageId, el.id);
      }

      if (stateChanged) {
        if (appState.metadata) {
          appState.metadata.isSampleContent = false;
        }
        pushUndoSnapshot(beforeSnapshot);
        window.cycleMockSaveState('dirty');
      }
    }

    node.addEventListener('blur', onBlur);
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

    // Sinh các phần tử mới với ID duy nhất và gắn sẵn Loose Group để tiện kéo cả khối
    const blockGroupId = `grp_blk_${Date.now().toString(36)}`;
    let newElements = [];
    if (mathCore && mathCore.generateBlockElements) {
      newElements = mathCore.generateBlockElements(template.elements, targetOriginX, targetOriginY, maxZ + 1)
        .map(item => ({ ...item, groupId: blockGroupId, autoFlow: true }));
    } else {
      const timePrefix = Date.now().toString(36);
      newElements = template.elements.map((tplEl, idx) => ({
        ...tplEl,
        id: `el_blk_${timePrefix}_${idx}`,
        x: targetOriginX + (tplEl.x - minX),
        y: targetOriginY + (tplEl.y - minY),
        zIndex: maxZ + 1 + idx,
        groupId: blockGroupId,
        autoFlow: true,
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


  Object.assign(Studio, {
    addNewBlankPage,
    duplicatePageAction,
    deletePageAction,
    movePageAction,
    togglePageLock,
    pasteClipboardElement,
    deleteSelectedElement,
    groupSelectedElements,
    ungroupSelectedElements,
    nudgeSelectedElement,
    bindGlobalKeyboardShortcuts,
    initiateElementMove,
    applySmartSnapping,
    showSmartGuides,
    hideSmartGuides,
    initiateElementResize,
    initiateElementRotate,
    startInlineTextEditing,
    handlePageDrop,
    insertBlockIntoActivePage,
    insertTextPreset,
    insertShapePreset,
    insertIconPreset,
    startInteractionBenchmark,
    recordActiveFrame,
    stopInteractionBenchmark,
    startFpsMonitor
  });
})(window.CanvasStudio = window.CanvasStudio || {});
