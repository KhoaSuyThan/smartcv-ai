/**
 * SmartCV Canvas Studio - Module: studio-ai.js
 * Chức năng: Công cụ AI Thông minh (Dịch thuật Việt-Anh & Viết lại Bullet Point)
 */
(function (Studio) {
  'use strict';
  const { appState } = Studio;
  const pushUndoSnapshot = (...args) => Studio.pushUndoSnapshot(...args);
  const getSelectedElement = (...args) => Studio.getSelectedElement(...args);
  const updatePageCounter = (...args) => Studio.updatePageCounter(...args);
  const renderA4Pages = (...args) => Studio.renderA4Pages(...args);
  const syncRibbonWithSelectedElement = (...args) => Studio.syncRibbonWithSelectedElement(...args);

  // ========================================================
  // 2.3. DỊCH THUẬT CV THÔNG MINH (AI TRANSLATE - SMARTCV-52 HẠNG MỤC 8.2)
  // ========================================================
  function bindAiTranslationControls() {
    const btnOpenTranslate = document.getElementById('btnTranslateCV');
    const modal = document.getElementById('modalTranslateStudio');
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

          const targetDocId = appState.documentId || appState.resumeId;
          const res = await fetch(`/api/canvas-studio/translate/${targetDocId}`, {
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
          if (envelope.designDocument && window.CanvasDataAdapter?.toRuntimeState) {
            const adapted = window.CanvasDataAdapter.toRuntimeState(envelope);
            if (adapted && adapted.documentData) {
              appState.documentData = adapted.documentData;
            }
          } else if (envelope.designDocument) {
            appState.documentData = envelope.designDocument;
          }
          if (envelope.version) {
            appState.currentVersion = envelope.version;
          }

          renderA4Pages();
          if (typeof Studio.measureAndReflowAllPages === 'function') {
            Studio.measureAndReflowAllPages();
          }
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
    const modal = document.getElementById('modalRewriteBulletStudio');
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

          const targetDocId = appState.documentId || appState.resumeId;
          const res = await fetch(`/api/canvas-studio/ai/rewrite-bullet/${targetDocId}`, {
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
        activeRewriteTargetElement.isPlaceholder = false;
        const node = document.getElementById(`node_${activeRewriteTargetElement.id}`);
        if (node) {
          node.textContent = newText;
          node.classList.remove('is-placeholder-node');
        }

        // Cập nhật binding vào general/sections chuẩn Stage 0
        if (activeRewriteTargetElement.binding?.target && window.CanvasDataAdapter?.setNestedValue) {
          const targetWrapper = { general: appState.generalData, sections: appState.sectionsData };
          window.CanvasDataAdapter.setNestedValue(targetWrapper, activeRewriteTargetElement.binding.target, newText);
          appState.generalData = targetWrapper.general;
          appState.sectionsData = targetWrapper.sections;
        }

        if (typeof Studio.measureAndReflow === 'function') {
          Studio.measureAndReflow(appState.selectedPageId || appState.activePageId, activeRewriteTargetElement.id);
        }

        window.cycleMockSaveState('dirty');
        syncRibbonWithSelectedElement();
        closeRewriteModal();
      });
    }
  }


  Object.assign(Studio, {
    bindAiTranslationControls,
    bindAiBulletRewriteControls
  });
})(window.CanvasStudio = window.CanvasStudio || {});
