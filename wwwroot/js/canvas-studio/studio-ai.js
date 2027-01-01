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
  // 2.3. BỘ CHỌN TRANG AI 1 HÀNG & DỊCH THUẬT 5 NGÔN NGỮ
  // ========================================================
  let translatePageIndices = [0];

  function escapeHtmlSafe(str) {
    return String(str || '')
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;')
      .replace(/'/g, '&#39;');
  }

  function getActivePageIndex() {
    const pages = appState.documentData?.pages || [];
    if (pages.length <= 1) return 0;
    const idx = pages.findIndex(p => p.id === appState.activePageId);
    return idx >= 0 ? idx : 0;
  }

  function normalizePageIndices(rawIndices) {
    const pages = appState.documentData?.pages || [];
    if (pages.length <= 1) return [0];
    const arr = Array.isArray(rawIndices) ? rawIndices : [getActivePageIndex()];
    const clean = [...new Set(arr.map(Number).filter(i => Number.isInteger(i) && i >= 0 && i < pages.length))].sort((a, b) => a - b);
    return clean.length > 0 ? clean : [getActivePageIndex()];
  }

  function extractPageShortLabel(page, idx, maxLen = 42) {
    const els = (page?.elements || []).filter(e => e && e.type === 'text' && !e.isHidden && !e.isPlaceholder);
    const cleanText = (v) => String(v || '').replace(/&amp;/g, '&').replace(/\s+/g, ' ').trim();

    let roleTxt = '';
    const boundJob = els.find(e => String(e.binding?.target || '').toLowerCase() === 'general.jobtitle');
    if (boundJob) {
      roleTxt = cleanText(boundJob.text);
    } else {
      const topCandidates = els
        .filter(e => Number(e.y || 0) < 230)
        .sort((a, b) => Number(a.y || 0) - Number(b.y || 0))
        .map(e => cleanText(e.text))
        .filter(t => t.length >= 4 && t.length <= 65 && !t.includes('@') && !/^[\d\s\+\-\(\)\.]{7,}$/.test(t) && !/^(tp\.|hồ chí minh|hà nội|đà nẵng)/i.test(t));
      if (topCandidates.length >= 2) roleTxt = topCandidates[1];
      else if (topCandidates.length === 1) roleTxt = topCandidates[0];
    }

    if (!roleTxt) return `Trang ${idx + 1}`;
    let compact = roleTxt.replace(/^(thực tập sinh|nhân viên|kỹ sư|chuyên viên)\s+/i, '').trim();
    if (compact.length < 3) compact = roleTxt;
    if (compact.length > maxLen) compact = compact.slice(0, maxLen - 1) + '…';
    return `Trang ${idx + 1} · ${compact}`;
  }

  function formatPageScopeSummary(pageIndices) {
    const pages = appState.documentData?.pages || [];
    if (pages.length <= 1) return 'CV hiện tại';
    const clean = normalizePageIndices(pageIndices);
    if (clean.length >= pages.length) return `Tất cả (${pages.length} trang)`;
    if (clean.length === 1) return extractPageShortLabel(pages[clean[0]], clean[0], 34);
    return `Trang ${clean.map(i => i + 1).join(', ')}`;
  }

  let pageDdOutsideBound = false;
  function ensurePageDdOutsideClose() {
    if (pageDdOutsideBound) return;
    pageDdOutsideBound = true;
    document.addEventListener('click', (e) => {
      document.querySelectorAll('.scv-page-dd.open').forEach(dd => {
        if (!dd.contains(e.target)) dd.classList.remove('open');
      });
    });
  }

  function renderAiPageScopeBar(containerId, currentIndices, onChange, opts = {}) {
    const bar = document.getElementById(containerId);
    if (!bar) return;
    const pages = appState.documentData?.pages || [];
    if (pages.length <= 1) {
      bar.style.display = 'none';
      bar.innerHTML = '';
      return;
    }

    ensurePageDdOutsideClose();
    const wasOpen = !!bar.querySelector('.scv-page-dd.open');
    const selected = normalizePageIndices(currentIndices);
    const selectedSet = new Set(selected);
    const activePageIdx = getActivePageIndex();
    const labelText = opts.label || 'Trang áp dụng:';

    bar.style.display = 'flex';
    bar.innerHTML = '';

    const lbl = document.createElement('span');
    lbl.className = 'scv-page-scope-label';
    lbl.innerHTML = `<i class="fa-regular fa-file-lines text-primary"></i><span>${escapeHtmlSafe(labelText)}</span>`;
    bar.appendChild(lbl);

    const dd = document.createElement('div');
    dd.className = `scv-page-dd${wasOpen ? ' open' : ''}`;

    const trigger = document.createElement('button');
    trigger.type = 'button';
    trigger.className = 'scv-page-dd-trigger';
    trigger.innerHTML = `
      <span class="scv-page-dd-summary"></span>
      <span class="scv-page-dd-meta">
        <span class="scv-page-dd-count">${selected.length}/${pages.length} trang</span>
        <i class="fa-solid fa-chevron-down scv-page-dd-caret"></i>
      </span>
    `;
    trigger.querySelector('.scv-page-dd-summary').textContent = formatPageScopeSummary(selected);
    trigger.addEventListener('click', (e) => {
      e.stopPropagation();
      const willOpen = !dd.classList.contains('open');
      document.querySelectorAll('.scv-page-dd.open').forEach(o => o.classList.remove('open'));
      if (willOpen) dd.classList.add('open');
    });

    const menu = document.createElement('div');
    menu.className = 'scv-page-dd-menu';
    menu.addEventListener('click', (e) => e.stopPropagation());

    const head = document.createElement('div');
    head.className = 'scv-page-dd-head';
    const quickWrap = document.createElement('div');
    quickWrap.className = 'scv-page-dd-quick';

    const btnAll = document.createElement('button');
    btnAll.type = 'button';
    btnAll.className = 'scv-page-dd-quick-btn';
    btnAll.textContent = `Chọn tất cả (${pages.length})`;
    btnAll.addEventListener('click', () => onChange(pages.map((_, i) => i)));

    const btnOnlyActive = document.createElement('button');
    btnOnlyActive.type = 'button';
    btnOnlyActive.className = 'scv-page-dd-quick-btn';
    btnOnlyActive.textContent = `Chỉ Trang ${activePageIdx + 1}`;
    btnOnlyActive.addEventListener('click', () => onChange([activePageIdx]));

    const btnDone = document.createElement('button');
    btnDone.type = 'button';
    btnDone.className = 'scv-page-dd-done-btn';
    btnDone.textContent = 'Xong';
    btnDone.addEventListener('click', () => dd.classList.remove('open'));

    quickWrap.appendChild(btnAll);
    quickWrap.appendChild(btnOnlyActive);
    head.appendChild(quickWrap);
    head.appendChild(btnDone);
    menu.appendChild(head);

    const list = document.createElement('div');
    list.className = 'scv-page-dd-list';

    pages.forEach((pg, idx) => {
      const item = document.createElement('label');
      item.className = 'scv-page-dd-item';
      const fullLabel = extractPageShortLabel(pg, idx, 48);
      item.title = fullLabel;

      const cb = document.createElement('input');
      cb.type = 'checkbox';
      cb.checked = selectedSet.has(idx);
      cb.addEventListener('change', () => {
        const nextSet = new Set(selected);
        if (cb.checked) {
          nextSet.add(idx);
        } else {
          if (nextSet.size <= 1) {
            cb.checked = true;
            return;
          }
          nextSet.delete(idx);
        }
        onChange([...nextSet].sort((a, b) => a - b));
      });

      const txtSpan = document.createElement('span');
      txtSpan.className = 'scv-page-dd-item-text';
      txtSpan.textContent = fullLabel;

      item.appendChild(cb);
      item.appendChild(txtSpan);

      if (idx === activePageIdx) {
        const tag = document.createElement('span');
        tag.className = 'scv-page-dd-active-tag';
        tag.textContent = 'Đang xem';
        item.appendChild(tag);
      }

      list.appendChild(item);
    });

    menu.appendChild(list);
    dd.appendChild(trigger);
    dd.appendChild(menu);
    bar.appendChild(dd);
  }

  function bindAiTranslationControls() {
    const btnOpenTranslate = document.getElementById('btnTranslateCV');
    const modal = document.getElementById('modalTranslateStudio');
    const btnClose = document.getElementById('btnCloseTranslateModal');
    const btnCancel = document.getElementById('btnCancelTranslate');
    const btnExecute = document.getElementById('btnExecuteTranslate');
    const spinner = document.getElementById('translateLoadingState');

    const renderTranslatePageScope = () => {
      renderAiPageScopeBar('translatePageScopeBar', translatePageIndices, (nextIndices) => {
        translatePageIndices = nextIndices;
        renderTranslatePageScope();
      }, { label: 'Trang dịch:' });
    };

    if (btnOpenTranslate && modal) {
      btnOpenTranslate.addEventListener('click', () => {
        translatePageIndices = [getActivePageIndex()];
        renderTranslatePageScope();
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
          const totalPages = (appState.documentData?.pages || []).length;
          const cleanIndices = normalizePageIndices(translatePageIndices);
          const pageIndices = (totalPages > 1 && cleanIndices.length < totalPages) ? cleanIndices : null;

          const res = await fetch(`/api/canvas-studio/translate/${targetDocId}`, {
            method: 'POST',
            headers: {
              'Content-Type': 'application/json',
              'RequestVerificationToken': csrfToken
            },
            body: JSON.stringify({
              targetLanguage: targetLang,
              clientVersion: appState.currentVersion || 0,
              pageIndices: pageIndices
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
            const lCode = ({ vi: 'VI', en: 'EN', ja: 'JP', ko: 'KR', zh: 'CN' })[String(targetLang).toLowerCase()] || 'EN';
            langBadge.textContent = `Dịch · ${lCode}`;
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
  // 2.3.1. AI VIẾT LẠI THÔNG MINH (NHẬN DIỆN LOẠI MỤC + NGỮ CẢNH CV + PHONG CÁCH + ĐỊNH DẠNG DANH SÁCH)
  // ========================================================
  let activeRewriteTargetElement = null;
  let activeRewritePageId = null;
  let activeRewriteStyle = 'star';

  // Tự động nhận diện loại mục (Summary / Experience / Project / Skills / Education) từ binding và tiêu đề mục phía trên
  function detectSectionTypeForElement(el, pageId) {
    const bTarget = String(el?.binding?.target || '').toLowerCase();
    if (bTarget.includes('summary') || bTarget.includes('objective') || bTarget.includes('about')) return 'summary';
    if (bTarget.includes('skill')) return 'skills';
    if (bTarget.includes('education') || bTarget.includes('cert')) return 'education';
    if (bTarget.includes('project')) return 'project';
    if (bTarget.includes('exp') || bTarget.includes('work')) return 'experience';

    const page = (appState.documentData?.pages || []).find(p => p.id === pageId);
    if (page && Array.isArray(page.elements)) {
      const elY = Number(el.y || 0);
      const elX = Number(el.x || 0);
      const headingsAbove = page.elements
        .filter(other => {
          if (!other || other.id === el.id || other.type !== 'text' || other.isHidden) return false;
          const oy = Number(other.y || 0);
          const ox = Number(other.x || 0);
          if (oy >= elY || (elY - oy) > 320) return false;
          if (Math.abs(ox - elX) > 260) return false;
          const t = String(other.text || '').trim();
          if (t.length < 3 || t.length > 55) return false;
          const fw = Number(other.fontWeight || 400);
          return fw >= 600 || other.fontWeight === 'bold' || t === t.toUpperCase();
        })
        .sort((a, b) => Number(b.y || 0) - Number(a.y || 0));

      for (const h of headingsAbove) {
        const txt = String(h.text || '').toLowerCase();
        if (/mục tiêu|giới thiệu|tóm tắt|summary|objective|profile|about/.test(txt)) return 'summary';
        if (/kỹ năng|skills|tech stack|công nghệ/.test(txt)) return 'skills';
        if (/học vấn|chứng chỉ|giải thưởng|education|certification|award/.test(txt)) return 'education';
        if (/dự án|project/.test(txt)) return 'project';
        if (/kinh nghiệm|hoạt động|experience|work|employment/.test(txt)) return 'experience';
      }
    }
    return 'general';
  }

  // Trích xuất danh sách từ khóa công nghệ rất gọn từ mục Kỹ năng (không gửi toàn văn CV gây lạc mục)
  function collectCompactSkillsHint() {
    const tokens = [];
    const sections = Array.isArray(appState.sectionsData) ? appState.sectionsData : [];
    sections.forEach(s => {
      const k = `${s?.id || ''} ${s?.type || ''} ${s?.title || ''}`.toLowerCase();
      if (!k.includes('skill') && !k.includes('kỹ năng')) return;
      (s.items || []).forEach(it => {
        const val = (it?.name || it?.title || it?.desc || '').trim();
        if (val && val.length <= 80) tokens.push(val);
      });
    });
    const joined = [...new Set(tokens)].join(', ').replace(/\s+/g, ' ').trim();
    return joined ? joined.slice(0, 180) : null;
  }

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
        if (txt.length < 12 || txt.length > 750) return;
        const sec = detectSectionTypeForElement(el, pg.id);
        const priority = (sec === 'experience' || sec === 'project' || sec === 'summary') ? 1 : 2;
        candidates.push({ el, pageId: pg.id, pageNum: pgIdx + 1, text: txt, sectionType: sec, priority });
      });
    });
    candidates.sort((a, b) => a.priority - b.priority);
    return candidates;
  }

  function syncRewriteTargetPreview(el, pageId) {
    const originalTextContainer = document.getElementById('rewriteOriginalText');
    const suggestedTextContainer = document.getElementById('rewriteSuggestedText');
    const secSelect = document.getElementById('rewriteSectionTypeSelect');
    const btnAccept = document.getElementById('btnAcceptRewrite');
    const providerTag = document.getElementById('rewriteProviderTag');

    activeRewriteTargetElement = el;
    activeRewritePageId = pageId || appState.selectedPageId || appState.activePageId;

    const currentText = (el?.text || '').trim();
    if (originalTextContainer) originalTextContainer.textContent = currentText;
    if (suggestedTextContainer) suggestedTextContainer.textContent = '';
    if (btnAccept) btnAccept.disabled = true;
    if (providerTag) providerTag.style.display = 'none';

    const detected = detectSectionTypeForElement(el, activeRewritePageId);
    if (secSelect) secSelect.value = detected;
  }

  async function requestAiRewriteForElement(el, pageId) {
    const originalTextContainer = document.getElementById('rewriteOriginalText');
    const suggestedTextContainer = document.getElementById('rewriteSuggestedText');
    const spinner = document.getElementById('rewriteSpinner');
    const btnAccept = document.getElementById('btnAcceptRewrite');
    const btnRetry = document.getElementById('btnRetryRewrite');
    const secSelect = document.getElementById('rewriteSectionTypeSelect');
    const customInput = document.getElementById('rewriteCustomInstructionInput');
    const providerTag = document.getElementById('rewriteProviderTag');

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
    const sectionType = secSelect ? secSelect.value : detectSectionTypeForElement(el, activeRewritePageId);
    const customInstruction = (customInput?.value || '').trim();
    const shouldSendSkillHint = (sectionType === 'summary' || sectionType === 'project' || sectionType === 'experience') && currentText.length >= 35;
    const cvContext = shouldSendSkillHint ? collectCompactSkillsHint() : null;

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
        body: JSON.stringify({
          bulletText: currentText.slice(0, 800),
          jobTitle: jobTitle,
          sectionType: sectionType,
          style: activeRewriteStyle,
          customInstruction: customInstruction || null,
          cvContext: cvContext
        })
      });

      if (!res.ok) {
        const errData = await res.json().catch(() => ({}));
        throw new Error(errData.message || 'Lỗi khi gọi AI viết lại bullet point.');
      }

      const data = await res.json();
      if (suggestedTextContainer) {
        suggestedTextContainer.textContent = data.suggestedText || '';
        syncRewriteListButtons(data.suggestedText || '');
      }
      if (providerTag && data.provider) {
        providerTag.textContent = data.provider;
        providerTag.style.display = 'inline-block';
      }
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
    const customInput = document.getElementById('rewriteCustomInstructionInput');
    const spinner = document.getElementById('rewriteSpinner');
    const btnAccept = document.getElementById('btnAcceptRewrite');
    if (!modal) return;
    if (customInput) customInput.value = '';

    const el = explicitEl || getSelectedElement();
    if (el && el.type === 'text' && !el.isLocked && !el.isPlaceholder && (el.text || '').trim().length >= 5) {
      const targetPid = explicitPageId || appState.selectedPageId || appState.activePageId;
      if (pickerWrap) pickerWrap.style.display = 'none';
      syncRewriteTargetPreview(el, targetPid);
      modal.style.display = 'flex';
      requestAiRewriteForElement(el, targetPid);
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

      const secBadgeMap = { summary: 'Mục tiêu', experience: 'Kinh nghiệm', project: 'Dự án', skills: 'Kỹ năng', education: 'Học vấn', general: 'Nội dung' };
      candidates.forEach((c, idx) => {
        const opt = document.createElement('option');
        opt.value = `${c.pageId}::${c.el.id}`;
        const preview = c.text.replace(/\s+/g, ' ').slice(0, 68) + (c.text.length > 68 ? '…' : '');
        opt.textContent = `[Trang ${c.pageNum} · ${secBadgeMap[c.sectionType] || 'Nội dung'}] ${preview}`;
        if (idx === 0) opt.selected = true;
        pickerSelect.appendChild(opt);
      });

      pickerWrap.style.display = 'block';
      syncRewriteTargetPreview(candidates[0].el, candidates[0].pageId);
      modal.style.display = 'flex';
      requestAiRewriteForElement(candidates[0].el, candidates[0].pageId);
    }
  }

  const REWRITE_STRIP_LIST_RE = /^(?:\d+[\.\)]\s+|[•\-\–\—\*\+]\s+)/;

  // Đọc văn bản giữ nguyên toàn bộ xuống dòng từ ô contenteditable (tránh .textContent nuốt mất Enter/<div>)
  function getRewriteEditorPlainText(el) {
    if (!el) return '';
    return String(el.innerText || el.textContent || '')
      .replace(/\r\n/g, '\n')
      .replace(/\u00A0/g, ' ')
      .replace(/\n{3,}/g, '\n\n')
      .trim();
  }

  function detectRewriteListStyle(text) {
    const nonEmpty = String(text || '').split('\n').map(l => l.trim()).filter(Boolean);
    if (nonEmpty.length === 0) return 'none';
    if (nonEmpty.every(l => /^\d+[\.\)]\s+/.test(l))) return 'ordered';
    if (nonEmpty.every(l => /^•\s+/.test(l))) return 'bullet';
    if (nonEmpty.every(l => /^[\–\-\—]\s+/.test(l))) return 'dash';
    return 'none';
  }

  function syncRewriteListButtons(text) {
    const activeKind = detectRewriteListStyle(text);
    document.querySelectorAll('#rewriteListFormatGroup .scv-rewrite-list-btn').forEach(btn => {
      const k = btn.getAttribute('data-list-style') || 'none';
      btn.classList.toggle('active', k === activeKind);
    });
  }

  function applyRewriteListFormat(requestedKind) {
    const editor = document.getElementById('rewriteSuggestedText');
    if (!editor) return;
    const raw = getRewriteEditorPlainText(editor);
    if (!raw) return;

    const currentStyle = detectRewriteListStyle(raw);
    const targetStyle = (requestedKind !== 'none' && currentStyle === requestedKind) ? 'none' : requestedKind;

    const normalizedRaw = raw.includes('\n') ? raw : raw.replace(/(?<=\S)\s+•\s*/g, '\n• ');
    const lines = normalizedRaw.split('\n');
    let counter = 1;
    const formatted = lines.map(line => {
      const t = line.trim();
      if (!t) return '';
      const stripped = t.replace(REWRITE_STRIP_LIST_RE, '').trim();
      if (targetStyle === 'none') return stripped;
      if (targetStyle === 'ordered') return `${counter++}. ${stripped}`;
      if (targetStyle === 'dash') return `– ${stripped}`;
      return `• ${stripped}`;
    }).filter((v, idx, arr) => v !== '' || (idx > 0 && arr[idx - 1] !== '')).join('\n');

    editor.textContent = formatted;
    syncRewriteListButtons(formatted);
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

    document.querySelectorAll('.rewrite-style-chip').forEach(chip => {
      chip.addEventListener('click', () => {
        activeRewriteStyle = chip.getAttribute('data-style') || 'star';
        document.querySelectorAll('.rewrite-style-chip').forEach(c => {
          c.classList.toggle('active', c === chip);
        });
      });
    });

    document.querySelectorAll('#rewriteListFormatGroup .scv-rewrite-list-btn').forEach(btn => {
      btn.addEventListener('click', () => {
        applyRewriteListFormat(btn.getAttribute('data-list-style') || 'bullet');
      });
    });

    if (suggestedTextContainer) {
      suggestedTextContainer.addEventListener('input', () => {
        syncRewriteListButtons(getRewriteEditorPlainText(suggestedTextContainer));
      });
    }

    if (pickerSelect) {
      pickerSelect.addEventListener('change', () => {
        const [pId, elId] = (pickerSelect.value || '').split('::');
        const page = appState.documentData?.pages?.find(p => p.id === pId);
        const found = page?.elements?.find(e => e.id === elId);
        if (found) {
          syncRewriteTargetPreview(found, pId);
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
        const newText = getRewriteEditorPlainText(suggestedTextContainer);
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
    const tipsCountBadge = document.getElementById('sbCompletionTipsCount');
    const tipsToggleBtn = document.getElementById('btnToggleCompletionTips');
    const scanBtn = document.getElementById('btnAiScanToolbar');

    if (tipsToggleBtn && !tipsToggleBtn.dataset.boundToggle) {
      tipsToggleBtn.dataset.boundToggle = '1';
      tipsToggleBtn.addEventListener('click', () => {
        const listEl = document.getElementById('sbCompletionTipsList');
        const expanded = tipsToggleBtn.getAttribute('aria-expanded') === 'true';
        const nextExpanded = !expanded;
        tipsToggleBtn.setAttribute('aria-expanded', nextExpanded ? 'true' : 'false');
        if (listEl) listEl.style.display = nextExpanded ? 'flex' : 'none';
      });
    }

    if (tipsCountBadge) {
      const needFixCount = tips.filter(t => t.status !== 'done').length;
      tipsCountBadge.textContent = needFixCount > 0 ? `${needFixCount} gợi ý` : 'Đạt chuẩn';
      tipsCountBadge.classList.toggle('is-ok', needFixCount === 0);
    }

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

  // ========================================================
  // 2.4. TẠO NHANH COVER LETTER AI 5 NGÔN NGỮ & XUẤT PDF A4
  // ========================================================
  let clPageIndices = [0];
  let clMode = 'system';
  let clJobsCache = null;
  let clSelectedJob = null;
  let clElapsedTimer = null;
  let clLastLanguage = 'vi';
  let clLastJobTitle = '';
  let clLastCompanyName = '';
  let clLastCandidateName = '';

  function getCsrfTokenSafe() {
    return document.querySelector('meta[name="csrf-token"]')?.getAttribute('content') ||
           document.querySelector('input[name="__RequestVerificationToken"]')?.value || '';
  }

  function startClTimer(el, baseText) {
    stopClTimer();
    let sec = 0;
    if (el) el.textContent = baseText;
    clElapsedTimer = setInterval(() => {
      sec += 1;
      if (el) el.textContent = `${baseText} (${sec}s)`;
    }, 1000);
  }

  function stopClTimer() {
    if (clElapsedTimer) {
      clearInterval(clElapsedTimer);
      clElapsedTimer = null;
    }
  }

  // Đọc văn bản sống trên Canvas đúng theo phạm vi trang được chọn
  function collectCoverLetterLiveText(pageIndices = null) {
    const parts = [];
    const pages = appState.documentData?.pages || [];
    const hasFilter = Array.isArray(pageIndices) && pageIndices.length > 0 && pages.length > 0;
    const cleanIdx = hasFilter ? normalizePageIndices(pageIndices) : null;
    const targetPages = cleanIdx
      ? cleanIdx.map(i => pages[i]).filter(Boolean)
      : pages;

    // Chỉ bổ sung generalData khi không lọc trang hoặc phạm vi chọn có chứa Trang 1
    if (!cleanIdx || pages.length <= 1 || cleanIdx.includes(0)) {
      const g = appState.generalData || {};
      [g.jobTitle, g.summary].forEach(v => {
        if (typeof v === 'string' && v.trim()) parts.push(v.trim());
      });
    }

    targetPages.forEach(pg => {
      if (!pg) return;
      (pg.elements || []).forEach(el => {
        if (el.type === 'text' && !el.isHidden && !el.isPlaceholder) {
          const txt = String(el.text || '')
            .replace(/&amp;/g, '&')
            .replace(/&lt;/g, '<')
            .replace(/&gt;/g, '>')
            .replace(/&quot;/g, '"')
            .replace(/&#39;/g, "'")
            .trim();
          if (txt.length >= 2) parts.push(txt);
        }
      });
    });

    return [...new Set(parts)].join('\n');
  }

  function syncCoverLetterFullEditorLink() {
    const linkEl = document.getElementById('linkCoverLetterFullEditor');
    if (!linkEl) return;
    const resumeId = appState.documentId || appState.resumeId || 0;
    let url = `/CoverLetter?resumeId=${encodeURIComponent(resumeId)}`;
    if (clMode === 'system' && clSelectedJob && clSelectedJob.jobId) {
      url += `&jobId=${encodeURIComponent(clSelectedJob.jobId)}`;
    }
    linkEl.href = url;
  }

  function updateCoverLetterWordCount() {
    const textarea = document.getElementById('clOutputTextarea');
    const badge = document.getElementById('clWordCountBadge');
    const btnCopy = document.getElementById('btnCopyCoverLetter');
    const btnPdf = document.getElementById('btnExportCoverLetterPdf');
    const text = (textarea?.value || '').trim();
    const hasText = text.length > 0;

    if (badge) {
      if (!hasText) {
        badge.textContent = '0 ký tự';
      } else {
        const lang = document.querySelector('input[name="radioClLang"]:checked')?.value || clLastLanguage || 'vi';
        if (lang === 'ja' || lang === 'zh') {
          badge.textContent = `${text.length} ký tự`;
        } else {
          const words = text.split(/\s+/).filter(Boolean).length;
          badge.textContent = `${words} từ · ${text.length} ký tự`;
        }
      }
    }

    if (btnCopy) btnCopy.disabled = !hasText;
    if (btnPdf) btnPdf.disabled = !hasText;
  }

  function renderClSelectedJobBanner() {
    const pickerWrap = document.getElementById('clJobPickerWrap');
    const banner = document.getElementById('clSelectedJobBanner');
    const titleEl = document.getElementById('clSelectedJobTitle');
    const compEl = document.getElementById('clSelectedJobCompany');
    const linkEl = document.getElementById('clSelectedJobSourceLink');

    if (clSelectedJob) {
      if (pickerWrap) pickerWrap.style.display = 'none';
      if (banner) banner.style.setProperty('display', 'flex', 'important');
      if (titleEl) titleEl.textContent = clSelectedJob.jobTitle || 'Vị trí tuyển dụng';
      if (compEl) compEl.textContent = clSelectedJob.companyName || 'Doanh nghiệp';
      if (linkEl) {
        const detailUrl = clSelectedJob.detailUrl || `/Home/Details/${encodeURIComponent(clSelectedJob.jobId || '')}`;
        linkEl.href = detailUrl;
        linkEl.style.display = clSelectedJob.jobId ? 'inline-flex' : 'none';
      }
    } else {
      if (pickerWrap) pickerWrap.style.display = 'block';
      if (banner) banner.style.setProperty('display', 'none', 'important');
    }

    syncCoverLetterFullEditorLink();
  }

  function renderClJobPickerList(filterText = '') {
    const listEl = document.getElementById('clJobPickerList');
    if (!listEl) return;

    if (!Array.isArray(clJobsCache)) {
      listEl.innerHTML = '<div class="p-3 text-center text-muted small">Đang tải danh sách việc làm đang tuyển...</div>';
      return;
    }

    const q = filterText.trim().toLowerCase();
    const filtered = q
      ? clJobsCache.filter(j =>
          (j.jobTitle || '').toLowerCase().includes(q) ||
          (j.companyName || '').toLowerCase().includes(q) ||
          (j.workLocation || '').toLowerCase().includes(q))
      : clJobsCache;

    if (filtered.length === 0) {
      listEl.innerHTML = '<div class="p-3 text-center text-muted small">Không tìm thấy vị trí phù hợp. Bạn có thể chuyển sang tab "Dán JD tự do".</div>';
      return;
    }

    listEl.innerHTML = '';
    filtered.forEach(j => {
      const row = document.createElement('div');
      const isSelected = clSelectedJob && Number(clSelectedJob.jobId) === Number(j.jobId);
      row.className = `ats-job-row${isSelected ? ' selected' : ''}`;
      row.innerHTML = `
        <div style="min-width: 0; flex: 1;">
          <div class="ats-job-row-title text-truncate">${escapeHtmlSafe(j.jobTitle)}</div>
          <div class="ats-job-row-sub text-truncate">${escapeHtmlSafe(j.companyName)} · ${escapeHtmlSafe(j.workLocation || 'Việt Nam')}</div>
        </div>
        <span class="ats-job-row-tag">${isSelected ? 'Đã chọn' : 'Chọn'}</span>
      `;
      row.addEventListener('click', () => {
        clSelectedJob = j;
        renderClSelectedJobBanner();
      });
      listEl.appendChild(row);
    });
  }

  async function ensureClJobsLoaded() {
    if (Array.isArray(clJobsCache)) {
      renderClJobPickerList(document.getElementById('clJobSearchInput')?.value || '');
      return;
    }

    try {
      const res = await fetch('/api/canvas-studio/ai/jobs?limit=220');
      const data = await res.json().catch(() => ({}));
      if (res.ok && data.success && Array.isArray(data.jobs)) {
        clJobsCache = data.jobs;
        renderClJobPickerList(document.getElementById('clJobSearchInput')?.value || '');
      } else {
        throw new Error(data.message || 'Không thể tải danh sách việc làm.');
      }
    } catch (err) {
      const listEl = document.getElementById('clJobPickerList');
      if (listEl) {
        listEl.innerHTML = `<div class="p-3 text-center text-danger small">${escapeHtmlSafe(err.message)}</div>`;
      }
    }
  }

  function switchClMode(mode) {
    clMode = mode === 'custom' ? 'custom' : 'system';
    document.querySelectorAll('#modalCoverLetterStudio .ats-mode-tab[data-cl-mode]').forEach(tab => {
      tab.classList.toggle('active', tab.getAttribute('data-cl-mode') === clMode);
    });
    const paneSys = document.getElementById('clPaneSystem');
    const paneCustom = document.getElementById('clPaneCustom');
    if (paneSys) paneSys.style.display = clMode === 'system' ? 'block' : 'none';
    if (paneCustom) paneCustom.style.display = clMode === 'custom' ? 'block' : 'none';
    syncCoverLetterFullEditorLink();
  }

  function renderClPageScope() {
    renderAiPageScopeBar('clPageScopeBar', clPageIndices, (nextIndices) => {
      clPageIndices = nextIndices;
      renderClPageScope();
    }, { label: 'Phạm vi CV:' });
  }

  // Hook công khai cho studio-ai-match.js mở thẳng Modal Cover Letter gắn sẵn JD
  function openCoverLetterModalForJob(job = null, pageIndices = null) {
    const modal = document.getElementById('modalCoverLetterStudio');
    if (!modal) return;

    const errBox = document.getElementById('clErrorBox');
    if (errBox) errBox.style.display = 'none';

    clPageIndices = Array.isArray(pageIndices) && pageIndices.length > 0
      ? normalizePageIndices(pageIndices)
      : [getActivePageIndex()];
    renderClPageScope();

    if (job && job.jobId) {
      clSelectedJob = job;
      switchClMode('system');
      renderClSelectedJobBanner();
    } else {
      renderClSelectedJobBanner();
      syncCoverLetterFullEditorLink();
    }

    updateCoverLetterWordCount();
    modal.style.display = 'flex';
    ensureClJobsLoaded();
  }

  function bindCoverLetterControls() {
    const btnOpen = document.getElementById('btnSbAiCoverLetter');
    const modal = document.getElementById('modalCoverLetterStudio');
    const btnClose = document.getElementById('btnCloseCoverLetterModal');
    const btnCancel = document.getElementById('btnCancelCoverLetter');
    const btnChangeJob = document.getElementById('btnClChangeJob');
    const searchInput = document.getElementById('clJobSearchInput');
    const btnGenerate = document.getElementById('btnGenerateCoverLetter');
    const btnCopy = document.getElementById('btnCopyCoverLetter');
    const btnExportPdf = document.getElementById('btnExportCoverLetterPdf');
    const loadingBox = document.getElementById('clLoadingBox');
    const loadingText = document.getElementById('clLoadingText');
    const errBox = document.getElementById('clErrorBox');
    const resultSection = document.getElementById('clResultSection');
    const outputTextarea = document.getElementById('clOutputTextarea');
    const providerBadge = document.getElementById('clProviderBadge');

    if (!modal) return;

    function closeClModal() {
      stopClTimer();
      modal.style.display = 'none';
      if (loadingBox) loadingBox.style.display = 'none';
      if (btnGenerate) btnGenerate.disabled = false;
    }

    if (btnOpen) {
      btnOpen.addEventListener('click', () => openCoverLetterModalForJob(clSelectedJob, null));
    }
    if (btnClose) btnClose.addEventListener('click', closeClModal);
    if (btnCancel) btnCancel.addEventListener('click', closeClModal);
    modal.addEventListener('click', (e) => {
      if (e.target === modal) closeClModal();
    });

    document.querySelectorAll('#modalCoverLetterStudio .ats-mode-tab[data-cl-mode]').forEach(tab => {
      tab.addEventListener('click', () => switchClMode(tab.getAttribute('data-cl-mode')));
    });

    if (btnChangeJob) {
      btnChangeJob.addEventListener('click', () => {
        clSelectedJob = null;
        renderClSelectedJobBanner();
        renderClJobPickerList(searchInput?.value || '');
      });
    }

    if (searchInput) {
      searchInput.addEventListener('input', () => renderClJobPickerList(searchInput.value));
    }

    document.querySelectorAll('input[name="radioClLang"]').forEach(radio => {
      radio.addEventListener('change', updateCoverLetterWordCount);
    });

    if (outputTextarea) {
      outputTextarea.addEventListener('input', updateCoverLetterWordCount);
    }

    // Tạo thư xin việc bằng AI
    if (btnGenerate) {
      btnGenerate.addEventListener('click', async () => {
        if (errBox) errBox.style.display = 'none';

        const lang = document.querySelector('input[name="radioClLang"]:checked')?.value || 'vi';
        const tone = document.getElementById('clToneSelect')?.value || 'professional';
        const customTitle = (document.getElementById('clCustomTitleInput')?.value || '').trim();
        const customCompany = (document.getElementById('clCustomCompanyInput')?.value || '').trim();
        const customJd = (document.getElementById('clCustomJdInput')?.value || '').trim();

        if (clMode === 'system' && !(clSelectedJob && clSelectedJob.jobId)) {
          if (errBox) {
            errBox.textContent = 'Vui lòng chọn 1 tin tuyển dụng trong danh sách hoặc chuyển sang tab "Dán JD tự do".';
            errBox.style.display = 'block';
          }
          return;
        }
        if (clMode === 'custom' && customJd.length < 15) {
          if (errBox) {
            errBox.textContent = 'Vui lòng dán nội dung mô tả công việc (JD) tối thiểu 15 ký tự.';
            errBox.style.display = 'block';
          }
          return;
        }

        const totalPages = (appState.documentData?.pages || []).length;
        const cleanIndices = normalizePageIndices(clPageIndices);
        const livePlainText = collectCoverLetterLiveText(cleanIndices);
        const g = appState.generalData || {};
        const targetDocId = appState.documentId || appState.resumeId;

        if (loadingBox) loadingBox.style.display = 'block';
        startClTimer(loadingText, 'Đang sinh thư xin việc bằng AI...');
        btnGenerate.disabled = true;

        try {
          const res = await fetch(`/api/canvas-studio/ai/cover-letter/${targetDocId}`, {
            method: 'POST',
            headers: {
              'Content-Type': 'application/json',
              'RequestVerificationToken': getCsrfTokenSafe()
            },
            body: JSON.stringify({
              jobId: clMode === 'system' ? Number(clSelectedJob.jobId) : null,
              customJdTitle: clMode === 'custom' ? (customTitle || null) : null,
              companyName: clMode === 'custom' ? (customCompany || null) : null,
              customJdText: clMode === 'custom' ? customJd : null,
              language: lang,
              tone: tone,
              pageIndices: (totalPages > 1 && cleanIndices.length < totalPages) ? cleanIndices : null,
              livePlainText: livePlainText || null,
              candidateName: (g.fullName || '').trim() || null
            })
          });

          const data = await res.json().catch(() => ({}));
          if (!res.ok || !data.success) {
            throw new Error(data.message || 'Không thể sinh thư xin việc bằng AI. Vui lòng thử lại.');
          }

          clLastLanguage = data.language || lang;
          clLastJobTitle = data.jobTitle || (clMode === 'system' ? (clSelectedJob?.jobTitle || '') : customTitle);
          clLastCompanyName = data.companyName || (clMode === 'system' ? (clSelectedJob?.companyName || '') : customCompany);
          clLastCandidateName = data.candidateName || (g.fullName || '').trim();

          if (outputTextarea) outputTextarea.value = data.content || data.coverLetter || '';
          if (resultSection) resultSection.style.display = 'block';
          if (providerBadge) {
            if (data.provider) {
              providerBadge.textContent = data.provider;
              providerBadge.style.display = 'inline-flex';
            } else {
              providerBadge.style.display = 'none';
            }
          }

          const genBtnSpan = btnGenerate.querySelector('span');
          if (genBtnSpan) genBtnSpan.textContent = 'Tạo lại thư';

          updateCoverLetterWordCount();
          resultSection?.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
        } catch (err) {
          if (errBox) {
            errBox.textContent = err.message || 'Đã xảy ra lỗi khi tạo thư xin việc.';
            errBox.style.display = 'block';
          }
        } finally {
          stopClTimer();
          if (loadingBox) loadingBox.style.display = 'none';
          btnGenerate.disabled = false;
        }
      });
    }

    // Sao chép nội dung thư hiện tại (kể cả phần đã sửa tay)
    if (btnCopy) {
      btnCopy.addEventListener('click', async () => {
        const text = (outputTextarea?.value || '').trim();
        if (!text) return;

        let copied = false;
        try {
          if (navigator.clipboard && navigator.clipboard.writeText) {
            await navigator.clipboard.writeText(text);
            copied = true;
          }
        } catch {
          copied = false;
        }

        if (!copied && outputTextarea) {
          outputTextarea.select();
          try {
            copied = document.execCommand('copy');
          } catch {
            copied = false;
          }
        }

        if (copied) {
          const span = btnCopy.querySelector('span');
          const oldText = span ? span.textContent : 'Sao chép';
          if (span) span.textContent = 'Đã sao chép';
          btnCopy.classList.add('btn-success', 'text-white');
          btnCopy.classList.remove('btn-outline-secondary');
          setTimeout(() => {
            if (span) span.textContent = oldText;
            btnCopy.classList.remove('btn-success', 'text-white');
            btnCopy.classList.add('btn-outline-secondary');
          }, 1800);
        }
      });
    }

    // Xuất PDF A4 qua Playwright Chromium (hỗ trợ font VI/EN/JP/KR/CN)
    if (btnExportPdf) {
      btnExportPdf.addEventListener('click', async () => {
        const content = (outputTextarea?.value || '').trim();
        if (!content) return;
        if (errBox) errBox.style.display = 'none';

        const activeLang = document.querySelector('input[name="radioClLang"]:checked')?.value || clLastLanguage || 'vi';
        const g = appState.generalData || {};
        const jobTitle = clMode === 'system'
          ? (clSelectedJob?.jobTitle || clLastJobTitle || '')
          : ((document.getElementById('clCustomTitleInput')?.value || '').trim() || clLastJobTitle || '');
        const companyName = clMode === 'system'
          ? (clSelectedJob?.companyName || clLastCompanyName || '')
          : ((document.getElementById('clCustomCompanyInput')?.value || '').trim() || clLastCompanyName || '');

        const span = btnExportPdf.querySelector('span');
        const oldLabel = span ? span.textContent : 'Xuất PDF A4';
        if (span) span.textContent = 'Đang xuất PDF...';
        btnExportPdf.disabled = true;

        try {
          const res = await fetch('/api/canvas-studio/ai/cover-letter/export-pdf', {
            method: 'POST',
            headers: {
              'Content-Type': 'application/json',
              'RequestVerificationToken': getCsrfTokenSafe()
            },
            body: JSON.stringify({
              content: content,
              language: activeLang,
              candidateName: (g.fullName || clLastCandidateName || '').trim() || null,
              candidateTitle: (g.jobTitle || '').trim() || null,
              candidateEmail: (g.email || '').trim() || null,
              candidatePhone: (g.phone || '').trim() || null,
              candidateAddress: (g.address || '').trim() || null,
              jobTitle: jobTitle || null,
              companyName: companyName || null
            })
          });

          const contentType = res.headers.get('content-type') || '';
          if (!res.ok || !contentType.includes('application/pdf')) {
            const errData = await res.json().catch(() => ({}));
            throw new Error(errData.message || 'Không thể xuất file PDF A4. Vui lòng thử lại.');
          }

          const blob = await res.blob();
          let fileName = `CoverLetter_${activeLang.toUpperCase()}.pdf`;
          const disposition = res.headers.get('content-disposition') || '';
          const matchUtf8 = disposition.match(/filename\*=UTF-8''([^;]+)/i);
          const matchPlain = disposition.match(/filename="?([^";]+)"?/i);
          if (matchUtf8 && matchUtf8[1]) {
            fileName = decodeURIComponent(matchUtf8[1]);
          } else if (matchPlain && matchPlain[1]) {
            fileName = matchPlain[1];
          }

          const objectUrl = URL.createObjectURL(blob);
          const anchor = document.createElement('a');
          anchor.href = objectUrl;
          anchor.download = fileName;
          document.body.appendChild(anchor);
          anchor.click();
          anchor.remove();
          setTimeout(() => URL.revokeObjectURL(objectUrl), 1000);
        } catch (err) {
          if (errBox) {
            errBox.textContent = err.message || 'Lỗi khi xuất PDF thư xin việc.';
            errBox.style.display = 'block';
          }
        } finally {
          if (span) span.textContent = oldLabel;
          updateCoverLetterWordCount();
        }
      });
    }

    // Nút Mở rộng / Thu gọn dùng chung cho các hộp thoại AI nhiều dữ liệu trong Canvas Studio
    if (!document.body.dataset.scvAiExpandBound) {
      document.body.dataset.scvAiExpandBound = '1';
      document.addEventListener('click', (e) => {
        const btn = e.target.closest('.js-toggle-modal-expand');
        if (!btn) return;
        const dialog = btn.closest('.scv-resizable-ai-modal');
        if (!dialog) return;
        const nextExpanded = !dialog.classList.contains('is-modal-expanded');
        dialog.classList.toggle('is-modal-expanded', nextExpanded);
        btn.innerHTML = nextExpanded
          ? '<i class="fa-solid fa-compress"></i><span>Thu gọn</span>'
          : '<i class="fa-solid fa-expand"></i><span>Mở rộng</span>';
      });
    }
  }

  Object.assign(Studio, {
    getActivePageIndex,
    normalizePageIndices,
    renderAiPageScopeBar,
    bindAiTranslationControls,
    bindAiBulletRewriteControls,
    bindCoverLetterControls,
    openCoverLetterModalForJob,
    openAiRewriteModal,
    evaluateCvCompleteness,
    scheduleCompletenessRefresh,
    runAiScanAction
  });
})(window.CanvasStudio = window.CanvasStudio || {});
