/**
 * SmartCV Canvas Studio - Module: studio-renderer.js
 * Chức năng: Bộ dựng Trang A4 Đa tầng, Khung chọn Bounding Box & Khay Thumbnail
 */
(function (Studio) {
  'use strict';
  const { appState } = Studio;
  const isPageLocked = (...args) => Studio.isPageLocked(...args);
  const getSelectedElement = (...args) => Studio.getSelectedElement(...args);
  const updatePageCounter = (...args) => Studio.updatePageCounter(...args);
  const setActivePage = (...args) => Studio.setActivePage(...args);
  const addNewBlankPage = (...args) => Studio.addNewBlankPage(...args);
  const duplicatePageAction = (...args) => Studio.duplicatePageAction(...args);
  const deletePageAction = (...args) => Studio.deletePageAction(...args);
  const movePageAction = (...args) => Studio.movePageAction(...args);
  const togglePageLock = (...args) => Studio.togglePageLock(...args);
  const initiateElementMove = (...args) => Studio.initiateElementMove(...args);
  const initiateElementResize = (...args) => Studio.initiateElementResize(...args);
  const initiateElementRotate = (...args) => Studio.initiateElementRotate(...args);
  const startInlineTextEditing = (...args) => Studio.startInlineTextEditing(...args);
  const handlePageDrop = (...args) => Studio.handlePageDrop(...args);
  const syncRibbonWithSelectedElement = (...args) => Studio.syncRibbonWithSelectedElement(...args);
  const highlightLayerItem = (...args) => Studio.highlightLayerItem(...args);
  const syncInspectorWithSelectedElement = (...args) => Studio.syncInspectorWithSelectedElement(...args);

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


  Object.assign(Studio, {
    bindThumbnailsDrawer,
    toggleThumbnailsDrawer,
    renderThumbnailsDrawer,
    renderA4Pages,
    createBoundNode,
    createBoundingBoxElement,
    selectElement,
    clearSelection,
    refreshBoundingBox
  });
})(window.CanvasStudio = window.CanvasStudio || {});
