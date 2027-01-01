/**
 * SmartCV Canvas Studio - Module: studio-ai-match.js
 * Gói B (SMARTCV-73 & SMARTCV-74):
 * - Chấm điểm ATS & Keyword Gap 2 chế độ (Chấm nhanh ONNX & Chấm chuyên sâu Rubric + Grounding)
 * - So khớp Việc làm AI nội tuyến kèm khung Chấm ATS trong cùng hộp thoại
 */
(function (Studio) {
  'use strict';
  const { appState } = Studio;

  // ========================================================
  // 1. HELPER DÙNG CHUNG (CSRF, ESCAPE, ĐẾM GIÂY, TRÍCH TEXT CV)
  // ========================================================
  function escapeHtmlSafe(str) {
    return String(str || '')
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;')
      .replace(/'/g, '&#39;');
  }

  function getCsrfToken() {
    return document.querySelector('meta[name="csrf-token"]')?.getAttribute('content') ||
           document.querySelector('input[name="__RequestVerificationToken"]')?.value || '';
  }

  function getActivePageIdx() {
    if (typeof Studio.getActivePageIndex === 'function') return Studio.getActivePageIndex();
    const pages = appState.documentData?.pages || [];
    if (pages.length <= 1) return 0;
    const idx = pages.findIndex(p => p.id === appState.activePageId);
    return idx >= 0 ? idx : 0;
  }

  function normalizeIndices(rawIndices) {
    if (typeof Studio.normalizePageIndices === 'function') return Studio.normalizePageIndices(rawIndices);
    const pages = appState.documentData?.pages || [];
    if (pages.length <= 1) return [0];
    const arr = Array.isArray(rawIndices) ? rawIndices : [getActivePageIdx()];
    const clean = [...new Set(arr.map(Number).filter(i => Number.isInteger(i) && i >= 0 && i < pages.length))].sort((a, b) => a - b);
    return clean.length > 0 ? clean : [getActivePageIdx()];
  }

  function formatScopeSummaryLocal(pageIndices) {
    const pages = appState.documentData?.pages || [];
    if (pages.length <= 1) return 'CV hiện tại';
    const clean = normalizeIndices(pageIndices);
    if (clean.length >= pages.length) return `Tất cả (${pages.length} trang)`;
    if (clean.length === 1) return `Trang ${clean[0] + 1}`;
    return `Trang ${clean.map(i => i + 1).join(', ')}`;
  }

  function startElapsedTimer(targetEl, baseText) {
    let sec = 0;
    if (targetEl) targetEl.textContent = baseText;
    return setInterval(() => {
      sec += 1;
      if (targetEl) targetEl.textContent = `${baseText} (${sec}s)`;
    }, 1000);
  }

  function stopTimer(timerRef) {
    if (timerRef) clearInterval(timerRef);
    return null;
  }

  // Đọc văn bản sống trên Canvas đúng theo danh sách trang được chọn (không trộn dữ liệu trang không chọn)
  function collectLivePlainTextFromCanvas(pageIndices = null) {
    const parts = [];
    const pages = appState.documentData?.pages || [];
    const hasFilter = Array.isArray(pageIndices) && pageIndices.length > 0 && pages.length > 0;
    const targetPages = hasFilter
      ? normalizeIndices(pageIndices).map(i => pages[i]).filter(Boolean)
      : pages;

    // Chỉ bổ sung generalData khi không lọc trang hoặc phạm vi chọn có bao gồm Trang 1
    if (!hasFilter || pages.length <= 1 || normalizeIndices(pageIndices).includes(0)) {
      const g = appState.generalData || {};
      [g.fullName, g.jobTitle, g.summary].forEach(v => {
        if (typeof v === 'string' && v.trim()) parts.push(v.trim());
      });
    }

    targetPages.forEach(pg => {
      if (!pg) return;
      (pg.elements || []).forEach(el => {
        if (el.type === 'text' && !el.isHidden && !el.isPlaceholder) {
          const txt = String(el.text || '')
            .replace(/&amp;/g, '&').replace(/&lt;/g, '<').replace(/&gt;/g, '>')
            .trim();
          if (txt.length >= 2) parts.push(txt);
        }
      });
    });
    return [...new Set(parts)].join('\n');
  }

  // Hook linh hoạt chuyển sang Cover Letter: ưu tiên Modal SMARTCV-75 nếu đã merge, fallback mở trang /CoverLetter
  function navigateToCoverLetterForJob(job, pageIndices) {
    const resumeId = appState.documentId || appState.resumeId || 0;
    if (typeof Studio.openCoverLetterModalForJob === 'function') {
      Studio.openCoverLetterModalForJob({
        jobId: job.jobId,
        companyName: job.companyName,
        jobTitle: job.jobTitle,
        detailUrl: job.detailUrl
      }, pageIndices);
      return;
    }
    const url = `/CoverLetter?resumeId=${encodeURIComponent(resumeId)}&jobId=${encodeURIComponent(job.jobId || '')}`;
    window.open(url, '_blank', 'noopener,noreferrer');
  }

  // ========================================================
  // 2. DỰNG HTML KẾT QUẢ CHẤM NHANH & CHẤM CHUYÊN SÂU (DÙNG CHUNG 2 MODAL)
  // ========================================================
  function buildCvIntegrityBannerHtml(integrity) {
    if (!integrity) return '';
    const count = Number(integrity.strippedCount || 0);
    const hasThreat = integrity.status === 'sanitized_threat' || count > 0;
    if (!hasThreat) return '';
    const findings = Array.isArray(integrity.findings) ? integrity.findings : [];
    const listHtml = findings.length > 0
      ? `<ul class="mb-0 mt-1 ps-3">${findings.map(f => `<li><strong>${escapeHtmlSafe(f.kind || f.type || 'Bất thường')}</strong>${f.line ? ` (Dòng ${f.line})` : ''}: <code>${escapeHtmlSafe(f.excerpt || '')}</code></li>`).join('')}</ul>`
      : '';
    return `
      <div class="alert alert-danger py-2 px-3 mb-2" style="font-size:11.8px; border-radius:10px;">
        <div class="fw-bold"><i class="fa-solid fa-shield-halved me-1"></i>Lá chắn CV đã phát hiện &amp; tước bỏ ${count} đoạn có dấu hiệu thao túng điểm AI (${Number(integrity.strippedCharCount || 0)} ký tự)</div>
        ${listHtml}
      </div>
    `;
  }

  function buildCascadeBannerHtml(cascade) {
    if (!cascade) return '';
    if (cascade.status === 'disagreement_verify_v2') {
      return `
        <div class="alert alert-warning py-2 px-3 mb-2" style="font-size:11.8px; border-radius:10px;">
          <i class="fa-solid fa-code-branch me-1"></i><strong>Confidence-Gated Hybrid Cascade (<code>disagreement_verify_v2</code>):</strong>
          ${escapeHtmlSafe(cascade.note || '')}
        </div>
      `;
    }
    if (cascade.status === 'local_slm_verified') {
      return `
        <div class="alert alert-success py-1 px-2 mb-2" style="font-size:11.5px; border-radius:10px;">
          <i class="fa-solid fa-check-double me-1"></i><strong>Cascade (<code>local_slm_verified</code>):</strong>
          ${escapeHtmlSafe(cascade.note || '')}
        </div>
      `;
    }
    return '';
  }

  function buildFastAtsResultHtml(data, extraMarginTop = true) {
    const scoreNum = Number(data.atsScore || 0);
    const scoreColor = scoreNum >= 75 ? '#16a34a' : (scoreNum >= 55 ? '#d97706' : '#dc2626');
    const recMap = {
      strong_match: 'Rất phù hợp (Khuyên nộp ngay)',
      good_match: 'Phù hợp tốt',
      partial_match: 'Phù hợp một phần (Cần bổ sung)',
      weak_match: 'Độ khớp thấp (Cần tối ưu thêm)'
    };
    const recText = recMap[data.recommendation] || data.recommendation || 'Đã đánh giá';
    const renderChips = (arr, cls, emptyText) => {
      if (!Array.isArray(arr) || arr.length === 0) {
        return `<span class="text-muted" style="font-size:11.5px;">${escapeHtmlSafe(emptyText)}</span>`;
      }
      return arr.map(sk => `<span class="ats-skill-chip ${cls}">${escapeHtmlSafe(sk)}</span>`).join('');
    };

    return `
      <div class="ats-result-card"${extraMarginTop ? '' : ' style="margin-top:0;"'}>
        ${buildCvIntegrityBannerHtml(data.cvIntegrity)}
        ${data.summaryNotice ? `<div class="alert alert-warning py-1 px-2 mb-2" style="font-size:11.5px;">${escapeHtmlSafe(data.summaryNotice)}</div>` : ''}
        <div class="ats-score-grid">
          <div class="ats-metric-box">
            <div>
              <div class="ats-metric-label">ĐIỂM ATS TỔNG</div>
              <div class="ats-metric-sub">${escapeHtmlSafe(recText)}</div>
            </div>
            <div class="ats-metric-val" style="color:${scoreColor};">${scoreNum}%</div>
          </div>
          <div class="ats-metric-box">
            <div>
              <div class="ats-metric-label">KHỚP NGỮ NGHĨA</div>
              <div class="ats-metric-sub">Độ tương đồng · ${Math.round(data.latencyMs || 0)}ms</div>
            </div>
            <div class="ats-metric-val text-info">${Number(data.semanticScore || 0)}%</div>
          </div>
        </div>
        <div class="mb-2">
          <div style="font-size:12px; font-weight:700;" class="text-success"><i class="fa-solid fa-circle-check me-1"></i>Kỹ năng đã chứng minh trong dự án / kinh nghiệm (Proven)</div>
          <div class="ats-chip-wrap">${renderChips(data.provenSkills, 'proven', 'Chưa nhận diện kỹ năng có bối cảnh dự án rõ ràng')}</div>
        </div>
        <div class="mb-2">
          <div style="font-size:12px; font-weight:700;" class="text-warning"><i class="fa-solid fa-triangle-exclamation me-1"></i>Kỹ năng mới liệt kê, chưa có bối cảnh chứng minh (Unverified)</div>
          <div class="ats-chip-wrap">${renderChips(data.unverifiedSkills, 'unverified', 'Không có kỹ năng liệt kê chay')}</div>
        </div>
        <div class="mb-2">
          <div style="font-size:12px; font-weight:700;" class="text-danger"><i class="fa-solid fa-circle-xmark me-1"></i>Kỹ năng JD yêu cầu còn thiếu (Keyword Gap)</div>
          <div class="ats-chip-wrap">${renderChips(data.missingSkills, 'missing', 'CV đã phủ tốt các kỹ năng cốt lõi của JD này!')}</div>
        </div>
        <div class="mt-2 pt-2 border-top ats-body-copy">
          ${data.summary ? `<div><strong>Nhận xét:</strong> ${escapeHtmlSafe(data.summary)}</div>` : ''}
          ${data.strengths ? `<div class="mt-1"><strong>Điểm mạnh:</strong> ${escapeHtmlSafe(data.strengths)}</div>` : ''}
          ${data.suggestions ? `<div class="mt-1 text-primary"><strong>Gợi ý tối ưu:</strong> ${escapeHtmlSafe(data.suggestions)}</div>` : ''}
        </div>
      </div>
    `;
  }

  function buildDeepAtsResultHtml(data, extraMarginTop = true) {
    const scoreNum = Number(data.overallScore || 0);
    const scoreColor = scoreNum >= 75 ? '#16a34a' : (scoreNum >= 45 ? '#d97706' : '#dc2626');
    const r = data.rubric || {};
    const matched = Array.isArray(data.matchedSkills) ? data.matchedSkills : [];
    const missing = Array.isArray(data.missingSkills) ? data.missingSkills : [];
    const strengths = Array.isArray(data.strengths) ? data.strengths.filter(Boolean) : [];
    const improvements = Array.isArray(data.improvements) ? data.improvements.filter(Boolean) : [];
    const gs = data.groundingSummary || null;

    // Thanh tổng hợp kết quả hậu kiểm chống ảo giác (IAtsGroundingService)
    let groundingBannerHtml = '';
    if (gs) {
      const hasWarn = (gs.hallucinatedClaims > 0) || (Array.isArray(gs.warnings) && gs.warnings.length > 0);
      const warnLines = Array.isArray(gs.warnings) && gs.warnings.length > 0
        ? `<ul class="mb-0 mt-1 ps-3">${gs.warnings.map(w => `<li>${escapeHtmlSafe(w)}</li>`).join('')}</ul>`
        : '';
      groundingBannerHtml = `
        <div class="scv-grounding-banner${hasWarn ? ' has-warn' : ''}">
          <div>
            <i class="fa-solid ${hasWarn ? 'fa-shield-halved' : 'fa-circle-check'} me-1"></i>
            <strong>Xác minh bằng chứng CV:</strong> Đã đối chiếu nguyên văn <strong>${gs.verifiedSkillClaims ?? 0}/${gs.totalSkillClaims ?? 0}</strong> kỹ năng (${gs.groundingRatePct ?? 100}%).
          </div>
          ${warnLines}
        </div>
      `;
    }

    const evHtml = matched.length === 0
      ? '<span class="text-muted" style="font-size:11.5px;">Chưa tìm thấy bằng chứng kỹ năng khớp rõ ràng trong CV.</span>'
      : matched.map(item => {
          const verified = item.isFullyGrounded !== false;
          const badgeHtml = verified
            ? '<span class="scv-grounding-badge ok"><i class="fa-solid fa-check"></i>Khớp nguyên văn</span>'
            : '<span class="scv-grounding-badge warn"><i class="fa-solid fa-triangle-exclamation"></i>Cần đối chiếu</span>';
          return `
            <div class="ats-evidence-item${verified ? '' : ' is-warn'}">
              <div>
                <span class="ats-evidence-skill">${escapeHtmlSafe(item.skill || '')}</span>
                ${badgeHtml}
              </div>
              ${item.evidenceQuote ? `<div class="ats-evidence-quote">“${escapeHtmlSafe(item.evidenceQuote)}”</div>` : ''}
            </div>
          `;
        }).join('');

    const missingHtml = missing.length === 0
      ? '<span class="text-muted" style="font-size:11.5px;">Không phát hiện kỹ năng cốt lõi nào bị thiếu!</span>'
      : missing.map(sk => `<span class="ats-skill-chip missing">${escapeHtmlSafe(sk)}</span>`).join('');

    const latencyLabel = `Thời gian phân tích: ${(Number(data.latencyMs || 0) / 1000).toFixed(1)}s`;

    return `
      <div class="ats-result-card"${extraMarginTop ? '' : ' style="margin-top:0;"'}>
        ${buildCvIntegrityBannerHtml(data.cvIntegrity)}
        ${buildCascadeBannerHtml(data.cascade)}
        ${data.summaryNotice ? `<div class="alert alert-warning py-1 px-2 mb-2" style="font-size:11.5px;">${escapeHtmlSafe(data.summaryNotice)}</div>` : ''}
        <div class="ats-deep-header d-flex align-items-center justify-content-between gap-2 mb-2">
          <div>
            <div class="ats-deep-kicker">Đánh giá Rubric chuyên sâu</div>
            <div class="ats-deep-rec">${escapeHtmlSafe(data.recommendation || 'Đã hoàn tất phân tích chuyên sâu')}</div>
            <div class="ats-deep-meta">${escapeHtmlSafe(latencyLabel)}</div>
          </div>
          <div style="font-size:26px; font-weight:800; color:${scoreColor};">${scoreNum}/100</div>
        </div>
        ${groundingBannerHtml}
        <div class="row g-2 mb-3">
          <div class="col-6 col-sm-3"><div class="ats-rubric-tile"><div class="ats-rubric-label">Kỹ năng cứng</div><div style="font-size:15px; font-weight:700; color:#2563eb;">${r.hardSkills ?? 0}/40</div></div></div>
          <div class="col-6 col-sm-3"><div class="ats-rubric-tile"><div class="ats-rubric-label">Kinh nghiệm &amp; Dự án</div><div style="font-size:15px; font-weight:700; color:#059669;">${r.experienceProjects ?? 0}/30</div></div></div>
          <div class="col-6 col-sm-3"><div class="ats-rubric-tile"><div class="ats-rubric-label">Phù hợp vai trò</div><div style="font-size:15px; font-weight:700; color:#7c3aed;">${r.roleSeniorityFit ?? 0}/20</div></div></div>
          <div class="col-6 col-sm-3"><div class="ats-rubric-tile"><div class="ats-rubric-label">Trình bày &amp; Minh chứng</div><div style="font-size:15px; font-weight:700; color:#d97706;">${r.presentationEvidence ?? 0}/10</div></div></div>
        </div>
        <div class="mb-2">
          <div style="font-size:12px; font-weight:700;" class="text-success"><i class="fa-solid fa-quote-left me-1"></i>Kỹ năng phù hợp kèm trích dẫn nguyên văn từ CV</div>
          <div class="mt-1 d-flex flex-column gap-1">${evHtml}</div>
        </div>
        <div class="mb-2">
          <div style="font-size:12px; font-weight:700;" class="text-danger"><i class="fa-solid fa-circle-xmark me-1"></i>Kỹ năng còn thiếu so với JD</div>
          <div class="ats-chip-wrap">${missingHtml}</div>
        </div>
        <div class="mt-2 pt-2 border-top ats-body-copy">
          ${data.summary ? `<div><strong>Tổng quan:</strong> ${escapeHtmlSafe(data.summary)}</div>` : ''}
          ${strengths.length ? `<div class="mt-1"><strong>Điểm mạnh:</strong><ul class="mb-1 ps-3">${strengths.map(x => `<li>${escapeHtmlSafe(x)}</li>`).join('')}</ul></div>` : ''}
          ${improvements.length ? `<div class="mt-1 text-primary"><strong>Đề xuất cải thiện:</strong><ul class="mb-0 ps-3">${improvements.map(x => `<li>${escapeHtmlSafe(x)}</li>`).join('')}</ul></div>` : ''}
        </div>
      </div>
    `;
  }

  // ========================================================
  // 3. MODAL CHẤM ĐIỂM ATS & KEYWORD GAP (SMARTCV-73)
  // ========================================================
  let cachedActiveJobs = null;
  let selectedAtsJob = null;
  let activeAtsMode = 'system';
  let atsRequestSeq = 0;
  let atsElapsedTimer = null;
  let atsPageIndices = [0];
  let lastFastAtsScoreByKey = {};

  function setAtsJobPickerCollapsed(collapsed) {
    const pickerWrap = document.getElementById('atsJobPickerWrap');
    const btnChange = document.getElementById('btnAtsChangeJob');
    if (pickerWrap) pickerWrap.style.display = collapsed ? 'none' : 'block';
    if (btnChange) btnChange.style.setProperty('display', collapsed ? 'inline-flex' : 'none', 'important');
  }

  function clearAtsResultsView() {
    atsRequestSeq += 1;
    atsElapsedTimer = stopTimer(atsElapsedTimer);
    const loadingBox = document.getElementById('atsScanLoading');
    const errBox = document.getElementById('atsScanError');
    const resBox = document.getElementById('atsResultContainer');
    const deepBox = document.getElementById('atsDeepResultContainer');
    const btnRun = document.getElementById('btnRunAtsScan');
    const btnRunDeep = document.getElementById('btnRunAtsDeepScan');
    if (loadingBox) loadingBox.style.display = 'none';
    if (errBox) errBox.style.display = 'none';
    if (resBox) { resBox.style.display = 'none'; resBox.innerHTML = ''; }
    if (deepBox) { deepBox.style.display = 'none'; deepBox.innerHTML = ''; }
    if (btnRun) btnRun.disabled = false;
    if (btnRunDeep) btnRunDeep.disabled = false;
  }

  function renderAtsJobPickerList(filterText = '') {
    const listEl = document.getElementById('atsJobPickerList');
    if (!listEl) return;
    if (!Array.isArray(cachedActiveJobs)) {
      listEl.innerHTML = '<div class="p-3 text-center text-muted small">Đang tải danh sách việc làm đang tuyển...</div>';
      return;
    }

    const q = filterText.trim().toLowerCase();
    const filtered = q
      ? cachedActiveJobs.filter(j =>
          (j.jobTitle || '').toLowerCase().includes(q) ||
          (j.companyName || '').toLowerCase().includes(q) ||
          (j.workLocation || '').toLowerCase().includes(q))
      : cachedActiveJobs;

    if (filtered.length === 0) {
      listEl.innerHTML = '<div class="p-3 text-center text-muted small">Không tìm thấy vị trí phù hợp. Bạn có thể chuyển sang tab "Dán nội dung JD tự do".</div>';
      return;
    }

    listEl.innerHTML = '';
    filtered.slice(0, 120).forEach(job => {
      const row = document.createElement('div');
      const isSelected = selectedAtsJob && selectedAtsJob.jobId === job.jobId;
      row.className = `ats-job-row${isSelected ? ' selected' : ''}`;
      row.innerHTML = `
        <div style="min-width:0; flex:1;">
          <div class="ats-job-row-title text-truncate"></div>
          <div class="ats-job-row-sub text-truncate"></div>
        </div>
        <span class="ats-job-row-tag">${job.isSummaryOnly ? 'Tóm tắt' : 'JD chi tiết'}</span>
      `;
      row.querySelector('.ats-job-row-title').textContent = job.jobTitle || '';
      row.querySelector('.ats-job-row-sub').textContent = `${job.companyName || ''}${job.workLocation ? ' · ' + job.workLocation : ''}`;
      row.addEventListener('click', () => {
        selectedAtsJob = job;
        renderAtsJobPickerList(document.getElementById('atsJobSearchInput')?.value || '');
        const banner = document.getElementById('atsSelectedJobBanner');
        const tEl = document.getElementById('atsSelectedJobTitle');
        const cEl = document.getElementById('atsSelectedJobCompany');
        const linkEl = document.getElementById('atsSelectedJobSourceLink');
        if (banner) banner.style.setProperty('display', 'flex', 'important');
        if (tEl) tEl.textContent = job.jobTitle || '';
        if (cEl) cEl.textContent = job.companyName || '';
        if (linkEl) {
          if (job.detailUrl) {
            linkEl.href = job.detailUrl;
            linkEl.style.setProperty('display', 'inline-flex', 'important');
          } else {
            linkEl.style.setProperty('display', 'none', 'important');
          }
        }
      });
      listEl.appendChild(row);
    });
  }

  async function ensureActiveJobsLoaded() {
    if (Array.isArray(cachedActiveJobs)) {
      renderAtsJobPickerList(document.getElementById('atsJobSearchInput')?.value || '');
      return;
    }
    try {
      const res = await fetch('/api/canvas-studio/ai/jobs?limit=220');
      const data = await res.json().catch(() => ({}));
      if (res.ok && data.success && Array.isArray(data.jobs)) {
        cachedActiveJobs = data.jobs;
        renderAtsJobPickerList(document.getElementById('atsJobSearchInput')?.value || '');
      } else {
        throw new Error(data.message || 'Không thể tải danh sách việc làm.');
      }
    } catch (err) {
      const listEl = document.getElementById('atsJobPickerList');
      if (listEl) {
        listEl.innerHTML = `<div class="p-3 text-danger small">${escapeHtmlSafe(err.message)}</div>`;
      }
    }
  }

  function renderAtsPageScope() {
    if (typeof Studio.renderAiPageScopeBar === 'function') {
      Studio.renderAiPageScopeBar('atsPageScopeBar', atsPageIndices, (nextIndices) => {
        atsPageIndices = nextIndices;
        clearAtsResultsView();
        renderAtsPageScope();
      }, { label: 'Trang chấm ATS:' });
    }
  }

  function openAtsScanModal() {
    const modal = document.getElementById('modalAtsScanStudio');
    if (!modal) return;
    const errBox = document.getElementById('atsScanError');
    if (errBox) errBox.style.display = 'none';
    const activeIdx = getActivePageIdx();
    if (atsPageIndices.length !== 1 || atsPageIndices[0] !== activeIdx) {
      atsPageIndices = [activeIdx];
      clearAtsResultsView();
    }
    renderAtsPageScope();
    modal.style.display = 'flex';
    ensureActiveJobsLoaded();
  }

  function bindAtsScanControls() {
    const btnOpen = document.getElementById('btnSbAiAtsScan');
    const modal = document.getElementById('modalAtsScanStudio');
    const btnClose = document.getElementById('btnCloseAtsModal');
    const btnCancel = document.getElementById('btnCancelAtsModal');
    const btnRun = document.getElementById('btnRunAtsScan');
    const btnRunDeep = document.getElementById('btnRunAtsDeepScan');
    const btnChangeJob = document.getElementById('btnAtsChangeJob');
    const searchInput = document.getElementById('atsJobSearchInput');

    if (btnOpen) btnOpen.addEventListener('click', openAtsScanModal);

    const closeModal = () => {
      atsRequestSeq += 1;
      atsElapsedTimer = stopTimer(atsElapsedTimer);
      const loadingBox = document.getElementById('atsScanLoading');
      if (loadingBox) loadingBox.style.display = 'none';
      if (btnRun) btnRun.disabled = false;
      if (btnRunDeep) btnRunDeep.disabled = false;
      if (modal) modal.style.display = 'none';
    };

    if (btnClose) btnClose.addEventListener('click', closeModal);
    if (btnCancel) btnCancel.addEventListener('click', closeModal);
    if (modal) {
      modal.addEventListener('click', (e) => { if (e.target === modal) closeModal(); });
    }

    if (btnChangeJob) {
      btnChangeJob.addEventListener('click', () => {
        clearAtsResultsView();
        setAtsJobPickerCollapsed(false);
        searchInput?.focus();
      });
    }

    document.querySelectorAll('#modalAtsScanStudio .ats-mode-tab').forEach(tab => {
      tab.addEventListener('click', () => {
        const nextMode = tab.getAttribute('data-ats-mode') || 'system';
        if (nextMode !== activeAtsMode) {
          clearAtsResultsView();
          setAtsJobPickerCollapsed(false);
        }
        activeAtsMode = nextMode;
        document.querySelectorAll('#modalAtsScanStudio .ats-mode-tab').forEach(t => t.classList.toggle('active', t === tab));
        const pSys = document.getElementById('atsPaneSystem');
        const pCustom = document.getElementById('atsPaneCustom');
        if (pSys) pSys.style.display = activeAtsMode === 'system' ? 'block' : 'none';
        if (pCustom) pCustom.style.display = activeAtsMode === 'custom' ? 'block' : 'none';
      });
    });

    if (searchInput) {
      searchInput.addEventListener('input', () => renderAtsJobPickerList(searchInput.value));
    }

    function buildAtsPayload(errBox) {
      const payload = { liveCvText: collectLivePlainTextFromCanvas(atsPageIndices) };
      if (activeAtsMode === 'system') {
        if (!selectedAtsJob) {
          if (errBox) {
            errBox.textContent = 'Vui lòng chọn 1 tin tuyển dụng trong danh sách hoặc chuyển sang tab Dán JD tự do.';
            errBox.style.display = 'block';
          }
          return null;
        }
        payload.jobId = selectedAtsJob.jobId;
      } else {
        const customText = (document.getElementById('atsCustomTextInput')?.value || '').trim();
        const customTitle = (document.getElementById('atsCustomTitleInput')?.value || '').trim();
        if (customText.length < 20) {
          if (errBox) {
            errBox.textContent = 'Vui lòng dán nội dung mô tả công việc (tối thiểu 20 ký tự).';
            errBox.style.display = 'block';
          }
          return null;
        }
        payload.customJdTitle = customTitle || 'Vị trí mục tiêu';
        payload.customJdText = customText;
      }
      return payload;
    }

    async function executeAtsScan(isDeep) {
      const errBox = document.getElementById('atsScanError');
      const loadingBox = document.getElementById('atsScanLoading');
      const loadingText = document.getElementById('atsScanLoadingText');
      const resultBox = document.getElementById('atsResultContainer');
      const deepResultBox = document.getElementById('atsDeepResultContainer');
      if (errBox) errBox.style.display = 'none';

      const payload = buildAtsPayload(errBox);
      if (!payload) return;

      const scoreKey = activeAtsMode === 'system' ? `job:${payload.jobId}` : `custom:${(payload.customJdTitle || '').toLowerCase()}`;
      if (isDeep && Number.isFinite(lastFastAtsScoreByKey[scoreKey])) {
        payload.lastFastAtsScore = Math.round(lastFastAtsScoreByKey[scoreKey]);
      }

      if (activeAtsMode === 'system') setAtsJobPickerCollapsed(true);

      const mySeq = ++atsRequestSeq;
      atsElapsedTimer = stopTimer(atsElapsedTimer);
      atsElapsedTimer = startElapsedTimer(
        loadingText,
        isDeep ? 'Đang chấm chuyên sâu 4 tiêu chí Rubric & xác minh trích dẫn...' : 'Đang chấm nhanh mức độ phù hợp ATS...'
      );
      if (loadingBox) loadingBox.style.display = 'block';
      if (resultBox) { resultBox.style.display = 'none'; resultBox.innerHTML = ''; }
      if (deepResultBox) { deepResultBox.style.display = 'none'; deepResultBox.innerHTML = ''; }
      if (btnRun) btnRun.disabled = true;
      if (btnRunDeep) btnRunDeep.disabled = true;

      try {
        const targetDocId = appState.documentId || appState.resumeId;
        const endpoint = isDeep
          ? `/api/canvas-studio/ai/ats-deep-scan/${targetDocId}`
          : `/api/canvas-studio/ai/ats-scan/${targetDocId}`;

        const res = await fetch(endpoint, {
          method: 'POST',
          headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': getCsrfToken() },
          body: JSON.stringify(payload)
        });
        const data = await res.json().catch(() => ({}));
        if (mySeq !== atsRequestSeq) return;
        if (!res.ok || !data.success) {
          throw new Error(data.message || (isDeep ? 'Không thể chấm chuyên sâu lúc này.' : 'Không thể chấm điểm ATS lúc này.'));
        }

        if (!isDeep && data.atsScore !== undefined && data.atsScore !== null) {
          lastFastAtsScoreByKey[scoreKey] = Number(data.atsScore);
        }

        const targetContainer = isDeep ? deepResultBox : resultBox;
        if (targetContainer) {
          targetContainer.innerHTML = isDeep ? buildDeepAtsResultHtml(data, true) : buildFastAtsResultHtml(data, true);
          targetContainer.style.display = 'block';
          targetContainer.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
        }
      } catch (err) {
        if (mySeq !== atsRequestSeq) return;
        if (errBox) {
          errBox.textContent = err.message;
          errBox.style.display = 'block';
        }
      } finally {
        if (mySeq === atsRequestSeq) {
          atsElapsedTimer = stopTimer(atsElapsedTimer);
          if (loadingBox) loadingBox.style.display = 'none';
          if (btnRun) btnRun.disabled = false;
          if (btnRunDeep) btnRunDeep.disabled = false;
        }
      }
    }

    if (btnRun) btnRun.addEventListener('click', () => executeAtsScan(false));
    if (btnRunDeep) btnRunDeep.addEventListener('click', () => executeAtsScan(true));
  }

  // ========================================================
  // 4. MODAL SO KHỚP VIỆC LÀM AI & CHẤM ATS NỘI TUYẾN (SMARTCV-74)
  // ========================================================
  function bindJobMatchStudioControls() {
    const btnOpen = document.getElementById('btnSbAiJobMatch');
    const modal = document.getElementById('modalJobMatchStudio');
    const btnClose = document.getElementById('btnCloseJobMatchModal');
    const btnRun = document.getElementById('btnRunStudioJobMatch');
    const listView = document.getElementById('studioJobMatchListView');
    const atsView = document.getElementById('studioJobMatchAtsView');
    const loadingBox = document.getElementById('studioJobMatchLoading');
    const errBox = document.getElementById('studioJobMatchError');
    const metaBox = document.getElementById('studioJobMatchMeta');
    const listBox = document.getElementById('studioJobMatchList');

    // Khung chấm ATS nội tuyến ngay trong modal So khớp
    const btnBack = document.getElementById('btnJmBackToList');
    const jmTitle = document.getElementById('jmAtsJobTitle');
    const jmCompany = document.getElementById('jmAtsCompanyName');
    const jmLink = document.getElementById('jmAtsDetailLink');
    const btnJmFast = document.getElementById('btnJmRunFastAts');
    const btnJmDeep = document.getElementById('btnJmRunDeepAts');
    const btnJmCl = document.getElementById('btnJmToCoverLetter');
    const jmLoading = document.getElementById('jmAtsLoading');
    const jmLoadingText = document.getElementById('jmAtsLoadingText');
    const jmError = document.getElementById('jmAtsError');
    const jmResultBody = document.getElementById('jmAtsResultBody');

    let currentInlineJob = null;
    let jmAtsSeq = 0;
    let jmElapsedTimer = null;
    let jmPageIndices = [0];
    let jmRescanDebounce = null;

    function renderJmPageScope() {
      if (typeof Studio.renderAiPageScopeBar === 'function') {
        Studio.renderAiPageScopeBar('jmPageScopeBar', jmPageIndices, (nextIndices) => {
          jmPageIndices = nextIndices;
          renderJmPageScope();
          if (jmRescanDebounce) clearTimeout(jmRescanDebounce);
          jmRescanDebounce = setTimeout(() => {
            jmRescanDebounce = null;
            runMatch();
          }, 400);
        }, { label: 'Trang so khớp:' });
      }
    }

    function showListView() {
      jmAtsSeq += 1;
      jmElapsedTimer = stopTimer(jmElapsedTimer);
      if (jmLoading) jmLoading.style.display = 'none';
      if (jmError) jmError.style.display = 'none';
      if (atsView) atsView.style.display = 'none';
      if (listView) listView.style.display = 'block';
    }

    async function runInlineAts(mode) {
      if (!currentInlineJob) return;
      const mySeq = ++jmAtsSeq;
      jmElapsedTimer = stopTimer(jmElapsedTimer);
      if (jmError) jmError.style.display = 'none';
      if (jmResultBody) jmResultBody.innerHTML = '';
      if (jmLoading) jmLoading.style.display = 'block';
      if (btnJmFast) btnJmFast.disabled = true;
      if (btnJmDeep) btnJmDeep.disabled = true;

      const isDeep = mode === 'deep';
      jmElapsedTimer = startElapsedTimer(
        jmLoadingText,
        isDeep ? 'Đang chấm chuyên sâu 4 tiêu chí Rubric & xác minh trích dẫn...' : 'Đang chấm nhanh mức độ phù hợp ATS...'
      );

      try {
        const targetDocId = appState.documentId || appState.resumeId;
        const endpoint = isDeep
          ? `/api/canvas-studio/ai/ats-deep-scan/${targetDocId}`
          : `/api/canvas-studio/ai/ats-scan/${targetDocId}`;

        const inlineScoreKey = `job:${currentInlineJob.jobId}`;
        const inlinePayload = {
          jobId: currentInlineJob.jobId,
          liveCvText: collectLivePlainTextFromCanvas(jmPageIndices)
        };
        if (isDeep && Number.isFinite(lastFastAtsScoreByKey[inlineScoreKey])) {
          inlinePayload.lastFastAtsScore = Math.round(lastFastAtsScoreByKey[inlineScoreKey]);
        }

        const res = await fetch(endpoint, {
          method: 'POST',
          headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': getCsrfToken() },
          body: JSON.stringify(inlinePayload)
        });
        const data = await res.json().catch(() => ({}));
        if (mySeq !== jmAtsSeq) return;
        if (!res.ok || !data.success) {
          throw new Error(data.message || 'Không thể chấm điểm ATS lúc này.');
        }

        if (!isDeep && data.atsScore !== undefined && data.atsScore !== null) {
          lastFastAtsScoreByKey[inlineScoreKey] = Number(data.atsScore);
        }

        if (jmResultBody) {
          jmResultBody.innerHTML = isDeep ? buildDeepAtsResultHtml(data, false) : buildFastAtsResultHtml(data, false);
        }
      } catch (err) {
        if (mySeq !== jmAtsSeq) return;
        if (jmError) {
          jmError.textContent = err.message;
          jmError.style.display = 'block';
        }
      } finally {
        if (mySeq === jmAtsSeq) {
          jmElapsedTimer = stopTimer(jmElapsedTimer);
          if (jmLoading) jmLoading.style.display = 'none';
          if (btnJmFast) btnJmFast.disabled = false;
          if (btnJmDeep) btnJmDeep.disabled = false;
        }
      }
    }

    function openInlineAtsForJob(job) {
      currentInlineJob = job;
      if (jmTitle) jmTitle.textContent = job.jobTitle || '';
      if (jmCompany) jmCompany.textContent = job.companyName || '';
      if (jmLink) {
        if (job.detailUrl) {
          jmLink.href = job.detailUrl;
          jmLink.style.setProperty('display', 'inline-flex', 'important');
        } else {
          jmLink.style.setProperty('display', 'none', 'important');
        }
      }
      if (listView) listView.style.display = 'none';
      if (atsView) atsView.style.display = 'block';
      runInlineAts('fast');
    }

    const closeModal = () => {
      showListView();
      if (modal) modal.style.display = 'none';
    };

    if (btnClose) btnClose.addEventListener('click', closeModal);
    if (modal) modal.addEventListener('click', (e) => { if (e.target === modal) closeModal(); });
    if (btnBack) btnBack.addEventListener('click', showListView);
    if (btnJmFast) btnJmFast.addEventListener('click', () => runInlineAts('fast'));
    if (btnJmDeep) btnJmDeep.addEventListener('click', () => runInlineAts('deep'));
    if (btnJmCl) {
      btnJmCl.addEventListener('click', () => {
        if (!currentInlineJob) return;
        const jobCopy = currentInlineJob;
        closeModal();
        navigateToCoverLetterForJob(jobCopy, jmPageIndices);
      });
    }

    async function runMatch() {
      showListView();
      if (errBox) errBox.style.display = 'none';
      if (loadingBox) loadingBox.style.display = 'block';
      if (listBox) listBox.innerHTML = '';
      if (metaBox) metaBox.style.display = 'none';
      if (btnRun) btnRun.disabled = true;

      try {
        const targetDocId = appState.documentId || appState.resumeId;
        const res = await fetch(`/api/canvas-studio/ai/match-jobs/${targetDocId}`, {
          method: 'POST',
          headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': getCsrfToken() },
          body: JSON.stringify({ liveCvText: collectLivePlainTextFromCanvas(jmPageIndices), topK: 20 })
        });
        const data = await res.json().catch(() => ({}));
        if (!res.ok || !data.success) {
          throw new Error(data.message || 'Không thể so khớp việc làm lúc này.');
        }

        const jobs = Array.isArray(data.jobs) ? data.jobs : [];
        if (metaBox) {
          const scopeLabel = formatScopeSummaryLocal(jmPageIndices);
          metaBox.textContent = `Đã quét ${data.totalJobsScanned || 0} vị trí trong ${data.latencyMs || 0}ms cho [${scopeLabel}] · Hiển thị Top ${jobs.length} vị trí phù hợp nhất.`;
          metaBox.style.display = 'block';
        }

        if (jobs.length === 0 && listBox) {
          listBox.innerHTML = '<div class="text-center text-muted small py-3">Chưa có vị trí tuyển dụng đang mở phù hợp với hồ sơ hiện tại.</div>';
          return;
        }

        jobs.forEach(j => {
          const score = Number(j.score || 0);
          const badgeStyle = score >= 70
            ? 'background:#dcfce7; color:#15803d; border:1px solid #86efac;'
            : (score >= 40
                ? 'background:#fef3c7; color:#b45309; border:1px solid #fcd34d;'
                : 'background:#f1f5f9; color:#475569; border:1px solid #cbd5e1;');

          const card = document.createElement('div');
          card.className = 'jm-job-card';
          card.innerHTML = `
            <div class="d-flex flex-wrap align-items-start justify-content-between gap-2">
              <div style="min-width:0; flex:1;">
                <div class="d-flex flex-wrap align-items-center gap-2">
                  <strong class="jm-job-title job-title-txt"></strong>
                  <span style="font-size:11.5px; font-weight:700; padding:2px 9px; border-radius:999px; ${badgeStyle}">${score}% · ${escapeHtmlSafe(j.matchLevel || '')}</span>
                </div>
                <div class="job-company-txt small text-muted mt-1"></div>
              </div>
              <div class="d-flex flex-wrap gap-1">
                ${j.detailUrl ? `<a class="btn btn-xs btn-outline-secondary py-1 px-2" style="font-size:11.5px;" target="_blank" rel="noopener noreferrer" href="${escapeHtmlSafe(j.detailUrl)}"><i class="fa-solid fa-arrow-up-right-from-square me-1"></i>Xem chi tiết</a>` : ''}
                <button type="button" class="btn btn-xs btn-outline-primary py-1 px-2 btn-jm-ats" style="font-size:11.5px;"><i class="fa-solid fa-bullseye me-1"></i>Chấm ATS</button>
                <button type="button" class="btn btn-xs btn-outline-secondary py-1 px-2 btn-jm-cl" style="font-size:11.5px;"><i class="fa-solid fa-envelope-open-text me-1"></i>Cover Letter</button>
              </div>
            </div>
            <div class="jm-job-metrics d-flex flex-wrap gap-3 mt-2">
              <span><i class="fa-solid fa-brain text-primary me-1"></i>Ngữ nghĩa: <strong>${j.semanticPercent || 0}%</strong></span>
              <span><i class="fa-solid fa-code text-success me-1"></i>Kỹ năng: <strong>${j.evidencePercent || 0}%</strong></span>
            </div>
            <div class="jm-chips mt-2 d-flex flex-wrap gap-1"></div>
            <div class="jm-job-exp jm-exp mt-1"></div>
          `;
          card.querySelector('.job-title-txt').textContent = j.jobTitle || '';
          card.querySelector('.job-company-txt').textContent = `${j.companyName || ''}${j.workLocation ? ' · ' + j.workLocation : ''}`;
          card.querySelector('.jm-exp').textContent = j.explanation || '';

          const chipWrap = card.querySelector('.jm-chips');
          (j.matchedEvidence || []).slice(0, 6).forEach(sk => {
            const sp = document.createElement('span');
            sp.className = 'ats-skill-chip proven';
            sp.textContent = sk;
            chipWrap.appendChild(sp);
          });
          (j.missingEvidence || []).slice(0, 4).forEach(sk => {
            const sp = document.createElement('span');
            sp.className = 'ats-skill-chip missing';
            sp.textContent = 'Thiếu: ' + sk;
            chipWrap.appendChild(sp);
          });

          // Bấm Chấm ATS chạy nội tuyến ngay trong cùng modal
          card.querySelector('.btn-jm-ats')?.addEventListener('click', () => {
            openInlineAtsForJob(j);
          });

          // Bấm Cover Letter qua hook linh hoạt
          card.querySelector('.btn-jm-cl')?.addEventListener('click', () => {
            closeModal();
            navigateToCoverLetterForJob(j, jmPageIndices);
          });

          listBox?.appendChild(card);
        });
      } catch (err) {
        if (errBox) {
          errBox.textContent = err.message;
          errBox.style.display = 'block';
        }
      } finally {
        if (loadingBox) loadingBox.style.display = 'none';
        if (btnRun) btnRun.disabled = false;
      }
    }

    if (btnOpen && modal) {
      btnOpen.addEventListener('click', () => {
        jmPageIndices = [getActivePageIdx()];
        renderJmPageScope();
        modal.style.display = 'flex';
        runMatch();
      });
    }
    if (btnRun) btnRun.addEventListener('click', runMatch);
  }

  Object.assign(Studio, {
    bindAtsScanControls,
    bindJobMatchStudioControls,
    openAtsScanModal
  });
})(window.CanvasStudio = window.CanvasStudio || {});
