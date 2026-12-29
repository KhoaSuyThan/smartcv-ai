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

    // Nhấp vào vùng nền xám bên ngoài trang A4 coi như nhấp khoảng trống: bỏ chọn phần tử & ẩn khung thuộc tính
    if (!viewport.dataset.outsideClearBound) {
      viewport.dataset.outsideClearBound = '1';
      viewport.addEventListener('mousedown', (e) => {
        if (e.button !== 0) return;
        const target = e.target;
        const isOutsidePaper = (
          target === viewport ||
          target.classList.contains('a4-page-card-slot') ||
          target.classList.contains('page-insert-divider')
        );
        if (!isOutsidePaper) return;
        if (document.activeElement && document.activeElement.isContentEditable) {
          document.activeElement.blur();
        }
        clearSelection();
      });
    }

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

      // Nhận diện kéo thả khối CV & 4 nhóm yếu tố đồ họa kèm Live Drag Ghost Preview đầy đủ
      pageWrapper.addEventListener('dragover', (e) => {
        e.preventDefault();
        e.dataTransfer.dropEffect = 'copy';
        if (!page.isLocked) {
          updateDragGhostPreview(e, pageWrapper, page.id);
        }
      });

      pageWrapper.addEventListener('dragleave', (e) => {
        if (!pageWrapper.contains(e.relatedTarget)) {
          clearDragGhostPreviews(page.id);
        }
      });

      pageWrapper.addEventListener('drop', (e) => {
        e.preventDefault();
        const ghostPos = (window.__SMARTCV_LAST_GHOST_POS && window.__SMARTCV_LAST_GHOST_POS.pageId === page.id)
          ? { x: window.__SMARTCV_LAST_GHOST_POS.x, y: window.__SMARTCV_LAST_GHOST_POS.y }
          : null;
        clearDragGhostPreviews();
        if (page.isLocked) {
          alert('Trang này đang bị khóa, không thể chèn nội dung mới!');
          return;
        }
        handlePageDrop(e, page.id, ghostPos);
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

      // 3. Mặt giấy A4 chứa nội dung (gắn force-light-card để site.css Dark Mode không biến contenteditable trên giấy trắng thành nền đen)
      const surface = document.createElement('div');
      surface.className = `a4-page-surface force-light-card${appState.showGrid ? ' show-grid' : ''}${appState.showPrintMargins ? ' show-print-margins' : ''}`;
      surface.id = `surface_${page.id}`;
      surface.style.background = page.background || '#ffffff';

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

      // Khung kéo khoanh vùng chọn nhiều phần tử (Marquee / Lasso Selection)
      const marqueeBox = document.createElement('div');
      marqueeBox.className = 'canvas-marquee-box';
      marqueeBox.id = `marquee_${page.id}`;
      overlay.appendChild(marqueeBox);

      pageWrapper.appendChild(overlay);

      // Nhấp vùng trống để bỏ chọn, hoặc kéo chuột để khoanh vùng chọn nhiều phần tử (Marquee Selection)
      pageWrapper.addEventListener('mousedown', (e) => {
        if (e.button !== 0) return;
        const isEmptyTarget = (e.target === pageWrapper || e.target === surface || e.target === overlay);
        if (!isEmptyTarget) return;
        if (page.isLocked) {
          clearSelection();
          return;
        }
        startMarqueeSelection(e, pageWrapper, page);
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
    if (el.isPlaceholder === true) {
      node.classList.add('is-placeholder-node');
    }
    if (el.groupId) {
      node.dataset.groupId = el.groupId;
    }
    if (el.isHidden) {
      node.style.display = 'none';
    }
    if (el.opacity !== undefined && el.opacity !== null) {
      node.style.opacity = (el.opacity / 100).toString();
    }

    if (el.type === 'shape') {
      const normalizedShape = (el.shapeType === 'rect' || !el.shapeType) ? 'rectangle' : el.shapeType;
      const fillVal = el.fill || 'transparent';
      const strokeVal = el.stroke || '';
      const strokeW = el.strokeWidth !== undefined ? Number(el.strokeWidth) : 1;

      if (normalizedShape === 'rectangle' || normalizedShape === 'circle') {
        if (typeof fillVal === 'string' && fillVal.includes('gradient(')) {
          node.style.background = fillVal;
        } else {
          node.style.backgroundColor = fillVal;
        }
        if (strokeVal && strokeW > 0) {
          node.style.border = `${strokeW}px ${el.strokeStyle || 'solid'} ${strokeVal}`;
        }
        if (normalizedShape === 'circle') {
          node.style.borderRadius = '50%';
        } else if (el.borderRadius) {
          const idL = String(el.id || '').toLowerCase();
          const grpL = String(el.groupId || '').toLowerCase();
          const isAvatarRing = idL.includes('avatar') || grpL.includes('avatar');
          const minSide = Math.min(Number(el.width || 0), Number(el.height || 0));
          const isFullRound = el.borderRadius >= 500 || (isAvatarRing && minSide >= 40 && el.borderRadius >= minSide / 2 - 2);
          node.style.borderRadius = isFullRound ? '50%' : `${el.borderRadius}px`;
        }
        // Cho phép nhấp đúp tải ảnh trực tiếp khi CV chỉ còn khung viền avatar (thiếu node el-avatar)
        const shapeIdL = String(el.id || '').toLowerCase();
        const shapeGrpL = String(el.groupId || '').toLowerCase();
        if ((shapeIdL.includes('avatar') || shapeGrpL.includes('avatar')) && !el.isLocked) {
          node.addEventListener('dblclick', (e) => {
            if (el.isLocked || isPageLocked(pageId)) return;
            const pg = appState.documentData?.pages?.find(p => p.id === pageId);
            const hasAvatarImg = pg && Array.isArray(pg.elements) && pg.elements.some(other =>
              other && other.type === 'image' && (
                String(other.id || '').toLowerCase().includes('avatar') ||
                String(other.groupId || '').toLowerCase().includes('avatar') ||
                other.binding?.target === 'general.avatar'
              )
            );
            if (hasAvatarImg) return;
            e.stopPropagation();
            const fileInput = document.getElementById('assetImageUploadInput');
            if (fileInput) {
              appState.pendingReplaceImageId = el.id;
              fileInput.value = '';
              fileInput.click();
            }
          });
        }
      } else if (normalizedShape === 'line') {
        const lineStyle = (el.strokeStyle || 'solid').toLowerCase();
        const lineColor = strokeVal || '#000000';
        const lineThickness = Math.max(1, strokeW || 1);
        const svgLineStyles = new Set([
          'arrow-line', 'arrow-both', 'arrow-dashed',
          'dot-both', 'hollow-dot-both', 'diamond-both', 'vertical-line'
        ]);
        if (lineStyle === 'vertical-line') {
          node.style.width = `${Math.max(lineThickness + 10, el.width || 12)}px`;
          node.style.height = `${Math.max(40, el.height || 180)}px`;
          node.style.display = el.isHidden ? 'none' : 'flex';
          node.style.justifyContent = 'center';
        } else {
          node.style.height = `${svgLineStyles.has(lineStyle) ? Math.max(lineThickness + 12, 16) : Math.max(lineThickness, 6)}px`;
          node.style.display = el.isHidden ? 'none' : 'flex';
          node.style.alignItems = 'center';
        }

        if (lineStyle === 'gradient') {
          const bar = document.createElement('div');
          bar.style.width = '100%';
          bar.style.height = `${Math.max(2, lineThickness)}px`;
          bar.style.borderRadius = '999px';
          bar.style.background = `linear-gradient(90deg, transparent 0%, ${lineColor} 50%, transparent 100%)`;
          bar.style.pointerEvents = 'none';
          node.appendChild(bar);
        } else if (svgLineStyles.has(lineStyle) && typeof Studio.renderLineSvgMarkup === 'function') {
          node.innerHTML = Studio.renderLineSvgMarkup(lineStyle, lineColor, lineThickness, el.width || 360);
        } else {
          const bar = document.createElement('div');
          bar.style.width = '100%';
          bar.style.height = lineStyle === 'double' ? `${Math.max(4, lineThickness)}px` : '0px';
          bar.style.borderTop = `${lineStyle === 'double' ? Math.max(4, lineThickness) : lineThickness}px ${lineStyle} ${lineColor}`;
          bar.style.pointerEvents = 'none';
          node.appendChild(bar);
        }
      } else if (typeof Studio.getShapeSvgDefinition === 'function' && Studio.getShapeSvgDefinition(normalizedShape)) {
        // Vẽ vector SVG sắc nét cho toàn bộ 48 hình dạng (đa giác, mũi tên, ngôi sao, huy hiệu, ghi chú...)
        const def = Studio.getShapeSvgDefinition(normalizedShape);
        const svgNS = 'http://www.w3.org/2000/svg';
        const svg = document.createElementNS(svgNS, 'svg');
        svg.setAttribute('viewBox', '0 0 100 100');
        svg.setAttribute('preserveAspectRatio', 'none');
        svg.style.width = '100%';
        svg.style.height = '100%';
        svg.style.display = 'block';
        svg.style.pointerEvents = 'none';

        let svgFill = fillVal;
        if (typeof svgFill === 'string' && svgFill.includes('gradient(')) {
          const hexMatch = svgFill.match(/#[0-9a-fA-F]{3,8}/);
          svgFill = hexMatch ? hexMatch[0] : '#2563eb';
        }

        const shapeEl = document.createElementNS(svgNS, def.tag === 'path' ? 'path' : 'polygon');
        if (def.tag === 'path') {
          shapeEl.setAttribute('d', def.d);
        } else {
          shapeEl.setAttribute('points', def.points);
        }

        shapeEl.setAttribute('fill', svgFill || '#e2e8f0');
        if (strokeVal && strokeW > 0) {
          shapeEl.setAttribute('stroke', strokeVal);
          shapeEl.setAttribute('stroke-width', String(Math.max(1, strokeW * 1.5)));
          shapeEl.setAttribute('vector-effect', 'non-scaling-stroke');
          if (el.strokeStyle === 'dashed') {
            shapeEl.setAttribute('stroke-dasharray', '6 4');
          } else if (el.strokeStyle === 'dotted') {
            shapeEl.setAttribute('stroke-dasharray', '2 4');
            shapeEl.setAttribute('stroke-linecap', 'round');
          }
        }
        if (el.borderRadius) {
          node.style.borderRadius = el.borderRadius >= 500 ? '50%' : `${el.borderRadius}px`;
          node.style.overflow = 'hidden';
        }
        svg.appendChild(shapeEl);
        node.appendChild(svg);
      }
    } else if (el.type === 'text') {
      // Dựng nội dung văn bản (hỗ trợ cả văn bản thuần lẫn các đoạn con định dạng riêng el.runs, an toàn XSS 100%)
      if (window.StudioRichText && typeof window.StudioRichText.renderElementContent === 'function') {
        window.StudioRichText.renderElementContent(node, el);
      } else {
        const rawText = typeof el.text === 'string' ? el.text : '';
        node.textContent = rawText
          .replace(/&amp;/g, '&')
          .replace(/&lt;/g, '<')
          .replace(/&gt;/g, '>')
          .replace(/&quot;/g, '"')
          .replace(/&#39;/g, "'");
      }
      node.style.fontSize = `${el.fontSize || 12}px`;
      node.style.fontWeight = el.fontWeight || 'normal';
      node.style.fontFamily = el.fontFamily || 'Inter, sans-serif';
      node.style.color = el.color || '#000000';
      if (el.backgroundColor) {
        if (typeof el.backgroundColor === 'string' && el.backgroundColor.includes('gradient(')) {
          node.style.background = el.backgroundColor;
        } else {
          node.style.backgroundColor = el.backgroundColor;
        }
      }
      if (el.fontStyle) node.style.fontStyle = el.fontStyle;
      if (el.textDecoration) node.style.textDecoration = el.textDecoration;
      if (el.lineHeight) node.style.lineHeight = el.lineHeight;
      if (el.letterSpacing !== undefined) node.style.letterSpacing = `${el.letterSpacing}px`;
      if (el.textAlign) node.style.textAlign = el.textAlign;
      node.style.whiteSpace = 'pre-wrap';
      node.style.wordBreak = 'break-word';

      // Inline Rich Text Editing: Nhấp đúp chuột để gõ chữ
      node.addEventListener('dblclick', (e) => {
        if (el.isLocked || isPageLocked(pageId)) return;
        e.stopPropagation();
        startInlineTextEditing(node, el, pageId);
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
      if (el.backgroundColor && el.backgroundColor !== 'transparent') {
        node.style.backgroundColor = el.backgroundColor;
      }
      if (el.stroke && el.stroke !== 'transparent' && (el.strokeWidth || 0) > 0) {
        node.style.border = `${el.strokeWidth}px ${el.strokeStyle || 'solid'} ${el.stroke}`;
      }
      if (el.borderRadius) {
        node.style.borderRadius = el.borderRadius >= 500 ? '50%' : `${el.borderRadius}px`;
      }
      node.style.display = el.isHidden ? 'none' : 'flex';
      node.style.alignItems = 'center';
      node.style.justifyContent = 'center';
    } else if (el.type === 'image') {
      const hasSrc = typeof el.src === 'string' && el.src.trim().length > 0;
      const minSide = Math.min(Number(el.width || 0), Number(el.height || 0));
      const isRoundImg = Number(el.borderRadius || 0) >= 500 || (minSide >= 40 && Number(el.borderRadius || 0) >= minSide / 2 - 2);
      const borderRad = isRoundImg ? '50%' : (el.borderRadius ? `${el.borderRadius}px` : '0px');
      node.style.borderRadius = borderRad;
      node.style.overflow = 'hidden';
      const borderCss = (el.stroke && (el.strokeWidth === undefined || el.strokeWidth > 0))
        ? `${el.strokeWidth || 1}px solid ${el.stroke}`
        : 'none';

      // Khung placeholder gọn sạch khi chưa tải ảnh hoặc ảnh bị lỗi (tránh vỡ icon & chữ "Ảnh CV")
      const renderImagePlaceholder = () => {
        node.innerHTML = '';
        const ph = document.createElement('div');
        ph.style.width = '100%';
        ph.style.height = '100%';
        ph.style.display = 'flex';
        ph.style.flexDirection = 'column';
        ph.style.alignItems = 'center';
        ph.style.justifyContent = 'center';
        ph.style.gap = '4px';
        ph.style.background = '#f1f5f9';
        ph.style.color = '#64748b';
        ph.style.borderRadius = borderRad;
        if (borderCss !== 'none') ph.style.border = borderCss;
        ph.style.overflow = 'hidden';
        ph.style.userSelect = 'none';
        ph.innerHTML =
          '<svg width="42%" height="42%" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" style="opacity:0.75">' +
            '<circle cx="12" cy="8" r="4"></circle>' +
            '<path d="M5 20c0-3.8 3.1-6.5 7-6.5s7 2.7 7 6.5"></path>' +
          '</svg>' +
          '<span style="font-size:10px;font-weight:500;opacity:0.8;text-align:center;padding:0 6px;line-height:1.2;">Nhấp đúp tải ảnh</span>';
        node.appendChild(ph);
      };

      if (hasSrc) {
        const img = document.createElement('img');
        img.src = el.src;
        img.alt = '';
        img.loading = 'eager';
        img.draggable = false;
        img.style.width = '100%';
        img.style.height = '100%';
        img.style.objectFit = el.objectFit || 'cover';
        img.style.objectPosition = el.objectPosition || '50% 50%';
        img.style.display = 'block';
        if (el.borderRadius) img.style.borderRadius = borderRad;
        if (borderCss !== 'none') img.style.border = borderCss;
        img.onerror = renderImagePlaceholder;
        node.appendChild(img);
      } else {
        renderImagePlaceholder();
      }

      node.title = 'Nhấp đúp để thay ảnh đại diện';
      node.style.display = el.isHidden ? 'none' : 'block';

      // Nhấp đúp vào khung ảnh để thay ảnh trực tiếp tại chỗ (giữ nguyên khung tròn / 3:4)
      node.addEventListener('dblclick', (e) => {
        if (el.isLocked || isPageLocked(pageId)) return;
        e.stopPropagation();
        const fileInput = document.getElementById('assetImageUploadInput');
        if (fileInput) {
          appState.pendingReplaceImageId = el.id;
          fileInput.value = '';
          fileInput.click();
        }
      });
    }

    // Sự kiện Mousedown: Chọn phần tử (hỗ trợ Shift+Click / Ctrl+Click đa chọn & Alt+Click chọn lẻ trong nhóm)
    node.addEventListener('mousedown', (e) => {
      if (e.button !== 0) return; // Chỉ nhận chuột trái
      if (node.getAttribute('contenteditable') === 'true') return; // Không kéo khi đang gõ chữ

      e.stopPropagation();
      const isAdditive = !!(e.shiftKey || e.ctrlKey || e.metaKey);
      const alreadyInMulti = !isAdditive && !e.altKey &&
        appState.selectedPageId === pageId &&
        Array.isArray(appState.selectedElementIds) &&
        appState.selectedElementIds.length > 1 &&
        appState.selectedElementIds.includes(el.id);

      if (!alreadyInMulti) {
        selectElement(el.id, pageId, {
          additive: isAdditive,
          singleChild: !!e.altKey
        });
      }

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

    // Huy hiệu nhóm (Loose Group Badge) — Đã bỏ nhãn đỏ "Đã khóa", chỉ hiển thị icon khóa vàng gọn trên Floating Bar
    const groupBadge = document.createElement('div');
    groupBadge.className = 'bb-group-badge';
    groupBadge.innerHTML = '<i class="fa-solid fa-object-group"></i> Nhóm';
    box.appendChild(groupBadge);

    // Thanh công cụ nổi chuẩn Canva ngay trên Bounding Box (AI Viết lại / Thay ảnh / Nhóm / Bỏ nhóm / Nhân bản / Khóa vàng / Xóa)
    const floatBar = document.createElement('div');
    floatBar.className = 'bb-floating-actions';
    floatBar.addEventListener('mousedown', (e) => e.stopPropagation());
    floatBar.addEventListener('click', (e) => e.stopPropagation());

    const mkFloatBtn = (cls, iconHtml, title, labelText, onClick) => {
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = `bb-float-btn ${cls}`;
      btn.title = title;
      btn.innerHTML = labelText ? `${iconHtml}<span>${labelText}</span>` : iconHtml;
      btn.addEventListener('click', (e) => {
        e.stopPropagation();
        onClick();
      });
      return btn;
    };

    const btnAi = mkFloatBtn('bb-float-ai', '<i class="fa-solid fa-wand-magic-sparkles"></i>', 'AI Viết lại đoạn chữ này', 'AI Viết lại', () => {
      const el = getSelectedElement();
      if (el && typeof Studio.openAiRewriteModal === 'function') {
        Studio.openAiRewriteModal(el, pageId);
      }
    });
    const btnReplaceImg = mkFloatBtn('bb-float-img', '<i class="fa-solid fa-image"></i>', 'Thay ảnh khác vào khung này', 'Thay ảnh', () => {
      const el = getSelectedElement();
      const fileInput = document.getElementById('assetImageUploadInput');
      if (el && el.type === 'image' && !el.isLocked && fileInput) {
        appState.pendingReplaceImageId = el.id;
        fileInput.value = '';
        fileInput.click();
      }
    });
    const btnGroup = mkFloatBtn('bb-float-group', '<i class="fa-solid fa-object-group"></i>', 'Gom nhóm các phần tử đã chọn (Ctrl+G)', 'Nhóm', () => {
      if (typeof Studio.groupSelectedElements === 'function') {
        Studio.groupSelectedElements();
      }
    });
    const btnUngroup = mkFloatBtn('bb-float-ungroup', '<i class="fa-solid fa-object-ungroup"></i>', 'Tách nhóm phần tử (Ctrl+Shift+G)', 'Tách nhóm', () => {
      if (typeof Studio.ungroupSelectedElements === 'function') {
        Studio.ungroupSelectedElements();
      }
    });
    const btnSaveVault = mkFloatBtn('bb-float-vault', '<i class="fa-solid fa-bookmark"></i>', 'Lưu nhanh nội dung khung này vào Kho cá nhân', 'Lưu Kho', () => {
      if (typeof Studio.openSaveSelectedToVaultModal === 'function') {
        Studio.openSaveSelectedToVaultModal();
      }
    });
    const btnDup = mkFloatBtn('bb-float-dup', '<i class="fa-regular fa-clone"></i>', 'Nhân bản phần tử (Ctrl+D)', '', () => {
      if (typeof Studio.duplicateSelectedElement === 'function') {
        Studio.duplicateSelectedElement();
      }
    });
    const btnLock = mkFloatBtn('bb-float-lock', '<i class="fa-solid fa-lock-open"></i>', 'Khóa / Mở khóa phần tử', '', () => {
      if (typeof Studio.toggleSelectedElementLock === 'function') {
        Studio.toggleSelectedElementLock();
      }
    });
    const btnDel = mkFloatBtn('bb-float-del', '<i class="fa-solid fa-trash-can"></i>', 'Xóa phần tử (Delete)', '', () => {
      if (typeof Studio.deleteSelectedElement === 'function') {
        Studio.deleteSelectedElement();
      }
    });

    floatBar.appendChild(btnAi);
    floatBar.appendChild(btnReplaceImg);
    floatBar.appendChild(btnGroup);
    floatBar.appendChild(btnUngroup);
    floatBar.appendChild(btnSaveVault);
    floatBar.appendChild(btnDup);
    floatBar.appendChild(btnLock);
    floatBar.appendChild(btnDel);
    box.appendChild(floatBar);

    return box;
  }

  // Chọn hàng loạt nhiều phần tử (phục vụ Marquee Selection & Ctrl+A)
  function selectMultipleElements(elementIds, pageId) {
    if (!pageId || !Array.isArray(elementIds) || elementIds.length === 0) {
      clearSelection();
      return;
    }
    if (appState.activePageId !== pageId) {
      setActivePage(pageId);
    }
    appState.selectedPageId = pageId;
    appState.selectedElementIds = [...elementIds];
    appState.selectedElementId = elementIds[0];
    appState.singleChildOverride = false;

    const idSet = new Set(elementIds);
    document.querySelectorAll('.cv-bound-node').forEach(n => {
      n.classList.remove('selected', 'multi-selected', 'in-selected-group');
      if (idSet.has(n.dataset.elementId)) {
        n.classList.add(idSet.size > 1 ? 'multi-selected' : 'selected');
      }
    });

    refreshBoundingBox();
    syncRibbonWithSelectedElement();
    syncInspectorWithSelectedElement();
    highlightLayerItem(appState.selectedElementId);
    if (typeof Studio.updateGroupToolbarButtons === 'function') {
      Studio.updateGroupToolbarButtons();
    }
  }

  // Tính tỉ lệ hiển thị thực tế của mặt giấy A4 (tự động bù cả html { zoom: 80% } lẫn transform: scale)
  function getPageSurfaceMetrics(pageId, fallbackEl = null) {
    const surfaceEl = document.getElementById(`surface_${pageId}`)
      || document.getElementById(`a4Card_${pageId}`)
      || fallbackEl;
    const fallbackZoom = appState.zoom || 1.0;
    if (!surfaceEl) {
      return { rect: { left: 0, top: 0, width: 794 * fallbackZoom, height: 1123 * fallbackZoom }, scaleX: fallbackZoom, scaleY: fallbackZoom };
    }
    const rect = surfaceEl.getBoundingClientRect();
    const scaleX = rect.width > 0 ? (rect.width / 794) : fallbackZoom;
    const scaleY = rect.height > 0 ? (rect.height / 1123) : fallbackZoom;
    return { rect, scaleX, scaleY };
  }

  // Quy đổi tọa độ chuột viewport (clientX, clientY) sang tọa độ chuẩn trang A4 (0..794, 0..1123)
  function clientToPageCoords(clientX, clientY, pageId, fallbackEl = null) {
    const { rect, scaleX, scaleY } = getPageSurfaceMetrics(pageId, fallbackEl);
    return {
      x: (clientX - rect.left) / scaleX,
      y: (clientY - rect.top) / scaleY,
      scaleX,
      scaleY,
      rect
    };
  }

  // Kéo khoanh vùng chọn nhiều phần tử trên mặt giấy A4 (Marquee / Rubber-band Selection)
  function startMarqueeSelection(startEvent, pageWrapper, page) {
    const { rect, scaleX, scaleY } = getPageSurfaceMetrics(page.id, pageWrapper);
    const startX = (startEvent.clientX - rect.left) / scaleX;
    const startY = (startEvent.clientY - rect.top) / scaleY;
    const marqueeEl = document.getElementById(`marquee_${page.id}`);
    const isAdditive = !!(startEvent.shiftKey || startEvent.ctrlKey || startEvent.metaKey);
    const prevSelected = isAdditive && appState.selectedPageId === page.id
      ? [...(appState.selectedElementIds || [])]
      : [];

    let isDraggingMarquee = false;

    function onMouseMove(moveEvent) {
      const curX = Math.max(0, Math.min(794, (moveEvent.clientX - rect.left) / scaleX));
      const curY = Math.max(0, Math.min(1123, (moveEvent.clientY - rect.top) / scaleY));
      const dx = curX - startX;
      const dy = curY - startY;

      if (!isDraggingMarquee && (Math.abs(dx) > 4 || Math.abs(dy) > 4)) {
        isDraggingMarquee = true;
        if (marqueeEl) marqueeEl.classList.add('active');
      }

      if (!isDraggingMarquee) return;

      const minX = Math.min(startX, curX);
      const minY = Math.min(startY, curY);
      const width = Math.abs(dx);
      const height = Math.abs(dy);

      if (marqueeEl) {
        marqueeEl.style.left = `${minX}px`;
        marqueeEl.style.top = `${minY}px`;
        marqueeEl.style.width = `${width}px`;
        marqueeEl.style.height = `${height}px`;
      }

      // Kiểm tra giao nhau AABB với các phần tử trên trang
      const hitIds = new Set(prevSelected);
      (page.elements || []).forEach(el => {
        if (el.isLocked || el.isHidden) return;
        const ex1 = el.x || 0;
        const ey1 = el.y || 0;
        const ex2 = ex1 + (el.width || 0);
        const ey2 = ey1 + (el.height || 0);
        const intersects = !(ex2 < minX || ex1 > minX + width || ey2 < minY || ey1 > minY + height);
        if (intersects) hitIds.add(el.id);
      });

      if (hitIds.size > 0) {
        selectMultipleElements(Array.from(hitIds), page.id);
      } else {
        clearSelection();
      }
    }

    function onMouseUp() {
      window.removeEventListener('mousemove', onMouseMove);
      window.removeEventListener('mouseup', onMouseUp);
      if (marqueeEl) {
        marqueeEl.classList.remove('active');
        marqueeEl.style.width = '0px';
        marqueeEl.style.height = '0px';
      }
      if (!isDraggingMarquee && !isAdditive) {
        clearSelection();
      }
    }

    window.addEventListener('mousemove', onMouseMove);
    window.addEventListener('mouseup', onMouseUp);
  }

  // ========================================================
  // 6.1. LIVE DRAG GHOST PREVIEW KHI KÉO MỤC CV & 4 YẾU TỐ ĐỒ HỌA VÀO A4
  // ========================================================
  function buildDragGhostSpec(payload) {
    if (!payload || !payload.kind) return null;
    const themePrimary = appState.theme?.primaryColor || '#2563eb';
    const themeAccentBg = appState.theme?.accentBgColor || '#eff6ff';
    const themeFont = appState.theme?.bodyFont || 'Inter, sans-serif';

    if (payload.kind === 'cv-block') {
      const tpl = (Studio.cvBlockTemplates || []).find(t => t.key === payload.templateKey);
      if (!tpl || !Array.isArray(tpl.elements) || tpl.elements.length === 0) return null;
      let minX = Infinity, minY = Infinity, maxX = -Infinity, maxY = -Infinity;
      tpl.elements.forEach(el => {
        minX = Math.min(minX, el.x);
        minY = Math.min(minY, el.y);
        maxX = Math.max(maxX, el.x + el.width);
        maxY = Math.max(maxY, el.y + el.height);
      });
      const items = tpl.elements.map(el => ({
        ...el,
        x: el.x - minX,
        y: el.y - minY,
        fontFamily: el.type === 'text' ? themeFont : el.fontFamily,
        color: (el.color === '#2563eb' || el.themeRole === 'primary') ? themePrimary : el.color,
        stroke: (el.stroke === '#2563eb' || el.strokeRole === 'primary') ? themePrimary : el.stroke
      }));
      return { width: maxX - minX, height: maxY - minY, elements: items };
    }

    if (payload.kind === 'preset-heading-level') {
      const size = Number(payload.fontSize) || 22;
      const lvl = (payload.level || 'h2').toUpperCase();
      return {
        width: 340,
        height: size + 16,
        elements: [{ type: 'text', x: 0, y: 0, width: 340, height: size + 16, text: `Tiêu đề ${lvl}`, fontSize: size, fontWeight: payload.fontWeight || 'bold', fontFamily: themeFont, color: '#0f172a' }]
      };
    }

    if (payload.kind === 'preset-text') {
      const preset = (Studio.textPresets || []).find(p => p.key === payload.presetKey) || { width: 420, height: 42, preview: 'Đoạn văn bản mô tả chi tiết nội dung CV...', fontSize: 11, fontWeight: 'normal', color: '#334155', lineHeight: 1.5 };
      return {
        width: preset.width,
        height: preset.height,
        elements: [{ type: 'text', x: 0, y: 0, width: preset.width, height: preset.height, text: preset.preview, fontSize: preset.fontSize, fontWeight: preset.fontWeight, fontFamily: themeFont, color: preset.color, lineHeight: preset.lineHeight || 1.5 }]
      };
    }

    if (payload.kind === 'preset-shape-kind') {
      const preset = Studio.buildShapePresetByKind(payload.shapeKind || 'rectangle', themePrimary, themeAccentBg);
      const spec = Object.assign({ type: 'shape', x: 0, y: 0 }, preset);
      return { width: spec.width, height: spec.height, elements: [spec] };
    }

    if (payload.kind === 'preset-line-style') {
      const preset = Studio.buildLinePresetByStyle(payload.lineStyle || 'solid', payload.strokeWidth || 2, themePrimary);
      const spec = Object.assign({ type: 'shape', x: 0, y: 0 }, preset);
      return { width: spec.width, height: Math.max(spec.height, 8), elements: [spec] };
    }

    if (payload.kind === 'preset-icon') {
      return {
        width: 36,
        height: 36,
        elements: [{ type: 'icon', x: 0, y: 0, width: 36, height: 36, iconClass: payload.iconClass || 'fa-solid fa-star', fontSize: 24, color: themePrimary }]
      };
    }
    return null;
  }

  function renderGhostElementDom(el) {
    const d = document.createElement('div');
    d.style.position = 'absolute';
    d.style.left = `${el.x}px`;
    d.style.top = `${el.y}px`;
    d.style.width = `${el.width}px`;
    d.style.height = `${el.height}px`;
    d.style.pointerEvents = 'none';

    if (el.type === 'text') {
      d.textContent = el.text || '';
      d.style.fontSize = `${el.fontSize || 12}px`;
      d.style.fontWeight = el.fontWeight || 'normal';
      d.style.fontFamily = el.fontFamily || 'Inter, sans-serif';
      d.style.color = el.color || '#0f172a';
      if (el.lineHeight) d.style.lineHeight = String(el.lineHeight);
      if (el.textAlign) d.style.textAlign = el.textAlign;
      d.style.whiteSpace = 'pre-wrap';
    } else if (el.type === 'icon') {
      d.style.display = 'flex';
      d.style.alignItems = 'center';
      d.style.justifyContent = 'center';
      const i = document.createElement('i');
      i.className = el.iconClass || 'fa-solid fa-star';
      i.style.fontSize = `${el.fontSize || 24}px`;
      i.style.color = el.color || '#2563eb';
      d.appendChild(i);
    } else if (el.type === 'shape') {
      const st = el.shapeType || 'rectangle';
      if (st === 'line') {
        d.style.display = 'flex';
        d.style.alignItems = 'center';
        const bar = document.createElement('div');
        bar.style.width = '100%';
        bar.style.borderTop = `${el.strokeWidth || 2}px ${el.strokeStyle || 'solid'} ${el.stroke || '#2563eb'}`;
        d.appendChild(bar);
      } else if (st === 'triangle' || st === 'diamond' || st === 'star') {
        const svgNS = 'http://www.w3.org/2000/svg';
        const svg = document.createElementNS(svgNS, 'svg');
        svg.setAttribute('viewBox', '0 0 100 100');
        svg.setAttribute('preserveAspectRatio', 'none');
        svg.style.width = '100%';
        svg.style.height = '100%';
        const poly = document.createElementNS(svgNS, 'polygon');
        if (st === 'triangle') poly.setAttribute('points', '50,4 96,94 4,94');
        else if (st === 'diamond') poly.setAttribute('points', '50,4 96,50 50,96 4,50');
        else poly.setAttribute('points', '50,4 63,36 97,38 71,60 79,94 50,76 21,94 29,60 3,38 37,36');
        poly.setAttribute('fill', el.fill || '#eff6ff');
        if (el.stroke) {
          poly.setAttribute('stroke', el.stroke);
          poly.setAttribute('stroke-width', '2');
        }
        svg.appendChild(poly);
        d.appendChild(svg);
      } else {
        d.style.backgroundColor = el.fill || 'transparent';
        if (el.stroke) d.style.border = `${el.strokeWidth || 1}px solid ${el.stroke}`;
        if (st === 'circle') d.style.borderRadius = '50%';
        else if (el.borderRadius) d.style.borderRadius = `${el.borderRadius}px`;
      }
    }
    return d;
  }

  function clearDragGhostPreviews(onlyPageId = null) {
    document.querySelectorAll('.drag-drop-ghost').forEach(g => {
      if (!onlyPageId || g.dataset.pageId === onlyPageId) g.remove();
    });
    if (!onlyPageId) {
      window.__SMARTCV_LAST_GHOST_POS = null;
    }
  }

  function updateDragGhostPreview(e, pageWrapper, pageId) {
    const payload = window.__SMARTCV_ACTIVE_DRAG;
    if (!payload) return;
    const overlay = document.getElementById(`overlay_${pageId}`);
    if (!overlay) return;

    const spec = buildDragGhostSpec(payload);
    if (!spec) return;

    const { x: localX, y: localY } = clientToPageCoords(e.clientX, e.clientY, pageId, pageWrapper);

    let gx = Math.round(localX - spec.width / 2);
    let gy = Math.round(localY - spec.height / 2);

    // Bắt dính nhẹ vào lề trái chuẩn 48px khi kéo khối CV rộng
    if (Math.abs(gx - 48) <= 18) gx = 48;
    gx = Math.max(12, Math.min(gx, 794 - spec.width - 12));
    gy = Math.max(12, Math.min(gy, 1123 - spec.height - 12));

    const payloadSig = JSON.stringify(payload);
    let ghost = overlay.querySelector('.drag-drop-ghost');
    if (!ghost || ghost.dataset.sig !== payloadSig) {
      clearDragGhostPreviews();
      ghost = document.createElement('div');
      ghost.className = 'drag-drop-ghost';
      ghost.dataset.pageId = pageId;
      ghost.dataset.sig = payloadSig;
      ghost.style.width = `${spec.width}px`;
      ghost.style.height = `${spec.height}px`;
      spec.elements.forEach(item => ghost.appendChild(renderGhostElementDom(item)));
      overlay.appendChild(ghost);
    }

    ghost.style.left = `${gx}px`;
    ghost.style.top = `${gy}px`;
    window.__SMARTCV_LAST_GHOST_POS = { pageId, x: gx, y: gy };
  }

  if (typeof window !== 'undefined' && !window.__SMARTCV_DRAGEND_CLEANUP) {
    window.__SMARTCV_DRAGEND_CLEANUP = true;
    document.addEventListener('dragend', () => {
      window.__SMARTCV_ACTIVE_DRAG = null;
      clearDragGhostPreviews();
    });
  }

  // Chọn phần tử theo ID (hỗ trợ Shift+Click đa chọn & Loose Grouping)
  function selectElement(elementId, pageId, options = {}) {
    const additive = !!options.additive;
    const singleChild = !!options.singleChild;

    if (pageId && appState.activePageId !== pageId) {
      setActivePage(pageId);
    }

    if (additive && appState.selectedPageId === pageId && Array.isArray(appState.selectedElementIds)) {
      const idx = appState.selectedElementIds.indexOf(elementId);
      if (idx >= 0 && appState.selectedElementIds.length > 1) {
        appState.selectedElementIds.splice(idx, 1);
        appState.selectedElementId = appState.selectedElementIds[appState.selectedElementIds.length - 1];
      } else if (idx === -1) {
        appState.selectedElementIds.push(elementId);
        appState.selectedElementId = elementId;
      }
      appState.singleChildOverride = false;
    } else {
      appState.selectedElementId = elementId;
      appState.selectedElementIds = elementId ? [elementId] : [];
      appState.selectedPageId = pageId;
      appState.singleChildOverride = singleChild;
    }

    document.querySelectorAll('.cv-bound-node').forEach(n => {
      n.classList.remove('selected', 'multi-selected', 'in-selected-group');
    });

    const primaryEl = getSelectedElement();
    const idSet = new Set(appState.selectedElementIds || []);

    idSet.forEach(id => {
      const n = document.getElementById(`node_${id}`);
      if (n) {
        n.classList.add(idSet.size > 1 ? 'multi-selected' : 'selected');
      }
    });

    // Làm nổi bật các phần tử anh em cùng Loose Group khi không ở chế độ chọn lẻ Alt
    if (primaryEl && primaryEl.groupId && !appState.singleChildOverride && idSet.size === 1) {
      const siblings = Studio.getGroupMembers ? Studio.getGroupMembers(pageId, primaryEl.groupId) : [];
      siblings.forEach(sib => {
        if (sib.id !== primaryEl.id) {
          const sibNode = document.getElementById(`node_${sib.id}`);
          if (sibNode) sibNode.classList.add('in-selected-group');
        }
      });
    }

    refreshBoundingBox();
    syncRibbonWithSelectedElement();
    syncInspectorWithSelectedElement();
    highlightLayerItem(appState.selectedElementId);
    if (typeof Studio.updateGroupToolbarButtons === 'function') {
      Studio.updateGroupToolbarButtons();
    }
  }

  // Bỏ chọn phần tử
  function clearSelection() {
    appState.selectedElementId = null;
    appState.selectedElementIds = [];
    appState.singleChildOverride = false;
    appState.selectedPageId = null;
    appState.inlineSelection = null;

    document.querySelectorAll('.cv-bound-node').forEach(n => {
      n.classList.remove('selected', 'multi-selected', 'in-selected-group');
      if (n.getAttribute('contenteditable') === 'true') {
        n.removeAttribute('contenteditable');
      }
    });

    document.querySelectorAll('.canvas-bounding-box').forEach(b => {
      b.classList.remove('active', 'group-box');
    });

    syncRibbonWithSelectedElement();
    syncInspectorWithSelectedElement();
    highlightLayerItem(null);
    if (typeof Studio.updateGroupToolbarButtons === 'function') {
      Studio.updateGroupToolbarButtons();
    }
  }

  // Làm mới vị trí khung Bounding Box khớp với phần tử hoặc đa lựa chọn đang chọn
  function refreshBoundingBox() {
    document.querySelectorAll('.canvas-bounding-box').forEach(b => {
      b.classList.remove('active', 'locked-box', 'out-of-bounds', 'group-box');
    });

    const el = getSelectedElement();
    if (!el || !appState.selectedPageId) return;

    const bBox = document.getElementById(`bBox_${appState.selectedPageId}`);
    if (!bBox) return;

    const page = appState.documentData?.pages?.find(p => p.id === appState.selectedPageId);
    const selectedIds = Array.isArray(appState.selectedElementIds) ? appState.selectedElementIds : [el.id];

    if (page && selectedIds.length > 1) {
      const selectedEls = page.elements.filter(e => selectedIds.includes(e.id));
      if (selectedEls.length > 0) {
        let minX = Infinity, minY = Infinity, maxX = -Infinity, maxY = -Infinity;
        selectedEls.forEach(item => {
          minX = Math.min(minX, item.x);
          minY = Math.min(minY, item.y);
          maxX = Math.max(maxX, item.x + item.width);
          maxY = Math.max(maxY, item.y + item.height);
        });
        bBox.style.left = `${minX}px`;
        bBox.style.top = `${minY}px`;
        bBox.style.width = `${Math.max(10, maxX - minX)}px`;
        bBox.style.height = `${Math.max(10, maxY - minY)}px`;
        bBox.style.transform = 'none';
        const multiFloatBar = bBox.querySelector('.bb-floating-actions');
        if (multiFloatBar) {
          multiFloatBar.style.display = isPageLocked(appState.selectedPageId) ? 'none' : 'inline-flex';
          multiFloatBar.classList.toggle('flip-bottom', minY < 48);
          multiFloatBar.classList.remove('lock-only-pill');
          const hasAnyGroup = selectedEls.some(e => !!e.groupId);
          const btnAi = multiFloatBar.querySelector('.bb-float-ai');
          const btnImg = multiFloatBar.querySelector('.bb-float-img');
          const btnGrp = multiFloatBar.querySelector('.bb-float-group');
          const btnUngrp = multiFloatBar.querySelector('.bb-float-ungroup');
          const btnVault = multiFloatBar.querySelector('.bb-float-vault');
          const btnLock = multiFloatBar.querySelector('.bb-float-lock');
          const btnDup = multiFloatBar.querySelector('.bb-float-dup');
          const btnDel = multiFloatBar.querySelector('.bb-float-del');
          if (btnAi) btnAi.style.display = 'none';
          if (btnImg) btnImg.style.display = 'none';
          if (btnGrp) btnGrp.style.display = 'inline-flex';
          if (btnUngrp) btnUngrp.style.display = hasAnyGroup ? 'inline-flex' : 'none';
          if (btnVault) btnVault.style.display = selectedEls.some(e => e.type === 'text') ? 'inline-flex' : 'none';
          if (btnLock) btnLock.style.display = 'none';
          if (btnDup) btnDup.style.display = 'inline-flex';
          if (btnDel) btnDel.style.display = 'inline-flex';
        }
        bBox.classList.add('active', 'group-box');
        return;
      }
    }

    bBox.style.left = `${el.x}px`;
    bBox.style.top = `${el.y}px`;
    bBox.style.width = `${el.width}px`;
    bBox.style.height = `${el.height}px`;

    if (el.rotation) {
      bBox.style.transform = `rotate(${el.rotation}deg)`;
    } else {
      bBox.style.transform = 'none';
    }

    if (el.groupId && !appState.singleChildOverride) {
      bBox.classList.add('group-box');
    }

    if (el.isLocked || isPageLocked(appState.selectedPageId)) {
      bBox.classList.add('locked-box');
    }

    const mathCore = window.CanvasMathCore;
    if (mathCore && mathCore.isElementOutOfBounds) {
      const oob = mathCore.isElementOutOfBounds(el, 794, 1123);
      if (oob.isOutOfBounds) {
        bBox.classList.add('out-of-bounds');
      }
    }

    // Đồng bộ nút hiện/ẩn trên thanh nổi Canva theo loại phần tử và vị trí mép trên
    const floatBar = bBox.querySelector('.bb-floating-actions');
    if (floatBar) {
      const pageLocked = isPageLocked(appState.selectedPageId);
      const isElLocked = !!el.isLocked;
      floatBar.style.display = pageLocked ? 'none' : 'inline-flex';
      floatBar.classList.toggle('flip-bottom', el.y < 48);

      const btnAi = floatBar.querySelector('.bb-float-ai');
      const btnImg = floatBar.querySelector('.bb-float-img');
      const btnGrp = floatBar.querySelector('.bb-float-group');
      const btnUngrp = floatBar.querySelector('.bb-float-ungroup');
      const btnVault = floatBar.querySelector('.bb-float-vault');
      const btnDup = floatBar.querySelector('.bb-float-dup');
      const btnLock = floatBar.querySelector('.bb-float-lock');
      const btnDel = floatBar.querySelector('.bb-float-del');

      floatBar.classList.toggle('lock-only-pill', isElLocked);
      if (btnAi) btnAi.style.display = (el.type === 'text' && !isElLocked) ? 'inline-flex' : 'none';
      if (btnImg) btnImg.style.display = (el.type === 'image' && !isElLocked) ? 'inline-flex' : 'none';
      if (btnVault) btnVault.style.display = (el.type === 'text' && !isElLocked) ? 'inline-flex' : 'none';
      if (btnGrp) btnGrp.style.display = 'none';
      if (btnUngrp) btnUngrp.style.display = (!isElLocked && !!el.groupId) ? 'inline-flex' : 'none';
      if (btnDup) btnDup.style.display = isElLocked ? 'none' : 'inline-flex';
      if (btnDel) btnDel.style.display = isElLocked ? 'none' : 'inline-flex';
      if (btnLock) {
        btnLock.style.display = 'inline-flex';
        btnLock.innerHTML = `<i class="fa-solid ${isElLocked ? 'fa-lock' : 'fa-lock-open'}"></i>`;
        btnLock.title = isElLocked ? 'Mở khóa phần tử' : 'Khóa phần tử';
        btnLock.classList.toggle('is-locked-active', isElLocked);
      }
    }

    bBox.classList.add('active');
  }

  // ========================================================
  // 7. AUTO-REFLOW VĂN BẢN THEO CỘT (DOM MEASUREMENT & REFLOW)
  // ========================================================
  function estimateTextHeightPx(el) {
    const fs = Number(el.fontSize) || 12;
    const lh = Number(el.lineHeight) || 1.45;
    const linePx = fs * lh;
    const width = Math.max(40, Number(el.width) || 200);
    const avgCharW = fs * ((el.fontWeight === 'bold' || el.fontWeight === '700') ? 0.58 : 0.52);
    const charsPerLine = Math.max(6, Math.floor(width / avgCharW));
    const rawText = String(el.text || '');
    if (!rawText.trim()) {
      return Math.ceil(linePx + 4);
    }

    const paragraphs = rawText.split('\n');
    let totalLines = 0;
    paragraphs.forEach(p => {
      const len = p.trim().length;
      totalLines += len === 0 ? 1 : Math.max(1, Math.ceil(len / charsPerLine));
    });

    return Math.ceil(totalLines * linePx + 4);
  }

  function measureTextElementNaturalHeight(el, pageId) {
    const minSingleLine = Math.ceil((Number(el.fontSize) || 12) * (Number(el.lineHeight) || 1.4)) + 2;
    if (typeof document !== 'undefined') {
      const surface = document.getElementById(`surface_${pageId}`);
      if (surface) {
        let probe = surface.querySelector('.cv-reflow-measure-probe');
        if (!probe) {
          probe = document.createElement('div');
          probe.className = 'cv-reflow-measure-probe';
          probe.style.position = 'absolute';
          probe.style.left = '-9999px';
          probe.style.top = '0';
          probe.style.visibility = 'hidden';
          probe.style.pointerEvents = 'none';
          probe.style.height = 'auto';
          probe.style.minHeight = '0';
          probe.style.boxSizing = 'border-box';
          probe.style.whiteSpace = 'pre-wrap';
          probe.style.wordBreak = 'break-word';
          surface.appendChild(probe);
        }

        probe.style.width = `${el.width}px`;
        probe.style.fontSize = `${el.fontSize || 12}px`;
        probe.style.fontWeight = el.fontWeight || 'normal';
        probe.style.fontFamily = el.fontFamily || 'Inter, sans-serif';
        probe.style.fontStyle = el.fontStyle || 'normal';
        probe.style.lineHeight = el.lineHeight ? String(el.lineHeight) : 'normal';
        probe.style.letterSpacing = el.letterSpacing !== undefined ? `${el.letterSpacing}px` : 'normal';
        if (window.StudioRichText && typeof window.StudioRichText.renderElementContent === 'function' && window.StudioRichText.hasValidRuns(el)) {
          window.StudioRichText.renderElementContent(probe, el);
        } else {
          probe.textContent = el.text || ' ';
        }

        const domH = probe.scrollHeight;
        if (domH && domH > 0) {
          return Math.max(minSingleLine, Math.ceil(domH + 2));
        }
      }
    }
    return Math.max(minSingleLine, estimateTextHeightPx(el));
  }

  /**
   * Đo chiều cao thực tế của văn bản và tự động đẩy/kéo các khối autoFlow phía dưới trong cùng dải cột X
   */
  function measureAndReflow(pageId, changedElementId = null) {
    if (!appState.documentData || !Array.isArray(appState.documentData.pages)) return false;
    const page = appState.documentData.pages.find(p => p.id === pageId);
    if (!page || page.isLocked || !Array.isArray(page.elements)) return false;

    const onlyGrow = !changedElementId;
    const targets = changedElementId
      ? page.elements.filter(e => e.id === changedElementId && e.type === 'text' && !e.isHidden)
      : [...page.elements].filter(e => e.type === 'text' && !e.isHidden && e.autoFlow !== false).sort((a, b) => a.y - b.y);

    let anyReflowed = false;

    targets.forEach(el => {
      const oldH = el.height || 24;
      const measuredH = measureTextElementNaturalHeight(el, page.id);
      const nextH = onlyGrow ? Math.max(oldH, measuredH) : measuredH;
      const deltaH = nextH - oldH;

      if (Math.abs(deltaH) < 2) return;

      anyReflowed = true;
      const triggerBottom = el.y + oldH;

      // 1. Tính dải ngang (Column Band) và đáy cũ (groupOldBottom) TRƯỚC KHI cập nhật el.height
      let bandMinX = el.x;
      let bandMaxX = el.x + el.width;
      let groupOldBottom = triggerBottom;

      const siblings = el.groupId ? page.elements.filter(s => s.groupId === el.groupId) : [];
      siblings.forEach(sib => {
        bandMinX = Math.min(bandMinX, sib.x);
        bandMaxX = Math.max(bandMaxX, sib.x + sib.width);
        const sibOldH = sib.id === el.id ? oldH : (sib.height || 0);
        groupOldBottom = Math.max(groupOldBottom, sib.y + sibOldH);
      });

      // Cập nhật chiều cao mới cho el và dịch chuyển các phần tử anh em nằm dưới el trong cùng nhóm
      el.height = nextH;
      const elNode = document.getElementById(`node_${el.id}`);
      if (elNode) elNode.style.height = `${nextH}px`;

      siblings.forEach(sib => {
        if (sib.id !== el.id && !sib.isLocked && sib.autoFlow !== false && sib.y >= triggerBottom - 5) {
          sib.y = Math.max(0, Math.round(sib.y + deltaH));
          const sibNode = document.getElementById(`node_${sib.id}`);
          if (sibNode) sibNode.style.top = `${sib.y}px`;
        }
      });

      // 2. Gom các phần tử còn lại theo đơn vị nhóm (Group Unit) để đẩy đồng bộ theo dải cột
      const processedGroups = new Set();
      if (el.groupId) processedGroups.add(el.groupId);

      page.elements.forEach(candidate => {
        if (candidate.id === el.id) return;
        if (candidate.isLocked && candidate.height > 400) return; // Không đụng vào nền Sidebar / trục dài cố định
        if (candidate.autoFlow === false) return;

        if (candidate.groupId) {
          if (processedGroups.has(candidate.groupId)) return;
          processedGroups.add(candidate.groupId);

          const unitMembers = page.elements.filter(m => m.groupId === candidate.groupId && !m.isLocked && m.autoFlow !== false);
          if (unitMembers.length === 0) return;

          let uMinX = Infinity, uMaxX = -Infinity, uMinY = Infinity;
          unitMembers.forEach(m => {
            uMinX = Math.min(uMinX, m.x);
            uMaxX = Math.max(uMaxX, m.x + m.width);
            uMinY = Math.min(uMinY, m.y);
          });

          const overlapX = Math.min(bandMaxX, uMaxX) - Math.max(bandMinX, uMinX);
          if (overlapX >= 24 && uMinY >= groupOldBottom - 6) {
            unitMembers.forEach(m => {
              m.y = Math.max(0, Math.round(m.y + deltaH));
              const mNode = document.getElementById(`node_${m.id}`);
              if (mNode) mNode.style.top = `${m.y}px`;
            });
          }
        } else if (!candidate.isLocked) {
          const overlapX = Math.min(bandMaxX, candidate.x + candidate.width) - Math.max(bandMinX, candidate.x);
          if (overlapX >= 24 && candidate.y >= groupOldBottom - 6) {
            candidate.y = Math.max(0, Math.round(candidate.y + deltaH));
            const cNode = document.getElementById(`node_${candidate.id}`);
            if (cNode) cNode.style.top = `${candidate.y}px`;
          }
        }
      });
    });

    if (anyReflowed) {
      refreshBoundingBox();
      syncInspectorWithSelectedElement();
    }
    return anyReflowed;
  }

  function measureAndReflowAllPages() {
    if (!appState.documentData || !Array.isArray(appState.documentData.pages)) return;
    appState.documentData.pages.forEach(p => {
      measureAndReflow(p.id, null);
    });
  }


  Object.assign(Studio, {
    bindThumbnailsDrawer,
    toggleThumbnailsDrawer,
    renderThumbnailsDrawer,
    renderA4Pages,
    createBoundNode,
    createBoundingBoxElement,
    getPageSurfaceMetrics,
    clientToPageCoords,
    selectElement,
    selectMultipleElements,
    clearSelection,
    refreshBoundingBox,
    clearDragGhostPreviews,
    estimateTextHeightPx,
    measureAndReflow,
    measureAndReflowAllPages
  });
})(window.CanvasStudio = window.CanvasStudio || {});
