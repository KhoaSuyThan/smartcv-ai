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

    // Gỡ binding trên trang bản sao để sửa chữ hoặc dịch riêng trang mới không ghi đè lan sang trang gốc
    (clonedPage.elements || []).forEach(el => {
      if (el && el.binding) delete el.binding;
    });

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

  // Dán 1 hoặc nhiều phần tử từ Clipboard (hỗ trợ giữ nguyên khoảng cách tương đối khi dán đa phần tử)
  function pasteClipboardElement() {
    const cb = appState.clipboard;
    const list = cb && Array.isArray(cb.elementsData) && cb.elementsData.length > 0
      ? cb.elementsData
      : (cb && cb.elementData ? [cb.elementData] : []);
    if (list.length === 0) return;

    const targetPageId = appState.activePageId;
    if (isPageLocked(targetPageId)) {
      alert('Trang hiện tại đang bị khóa, không thể dán đối tượng vào trang này!');
      return;
    }

    const targetPage = appState.documentData.pages.find(p => p.id === targetPageId);
    if (!targetPage) return;

    const beforeSnap = takeSnapshot();
    const mathCore = window.CanvasMathCore;

    const samePage = cb.sourcePageId === targetPageId;
    const pasteOffset = samePage ? ((cb.pasteCount + 1) * 20) : 0;
    if (samePage) {
      cb.pasteCount++;
    } else {
      cb.sourcePageId = targetPageId;
      cb.pasteCount = 0;
    }

    const existingIds = new Set();
    appState.documentData.pages.forEach(p => {
      existingIds.add(p.id);
      p.elements?.forEach(el => existingIds.add(el.id));
    });

    let maxZ = (targetPage.elements || []).reduce((m, el) => Math.max(m, el.zIndex || 1), 1);
    if (!targetPage.elements) targetPage.elements = [];

    const pastedIds = [];
    list.forEach((orig, idx) => {
      const newId = mathCore && mathCore.generateUniqueId
        ? mathCore.generateUniqueId('el', existingIds)
        : `el-pst-${Date.now().toString(36)}-${idx}`;
      existingIds.add(newId);

      const copy = JSON.parse(JSON.stringify(orig));
      copy.id = newId;
      copy.x = Math.max(0, Math.min((orig.x || 0) + pasteOffset, Math.max(0, 794 - (orig.width || 20))));
      copy.y = Math.max(0, Math.min((orig.y || 0) + pasteOffset, Math.max(0, 1123 - (orig.height || 20))));
      copy.zIndex = ++maxZ;
      copy.isLocked = false;
      if (copy.binding) delete copy.binding;
      if (list.length === 1 && copy.groupId) delete copy.groupId;

      targetPage.elements.push(copy);
      pastedIds.push(newId);
    });

    pushUndoSnapshot(beforeSnap);
    renderA4Pages();
    if (pastedIds.length > 1 && typeof Studio.selectMultipleElements === 'function') {
      Studio.selectMultipleElements(pastedIds, targetPageId);
    } else if (pastedIds.length === 1) {
      selectElement(pastedIds[0], targetPageId);
    }
    renderLayersTree();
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
    if (typeof Studio.renderBlocksCatalog === 'function') Studio.renderBlocksCatalog();
    window.cycleMockSaveState('dirty');
  }

  // Nhân bản nhanh phần tử hoặc đa lựa chọn đang chọn (Ctrl+D / Floating Bar)
  function duplicateSelectedElement() {
    if (!appState.selectedElementId || !appState.selectedPageId) return;
    if (isPageLocked(appState.selectedPageId)) return;

    const page = appState.documentData?.pages?.find(p => p.id === appState.selectedPageId);
    if (!page || !Array.isArray(page.elements)) return;

    const targetIds = (Array.isArray(appState.selectedElementIds) && appState.selectedElementIds.length > 0)
      ? appState.selectedElementIds
      : [appState.selectedElementId];

    const originals = page.elements.filter(e => targetIds.includes(e.id) && !e.isLocked);
    if (originals.length === 0) return;

    const beforeSnap = takeSnapshot();
    const existingIds = new Set();
    appState.documentData.pages.forEach(p => {
      existingIds.add(p.id);
      (p.elements || []).forEach(el => existingIds.add(el.id));
    });

    const mathCore = window.CanvasMathCore;
    let maxZ = page.elements.reduce((m, el) => Math.max(m, el.zIndex || 1), 1);
    const clonedIds = [];

    originals.forEach((orig, idx) => {
      const newId = (mathCore && mathCore.generateUniqueId)
        ? mathCore.generateUniqueId('el', existingIds)
        : `el-dup-${Date.now().toString(36)}-${idx}`;
      existingIds.add(newId);

      const copy = JSON.parse(JSON.stringify(orig));
      copy.id = newId;
      copy.x = Math.min(Math.max(0, (orig.x || 0) + 18), Math.max(0, 794 - (orig.width || 40)));
      copy.y = Math.min(Math.max(0, (orig.y || 0) + 18), Math.max(0, 1123 - (orig.height || 20)));
      copy.zIndex = ++maxZ;
      copy.isLocked = false;
      // Gỡ binding cũ để bản nhân bản độc lập dữ liệu với bản gốc
      if (copy.binding) delete copy.binding;
      if (originals.length === 1 && copy.groupId) delete copy.groupId;

      page.elements.push(copy);
      clonedIds.push(newId);
    });

    pushUndoSnapshot(beforeSnap);
    renderA4Pages();
    if (clonedIds.length === 1) {
      selectElement(clonedIds[0], page.id);
    } else if (clonedIds.length > 1) {
      selectElement(clonedIds[0], page.id);
      clonedIds.slice(1).forEach(id => selectElement(id, page.id, { additive: true }));
    }
    renderLayersTree();
    if (appState.thumbnailsDrawerOpen) renderThumbnailsDrawer();
    window.cycleMockSaveState('dirty');
  }

  // Khóa / Mở khóa nhanh phần tử đang chọn (Floating Bar)
  function toggleSelectedElementLock() {
    const el = getSelectedElement();
    if (!el || isPageLocked(appState.selectedPageId)) return;
    const beforeSnap = takeSnapshot();
    el.isLocked = !el.isLocked;
    const node = document.getElementById(`node_${el.id}`);
    if (node) node.classList.toggle('is-locked', el.isLocked);
    refreshBoundingBox();
    renderLayersTree();
    syncInspectorWithSelectedElement();
    pushUndoSnapshot(beforeSnap);
    window.cycleMockSaveState('dirty');
  }

  // Căn chỉnh & Phân bố đối tượng chuẩn Canva (1 phần tử -> căn theo lề trang A4; nhiều phần tử -> căn với nhau)
  function alignSelectedElements(mode) {
    if (!appState.selectedElementId || !appState.selectedPageId) return;
    if (isPageLocked(appState.selectedPageId)) return;

    const page = appState.documentData?.pages?.find(p => p.id === appState.selectedPageId);
    if (!page || !Array.isArray(page.elements)) return;

    const targetIds = (Array.isArray(appState.selectedElementIds) && appState.selectedElementIds.length > 0)
      ? appState.selectedElementIds
      : [appState.selectedElementId];
    const els = page.elements.filter(e => targetIds.includes(e.id) && !e.isLocked);
    if (els.length === 0) return;

    const SAFE_LEFT = 48, SAFE_RIGHT = 746, SAFE_TOP = 48, SAFE_BOTTOM = 1075;
    const PAGE_CENTER_X = 397, PAGE_CENTER_Y = 561.5;

    const beforeSnap = takeSnapshot();

    if (els.length === 1) {
      const el = els[0];
      if (mode === 'left') el.x = SAFE_LEFT;
      else if (mode === 'center-x') el.x = Math.round(PAGE_CENTER_X - el.width / 2);
      else if (mode === 'right') el.x = Math.round(SAFE_RIGHT - el.width);
      else if (mode === 'top') el.y = SAFE_TOP;
      else if (mode === 'center-y') el.y = Math.round(PAGE_CENTER_Y - el.height / 2);
      else if (mode === 'bottom') el.y = Math.round(SAFE_BOTTOM - el.height);
    } else {
      let minX = Infinity, maxX = -Infinity, minY = Infinity, maxY = -Infinity;
      els.forEach(e => {
        minX = Math.min(minX, e.x);
        maxX = Math.max(maxX, e.x + e.width);
        minY = Math.min(minY, e.y);
        maxY = Math.max(maxY, e.y + e.height);
      });
      const midX = (minX + maxX) / 2;
      const midY = (minY + maxY) / 2;

      if (mode === 'left') els.forEach(e => { e.x = Math.round(minX); });
      else if (mode === 'center-x') els.forEach(e => { e.x = Math.round(midX - e.width / 2); });
      else if (mode === 'right') els.forEach(e => { e.x = Math.round(maxX - e.width); });
      else if (mode === 'top') els.forEach(e => { e.y = Math.round(minY); });
      else if (mode === 'center-y') els.forEach(e => { e.y = Math.round(midY - e.height / 2); });
      else if (mode === 'bottom') els.forEach(e => { e.y = Math.round(maxY - e.height); });
      else if (mode === 'distribute-h' && els.length >= 3) {
        const sorted = [...els].sort((a, b) => a.x - b.x);
        const totalW = sorted.reduce((s, e) => s + e.width, 0);
        const span = (sorted[sorted.length - 1].x + sorted[sorted.length - 1].width) - sorted[0].x;
        const gap = (span - totalW) / (sorted.length - 1);
        let curX = sorted[0].x;
        sorted.forEach(e => { e.x = Math.round(curX); curX += e.width + gap; });
      } else if (mode === 'distribute-v' && els.length >= 3) {
        const sorted = [...els].sort((a, b) => a.y - b.y);
        const totalH = sorted.reduce((s, e) => s + e.height, 0);
        const span = (sorted[sorted.length - 1].y + sorted[sorted.length - 1].height) - sorted[0].y;
        const gap = (span - totalH) / (sorted.length - 1);
        let curY = sorted[0].y;
        sorted.forEach(e => { e.y = Math.round(curY); curY += e.height + gap; });
      }
    }

    els.forEach(e => {
      const node = document.getElementById(`node_${e.id}`);
      if (node) {
        node.style.left = `${e.x}px`;
        node.style.top = `${e.y}px`;
      }
    });

    pushUndoSnapshot(beforeSnap);
    refreshBoundingBox();
    syncInspectorWithSelectedElement();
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

      // Ctrl+C: Copy 1 hoặc toàn bộ nhiều phần tử đang khoanh chọn
      if (isCtrlOrCmd && (e.key === 'c' || e.key === 'C')) {
        const page = appState.documentData?.pages?.find(p => p.id === appState.selectedPageId);
        const selIds = (Array.isArray(appState.selectedElementIds) && appState.selectedElementIds.length > 0)
          ? appState.selectedElementIds
          : (appState.selectedElementId ? [appState.selectedElementId] : []);
        const selectedEls = (page && selIds.length > 0)
          ? page.elements.filter(item => selIds.includes(item.id))
          : [];
        if (selectedEls.length > 0) {
          e.preventDefault();
          const cloned = JSON.parse(JSON.stringify(selectedEls));
          appState.clipboard = {
            sourcePageId: appState.selectedPageId,
            elementData: cloned[0],
            elementsData: cloned,
            pasteCount: 0
          };
        }
        return;
      }

      // Ctrl+V: Paste đối tượng đồ họa (hỗ trợ cả đơn & đa phần tử)
      if (isCtrlOrCmd && (e.key === 'v' || e.key === 'V')) {
        if (appState.clipboard && (appState.clipboard.elementData || (appState.clipboard.elementsData && appState.clipboard.elementsData.length > 0))) {
          e.preventDefault();
          pasteClipboardElement();
        }
        return;
      }

      // Escape: Thoát chế độ Xem trước, đóng modal hoặc bỏ chọn phần tử
      if (e.key === 'Escape') {
        if (appState.isPreviewMode && typeof Studio.togglePreviewMode === 'function') {
          Studio.togglePreviewMode(false);
          return;
        }
        const openModals = ['modalPdfFullPreview', 'changeTemplateModal', 'modalTranslateStudio', 'modalCoverLetterStudio', 'modalAtsScanStudio', 'modalJobMatchStudio', 'modalRewriteBulletStudio', 'modalAdminSaveTemplate', 'modalShortcutsStudio', 'modalTailorJdStudio', 'modalExportPdfStudio'];
        let closedAny = false;
        openModals.forEach(mid => {
          const m = document.getElementById(mid);
          if (m && m.style.display && m.style.display !== 'none') {
            m.style.display = 'none';
            closedAny = true;
          }
        });
        if (!closedAny && appState.selectedElementId) {
          clearSelection();
        }
        return;
      }

      // Ctrl+D: Nhân bản nhanh phần tử đang chọn (Canva standard)
      if (isCtrlOrCmd && (e.key === 'd' || e.key === 'D')) {
        if (appState.selectedElementId) {
          e.preventDefault();
          duplicateSelectedElement();
        }
        return;
      }

      // Ctrl+A: Chọn tất cả phần tử trên trang hiện hành
      if (isCtrlOrCmd && (e.key === 'a' || e.key === 'A')) {
        const page = appState.documentData?.pages?.find(p => p.id === appState.activePageId);
        if (page && Array.isArray(page.elements) && !page.isLocked) {
          const selectable = page.elements.filter(el => !el.isLocked && !el.isHidden);
          if (selectable.length > 0) {
            e.preventDefault();
            selectElement(selectable[0].id, page.id);
            selectable.slice(1).forEach(el => selectElement(el.id, page.id, { additive: true }));
          }
        }
        return;
      }

      // Ctrl+B / Ctrl+I / Ctrl+U: Định dạng chữ Đậm / Nghiêng / Gạch chân khi đang chọn text node
      if (isCtrlOrCmd && ['b', 'B', 'i', 'I', 'u', 'U'].includes(e.key)) {
        const el = getSelectedElement();
        if (el && el.type === 'text' && !el.isLocked && typeof Studio.applyFormattingToSelected === 'function') {
          e.preventDefault();
          const k = e.key.toLowerCase();
          if (k === 'b') {
            Studio.applyFormattingToSelected('fontWeight', (el.fontWeight === 'bold' || el.fontWeight === '700') ? 'normal' : 'bold');
          } else if (k === 'i') {
            Studio.applyFormattingToSelected('fontStyle', el.fontStyle === 'italic' ? 'normal' : 'italic');
          } else if (k === 'u') {
            Studio.applyFormattingToSelected('textDecoration', el.textDecoration === 'underline' ? 'none' : 'underline');
          }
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
    const metrics = typeof Studio.getPageSurfaceMetrics === 'function'
      ? Studio.getPageSurfaceMetrics(pageId)
      : { scaleX: appState.zoom || 1.0, scaleY: appState.zoom || 1.0 };
    const scaleX = metrics.scaleX || 1.0;
    const scaleY = metrics.scaleY || 1.0;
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
      const dx = mathCore ? mathCore.normalizeZoomDelta(moveEvent.clientX - startMouseX, scaleX) : ((moveEvent.clientX - startMouseX) / scaleX);
      const dy = mathCore ? mathCore.normalizeZoomDelta(moveEvent.clientY - startMouseY, scaleY) : ((moveEvent.clientY - startMouseY) / scaleY);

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
    const metrics = typeof Studio.getPageSurfaceMetrics === 'function'
      ? Studio.getPageSurfaceMetrics(pageId)
      : { scaleX: appState.zoom || 1.0, scaleY: appState.zoom || 1.0 };
    const scaleX = metrics.scaleX || 1.0;
    const scaleY = metrics.scaleY || 1.0;
    const initialRotation = el.rotation || 0;
    const node = document.getElementById(`node_${el.id}`);
    const bBox = document.getElementById(`bBox_${pageId}`);

    // Đồng bộ co giãn theo cặp Ảnh đại diện (el-avatar) và Khung viền tròn/chữ nhật (el-avatar-ring / el-avatar-frame)
    const isAvatarLikeEl = (item) => {
      if (!item) return false;
      const idL = String(item.id || '').toLowerCase();
      const grpL = String(item.groupId || '').toLowerCase();
      return idL.includes('avatar') || grpL.includes('avatar');
    };
    const isCircularElement = (item) => {
      if (!item) return false;
      if (item.shapeType === 'circle') return true;
      const br = Number(item.borderRadius || 0);
      if (br >= 500) return true;
      const minS = Math.min(Number(item.width || 0), Number(item.height || 0));
      return minS >= 40 && br >= minS / 2 - 2;
    };

    const pageObj = appState.documentData?.pages?.find(p => p.id === pageId);
    let avatarPartner = null;
    let avatarPartnerNode = null;
    let partnerPads = null;
    const elIsCircular = isAvatarLikeEl(el) && isCircularElement(el);
    let partnerIsCircular = false;

    if (pageObj && isAvatarLikeEl(el) && (el.type === 'image' || el.type === 'shape')) {
      const targetType = el.type === 'image' ? 'shape' : 'image';
      avatarPartner = (pageObj.elements || []).find(other =>
        other && other.id !== el.id && other.type === targetType && !other.isLocked &&
        ((el.groupId && other.groupId === el.groupId) || isAvatarLikeEl(other)) &&
        Math.abs((other.x + other.width / 2) - (el.x + el.width / 2)) <= 24 &&
        Math.abs((other.y + other.height / 2) - (el.y + el.height / 2)) <= 24
      ) || null;
      if (avatarPartner) {
        avatarPartnerNode = document.getElementById(`node_${avatarPartner.id}`);
        partnerIsCircular = isCircularElement(avatarPartner);
        partnerPads = {
          l: avatarPartner.x - initialX,
          t: avatarPartner.y - initialY,
          r: (initialX + initialW) - (avatarPartner.x + avatarPartner.width),
          b: (initialY + initialH) - (avatarPartner.y + avatarPartner.height)
        };
      }
    }

    const beforeSnapshot = takeSnapshot();
    let hasResized = false;

    // Bắt đầu theo dõi độ trễ xử lý thao tác Resize
    startInteractionBenchmark('Resize');

    function onMouseMove(moveEvent) {
      const t0 = performance.now();

      // 1. Độ dịch chuyển chuột trên màn hình quy đổi theo tỉ lệ hiển thị thực tế (bù html zoom + canvas zoom)
      const mathCore = window.CanvasMathCore;
      const globalDx = mathCore ? mathCore.normalizeZoomDelta(moveEvent.clientX - startMouseX, scaleX) : ((moveEvent.clientX - startMouseX) / scaleX);
      const globalDy = mathCore ? mathCore.normalizeZoomDelta(moveEvent.clientY - startMouseY, scaleY) : ((moveEvent.clientY - startMouseY) / scaleY);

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
          if (elIsCircular) {
            node.style.borderRadius = '50%';
            const imgChild = node.querySelector('img');
            if (imgChild) imgChild.style.borderRadius = '50%';
          }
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
        if (elIsCircular) el.borderRadius = 999;

        // Kéo giãn đồng bộ khung viền / ảnh đại diện đi kèm khi người dùng kéo ngang hoặc dọc
        if (avatarPartner && partnerPads) {
          const pX = Math.round(newX + partnerPads.l);
          const pY = Math.round(newY + partnerPads.t);
          const pW = Math.max(20, Math.round(newW - partnerPads.l - partnerPads.r));
          const pH = Math.max(20, Math.round(newH - partnerPads.t - partnerPads.b));
          avatarPartner.x = pX;
          avatarPartner.y = pY;
          avatarPartner.width = pW;
          avatarPartner.height = pH;
          if (partnerIsCircular) avatarPartner.borderRadius = 999;
          if (avatarPartnerNode) {
            avatarPartnerNode.style.left = `${pX}px`;
            avatarPartnerNode.style.top = `${pY}px`;
            avatarPartnerNode.style.width = `${pW}px`;
            avatarPartnerNode.style.height = `${pH}px`;
            if (partnerIsCircular) {
              avatarPartnerNode.style.borderRadius = '50%';
              const pImg = avatarPartnerNode.querySelector('img');
              if (pImg) pImg.style.borderRadius = '50%';
            }
          }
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

    const metrics = typeof Studio.getPageSurfaceMetrics === 'function'
      ? Studio.getPageSurfaceMetrics(pageId, card)
      : { rect: card.getBoundingClientRect(), scaleX: appState.zoom || 1.0, scaleY: appState.zoom || 1.0 };

    // Tâm xoay của đối tượng theo hệ tọa độ viewport thực tế
    const centerX = metrics.rect.left + (el.x + el.width / 2) * metrics.scaleX;
    const centerY = metrics.rect.top + (el.y + el.height / 2) * metrics.scaleY;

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
  // 10. SOẠN THẢO VĂN BẢN TRỰC TIẾP (HỖ TRỢ INLINE RICH TEXT RUNS), PLACEHOLDER 3 TRẠNG THÁI & AUTO-REFLOW
  // ========================================================
  let activeInlineSession = null;

  // Kiểm tra phần tử nhận focus/click có nằm trên thanh định dạng chữ hay không (để không đóng sớm phiên bôi đen)
  function isInlineFormatToolbarElement(target) {
    if (!target || typeof target.closest !== 'function') return false;
    return !!(
      target.closest('.studio-format-bar') ||
      target.closest('#toolbarColorPopover') ||
      target.closest('#colorToolbarPopover') ||
      target.closest('#sliderFontSize') ||
      target.closest('#inputFontSizeNum') ||
      target.closest('#inputTextColor')
    );
  }

  // Đồng bộ nội dung DOM đang gõ vào el.text & el.runs (không re-render DOM để giữ nguyên con trỏ)
  function syncActiveInlineDomToModel() {
    if (!activeInlineSession) return;
    const { node, el } = activeInlineSession;
    const rt = window.StudioRichText;
    if (rt && typeof rt.extractRunsFromNode === 'function') {
      const extracted = rt.extractRunsFromNode(node, el);
      el.text = extracted.text;
      if (extracted.runs) {
        el.runs = extracted.runs;
      } else {
        delete el.runs;
      }
    } else {
      el.text = (node.innerText !== undefined ? node.innerText : node.textContent || '').replace(/\r/g, '');
      delete el.runs;
    }
    el.isPlaceholder = false;
  }

  // Trả về vùng bôi đen cục bộ hiện hành { node, el, pageId, start, end } nếu đang bôi đen ít nhất 1 ký tự
  function getActiveInlineRange() {
    if (!activeInlineSession) return null;
    const { node, el, pageId } = activeInlineSession;
    if (!node || !document.body.contains(node) || node.getAttribute('contenteditable') !== 'true') {
      return null;
    }
    const rt = window.StudioRichText;
    const liveOffsets = rt && typeof rt.getSelectionOffsets === 'function'
      ? rt.getSelectionOffsets(node)
      : null;
    if (liveOffsets && liveOffsets.end > liveOffsets.start) {
      appState.inlineSelection = {
        elementId: el.id,
        pageId,
        start: liveOffsets.start,
        end: liveOffsets.end
      };
      return { node, el, pageId, start: liveOffsets.start, end: liveOffsets.end };
    }
    const saved = appState.inlineSelection;
    if (saved && saved.elementId === el.id && saved.end > saved.start) {
      return { node, el, pageId, start: saved.start, end: saved.end };
    }
    return null;
  }

  // Áp dụng định dạng cục bộ ('style' | 'toggle' | 'case') lên đúng đoạn chữ đang bôi đen
  function applyInlineRangeAction(actionType, prop, value, options = {}) {
    const rt = window.StudioRichText;
    const active = getActiveInlineRange();
    if (!rt || !active || !activeInlineSession) return false;

    const { node, el, pageId, start, end } = active;
    if (start >= end) return false;

    // Đồng bộ những ký tự vừa gõ trước khi tách runs
    syncActiveInlineDomToModel();
    const beforeSnap = options.skipUndo ? null : takeSnapshot();

    let changed = false;
    if (actionType === 'toggle') {
      changed = rt.toggleStyleInRange(el, start, end, prop);
    } else if (actionType === 'style') {
      changed = rt.applyStyleToRange(el, start, end, prop, value);
    } else if (actionType === 'case') {
      changed = rt.transformCaseInRange(el, start, end);
    }
    if (!changed) return false;

    // Cập nhật binding nếu đổi hoa/thường làm đổi el.text
    const targetPath = el.binding?.target || '';
    if (actionType === 'case' && targetPath && window.CanvasDataAdapter?.setNestedValue) {
      const wrapper = { general: appState.generalData, sections: appState.sectionsData };
      window.CanvasDataAdapter.setNestedValue(wrapper, targetPath, el.text);
      appState.generalData = wrapper.general;
      appState.sectionsData = wrapper.sections;
    }

    // Dựng lại DOM sạch từ runs và khôi phục vùng bôi đen đúng vị trí [start, end]
    rt.renderElementContent(node, el);
    appState.inlineSelection = { elementId: el.id, pageId, start, end };

    if (!options.keepExternalFocus) {
      try {
        node.focus({ preventScroll: true });
      } catch (_) {
        node.focus();
      }
      rt.restoreSelectionOffsets(node, start, end);
    }

    // Đo lại chiều cao (khi đổi cỡ chữ / font / in đậm trên 1 phần văn bản) và đồng bộ thanh công cụ
    if (typeof Studio.measureAndReflow === 'function') {
      Studio.measureAndReflow(pageId, el.id);
    }
    refreshBoundingBox();

    if (appState.metadata) {
      appState.metadata.isSampleContent = false;
    }
    if (!options.skipUndo && beforeSnap) {
      pushUndoSnapshot(beforeSnap);
      activeInlineSession.beforeSnapshot = takeSnapshot();
      activeInlineSession.originalText = el.text || '';
      activeInlineSession.originalRunsJson = JSON.stringify(el.runs || null);
      window.cycleMockSaveState('dirty');
    }
    if (typeof Studio.syncRibbonWithSelectedElement === 'function') {
      Studio.syncRibbonWithSelectedElement();
    }
    return true;
  }

  // Đóng phiên soạn thảo inline hiện tại (nếu đang mở)
  function finishActiveInlineEditing() {
    if (activeInlineSession && typeof activeInlineSession.finish === 'function') {
      activeInlineSession.finish();
    }
  }

  function startInlineTextEditing(node, el, pageId) {
    if (!node || !el) return;
    if (activeInlineSession && activeInlineSession.node === node && node.getAttribute('contenteditable') === 'true') {
      return;
    }
    if (activeInlineSession && activeInlineSession.node !== node) {
      finishActiveInlineEditing();
    }

    const targetPageId = pageId || appState.selectedPageId || appState.activePageId;
    const rt = window.StudioRichText;
    const wasPlaceholder = el.isPlaceholder === true;
    const session = {
      node,
      el,
      pageId: targetPageId,
      beforeSnapshot: takeSnapshot(),
      wasPlaceholder,
      originalText: wasPlaceholder ? '' : (el.text || ''),
      originalRunsJson: JSON.stringify(el.runs || null),
      finished: false,
      finish: null
    };
    activeInlineSession = session;

    // Tự động xóa chữ gợi ý (Placeholder) ngay khi nhấp đúp để gõ nội dung thật
    if (wasPlaceholder) {
      node.textContent = '';
      node.classList.remove('is-placeholder-node');
      delete el.runs;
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

    const onCompStart = () => { appState.isComposing = true; };
    const onCompEnd = () => {
      appState.isComposing = false;
      syncActiveInlineDomToModel();
    };

    const onInput = () => {
      if (appState.isComposing) return;
      syncActiveInlineDomToModel();
    };

    // Chặn dán HTML rác từ web/Word: dán văn bản thuần kế thừa định dạng tại con trỏ
    const onPaste = (e) => {
      e.preventDefault();
      const plain = (e.clipboardData || window.clipboardData)?.getData('text/plain') || '';
      if (!plain) return;
      if (typeof document.execCommand === 'function') {
        document.execCommand('insertText', false, plain);
      } else {
        const sel = window.getSelection();
        if (sel && sel.rangeCount > 0) {
          const r = sel.getRangeAt(0);
          r.deleteContents();
          r.insertNode(document.createTextNode(plain));
          r.collapse(false);
        }
      }
      syncActiveInlineDomToModel();
    };

    // Phím tắt Ctrl+B / Ctrl+I / Ctrl+U trực tiếp trên đoạn chữ đang bôi đen & Escape để thoát sửa
    const onKeyDown = (e) => {
      if (appState.isComposing) return;
      if (e.key === 'Escape') {
        e.preventDefault();
        e.stopPropagation();
        finishEditing();
        return;
      }
      const isCtrlOrCmd = e.ctrlKey || e.metaKey;
      if (isCtrlOrCmd && ['b', 'B', 'i', 'I', 'u', 'U'].includes(e.key)) {
        const activeRange = getActiveInlineRange();
        if (activeRange && activeRange.end > activeRange.start) {
          e.preventDefault();
          e.stopPropagation();
          const k = e.key.toLowerCase();
          const prop = k === 'b' ? 'fontWeight' : (k === 'i' ? 'fontStyle' : 'textDecoration');
          applyInlineRangeAction('toggle', prop);
        } else {
          // Tránh trình duyệt chèn thẻ b/i/u khi chưa bôi đen đoạn nào
          e.preventDefault();
        }
      }
    };

    // Theo dõi vùng bôi đen để đồng bộ hiển thị thanh định dạng (Font, Cỡ chữ, B/I/U, Màu) theo con trỏ
    const onSelectionChange = () => {
      if (session.finished || !rt || typeof rt.getSelectionOffsets !== 'function') return;
      const offsets = rt.getSelectionOffsets(node);
      if (!offsets) return;
      appState.inlineSelection = {
        elementId: el.id,
        pageId: targetPageId,
        start: offsets.start,
        end: offsets.end
      };
      if (typeof Studio.syncRibbonWithSelectedElement === 'function') {
        Studio.syncRibbonWithSelectedElement();
      }
    };

    // Nếu người dùng đang mở dropdown Font/Cỡ chữ trên toolbar rồi click ra ngoài (không click vào node/toolbar) -> đóng phiên
    const onOutsideMouseDown = (e) => {
      if (session.finished) return;
      if (node.contains(e.target) || isInlineFormatToolbarElement(e.target)) return;
      finishEditing();
    };

    function finishEditing() {
      if (session.finished) return;
      session.finished = true;
      if (activeInlineSession === session) {
        activeInlineSession = null;
      }

      node.removeAttribute('contenteditable');
      node.removeEventListener('blur', onBlur);
      node.removeEventListener('compositionstart', onCompStart);
      node.removeEventListener('compositionend', onCompEnd);
      node.removeEventListener('input', onInput);
      node.removeEventListener('paste', onPaste);
      node.removeEventListener('keydown', onKeyDown);
      document.removeEventListener('selectionchange', onSelectionChange);
      document.removeEventListener('mousedown', onOutsideMouseDown, true);
      appState.inlineSelection = null;

      let extractedText = '';
      let extractedRuns = null;
      if (rt && typeof rt.extractRunsFromNode === 'function') {
        const res = rt.extractRunsFromNode(node, el);
        extractedText = res.text;
        extractedRuns = res.runs;
      } else {
        extractedText = (node.innerText !== undefined ? node.innerText : node.textContent || '').replace(/\r/g, '');
      }

      const rawTrimmed = extractedText.trim();
      const adapter = window.CanvasDataAdapter;
      const targetPath = el.binding?.target || '';
      const resolvedPlaceholder = adapter?.getPlaceholderForBinding
        ? adapter.getPlaceholderForBinding(targetPath, el.placeholder)
        : (el.placeholder || '');

      let stateChanged = false;

      if (rawTrimmed === '') {
        delete el.runs;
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
        stateChanged = !session.wasPlaceholder || session.originalText !== '';
      } else {
        // Cắt khoảng trắng đầu/cuối nếu không làm hỏng offset runs, ngược lại giữ nguyên extractedText đã sạch
        el.text = extractedRuns ? extractedText : rawTrimmed;
        el.isPlaceholder = false;
        if (extractedRuns) {
          el.runs = extractedRuns;
        } else {
          delete el.runs;
        }
        if (rt && typeof rt.renderElementContent === 'function') {
          rt.renderElementContent(node, el);
        } else {
          node.textContent = el.text;
        }
        node.classList.remove('is-placeholder-node');

        if (targetPath && adapter?.setNestedValue) {
          const wrapper = { general: appState.generalData, sections: appState.sectionsData };
          adapter.setNestedValue(wrapper, targetPath, el.text.trim());
          appState.generalData = wrapper.general;
          appState.sectionsData = wrapper.sections;
        }
        const newRunsJson = JSON.stringify(el.runs || null);
        stateChanged = session.wasPlaceholder || el.text !== session.originalText || newRunsJson !== session.originalRunsJson;
      }

      if (typeof Studio.measureAndReflow === 'function') {
        Studio.measureAndReflow(targetPageId, el.id);
      }

      if (stateChanged) {
        if (appState.metadata) {
          appState.metadata.isSampleContent = false;
        }
        // Tự động cập nhật tên CV (Vị trí_Họ và tên) ngay khi sinh viên điền đủ Họ tên & Vị trí
        if ((targetPath === 'general.fullName' || targetPath === 'general.jobTitle') && typeof Studio.syncSmartCvTitle === 'function') {
          Studio.syncSmartCvTitle(false);
        }
        pushUndoSnapshot(session.beforeSnapshot);
        window.cycleMockSaveState('dirty');
      }
      if (typeof Studio.syncRibbonWithSelectedElement === 'function') {
        Studio.syncRibbonWithSelectedElement();
      }
    }

    session.finish = finishEditing;

    function onBlur(e) {
      // Nếu focus chuyển lên thanh định dạng (dropdown Font, Cỡ chữ, Ô màu...) -> giữ phiên & vùng bôi đen!
      if (isInlineFormatToolbarElement(e.relatedTarget)) {
        syncActiveInlineDomToModel();
        return;
      }
      finishEditing();
    }

    node.addEventListener('compositionstart', onCompStart);
    node.addEventListener('compositionend', onCompEnd);
    node.addEventListener('input', onInput);
    node.addEventListener('paste', onPaste);
    node.addEventListener('keydown', onKeyDown);
    node.addEventListener('blur', onBlur);
    document.addEventListener('selectionchange', onSelectionChange);
    document.addEventListener('mousedown', onOutsideMouseDown, true);
  }


  // Xử lý sự kiện thả (Drop) vào trang A4 đúng tại tọa độ Live Ghost Preview cho Khối CV & 4 nhóm yếu tố
  function handlePageDrop(e, pageId, explicitOrigin = null) {
    setActivePage(pageId);

    let payload = null;
    try {
      const dataStr = e.dataTransfer.getData('application/json');
      if (dataStr) payload = JSON.parse(dataStr);
    } catch (err) {
      payload = null;
    }
    if (!payload && window.__SMARTCV_ACTIVE_DRAG) {
      payload = window.__SMARTCV_ACTIVE_DRAG;
    }
    window.__SMARTCV_ACTIVE_DRAG = null;
    if (!payload || !payload.kind) return;

    const accentColor = appState.theme?.primaryColor || '#2563eb';
    const accentBg = appState.theme?.accentBgColor || '#eff6ff';

    if (payload.kind === 'cv-block') {
      const tpl = cvBlockTemplates.find(t => t.key === payload.templateKey);
      if (tpl) insertBlockIntoActivePage(tpl, e.clientX, e.clientY, pageId, explicitOrigin);
    } else if (payload.kind === 'profile-block' && typeof Studio.insertSavedProfileBlockById === 'function') {
      Studio.insertSavedProfileBlockById(payload.blockId, e.clientX, e.clientY, pageId, explicitOrigin);
    } else if (payload.kind === 'preset-heading-level') {
      const lvl = payload.level || 'h2';
      const sz = Number(payload.fontSize) || 22;
      insertTextPreset({
        key: lvl,
        preview: `Tiêu đề ${lvl.toUpperCase()}`,
        fontSize: sz,
        fontWeight: payload.fontWeight || 'bold',
        color: '#0f172a',
        width: 340,
        height: sz + 16
      }, e.clientX, e.clientY, pageId, explicitOrigin);
    } else if (payload.kind === 'preset-text') {
      const preset = textPresets.find(p => p.key === payload.presetKey) || textPresets[3];
      if (preset) insertTextPreset(preset, e.clientX, e.clientY, pageId, explicitOrigin);
    } else if (payload.kind === 'preset-shape-kind') {
      const shapeKind = payload.shapeKind || 'rectangle';
      const shapePreset = Studio.buildShapePresetByKind(shapeKind, accentColor, accentBg);
      insertShapePreset(shapePreset, e.clientX, e.clientY, pageId, explicitOrigin);
      if (typeof Studio.recordRecentGraphic === 'function') {
        Studio.recordRecentGraphic({ kind: 'shape', shapeKind, label: shapePreset?.label || shapeKind });
      }
    } else if (payload.kind === 'preset-line-style') {
      const lineStyle = payload.lineStyle || 'solid';
      const strokeWidth = payload.strokeWidth || 2;
      const linePreset = Studio.buildLinePresetByStyle(lineStyle, strokeWidth, accentColor);
      insertShapePreset(linePreset, e.clientX, e.clientY, pageId, explicitOrigin);
      if (typeof Studio.recordRecentGraphic === 'function') {
        Studio.recordRecentGraphic({ kind: 'line', lineStyle, strokeWidth, label: linePreset?.label || lineStyle });
      }
    } else if (payload.kind === 'preset-shape') {
      const shapePreset = elementPresets.shapes.find(s => s.key === payload.shapeKey);
      if (shapePreset) insertShapePreset(shapePreset, e.clientX, e.clientY, pageId, explicitOrigin);
    } else if (payload.kind === 'preset-icon') {
      insertIconPreset(payload.iconClass, e.clientX, e.clientY, pageId, explicitOrigin);
      if (typeof Studio.recordRecentIcon === 'function') {
        Studio.recordRecentIcon(payload.iconClass);
      }
    }
  }

  // Chèn khối CV vào trang với Group Bounding Box Clamping (đặt đúng tọa độ Ghost nếu kéo thả)
  function insertBlockIntoActivePage(template, mouseX, mouseY, pageId, explicitOrigin = null) {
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

    if (explicitOrigin && typeof explicitOrigin.x === 'number' && typeof explicitOrigin.y === 'number') {
      targetOriginX = explicitOrigin.x;
      targetOriginY = explicitOrigin.y;
    } else if (mouseX !== null && mouseY !== null && pageCard && mathCore && mathCore.computeGroupDropCoordinates) {
      const metrics = typeof Studio.getPageSurfaceMetrics === 'function'
        ? Studio.getPageSurfaceMetrics(targetPageId, pageCard)
        : { rect: pageCard.getBoundingClientRect(), scaleX: appState.zoom || 1.0 };
      const coords = mathCore.computeGroupDropCoordinates(
        mouseX, mouseY, metrics.rect, metrics.scaleX,
        groupWidth, groupHeight, 794, 1123, 20
      );
      targetOriginX = coords.x;
      targetOriginY = coords.y;
    } else {
      // Nếu chèn bằng nút bấm: bỏ qua khung/viền trang trí nền, đặt ngay dưới phần tử nội dung cuối cùng
      const contentEls = page.elements.filter(el => {
        if (el.locked) return false;
        const bottom = (el.y || 0) + (el.height || 0);
        if (el.type === 'shape' && ((el.width || 0) >= 680 && (el.height || 0) >= 400 || bottom >= 1095)) return false;
        if (el.type === 'shape' && (el.y || 0) >= 1060) return false;
        return el.type === 'text' || el.type === 'image' || bottom < 1095;
      });
      if (contentEls.length > 0) {
        const lowestEl = contentEls.reduce((max, el) => (el.y + el.height > max.y + max.height ? el : max), contentEls[0]);
        targetOriginX = Math.max(24, Math.min(lowestEl.x || 48, 794 - groupWidth - 24));
        targetOriginY = Math.max(36, Math.min(lowestEl.y + lowestEl.height + 18, 1123 - groupHeight - 36));
      }
    }

    // Tìm max zIndex hiện tại
    const maxZ = page.elements.reduce((max, el) => Math.max(max, el.zIndex || 1), 1);

    // Sinh các phần tử mới với ID duy nhất, gắn Loose Group & kế thừa Theme hiện tại (Màu chủ đề + Font)
    const themePrimary = appState.theme?.primaryColor || '#2563eb';
    const themeFont = appState.theme?.bodyFont || appState.theme?.headingFont || 'Inter, sans-serif';
    const themedTemplateEls = template.elements.map(tplEl => {
      const cloned = JSON.parse(JSON.stringify(tplEl));
      if (cloned.type === 'text' && cloned.fontFamily === 'Inter, sans-serif') {
        cloned.fontFamily = themeFont;
      }
      if (cloned.color === '#2563eb' || cloned.themeRole === 'primary') {
        cloned.color = themePrimary;
        cloned.themeRole = 'primary';
      }
      if (cloned.stroke === '#2563eb' || cloned.strokeRole === 'primary') {
        cloned.stroke = themePrimary;
        cloned.strokeRole = 'primary';
      }
      return cloned;
    });

    const blockGroupId = `grp_blk_${Date.now().toString(36)}`;
    let newElements = [];
    if (mathCore && mathCore.generateBlockElements) {
      newElements = mathCore.generateBlockElements(themedTemplateEls, targetOriginX, targetOriginY, maxZ + 1)
        .map(item => ({ ...item, groupId: blockGroupId, autoFlow: true }));
    } else {
      const timePrefix = Date.now().toString(36);
      newElements = themedTemplateEls.map((tplEl, idx) => ({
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
    if (typeof Studio.renderBlocksCatalog === 'function') Studio.renderBlocksCatalog();
    window.cycleMockSaveState('dirty');
  }

  // Chèn một preset văn bản
  function insertTextPreset(preset, mouseX, mouseY, pageId, explicitOrigin = null) {
    const targetPageId = pageId || appState.activePageId;
    if (isPageLocked(targetPageId)) {
      alert('Trang này đang bị khóa. Vui lòng mở khóa trang trước khi chèn nội dung mới!');
      return;
    }
    const page = appState.documentData.pages.find(p => p.id === targetPageId);
    if (!page) return;

    // Tính toán độ lệch so le khi chèn bằng nút bấm liên tiếp
    const staggerOffset = (mouseX === null && mouseY === null && !explicitOrigin) ? ((appState.insertStaggerCount++ % 5) * 20) : 0;
    let posX = 48 + staggerOffset, posY = 100 + staggerOffset;
    const pageCard = document.getElementById(`a4Card_${targetPageId}`);
    if (explicitOrigin && typeof explicitOrigin.x === 'number' && typeof explicitOrigin.y === 'number') {
      posX = explicitOrigin.x;
      posY = explicitOrigin.y;
    } else if (mouseX !== null && mouseY !== null && pageCard) {
      const metrics = typeof Studio.getPageSurfaceMetrics === 'function'
        ? Studio.getPageSurfaceMetrics(targetPageId, pageCard)
        : { rect: pageCard.getBoundingClientRect(), scaleX: appState.zoom || 1.0 };
      const mathCore = window.CanvasMathCore;
      if (mathCore && mathCore.computeGroupDropCoordinates) {
        const coords = mathCore.computeGroupDropCoordinates(mouseX, mouseY, metrics.rect, metrics.scaleX, preset.width, preset.height, 794, 1123, 20);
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
      fontFamily: appState.theme?.bodyFont || 'Inter, sans-serif',
      color: preset.color,
      lineHeight: preset.lineHeight || 1.5,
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
  function insertShapePreset(shapePreset, mouseX, mouseY, pageId, explicitOrigin = null) {
    const targetPageId = pageId || appState.activePageId;
    if (isPageLocked(targetPageId)) {
      alert('Trang này đang bị khóa. Vui lòng mở khóa trang trước khi chèn nội dung mới!');
      return;
    }
    const page = appState.documentData.pages.find(p => p.id === targetPageId);
    if (!page) return;

    // Tính toán độ lệch so le khi chèn bằng nút bấm liên tiếp
    const staggerOffset = (mouseX === null && mouseY === null && !explicitOrigin) ? ((appState.insertStaggerCount++ % 5) * 20) : 0;
    let posX = 48 + staggerOffset, posY = 120 + staggerOffset;
    const pageCard = document.getElementById(`a4Card_${targetPageId}`);
    if (explicitOrigin && typeof explicitOrigin.x === 'number' && typeof explicitOrigin.y === 'number') {
      posX = explicitOrigin.x;
      posY = explicitOrigin.y;
    } else if (mouseX !== null && mouseY !== null && pageCard) {
      const metrics = typeof Studio.getPageSurfaceMetrics === 'function'
        ? Studio.getPageSurfaceMetrics(targetPageId, pageCard)
        : { rect: pageCard.getBoundingClientRect(), scaleX: appState.zoom || 1.0 };
      const mathCore = window.CanvasMathCore;
      if (mathCore && mathCore.computeGroupDropCoordinates) {
        const coords = mathCore.computeGroupDropCoordinates(mouseX, mouseY, metrics.rect, metrics.scaleX, shapePreset.width, shapePreset.height, 794, 1123, 20);
        posX = coords.x;
        posY = coords.y;
      }
    }

    const maxZ = page.elements.reduce((max, el) => Math.max(max, el.zIndex || 1), 1);
    const safeShapeType = (shapePreset.shapeType === 'rect' || !shapePreset.shapeType) ? 'rectangle' : shapePreset.shapeType;
    const rawLineStyle = shapePreset.strokeStyle || shapePreset.lineStyle || 'solid';
    const normalizedStrokeStyle = (rawLineStyle === 'dashed' || rawLineStyle === 'dotted') ? rawLineStyle : 'solid';
    const newEl = {
      id: `el_shp_${Date.now().toString(36)}_${Math.random().toString(36).substring(2, 6)}`,
      type: 'shape',
      shapeType: safeShapeType,
      x: posX,
      y: posY,
      width: shapePreset.width,
      height: shapePreset.height,
      fill: shapePreset.fill || 'transparent',
      stroke: shapePreset.stroke || '#000000',
      strokeWidth: shapePreset.strokeWidth || 1,
      strokeStyle: normalizedStrokeStyle,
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
  function insertIconPreset(iconClass, mouseX, mouseY, pageId, explicitOrigin = null) {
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

    const staggerOffset = (mouseX === null && mouseY === null && !explicitOrigin) ? ((appState.insertStaggerCount++ % 5) * 20) : 0;
    let posX = 60 + staggerOffset, posY = 140 + staggerOffset;
    const pageCard = document.getElementById(`a4Card_${targetPageId}`);
    if (explicitOrigin && typeof explicitOrigin.x === 'number' && typeof explicitOrigin.y === 'number') {
      posX = explicitOrigin.x;
      posY = explicitOrigin.y;
    } else if (mouseX !== null && mouseY !== null && pageCard && mathCore && mathCore.computeGroupDropCoordinates) {
      const metrics = typeof Studio.getPageSurfaceMetrics === 'function'
        ? Studio.getPageSurfaceMetrics(targetPageId, pageCard)
        : { rect: pageCard.getBoundingClientRect(), scaleX: appState.zoom || 1.0 };
      const coords = mathCore.computeGroupDropCoordinates(mouseX, mouseY, metrics.rect, metrics.scaleX, 40, 40, 794, 1123, 20);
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
    // Chỉ chạy vòng lặp RAF khi phần tử #statusFpsCounter thực sự tồn tại trên DOM (tránh tốn CPU nền)
    if (!document.getElementById('statusFpsCounter')) return;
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
    duplicateSelectedElement,
    toggleSelectedElementLock,
    alignSelectedElements,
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
    getActiveInlineRange,
    applyInlineRangeAction,
    finishActiveInlineEditing,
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
