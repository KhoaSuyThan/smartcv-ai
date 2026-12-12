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

    // Lấy dữ liệu mẫu gốc của template hiện tại để đối chiếu TỪNG MỤC độc lập
    const currentTplKey = appState.metadata?.templateKey || 'modern-minimalist';
    const currentTpl = window.CanvasTemplatesRegistry?.getTemplate?.(currentTplKey);
    const sampleGeneral = currentTpl?.sampleData?.general || {};

    const norm = (str) => String(str || '')
      .replace(/&amp;/g, '&')
      .replace(/\s+/g, ' ')
      .trim()
      .toLowerCase();

    const isStillSampleText = (val, sampleVal) => {
      const a = norm(val);
      if (!a) return true;
      const b = norm(sampleVal);
      if (!b) return false;
      if (a === b) return true;
      if (b.length >= 6 && (a.includes(b) || b.includes(a)) && Math.abs(a.length - b.length) <= 4) {
        return true;
      }
      return false;
    };

    const extractItemMeaningfulStrings = (it) => {
      if (!it || typeof it !== 'object') return [];
      const out = [];
      const skipKeys = new Set(['id', 'key', 'type', 'isvisible', 'order']);
      Object.entries(it).forEach(([k, v]) => {
        if (skipKeys.has(String(k).toLowerCase())) return;
        if (typeof v === 'string') {
          const t = norm(v);
          if (t.length >= 2) out.push(t);
        } else if (Array.isArray(v)) {
          v.forEach(sub => {
            if (typeof sub === 'string') {
              const t = norm(sub);
              if (t.length >= 2) out.push(t);
            }
          });
        }
      });
      return out;
    };

    // Tập hợp chuỗi text mẫu của tất cả 9 mẫu trong registry
    const allTemplates = window.CanvasTemplatesRegistry?.getAllTemplates?.() || (currentTpl ? [currentTpl] : []);
    const sampleSectionStringSet = new Set();
    allTemplates.forEach(tpl => {
      const sRaw = tpl?.sampleData?.sections;
      const sList = window.CanvasDataAdapter?.normalizeSectionsInput
        ? window.CanvasDataAdapter.normalizeSectionsInput(sRaw)
        : (Array.isArray(sRaw) ? sRaw : []);
      sList.forEach(sec => {
        (sec?.items || []).forEach(it => {
          extractItemMeaningfulStrings(it).forEach(s => {
            if (s.length >= 4) sampleSectionStringSet.add(s);
          });
        });
      });
    });

    const filterRealSectionItems = (items) => {
      return items.filter(it => {
        const parts = extractItemMeaningfulStrings(it);
        if (parts.length === 0) return false;
        let matchedCount = 0;
        parts.forEach(p => {
          if (sampleSectionStringSet.has(p)) {
            matchedCount++;
            return;
          }
          for (const sampleStr of sampleSectionStringSet) {
            if (isStillSampleText(p, sampleStr)) {
              matchedCount++;
              break;
            }
          }
        });
        return (matchedCount / parts.length) < 0.5;
      });
    };

    // 1. Thông tin cá nhân & Liên hệ thật (20 điểm)
    const sampleDemoNames = [
      'trần hoài thu', 'phạm minh châu', 'ngô hải yến',
      'đặng ngọc linh', 'lê minh quân', 'đỗ quỳnh an nhiên',
      'nguyễn văn a', 'nguyễn minh anh'
    ];
    const rawName = (g.fullName || '').trim();
    const isSampleName = isStillSampleText(rawName, sampleGeneral.fullName) ||
      sampleDemoNames.some(dn => isStillSampleText(rawName, dn));
    const hasRealName = rawName.length >= 2 && !isSampleName;

    const rawEmail = (g.email || '').trim();
    const isSampleEmail = isStillSampleText(rawEmail, sampleGeneral.email) || /@smartcv\.vn$/i.test(rawEmail);
    const hasRealEmail = /[^\s@]+@[^\s@]+\.[^\s@]+/.test(rawEmail) && !isSampleEmail;

    const rawPhone = (g.phone || '').trim();
    const isSamplePhone = isStillSampleText(rawPhone, sampleGeneral.phone);
    const hasRealPhone = /(?:\+84|0)\d[\d\s.\-]{7,12}/.test(rawPhone) && !isSamplePhone;

    const hasAvatar = allElements.some(x => x.el.type === 'image' && !x.el.isHidden && (x.el.src || '').trim().length > 0);
    const contactPts = (hasRealName ? 6 : 0) + (hasRealEmail ? 6 : 0) + (hasRealPhone ? 5 : 0) + (hasAvatar ? 3 : 0);
    score += contactPts;

    if (contactPts >= 17) {
      tips.push({ status: 'done', text: 'Thông tin liên hệ đầy đủ', action: { type: 'focus-section', bindings: ['general.fullName', 'general.email'], keywords: /thông tin cá nhân|@/i } });
    } else {
      const missing = [];
      if (!hasRealName) missing.push('họ tên');
      if (!hasRealEmail) missing.push('email');
      if (!hasRealPhone) missing.push('SĐT');
      if (!hasAvatar) missing.push('ảnh');
      tips.push({ status: 'pending', text: `Cập nhật thật: ${missing.join(', ')}`, action: { type: 'focus-section', bindings: ['general.fullName', 'general.email', 'general.phone'], keywords: /thông tin cá nhân|@/i, fallbackFirstText: true } });
    }

    // 2. Mục tiêu nghề nghiệp thật (15 điểm)
    const summaryText = (g.summary || '').trim();
    const isSampleSummary = isStillSampleText(summaryText, sampleGeneral.summary);
    const summaryWords = (!isSampleSummary && summaryText) ? summaryText.split(/\s+/).filter(Boolean).length : 0;
    if (summaryWords >= 18) {
      score += 15;
      tips.push({ status: 'done', text: `Mục tiêu rõ ràng (${summaryWords} từ)`, action: { type: 'focus-section', bindings: ['general.summary'], keywords: /mục tiêu|giới thiệu|summary/i } });
    } else if (summaryWords > 0) {
      score += 8;
      tips.push({ status: 'pending', text: `Mục tiêu còn ngắn (${summaryWords} từ)`, action: { type: 'focus-section', bindings: ['general.summary'], keywords: /mục tiêu|giới thiệu|summary/i } });
    } else {
      tips.push({ status: 'pending', text: isSampleSummary && summaryText ? 'Sửa Mục tiêu theo bản thân bạn' : 'Thêm mục tiêu nghề nghiệp', action: { type: 'focus-section', bindings: ['general.summary'], keywords: /mục tiêu|giới thiệu|summary/i, fallbackTab: 'blocks' } });
    }

    // 3. Kinh nghiệm làm việc thật & Số liệu định lượng (25 điểm)
    const expItems = filterRealSectionItems(findSectionItems(['exp', 'work']));
    const hasRealExp = expItems.length > 0;
    const expCombined = expItems.map(it => extractItemMeaningfulStrings(it).join(' ')).join(' ');
    const hasMetrics = /\d+\s*(%|năm|tháng|người|khách|dự án|triệu|tỷ|k\b|x\b|\+)/i.test(expCombined);
    if (hasRealExp && hasMetrics) {
      score += 25;
      tips.push({ status: 'done', text: 'Kinh nghiệm có số liệu rõ ràng', action: { type: 'focus-section', bindings: ['experience', 'exp', 'work'], keywords: /kinh nghiệm|experience/i } });
    } else if (hasRealExp) {
      score += 15;
      tips.push({ status: 'pending', text: 'Thêm số liệu (%, KPI) vào kinh nghiệm', action: { type: 'focus-section', bindings: ['experience', 'exp', 'work'], keywords: /kinh nghiệm|experience/i } });
    } else {
      tips.push({ status: 'pending', text: 'Cập nhật kinh nghiệm / dự án thật', action: { type: 'focus-section', bindings: ['experience', 'exp', 'work', 'project'], keywords: /kinh nghiệm|dự án|experience/i, fallbackTab: 'blocks' } });
    }

    // 4. Học vấn & Kỹ năng chuyên môn thật (15 điểm)
    const realEduItems = filterRealSectionItems(findSectionItems(['edu']));
    const realSkillItems = filterRealSectionItems(findSectionItems(['skill']));
    const hasRealEdu = realEduItems.length > 0;
    const hasRealSkills = realSkillItems.length >= 3;
    if (hasRealEdu && hasRealSkills) {
      score += 15;
      tips.push({ status: 'done', text: `Đã có Học vấn & Kỹ năng (${realSkillItems.length})`, action: { type: 'focus-section', bindings: ['education', 'edu', 'skill'], keywords: /học vấn|kỹ năng|education|skills/i } });
    } else {
      score += (hasRealEdu ? 8 : 0) + (realSkillItems.length > 0 ? Math.min(7, realSkillItems.length * 2) : 0);
      tips.push({ status: 'pending', text: !hasRealEdu ? 'Cập nhật trình độ Học vấn của bạn' : 'Cập nhật tối thiểu 3 kỹ năng thật', action: { type: 'focus-section', bindings: !hasRealEdu ? ['education', 'edu'] : ['skill'], keywords: !hasRealEdu ? /học vấn|education/i : /kỹ năng|skills/i, fallbackTab: 'blocks' } });
    }

    // 5. Mục điểm cộng thật: Dự án / Chứng chỉ / Giải thưởng / Ngoại ngữ (10 điểm)
    const bonusKeys = ['project', 'cert', 'award', 'lang', 'activit'];
    const realBonusItems = filterRealSectionItems(findSectionItems(bonusKeys));
    if (realBonusItems.length > 0) {
      score += 10;
      tips.push({ status: 'done', text: 'Đã có Dự án / Chứng chỉ thật', action: { type: 'focus-section', bindings: ['project', 'cert', 'award'], keywords: /dự án|chứng chỉ|giải thưởng|project|cert/i } });
    } else {
      tips.push({ status: 'pending', text: 'Cập nhật Dự án hoặc Chứng chỉ', action: { type: 'focus-section', bindings: ['project', 'cert', 'award'], keywords: /dự án|chứng chỉ|giải thưởng/i, fallbackTab: 'blocks' } });
    }

    // 6. Chất lượng trình bày A4 (15 điểm — chỉ cộng khi đã hoàn thiện đủ nội dung thật >= 40đ)
    const placeholderCount = allElements.filter(x => x.el.type === 'text' && !x.el.isHidden && x.el.isPlaceholder === true).length;
    const lintRes = (window.CanvasLayoutLinter && appState.documentData)
      ? window.CanvasLayoutLinter.lintDocument(appState.documentData)
      : { valid: true, errors: [], warnings: [] };
    const layoutErrors = (lintRes.errors || []).length;
    const hasAnyRealContent = score > 0;

    if (score >= 40) {
      if (placeholderCount === 0 && layoutErrors === 0) {
        score += 15;
        tips.push({ status: 'done', text: 'Bố cục A4 chuẩn, 0 lỗi tràn lề', action: null });
      } else {
        if (placeholderCount > 0) {
          score += 5;
          const firstPh = allElements.find(x => x.el.type === 'text' && !x.el.isHidden && x.el.isPlaceholder === true);
          tips.push({
            status: 'pending',
            text: `Còn ${placeholderCount} ô gợi ý chưa điền`,
            action: firstPh ? { type: 'select-element', elementId: firstPh.el.id, pageId: firstPh.pageId } : null
          });
        }
        if (layoutErrors > 0) {
          const firstErr = lintRes.errors[0];
          tips.push({
            status: 'error',
            text: `Có ${layoutErrors} lỗi trình bày A4`,
            action: firstErr?.elementId ? { type: 'select-element', elementId: firstErr.elementId, pageId: firstErr.pageId } : null
          });
        } else if (placeholderCount === 0) {
          score += 10;
        }
      }
    } else if (layoutErrors > 0) {
      const firstErr = lintRes.errors[0];
      tips.push({
        status: 'error',
        text: `Có ${layoutErrors} lỗi trình bày A4`,
        action: firstErr?.elementId ? { type: 'select-element', elementId: firstErr.elementId, pageId: firstErr.pageId } : null
      });
    }

    const isUsingSampleData = !hasAnyRealContent;
    score = Math.max(0, Math.min(100, Math.round(score)));

    // Cập nhật giao diện Tab Smart AI
    const badge = document.getElementById('sbCompletionScoreBadge');
    const fill = document.getElementById('sbCompletionProgressFill');
    const tipsList = document.getElementById('sbCompletionTipsList');
    const scanBtn = document.getElementById('btnAiScanToolbar');

    const colorHex = isUsingSampleData ? '#64748b' : (score >= 80 ? '#10b981' : (score >= 50 ? '#f59e0b' : '#ef4444'));
    if (badge) {
      badge.textContent = isUsingSampleData ? 'Dữ liệu mẫu' : `${score}%`;
      badge.style.color = colorHex;
    }
    if (fill) {
      fill.style.width = `${score}%`;
      fill.style.background = colorHex;
    }
    if (scanBtn) {
      const span = scanBtn.querySelector('span');
      if (span) span.textContent = isUsingSampleData ? 'AI Scan (Mẫu)' : `AI Scan (${score}%)`;
    }

    if (tipsList) {
      tipsList.innerHTML = '';
      tips.forEach(tip => {
        const item = document.createElement('div');
        item.className = `sb-tip-item ${tip.status}${tip.action ? ' is-actionable' : ''}`;
        item.title = tip.text;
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
          item.title = `${tip.text} — Nhấp để đi tới vị trí trên CV`;
          item.addEventListener('click', () => {
            const focusElementOnCanvas = (found) => {
              if (!found) return false;
              if (typeof Studio.setActivePage === 'function') {
                Studio.setActivePage(found.pageId);
              }
              if (typeof Studio.selectElement === 'function') {
                Studio.selectElement(found.el.id, found.pageId);
              }
              const domNode = document.getElementById(`node_${found.el.id}`);
              if (domNode) {
                domNode.scrollIntoView({ behavior: 'smooth', block: 'center' });
              }
              return true;
            };

            if (tip.action.type === 'open-tab') {
              document.querySelector(`.rail-btn[data-sidebar-tab="${tip.action.tab}"]`)?.click();
            } else if (tip.action.type === 'ai-rewrite') {
              openAiRewriteModal();
            } else if (tip.action.type === 'select-element') {
              focusElementOnCanvas({ el: { id: tip.action.elementId }, pageId: tip.action.pageId });
            } else if (tip.action.type === 'focus-binding') {
              const found = allElements.find(x => x.el.binding?.target === tip.action.binding);
              focusElementOnCanvas(found);
            } else if (tip.action.type === 'focus-section') {
              const bindings = tip.action.bindings || [];
              let found = null;
              for (const b of bindings) {
                found = allElements.find(x => x.el.type === 'text' && !x.el.isHidden && (
                  x.el.binding?.target === b || (x.el.binding?.target || '').toLowerCase().includes(b.toLowerCase())
                ));
                if (found) break;
              }
              if (!found && tip.action.keywords) {
                found = allElements.find(x => x.el.type === 'text' && !x.el.isHidden && tip.action.keywords.test(x.el.text || ''));
              }
              if (!found && tip.action.fallbackFirstText) {
                found = allElements.find(x => x.el.type === 'text' && !x.el.isHidden);
              }
              if (!focusElementOnCanvas(found) && tip.action.fallbackTab) {
                document.querySelector(`.rail-btn[data-sidebar-tab="${tip.action.fallbackTab}"]`)?.click();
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
