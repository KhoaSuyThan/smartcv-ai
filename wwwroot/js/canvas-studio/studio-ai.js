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
          // Bảo đảm đồng bộ bản đang chỉnh sửa lên DB trước khi dịch để không bị mất chữ vừa gõ
          if ((appState.saveStatus === 'dirty' || appState.isSaving) && typeof Studio.saveDocumentToServer === 'function') {
            await Studio.saveDocumentToServer(false);
          }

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
          if (envelope.metadata) appState.metadata = Object.assign({}, appState.metadata || {}, envelope.metadata);
          appState.metadata = appState.metadata || {};
          appState.metadata.lastTranslatedLanguage = targetLang;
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

          const langBadge = document.getElementById('textLangSwitchVal');
          if (langBadge) {
            langBadge.textContent = targetLang === 'en' ? 'EN ↔ VI' : 'VI ↔ EN';
          }

          renderA4Pages();
          if (typeof Studio.measureAndReflowAllPages === 'function') {
            Studio.measureAndReflowAllPages();
          }
          updatePageCounter();
          syncRibbonWithSelectedElement();
          evaluateCvCompleteness();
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
  let activeRewritePageId = null;

  // Thu thập các đoạn text phù hợp để AI viết lại trên toàn CV (khi user mở từ Sidebar mà chưa chọn phần tử)
  function collectRewriteCandidateTexts() {
    const candidates = [];
    const pages = appState.documentData?.pages || [];
    pages.forEach((pg, pgIdx) => {
      (pg.elements || []).forEach(el => {
        if (el.type !== 'text' || el.isLocked || el.isHidden || el.isPlaceholder) return;
        const txt = (el.text || '')
          .replace(/&amp;/g, '&')
          .replace(/&lt;/g, '<')
          .replace(/&gt;/g, '>')
          .replace(/&quot;/g, '"')
          .replace(/&#39;/g, "'")
          .trim();
        if (txt.length < 12 || txt.length > 500) return;
        const target = (el.binding?.target || '').toLowerCase();
        const priority = (target.includes('desc') || target.includes('summary') || target.includes('exp') || target.includes('project')) ? 1 : 2;
        candidates.push({ el, pageId: pg.id, pageNum: pgIdx + 1, text: txt, priority });
      });
    });
    candidates.sort((a, b) => a.priority - b.priority);
    return candidates;
  }

  async function requestAiRewriteForElement(el, pageId) {
    const originalTextContainer = document.getElementById('rewriteOriginalText');
    const suggestedTextContainer = document.getElementById('rewriteSuggestedText');
    const spinner = document.getElementById('rewriteSpinner');
    const btnAccept = document.getElementById('btnAcceptRewrite');
    const btnRetry = document.getElementById('btnRetryRewrite');

    if (!el || el.type !== 'text') return;
    activeRewriteTargetElement = el;
    activeRewritePageId = pageId || appState.selectedPageId || appState.activePageId;

    const currentText = (el.text || '').trim();
    if (originalTextContainer) originalTextContainer.textContent = currentText;
    if (suggestedTextContainer) suggestedTextContainer.textContent = '';

    if (currentText.length < 5) {
      if (spinner) spinner.style.display = 'none';
      if (suggestedTextContainer) suggestedTextContainer.textContent = 'Vui lòng nhập ít nhất 5 ký tự trong đoạn văn bản trước khi dùng AI viết lại.';
      if (btnAccept) btnAccept.disabled = true;
      return;
    }

    if (spinner) spinner.style.display = 'flex';
    if (btnAccept) btnAccept.disabled = true;
    if (btnRetry) btnRetry.disabled = true;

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
        body: JSON.stringify({ bulletText: currentText.slice(0, 500), jobTitle: jobTitle })
      });

      if (!res.ok) {
        const errData = await res.json().catch(() => ({}));
        throw new Error(errData.message || 'Lỗi khi gọi AI viết lại bullet point.');
      }

      const data = await res.json();
      if (suggestedTextContainer) suggestedTextContainer.textContent = data.suggestedText || '';
      if (btnAccept) btnAccept.disabled = !(data.suggestedText && data.suggestedText.trim());
    } catch (err) {
      if (suggestedTextContainer) suggestedTextContainer.textContent = 'Lỗi: ' + err.message;
    } finally {
      if (spinner) spinner.style.display = 'none';
      if (btnRetry) btnRetry.disabled = false;
    }
  }

  // Mở modal AI Viết lại: hỗ trợ gọi từ Floating Action Bar (đã chọn phần tử) lẫn Tab Smart AI (tự liệt kê đoạn văn)
  function openAiRewriteModal(explicitEl = null, explicitPageId = null) {
    const modal = document.getElementById('modalRewriteBulletStudio');
    const pickerWrap = document.getElementById('rewriteCandidatePickerWrap');
    const pickerSelect = document.getElementById('rewriteCandidateSelect');
    const originalTextContainer = document.getElementById('rewriteOriginalText');
    const suggestedTextContainer = document.getElementById('rewriteSuggestedText');
    const spinner = document.getElementById('rewriteSpinner');
    const btnAccept = document.getElementById('btnAcceptRewrite');
    if (!modal) return;

    const el = explicitEl || getSelectedElement();
    if (el && el.type === 'text' && !el.isLocked && !el.isPlaceholder && (el.text || '').trim().length >= 5) {
      if (pickerWrap) pickerWrap.style.display = 'none';
      modal.style.display = 'flex';
      requestAiRewriteForElement(el, explicitPageId || appState.selectedPageId || appState.activePageId);
      return;
    }

    // Chưa chọn text node phù hợp -> liệt kê các đoạn mô tả/kinh nghiệm trên CV để người dùng chọn 1-click
    const candidates = collectRewriteCandidateTexts();
    if (pickerWrap && pickerSelect) {
      pickerSelect.innerHTML = '';
      if (candidates.length === 0) {
        pickerWrap.style.display = 'none';
        if (originalTextContainer) originalTextContainer.textContent = 'Chưa có đoạn văn bản nào đủ nội dung trên CV để tối ưu.';
        if (suggestedTextContainer) suggestedTextContainer.textContent = 'Hãy nhấp đúp nhập nội dung mô tả kinh nghiệm/mục tiêu trên trang A4 rồi thử lại.';
        if (spinner) spinner.style.display = 'none';
        if (btnAccept) btnAccept.disabled = true;
        modal.style.display = 'flex';
        return;
      }

      candidates.forEach((c, idx) => {
        const opt = document.createElement('option');
        opt.value = `${c.pageId}::${c.el.id}`;
        const preview = c.text.replace(/\s+/g, ' ').slice(0, 72) + (c.text.length > 72 ? '…' : '');
        opt.textContent = `[Trang ${c.pageNum}] ${preview}`;
        if (idx === 0) opt.selected = true;
        pickerSelect.appendChild(opt);
      });

      pickerWrap.style.display = 'block';
      modal.style.display = 'flex';
      requestAiRewriteForElement(candidates[0].el, candidates[0].pageId);
    }
  }

  function bindAiBulletRewriteControls() {
    const modal = document.getElementById('modalRewriteBulletStudio');
    const btnClose = document.getElementById('btnCloseRewriteModal');
    const btnCancel = document.getElementById('btnCancelRewrite');
    const btnAccept = document.getElementById('btnAcceptRewrite');
    const btnRetry = document.getElementById('btnRetryRewrite');
    const pickerSelect = document.getElementById('rewriteCandidateSelect');
    const suggestedTextContainer = document.getElementById('rewriteSuggestedText');

    function closeRewriteModal() {
      if (modal) modal.style.display = 'none';
      activeRewriteTargetElement = null;
      activeRewritePageId = null;
    }

    if (btnClose) btnClose.addEventListener('click', closeRewriteModal);
    if (btnCancel) btnCancel.addEventListener('click', closeRewriteModal);
    if (modal) {
      modal.addEventListener('click', (e) => {
        if (e.target === modal) closeRewriteModal();
      });
    }

    if (pickerSelect) {
      pickerSelect.addEventListener('change', () => {
        const [pId, elId] = (pickerSelect.value || '').split('::');
        const page = appState.documentData?.pages?.find(p => p.id === pId);
        const found = page?.elements?.find(e => e.id === elId);
        if (found) {
          requestAiRewriteForElement(found, pId);
        }
      });
    }

    if (btnRetry) {
      btnRetry.addEventListener('click', () => {
        if (activeRewriteTargetElement) {
          requestAiRewriteForElement(activeRewriteTargetElement, activeRewritePageId);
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
          Studio.measureAndReflow(activeRewritePageId || appState.selectedPageId || appState.activePageId, activeRewriteTargetElement.id);
        }

        window.cycleMockSaveState('dirty');
        syncRibbonWithSelectedElement();
        evaluateCvCompleteness();
        closeRewriteModal();
      });
    }
  }

  // ========================================================
  // 2.3.2. ĐỘNG CƠ CHẤM ĐIỂM HOÀN THIỆN CV & ATS THỜI GIAN THỰC
  // ========================================================
  let completenessDebounceTimer = null;

  function evaluateCvCompleteness() {
    const pages = appState.documentData?.pages || [];
    const allElements = [];
    pages.forEach(p => (p.elements || []).forEach(el => allElements.push({ el, pageId: p.id })));

    const realTexts = allElements
      .filter(x => x.el.type === 'text' && !x.el.isHidden && !x.el.isPlaceholder && (x.el.text || '').trim().length > 0)
      .map(x => (x.el.text || '').trim());
    const combinedText = realTexts.join('\n');
    const combinedLower = combinedText.toLowerCase();

    const g = appState.generalData || {};
    const sections = Array.isArray(appState.sectionsData) ? appState.sectionsData : [];
    const findSectionItems = (keys) => {
      const found = sections.find(s => s && keys.some(k =>
        (s.id || '').toLowerCase().includes(k) || (s.type || '').toLowerCase().includes(k)
      ));
      if (!found || !Array.isArray(found.items)) return [];
      return found.items.filter(it => it && Object.values(it).some(v => typeof v === 'string' && v.trim().length > 0));
    };

    const tips = [];
    let score = 0;

    // 1. Thông tin cá nhân & Liên hệ (20 điểm)
    const hasName = !!(g.fullName && g.fullName.trim().length >= 2) || allElements.some(x => x.el.binding?.target === 'general.fullName' && !x.el.isPlaceholder && (x.el.text || '').trim().length >= 2);
    const hasEmail = /[^\s@]+@[^\s@]+\.[^\s@]+/.test(g.email || combinedText);
    const hasPhone = /(?:\+84|0)\d[\d\s.\-]{7,12}/.test(g.phone || combinedText);
    const hasAvatar = allElements.some(x => x.el.type === 'image' && !x.el.isHidden && (x.el.src || '').trim().length > 0);
    const contactPts = (hasName ? 6 : 0) + (hasEmail ? 6 : 0) + (hasPhone ? 5 : 0) + (hasAvatar ? 3 : 0);
    score += contactPts;
    if (contactPts >= 17) {
      tips.push({ status: 'done', text: 'Thông tin cá nhân & liên hệ đầy đủ', action: null });
    } else {
      const missing = [];
      if (!hasName) missing.push('họ tên');
      if (!hasEmail) missing.push('email');
      if (!hasPhone) missing.push('SĐT');
      if (!hasAvatar) missing.push('ảnh đại diện');
      tips.push({ status: 'pending', text: `Bổ sung thông tin liên hệ: ${missing.join(', ')}`, action: { type: 'focus-binding', binding: 'general.fullName' } });
    }

    // 2. Mục tiêu nghề nghiệp rõ ràng (15 điểm)
    const summaryText = (g.summary || '').trim();
    const summaryWords = summaryText ? summaryText.split(/\s+/).filter(Boolean).length : 0;
    if (summaryWords >= 18) {
      score += 15;
      tips.push({ status: 'done', text: `Mục tiêu nghề nghiệp rõ ràng (${summaryWords} từ)`, action: null });
    } else if (summaryWords > 0) {
      score += 8;
      tips.push({ status: 'pending', text: `Mục tiêu nghề nghiệp còn ngắn (${summaryWords} từ, nên 30–80 từ)`, action: { type: 'focus-binding', binding: 'general.summary' } });
    } else {
      tips.push({ status: 'pending', text: 'Thêm mục tiêu nghề nghiệp tóm tắt thế mạnh', action: { type: 'open-tab', tab: 'blocks' } });
    }

    // 3. Kinh nghiệm làm việc & Số liệu định lượng (25 điểm)
    const expItems = findSectionItems(['exp', 'work']);
    const hasExpSection = expItems.length > 0 || /kinh nghiệm|experience/i.test(combinedText);
    const expCombined = expItems.map(it => Object.values(it).join(' ')).join(' ') || combinedText;
    const hasMetrics = /\d+\s*(%|năm|tháng|người|khách|dự án|triệu|tỷ|k\b|x\b|\+)/i.test(expCombined);
    if (hasExpSection && hasMetrics) {
      score += 25;
      tips.push({ status: 'done', text: 'Kinh nghiệm làm việc có số liệu định lượng thuyết phục', action: null });
    } else if (hasExpSection) {
      score += 15;
      tips.push({ status: 'pending', text: 'Thêm số liệu định lượng (%, KPI, quy mô) vào kinh nghiệm', action: { type: 'ai-rewrite' } });
    } else {
      tips.push({ status: 'pending', text: 'Bổ sung mục Kinh nghiệm làm việc hoặc Dự án thực tế', action: { type: 'open-tab', tab: 'blocks' } });
    }

    // 4. Học vấn & Kỹ năng chuyên môn (15 điểm)
    const eduItems = findSectionItems(['edu']);
    const skillItems = findSectionItems(['skill']);
    const hasEdu = eduItems.length > 0 || /học vấn|đại học|cao đẳng|education/i.test(combinedText);
    const hasEnoughSkills = skillItems.length >= 4 || (/kỹ năng|skills/i.test(combinedText) && realTexts.length >= 8);
    if (hasEdu && hasEnoughSkills) {
      score += 15;
      tips.push({ status: 'done', text: `Đã có Học vấn & Kỹ năng chuyên môn (${Math.max(skillItems.length, 4)}+ mục)`, action: null });
    } else {
      score += (hasEdu ? 7 : 0) + (skillItems.length > 0 ? 5 : 0);
      tips.push({ status: 'pending', text: !hasEdu ? 'Bổ sung trình độ Học vấn & chuyên ngành' : 'Liệt kê tối thiểu 4 kỹ năng chuyên môn chuẩn ATS', action: { type: 'open-tab', tab: 'blocks' } });
    }

    // 5. Mục điểm cộng: Dự án / Chứng chỉ / Giải thưởng / Ngoại ngữ (10 điểm)
    const bonusItems = [
      ...findSectionItems(['project', 'cert', 'award', 'lang', 'activit'])
    ];
    const hasBonusText = bonusItems.length > 0 || /(chứng chỉ|giải thưởng|dự án|ielts|toeic|certificate|award|project)/i.test(combinedLower);
    if (hasBonusText) {
      score += 10;
      tips.push({ status: 'done', text: 'Đã bổ sung Dự án / Chứng chỉ tăng độ tin cậy', action: null });
    } else {
      tips.push({ status: 'pending', text: 'Bổ sung Dự án, Chứng chỉ hoặc Giải thưởng nổi bật', action: { type: 'open-tab', tab: 'blocks' } });
    }

    // 6. Chất lượng trình bày A4 & ATS via CanvasLayoutLinter (15 điểm)
    const placeholderCount = allElements.filter(x => x.el.type === 'text' && !x.el.isHidden && x.el.isPlaceholder === true).length;
    const lintRes = (window.CanvasLayoutLinter && appState.documentData)
      ? window.CanvasLayoutLinter.lintDocument(appState.documentData)
      : { valid: true, errors: [], warnings: [] };
    const layoutErrors = (lintRes.errors || []).length;

    if (placeholderCount === 0 && layoutErrors === 0) {
      score += 15;
      tips.push({ status: 'done', text: 'Bố cục A4 chuẩn in ấn, 0 lỗi tràn lề / chồng chữ', action: null });
    } else {
      if (placeholderCount > 0) {
        score += 5;
        const firstPh = allElements.find(x => x.el.type === 'text' && !x.el.isHidden && x.el.isPlaceholder === true);
        tips.push({
          status: 'pending',
          text: `Còn ${placeholderCount} ô gợi ý mờ chưa điền nội dung thật`,
          action: firstPh ? { type: 'select-element', elementId: firstPh.el.id, pageId: firstPh.pageId } : null
        });
      }
      if (layoutErrors > 0) {
        const firstErr = lintRes.errors[0];
        tips.push({
          status: 'error',
          text: `Phát hiện ${layoutErrors} lỗi trình bày A4 (${firstErr?.message || 'tràn lề / chồng chữ'})`,
          action: firstErr?.elementId ? { type: 'select-element', elementId: firstErr.elementId, pageId: firstErr.pageId } : null
        });
      } else if (placeholderCount === 0) {
        score += 10;
      }
    }

    score = Math.max(0, Math.min(100, Math.round(score)));

    // Cập nhật giao diện Tab Smart AI
    const badge = document.getElementById('sbCompletionScoreBadge');
    const fill = document.getElementById('sbCompletionProgressFill');
    const tipsList = document.getElementById('sbCompletionTipsList');
    const scanBtn = document.getElementById('btnAiScanToolbar');

    const colorHex = score >= 80 ? '#10b981' : (score >= 50 ? '#f59e0b' : '#ef4444');
    if (badge) {
      badge.textContent = `${score}%`;
      badge.style.color = colorHex;
    }
    if (fill) {
      fill.style.width = `${score}%`;
      fill.style.background = colorHex;
    }
    if (scanBtn) {
      const span = scanBtn.querySelector('span');
      if (span) span.textContent = `AI Scan (${score}%)`;
    }

    if (tipsList) {
      tipsList.innerHTML = '';
      tips.forEach(tip => {
        const item = document.createElement('div');
        item.className = `sb-tip-item ${tip.status}${tip.action ? ' is-actionable' : ''}`;
        const icon = document.createElement('i');
        if (tip.status === 'done') {
          icon.className = 'fa-solid fa-circle-check text-success';
        } else if (tip.status === 'error') {
          icon.className = 'fa-solid fa-circle-xmark text-danger';
        } else {
          icon.className = 'fa-solid fa-circle-exclamation text-warning';
        }
        const label = document.createElement('span');
        label.textContent = tip.text;
        item.appendChild(icon);
        item.appendChild(label);

        if (tip.action) {
          item.title = 'Nhấp để đi tới vị trí cần tối ưu';
          item.addEventListener('click', () => {
            if (tip.action.type === 'open-tab') {
              document.querySelector(`.rail-btn[data-sidebar-tab="${tip.action.tab}"]`)?.click();
            } else if (tip.action.type === 'ai-rewrite') {
              openAiRewriteModal();
            } else if (tip.action.type === 'select-element') {
              if (typeof Studio.selectElement === 'function') {
                Studio.selectElement(tip.action.elementId, tip.action.pageId);
              }
              document.getElementById(`node_${tip.action.elementId}`)?.scrollIntoView({ behavior: 'smooth', block: 'center' });
            } else if (tip.action.type === 'focus-binding') {
              const found = allElements.find(x => x.el.binding?.target === tip.action.binding);
              if (found && typeof Studio.selectElement === 'function') {
                Studio.selectElement(found.el.id, found.pageId);
                document.getElementById(`node_${found.el.id}`)?.scrollIntoView({ behavior: 'smooth', block: 'center' });
              }
            }
          });
        }

        tipsList.appendChild(item);
      });
    }

    return { score, tips, layoutErrors, placeholderCount };
  }

  function scheduleCompletenessRefresh(delayMs = 350) {
    if (completenessDebounceTimer) clearTimeout(completenessDebounceTimer);
    completenessDebounceTimer = setTimeout(() => {
      evaluateCvCompleteness();
    }, delayMs);
  }

  function runAiScanAction() {
    const res = evaluateCvCompleteness();
    const railAiBtn = document.querySelector('.rail-btn[data-sidebar-tab="ai"]');
    if (railAiBtn) railAiBtn.click();
    const card = document.querySelector('.sb-completion-card');
    if (card) {
      card.classList.remove('ai-scan-pulse');
      void card.offsetWidth;
      card.classList.add('ai-scan-pulse');
    }
    return res;
  }

  Object.assign(Studio, {
    bindAiTranslationControls,
    bindAiBulletRewriteControls,
    openAiRewriteModal,
    evaluateCvCompleteness,
    scheduleCompletenessRefresh,
    runAiScanAction
  });
})(window.CanvasStudio = window.CanvasStudio || {});
