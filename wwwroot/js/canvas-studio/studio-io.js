/**
 * SmartCV Canvas Studio - Module: studio-io.js
 * Chức năng: Đồng bộ API Server, Auto-Save, Quản lý Ảnh Asset & Tiện ích Xuất In
 */
(function (Studio) {
  'use strict';
  const { appState } = Studio;
  const takeSnapshot = (...args) => Studio.takeSnapshot(...args);
  const pushUndoSnapshot = (...args) => Studio.pushUndoSnapshot(...args);
  const updatePageCounter = (...args) => Studio.updatePageCounter(...args);
  const setActivePage = (...args) => Studio.setActivePage(...args);
  const renderA4Pages = (...args) => Studio.renderA4Pages(...args);
  const selectElement = (...args) => Studio.selectElement(...args);
  const showUnplacedItemsWarning = (...args) => Studio.showUnplacedItemsWarning(...args);
  const hideUnplacedItemsWarning = (...args) => Studio.hideUnplacedItemsWarning(...args);

  // ========================================================
  // 2.1. CƠ CHẾ AUTO-SAVE, PERSISTENCE & CONCURRENCY (SMARTCV-50)
  // ========================================================
  function setSaveStatus(status, customText) {
    appState.saveStatus = status;
    const badge = document.getElementById('statusSaveBadge');
    if (!badge) return;

    badge.className = 'status-badge status-' + status;

    let iconHtml = '<i class="fa-solid fa-circle-check"></i>';
    let text = customText || 'Đã lưu vào tài khoản';

    if (status === 'saving') {
      iconHtml = '<i class="fa-solid fa-arrows-rotate fa-spin"></i>';
      text = customText || 'Đang tự động lưu...';
    } else if (status === 'dirty') {
      iconHtml = '<i class="fa-solid fa-circle-dot" style="color: #f59e0b;"></i>';
      text = customText || 'Có thay đổi chưa lưu';
      scheduleAutoSave(2000);
      if (typeof Studio.scheduleCompletenessRefresh === 'function') {
        Studio.scheduleCompletenessRefresh();
      }
    } else if (status === 'error') {
      iconHtml = '<i class="fa-solid fa-triangle-exclamation"></i>';
      text = customText || 'Lỗi kết nối';
    } else if (status === 'conflict') {
      iconHtml = '<i class="fa-solid fa-triangle-exclamation"></i>';
      text = customText || 'Xung đột phiên bản - CV đã được sửa ở nơi khác';
    } else if (status === 'saved') {
      iconHtml = '<i class="fa-solid fa-circle-check"></i>';
      text = customText || 'Đã lưu vào tài khoản';
    }

    badge.innerHTML = `${iconHtml} <span>${text}</span>`;
    badge.title = (status === 'dirty' || status === 'error')
      ? 'Nhấp để lưu thủ công ngay (Ctrl+S)'
      : 'Trạng thái tự động lưu đám mây (Ctrl+S để lưu ngay)';
  }
  window.cycleMockSaveState = setSaveStatus;

  // Bảo vệ chống mất dữ liệu khi đóng/tải lại trang lúc chưa lưu & cho phép bấm badge để lưu ngay
  if (typeof window !== 'undefined' && !window.__SMARTCV_IO_GUARD_BOUND) {
    window.__SMARTCV_IO_GUARD_BOUND = true;
    window.addEventListener('beforeunload', (e) => {
      if (appState.saveStatus === 'dirty' || appState.isSaving) {
        e.preventDefault();
        e.returnValue = '';
      }
    });
    document.addEventListener('DOMContentLoaded', () => {
      const badge = document.getElementById('statusSaveBadge');
      if (badge) {
        badge.style.cursor = 'pointer';
        badge.addEventListener('click', () => {
          if (appState.saveStatus !== 'saving') {
            saveDocumentToServer(true);
          }
        });
      }
    });
  }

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

    const adapter = window.CanvasDataAdapter;
    if (!adapter) {
      console.warn('[CanvasStudio] Chưa tải module CanvasDataAdapter');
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
        appState.metadata,
        appState.theme,
        appState.unplacedItems
      );

      appState.activeSaveContext = {
        saveRequestId: saveRequestId,
        clientVersion: appState.currentVersion,
        bodyJson: JSON.stringify({
          clientVersion: appState.currentVersion,
          saveRequestId: saveRequestId,
          title: (appState.title || '').trim(),
          jsonContent: JSON.stringify(envelope)
        })
      };
    }

    const { saveRequestId, bodyJson } = appState.activeSaveContext;

    try {
      const response = await fetch(`/api/canvas-studio/save/${appState.documentId}`, {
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
      console.error('[CanvasStudio] Lỗi lưu CV:', err);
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

  // Tự tạo node ảnh đại diện (el-avatar) lồng khít bên trong khung viền nếu CV bị thiếu node ảnh
  function ensureAvatarNodeInRing(page, avatarUrl) {
    if (!page || !Array.isArray(page.elements)) return null;
    const existingImg = page.elements.find(el =>
      el && el.type === 'image' && (
        String(el.id || '').toLowerCase().includes('avatar') ||
        String(el.groupId || '').toLowerCase().includes('avatar') ||
        el.binding?.target === 'general.avatar'
      )
    );
    if (existingImg) {
      if (avatarUrl && typeof avatarUrl === 'string' && avatarUrl.trim()) {
        existingImg.src = avatarUrl;
      }
      return existingImg;
    }

    const ring = page.elements.find(el =>
      el && el.type === 'shape' &&
      (String(el.id || '').toLowerCase().includes('avatar') || String(el.groupId || '').toLowerCase().includes('avatar'))
    );
    if (!ring) return null;

    // Tránh trùng ID DOM nếu template cũ đặt id của khung tròn là 'el-avatar'
    let newAvatarId = 'el-avatar';
    if (page.elements.some(e => e && e.id === 'el-avatar')) {
      if (ring.id === 'el-avatar') {
        ring.id = 'el-avatar-ring';
      } else {
        newAvatarId = 'el-avatar-img';
      }
    }

    const pad = 4;
    const ringW = Number(ring.width || 136);
    const ringH = Number(ring.height || 136);
    const ringRadius = Number(ring.style?.borderRadius ?? ring.borderRadius ?? Math.min(ringW, ringH) / 2);
    const avatarNode = {
      id: newAvatarId,
      type: 'image',
      x: Number(ring.x || 0) + pad,
      y: Number(ring.y || 0) + pad,
      width: Math.max(40, ringW - pad * 2),
      height: Math.max(40, ringH - pad * 2),
      zIndex: Number(ring.zIndex || 2) + 2,
      rotation: 0,
      isLocked: false,
      isHidden: false,
      opacity: 100,
      groupId: ring.groupId || 'grp-avatar',
      autoFlow: true,
      src: avatarUrl || '',
      objectFit: 'cover',
      borderRadius: Math.max(0, ringRadius - pad),
      binding: { target: 'general.avatar', mode: 'two-way' }
    };
    page.elements.push(avatarNode);
    return avatarNode;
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
        // Nếu người dùng đang chọn sẵn một phần tử ảnh (ví dụ khung Avatar), thay ảnh ngay trong khung đó
        const selEl = typeof Studio.getSelectedElement === 'function' ? Studio.getSelectedElement() : null;
        appState.pendingReplaceImageId = (selEl && selEl.type === 'image' && !selEl.isLocked) ? selEl.id : null;
        fileInput.value = '';
        fileInput.click();
      });
    }

    fileInput.addEventListener('change', async (e) => {
      const file = e.target.files?.[0];
      const replaceTargetId = appState.pendingReplaceImageId || null;
      appState.pendingReplaceImageId = null;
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
        const response = await fetch(`/api/canvas-studio/upload-asset/${appState.documentId}`, {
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
          if (appState.metadata) {
            appState.metadata.isSampleContent = false;
          }

          // Kiểm tra nếu đang thay thế ảnh vào khung Avatar / Image có sẵn
          let replacedExisting = false;
          if (replaceTargetId && Array.isArray(appState.documentData?.pages)) {
            for (const pg of appState.documentData.pages) {
              const targetImg = (pg.elements || []).find(item => item.id === replaceTargetId && item.type === 'image');
              if (targetImg && !targetImg.isLocked && !pg.isLocked) {
                targetImg.src = data.fileUrl;
                replacedExisting = true;
                if (beforeSnap && pushUndoSnapshot) pushUndoSnapshot(beforeSnap);
                renderA4Pages();
                if (typeof selectElement === 'function') {
                  selectElement(targetImg.id, pg.id, { singleChild: true });
                }
                setSaveStatus('dirty', 'Đã cập nhật ảnh đại diện');
                scheduleAutoSave(1000);
                break;
              }
            }
          }

          if (!replacedExisting) {
            // Nếu trang chỉ có khung el-avatar-ring (thiếu node el-avatar) -> tự tạo ảnh lồng khít bên trong
            const targetIsAvatarRing = !!(replaceTargetId && (activePage.elements || []).some(item =>
              item && item.id === replaceTargetId && item.type === 'shape' &&
              (String(item.id || '').toLowerCase().includes('avatar') || String(item.groupId || '').toLowerCase().includes('avatar'))
            ));
            const hasRingWithoutImg = (activePage.elements || []).some(item =>
              item && item.type === 'shape' &&
              (String(item.id || '').toLowerCase().includes('avatar') || String(item.groupId || '').toLowerCase().includes('avatar'))
            ) && !(activePage.elements || []).some(item =>
              item && item.type === 'image' && (
                String(item.id || '').toLowerCase().includes('avatar') ||
                String(item.groupId || '').toLowerCase().includes('avatar') ||
                item.binding?.target === 'general.avatar'
              )
            );

            if (targetIsAvatarRing || hasRingWithoutImg) {
              const createdAvatar = ensureAvatarNodeInRing(activePage, data.fileUrl);
              if (createdAvatar) {
                if (beforeSnap && pushUndoSnapshot) pushUndoSnapshot(beforeSnap);
                renderA4Pages();
                if (typeof selectElement === 'function') {
                  selectElement(createdAvatar.id, activePage.id, { singleChild: true });
                }
                setSaveStatus('dirty', 'Đã cập nhật ảnh đại diện');
                scheduleAutoSave(1000);
                return;
              }
            }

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
              borderRadius: 8,
              objectFit: 'cover',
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
          }
        } else {
          alert('Tải ảnh thất bại: ' + (data.message || 'Lỗi máy chủ'));
          setSaveStatus('error', 'Lỗi tải ảnh');
        }
      } catch (err) {
        console.error('[CanvasStudio] Lỗi tải ảnh:', err);
        alert('Lỗi kết nối khi tải ảnh.');
        setSaveStatus('error', 'Lỗi kết nối');
      }
    });
  }


  async function loadDocumentFromApi() {
    if (window.CANVAS_STUDIO_CONFIG?.needsClone || window.CANVAS_STUDIO_CONFIG?.unsupportedFormat) {
      return;
    }
    const docId = appState.documentId;
    if (!docId) return;

    try {
      // Đồng bộ danh mục JSON Blueprint mới nhất từ bảng CanvasTemplates trước khi dựng trang
      if (window.CanvasTemplatesRegistry && typeof window.CanvasTemplatesRegistry.syncTemplatesFromServer === 'function') {
        await window.CanvasTemplatesRegistry.syncTemplatesFromServer();
      }

      const response = await fetch(`/api/canvas-studio/data/${docId}`);
      if (response.ok) {
        const result = await response.json();
        if (result.success && result.data) {
          appState.currentVersion = result.version || 1;
          const adapter = window.CanvasDataAdapter;
          if (adapter && result.data.designDocument) {
            const adapted = adapter.toRuntimeState(result.data);
            if (adapted && adapted.documentData) {
              appState.documentData = adapted.documentData;
              appState.generalData = adapted.general || {};
              appState.sectionsData = adapted.sections || [];
              appState.metadata = adapted.metadata || {};
              const activeTpl = window.CanvasTemplatesRegistry?.getTemplate(appState.metadata.templateKey || 'modern-minimalist');
              appState.theme = adapted.theme || (activeTpl?.theme ? JSON.parse(JSON.stringify(activeTpl.theme)) : null);

              // Chỉ tự sinh bố cục ban đầu khi tài liệu mới khởi tạo có cờ needsInitialLayout = true
              // hoặc khi trang đầu tiên chưa có phần tử nào (tránh ghi đè bố cục người dùng đã chỉnh sửa)
              const hasAnyElement = Array.isArray(appState.documentData.pages) &&
                appState.documentData.pages.some(p => Array.isArray(p.elements) && p.elements.length > 0);
              const needsLayout = appState.metadata.needsInitialLayout === true ||
                !appState.documentData.pages ||
                appState.documentData.pages.length === 0 ||
                !hasAnyElement;

              let initialLayoutGenerated = false;

              if (needsLayout) {
                let generatedLayout = null;
                if (appState.metadata.sourceVueTemplate === 'ModernBlueSidebar' && window.VueToCanvasConverter) {
                  generatedLayout = window.VueToCanvasConverter.adaptModernBlueSidebar(appState.generalData, appState.sectionsData);
                } else if (window.CanvasTemplatesRegistry) {
                  const tplKey = appState.metadata.templateKey || 'modern-minimalist';
                  const tpl = window.CanvasTemplatesRegistry.getTemplate(tplKey) || window.CanvasTemplatesRegistry.getTemplate('modern-minimalist');
                  if (tpl) {
                    generatedLayout = tpl.generateLayout(appState.generalData, appState.sectionsData, 3, appState.theme);
                  }
                }

                if (generatedLayout && generatedLayout.pages) {
                  if (generatedLayout.theme) {
                    appState.theme = generatedLayout.theme;
                  }
                  const runtimeFromGenerated = (adapter && adapter.toRuntimeState)
                    ? adapter.toRuntimeState({
                        general: appState.generalData,
                        sections: appState.sectionsData,
                        metadata: appState.metadata,
                        theme: appState.theme,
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

                  appState.unplacedItems = generatedLayout.unplacedItems || [];
                  if (appState.unplacedItems.length > 0) {
                    showUnplacedItemsWarning(appState.unplacedItems);
                  } else {
                    hideUnplacedItemsWarning();
                  }

                  initialLayoutGenerated = true;
                }
              }

              if (result.title) {
                appState.title = result.title;
                const titleInput = document.getElementById('docTitleInput');
                if (titleInput) titleInput.value = result.title;
              }

              // Nếu CV chỉ còn khung viền avatar nhưng bị thiếu node ảnh el-avatar -> tự tạo lồng khít bên trong
              const firstDocPage = appState.documentData?.pages?.[0];
              if (firstDocPage) {
                ensureAvatarNodeInRing(firstDocPage, appState.generalData?.avatar || '');
              }

              renderA4Pages();
              if (typeof Studio.measureAndReflowAllPages === 'function') {
                Studio.measureAndReflowAllPages();
              }
              if (typeof Studio.renderSidebarTemplates === 'function') {
                Studio.renderSidebarTemplates();
              }
              if (typeof Studio.syncDataModeSwitchUi === 'function') {
                Studio.syncDataModeSwitchUi();
              }
              if (typeof Studio.renderBlocksCatalog === 'function') {
                Studio.renderBlocksCatalog();
              }
              if (typeof Studio.evaluateCvCompleteness === 'function') {
                Studio.evaluateCvCompleteness();
              }
              // Đồng bộ nhãn ngôn ngữ dịch thuật & màu nền trang đang dùng
              const langBadge = document.getElementById('textLangSwitchVal');
              if (langBadge && appState.metadata?.lastTranslatedLanguage) {
                const lCode = ({ vi: 'VI', en: 'EN', ja: 'JP', ko: 'KR', zh: 'CN' })[String(appState.metadata.lastTranslatedLanguage).toLowerCase()];
                langBadge.textContent = lCode ? `Dịch · ${lCode}` : 'Dịch CV';
              }
              const firstBg = (appState.documentData?.pages?.[0]?.background || '#ffffff').toLowerCase();
              document.querySelectorAll('.sb-bg-presets .bg-preset-box').forEach(b => {
                b.classList.toggle('active', (b.dataset.bg || '').toLowerCase() === firstBg);
              });
              setActivePage(appState.activePageId);
              updatePageCounter();
              if (typeof Studio.onDocumentLoaded === 'function') {
                Studio.onDocumentLoaded();
              }

              if (initialLayoutGenerated) {
                setSaveStatus('dirty', 'Đang lưu bố cục mới...');
                saveDocumentToServer(false);
              } else {
                setSaveStatus('saved', 'Đã đồng bộ');
              }

              // Nếu mở từ nút "In nhanh" trong danh sách nhiều CV (?autoprint=1) -> tự động mở hộp thoại in ngay sau khi render xong
              if (typeof window !== 'undefined' && new URLSearchParams(window.location.search).get('autoprint') === '1') {
                setTimeout(() => {
                  if (typeof Studio.openExportPdfModal === 'function') {
                    Studio.openExportPdfModal();
                  } else {
                    window.print();
                  }
                }, 450);
              }
              return;
            }
          }
        }
      }
    } catch (err) {
      console.warn('[CanvasStudio] Không thể nạp dữ liệu từ API, sử dụng dữ liệu mặc định:', err);
    }
  }


  Object.assign(Studio, {
    setSaveStatus,
    scheduleAutoSave,
    saveDocumentToServer,
    ensureAvatarNodeInRing,
    initImageUploadControls,
    loadDocumentFromApi
  });
})(window.CanvasStudio = window.CanvasStudio || {});
