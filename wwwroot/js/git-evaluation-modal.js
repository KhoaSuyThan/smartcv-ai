/**
 * SmartCV — Module dùng chung: git-evaluation-modal.js (SMARTCV-77 & SMARTCV-78)
 * Hỗ trợ:
 *  - Nhà tuyển dụng chấm Git ứng viên trên /Jobs/Candidates (Kanban & Bảng)
 *  - Ứng viên tự kiểm tra GitHub/GitLab trong Canvas Studio (/Resume/Studio)
 */
(function (global) {
  'use strict';

  function escHtml(s) {
    return String(s ?? '').replace(/[&<>"']/g, c => ({
      '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
    }[c]));
  }

  function getCsrfToken() {
    return document.querySelector('#gitEvalCsrfHolder input[name="__RequestVerificationToken"]')?.value
      || document.querySelector('meta[name="csrf-token"]')?.getAttribute('content')
      || document.querySelector('input[name="__RequestVerificationToken"]')?.value
      || '';
  }

  function collectStudioLiveText() {
    try {
      const appState = global.CanvasStudio?.appState;
      const pages = appState?.documentData?.pages || [];
      const parts = [];
      const g = appState?.generalData || {};
      Object.values(g).forEach(v => {
        if (typeof v === 'string' && v.trim()) parts.push(v.trim());
      });
      pages.forEach(pg => {
        (pg.elements || []).forEach(el => {
          if (el.type === 'text' && !el.isHidden && !el.isPlaceholder && el.text) {
            parts.push(String(el.text).trim());
          }
        });
      });
      if (parts.length > 0) return parts.join('\n');
    } catch { /* fallback DOM */ }

    return Array.from(document.querySelectorAll('#canvasViewport [contenteditable], #canvasViewport .canvas-text-node'))
      .map(el => el.innerText || el.textContent || '')
      .join('\n');
  }

  const state = {
    mode: 'studio', // 'studio' | 'candidate' | 'standalone'
    resumeId: 0,
    applicationId: 0,
    candidateName: '',
    busy: false,
    lastEval: null,
    lastFromCache: false,
    activeView: 'profile',
    studioCacheEval: null,
    onCandidateEvaluated: null
  };

  function getEls() {
    return {
      modal: document.getElementById('modalGitEvaluationShared'),
      kicker: document.getElementById('gitEvalModalKicker'),
      title: document.getElementById('gitEvalModalTitle'),
      urlInput: document.getElementById('gitEvalUrlInput'),
      urlLockHint: document.getElementById('gitEvalUrlLockHint'),
      loading: document.getElementById('gitEvalLoading'),
      loadingText: document.getElementById('gitEvalLoadingText'),
      error: document.getElementById('gitEvalError'),
      result: document.getElementById('gitEvalResult'),
      footerHint: document.getElementById('gitEvalFooterHint'),
      btnRule: document.getElementById('btnGitEvalRule'),
      btnDeep: document.getElementById('btnGitEvalDeep'),
      btnRefresh: document.getElementById('btnGitEvalRefresh'),
      btnClose: document.getElementById('btnCloseGitEvalModal'),
      btnCancel: document.getElementById('btnCancelGitEvalModal')
    };
  }

  function setUrlInputLocked(locked) {
    const els = getEls();
    if (els.urlInput) {
      els.urlInput.readOnly = !!locked;
      els.urlInput.classList.toggle('bg-body-secondary', !!locked);
    }
    if (els.urlLockHint) {
      els.urlLockHint.style.display = locked ? 'block' : 'none';
    }
  }

  function setButtonsDisabled(disabled) {
    const els = getEls();
    if (els.btnRule) els.btnRule.disabled = disabled;
    if (els.btnDeep) els.btnDeep.disabled = disabled;
    if (els.btnRefresh) els.btnRefresh.disabled = disabled;
  }

  function renderResult(ev, fromCache, viewKey) {
    const els = getEls();
    if (!els.result) return;

    state.lastEval = ev;
    state.lastFromCache = !!fromCache;
    if (state.mode === 'studio') {
      state.studioCacheEval = ev;
    }

    const m = ev.metrics || {};
    const details = Array.isArray(m.repoDetails) ? m.repoDetails : [];
    state.activeView = viewKey || m.defaultView || 'profile';

    let viewData = null;
    if (state.activeView !== 'profile' && details.length > 0) {
      const found = details.find(r => r.fullName && r.fullName.toLowerCase() === state.activeView.toLowerCase());
      if (found) {
        viewData = {
          isProfile: false,
          score: found.overallScore,
          grade: found.grade,
          subtitle: `${found.language || 'Khác'} · ${found.commitCount || 0} commit · ${found.branchCount || 0} nhánh · ${found.prCount || 0} PR`,
          url: found.url || ev.githubUrl,
          linkLabel: found.fullName,
          pillars: found.pillars || [],
          strengths: found.highlights || [],
          risks: found.warnings || []
        };
      }
    }

    const ai = ev.aiReview || null;
    if (!viewData) {
      viewData = {
        isProfile: details.length > 0,
        score: (details.length > 0 && m.profileWeightedScore !== undefined) ? m.profileWeightedScore : ev.overallScore,
        grade: (details.length > 0 && m.profileGrade) ? m.profileGrade : ev.grade,
        subtitle: m.profileNote || '',
        url: (details.length > 0 && m.profileHtmlUrl) ? m.profileHtmlUrl : (m.repoHtmlUrl || ev.githubUrl),
        linkLabel: (details.length > 0 && m.profileOwner) ? ('github.com/' + m.profileOwner) : (m.evaluatedRepo || 'Mở kho mã nguồn'),
        pillars: (details.length > 0 && Array.isArray(m.profilePillars)) ? m.profilePillars : (m.pillars || []),
        strengths: (ai && Array.isArray(ai.strengths) && ai.strengths.length) ? ai.strengths : (m.profileHighlights || m.highlights || []),
        risks: (ai && Array.isArray(ai.risks) && ai.risks.length) ? ai.risks : (m.profileWarnings || m.warnings || [])
      };
    }

    // Thanh chuyển đổi nhanh: Tổng thể hồ sơ <-> từng dự án tiêu biểu Top 3-5
    let topHtml = '';
    if (details.length > 0) {
      const profBtn = details.length >= 3
        ? `<button type="button" class="btn btn-sm ${state.activeView === 'profile' ? 'btn-primary' : 'btn-outline-primary'} py-1 px-2 scv-git-view-chip" data-view="profile" style="font-size:11.5px;">
            <i class="fa-solid fa-chart-pie me-1"></i>Tổng thể hồ sơ · <strong>${m.profileWeightedScore ?? ev.overallScore}đ</strong>
           </button>`
        : '';
      const chips = details.map(r => {
        const active = state.activeView.toLowerCase() === (r.fullName || '').toLowerCase();
        return `<button type="button" class="btn btn-sm ${active ? 'btn-dark' : 'btn-outline-secondary'} py-1 px-2 scv-git-view-chip" data-view="${escHtml(r.fullName)}" style="font-size:11.5px;">
          ${escHtml(r.name)}${r.language ? ' · ' + escHtml(r.language) : ''}${r.inCv ? ' <span class="badge bg-success ms-1">CV</span>' : ''}${r.isPinned ? ' <span class="badge bg-warning text-dark ms-1">Ghim</span>' : ''} · <strong>${r.overallScore}đ</strong>
        </button>`;
      }).join('');
      topHtml = `<div class="scv-git-card p-3 mb-3">
        <div class="d-flex flex-wrap justify-content-between align-items-center gap-2 mb-2" style="font-size:12px;">
          <span class="fw-bold text-dark"><i class="fa-solid fa-layer-group text-primary me-1"></i>Dự án đánh giá</span>
          <span class="text-secondary">${m.publicRepoCount || details.length} repo · Chính chủ: <strong>${m.originalRatioPct ?? 100}%</strong></span>
        </div>
        <div class="d-flex flex-wrap gap-1">${profBtn}${chips}</div>
      </div>`;
    }

    // 4 Trụ cột · 12 tiêu chí con (mở rộng accordion)
    const pillarColors = { process: '#2563eb', collaboration: '#4f46e5', architecture: '#d97706', documentation: '#059669' };
    const pillarsHtml = (viewData.pillars || []).map(p => {
      const pct = Math.min(100, Math.round((p.score / Math.max(1, p.maxScore)) * 100));
      const subs = (p.subCriteria || []).map(sub => `
        <div class="scv-git-sub-item mb-1">
          <div class="d-flex justify-content-between fw-semibold text-dark">
            <span>${escHtml(sub.label)}</span>
            <span>${sub.score}/${sub.maxScore}</span>
          </div>
          <div class="text-secondary" style="font-size:11px;">${escHtml(sub.evidence)}</div>
        </div>
      `).join('');
      return `<div class="col-md-6">
        <details class="scv-git-card scv-git-pillar-details h-100">
          <summary class="p-3" style="list-style:none;cursor:pointer;">
            <div class="d-flex justify-content-between align-items-center mb-1" style="font-size:12.5px;">
              <span class="fw-bold text-dark">${escHtml(p.title)} <span class="badge bg-secondary bg-opacity-10 text-secondary border">${p.weightPercent}%</span></span>
              <span class="fw-bold text-dark">${p.score}/${p.maxScore} <i class="fa-solid fa-chevron-down ms-1 text-secondary" style="font-size:10px;"></i></span>
            </div>
            <div class="progress mb-2" style="height:6px;"><div class="progress-bar" style="width:${pct}%;background:${pillarColors[p.key] || '#2563eb'};"></div></div>
            <div class="text-secondary" style="font-size:11.5px;">${escHtml(p.note)}</div>
          </summary>
          <div class="scv-git-sub-box px-3 pb-3 pt-2">${subs}</div>
        </details>
      </div>`;
    }).join('');

    // Khung nhận xét AI & 3 câu hỏi xoáy repo (có nút Sao chép & ẩn/hiện)
    let aiHtml = '';
    if (ai) {
      const qs = (ai.interviewQuestions || []).map(q =>
        `<li class="mb-1"><strong>${escHtml(q.question)}</strong>${q.reason ? `<div class="text-secondary fst-italic" style="font-size:11px;">Mục đích kiểm chứng: ${escHtml(q.reason)}</div>` : ''}</li>`
      ).join('');
      const qCount = (ai.interviewQuestions || []).length;
      const qHeading = state.mode === 'studio'
        ? 'Câu hỏi nhà tuyển dụng có thể hỏi xoáy repo của bạn:'
        : 'Gợi ý câu hỏi phỏng vấn xoáy vào repo ứng viên:';
      aiHtml = `<details class="scv-git-ai-box mb-3" ${!fromCache && ev.evalMode === 'ai_deep' ? 'open' : ''}>
        <summary class="p-3 fw-bold text-primary d-flex justify-content-between align-items-center gap-2" style="list-style:none;cursor:pointer;">
          <span><i class="fa-solid fa-wand-magic-sparkles me-1"></i>Nhận xét AI &amp; Câu hỏi xoáy Repo ${qCount ? `<span class="badge bg-primary bg-opacity-10 text-primary border ms-1">${qCount} câu hỏi</span>` : ''}</span>
          <span class="d-inline-flex align-items-center gap-2">
            <button type="button" id="btnCopyGitAiReview" class="btn btn-xs btn-outline-primary py-0 px-2 fw-semibold" style="font-size:11px;">
              <i class="fa-regular fa-copy me-1"></i>Sao chép
            </button>
            <span class="small text-secondary fw-normal">${ev.evaluatedAt ? escHtml(ev.evaluatedAt) : ''} <i class="fa-solid fa-chevron-down ms-1"></i></span>
          </span>
        </summary>
        <div class="px-3 pb-3 pt-1 border-top">
          <p class="mb-2 text-dark">${escHtml(ai.executiveSummary)}</p>
          ${ai.cvConsistencyVerdict ? `<div class="scv-git-ai-inner mb-2"><strong>Đối chiếu CV:</strong> ${escHtml(ai.cvConsistencyVerdict)}</div>` : ''}
          ${qs ? `<div class="scv-git-ai-inner"><div class="fw-bold mb-1" style="font-size:11.5px;">${qHeading}</div><ol class="mb-0 ps-3">${qs}</ol></div>` : ''}
        </div>
      </details>`;
    }

    const riskHeading = state.mode === 'studio' ? 'Cần cải thiện trước khi nộp CV' : 'Điểm cần lưu ý / xác minh thêm';

    els.result.innerHTML = `
      <div class="scv-git-score-banner d-flex flex-wrap justify-content-between align-items-center gap-2 mb-3">
        <div class="flex-grow-1">
          <div class="d-flex align-items-center gap-1 position-relative">
            <span class="text-secondary fw-semibold" style="font-size:11px;text-transform:uppercase;">${viewData.isProfile ? 'Tổng điểm Hồ sơ GitHub' : 'Điểm dự án'}</span>
            <div class="position-relative d-inline-flex align-items-center">
              <button type="button" id="btnGitEvalInfo" class="btn btn-sm p-0 rounded-circle text-secondary d-inline-flex align-items-center justify-content-center" style="width:22px;height:22px;font-size:13px;" title="Xem cách tính điểm &amp; trọng số">
                <i class="fa-solid fa-circle-info"></i>
              </button>
              <div id="gitEvalInfoBox" class="scv-git-info-popover">
                <div class="fw-bold text-dark pb-1 mb-1 border-bottom d-flex justify-content-between">
                  <span>Cách tính điểm Git</span>
                  <span class="badge bg-secondary bg-opacity-10 text-secondary border">${ev.evalMode === 'ai_deep' ? 'Phân tích AI sâu' : 'Chấm định lượng'}</span>
                </div>
                <div>• Tổng hợp có trọng số từ Top 3–5 dự án công khai chính chủ (40/25/20/8/7%).</div>
                <div>• 4 trụ cột: Tiến trình (25%) · Đóng góp (25%) · Kiến trúc (30%) · Tài liệu (20%).</div>
              </div>
            </div>
          </div>
          <div class="d-flex align-items-baseline gap-2 flex-wrap">
            <span class="fw-bold text-dark" style="font-size:28px;">${viewData.score}</span>
            <span class="text-secondary">/ 100</span>
            <span class="badge bg-primary bg-opacity-10 text-primary border border-primary border-opacity-25">${escHtml(viewData.grade)}</span>
            ${fromCache ? '<span class="badge bg-success bg-opacity-10 text-success border border-success border-opacity-25">Đã lưu 24h</span>' : ''}
          </div>
          ${!viewData.isProfile && viewData.subtitle ? `<div class="text-secondary" style="font-size:11.5px;">${escHtml(viewData.subtitle)}</div>` : ''}
        </div>
        <a href="${escHtml(viewData.url)}" target="_blank" rel="noopener noreferrer" class="btn btn-sm btn-outline-dark fw-semibold">
          <i class="fa-brands ${m.platform === 'gitlab' ? 'fa-gitlab' : 'fa-github'} me-1"></i>${escHtml(viewData.linkLabel)}
        </a>
      </div>
      ${topHtml}
      <div class="d-flex justify-content-between align-items-center mb-2">
        <span class="small fw-bold text-secondary"><i class="fa-solid fa-list-check me-1"></i>Chi tiết 4 trụ cột · 12 tiêu chí con</span>
        <button type="button" id="btnToggleAllGitPillars" class="btn btn-xs btn-outline-secondary py-0 px-2 fw-semibold" style="font-size:11px;" data-expanded="0">
          <i class="fa-solid fa-angles-down me-1"></i>Mở rộng tất cả
        </button>
      </div>
      <div class="row g-2 mb-3 align-items-start">${pillarsHtml}</div>
      ${aiHtml}
      <div class="row g-2">
        ${viewData.strengths.length ? `<div class="col-md-6"><div class="scv-git-pro-box h-100"><div class="fw-bold text-success mb-1"><i class="fa-solid fa-circle-check me-1"></i>Điểm cộng</div><ul class="mb-0 ps-3">${viewData.strengths.map(x => `<li>${escHtml(x)}</li>`).join('')}</ul></div></div>` : ''}
        ${viewData.risks.length ? `<div class="col-md-6"><div class="scv-git-risk-box h-100"><div class="fw-bold text-danger mb-1"><i class="fa-solid fa-triangle-exclamation me-1"></i>${riskHeading}</div><ul class="mb-0 ps-3">${viewData.risks.map(x => `<li>${escHtml(x)}</li>`).join('')}</ul></div></div>` : ''}
      </div>
    `;

    document.getElementById('btnGitEvalInfo')?.addEventListener('click', () => {
      const box = document.getElementById('gitEvalInfoBox');
      if (box) box.style.display = box.style.display === 'none' ? 'block' : 'none';
    });

    const btnToggleAll = document.getElementById('btnToggleAllGitPillars');
    if (btnToggleAll) {
      btnToggleAll.addEventListener('click', () => {
        const expand = btnToggleAll.dataset.expanded !== '1';
        els.result.querySelectorAll('.scv-git-pillar-details').forEach(d => { d.open = expand; });
        btnToggleAll.dataset.expanded = expand ? '1' : '0';
        btnToggleAll.innerHTML = expand
          ? '<i class="fa-solid fa-angles-up me-1"></i>Thu gọn tất cả'
          : '<i class="fa-solid fa-angles-down me-1"></i>Mở rộng tất cả';
      });
    }

    const btnCopyAi = document.getElementById('btnCopyGitAiReview');
    if (btnCopyAi && ai) {
      btnCopyAi.addEventListener('click', async (evt) => {
        evt.preventDefault();
        evt.stopPropagation();
        const lines = [];
        if (ai.executiveSummary) lines.push(`Nhận xét tổng quan: ${ai.executiveSummary}`);
        if (ai.cvConsistencyVerdict) lines.push(`Đối chiếu CV: ${ai.cvConsistencyVerdict}`);
        if (Array.isArray(ai.interviewQuestions) && ai.interviewQuestions.length > 0) {
          lines.push('\nCâu hỏi phỏng vấn xoáy repo:');
          ai.interviewQuestions.forEach((q, idx) => {
            lines.push(`${idx + 1}. ${q.question}${q.reason ? ` (${q.reason})` : ''}`);
          });
        }
        try {
          await navigator.clipboard.writeText(lines.join('\n'));
          const oldHtml = btnCopyAi.innerHTML;
          btnCopyAi.innerHTML = '<i class="fa-solid fa-check me-1"></i>Đã sao chép';
          setTimeout(() => { btnCopyAi.innerHTML = oldHtml; }, 1800);
        } catch { /* bỏ qua nếu trình duyệt chặn clipboard */ }
      });
    }

    els.result.querySelectorAll('.scv-git-view-chip').forEach(btn => {
      btn.addEventListener('click', () => {
        renderResult(state.lastEval, state.lastFromCache, btn.dataset.view || 'profile');
      });
    });
  }

  function updateCandidateBadgesInDom(applicationId, overallScore) {
    if (!applicationId) return;
    document.querySelectorAll(`.js-open-git-eval[data-app-id="${applicationId}"]`).forEach(btn => {
      const scoreClass = overallScore >= 75 ? 'btn-outline-success' : (overallScore >= 50 ? 'btn-outline-warning' : 'btn-outline-danger');
      btn.classList.remove('btn-outline-dark', 'btn-outline-secondary', 'btn-outline-success', 'btn-outline-warning', 'btn-outline-danger');
      btn.classList.add(scoreClass);
      btn.innerHTML = `<i class="fab fa-github me-1"></i>Git: ${overallScore}đ`;
    });
  }

  async function runEvaluation(evalMode, forceRefresh) {
    if (state.busy) return;
    const els = getEls();
    if (!els.modal) return;

    state.busy = true;
    setButtonsDisabled(true);
    if (els.error) els.error.style.display = 'none';
    if (els.result) els.result.innerHTML = '';
    if (els.loadingText) {
      els.loadingText.textContent = evalMode === 'ai_deep'
        ? 'Đang phân tích sâu bằng AI & sinh 3 câu hỏi xoáy repo (~15–20 giây)...'
        : 'Đang quét song song các dự án tiêu biểu (commits, nhánh, contributors, cấu trúc, README)...';
    }
    if (els.loading) els.loading.style.display = 'block';

    try {
      const endpoint = state.mode === 'candidate'
        ? '/Jobs/EvaluateCandidateGit'
        : (state.mode === 'standalone' ? '/Jobs/EvaluateStandaloneGit' : '/api/canvas-studio/git-self-check');

      const body = state.mode === 'candidate'
        ? {
            applicationId: state.applicationId,
            githubUrl: (els.urlInput?.value || '').trim() || null,
            evalMode,
            forceRefresh: !!forceRefresh
          }
        : (state.mode === 'standalone'
            ? {
                githubUrl: (els.urlInput?.value || '').trim() || null,
                evalMode,
                forceRefresh: !!forceRefresh
              }
            : {
                resumeId: state.resumeId,
                githubUrl: (els.urlInput?.value || '').trim() || null,
                evalMode,
                forceRefresh: !!forceRefresh,
                liveCvText: collectStudioLiveText()
              });

      const res = await fetch(endpoint, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          'RequestVerificationToken': getCsrfToken()
        },
        body: JSON.stringify(body)
      });
      const data = await res.json().catch(() => ({}));

      if (!res.ok || !data.success || !data.evaluation) {
        if (data.needManualUrl) setUrlInputLocked(false);
        let errHtml = `<div>${escHtml(data.message || 'Chưa tìm thấy liên kết GitHub/GitLab trong CV. Hãy dán link trực tiếp vào ô phía trên rồi bấm Chấm nhanh.')}</div>`;
        if (Array.isArray(data.availableRepos) && data.availableRepos.length > 0) {
          const btns = data.availableRepos.map(ar =>
            `<button type="button" class="btn btn-sm btn-outline-dark mt-2 me-1 scv-git-pick-single" data-url="${escHtml(ar.url)}" style="font-size:11.5px;">
              <i class="fa-brands fa-github me-1"></i>Chấm riêng dự án: ${escHtml(ar.name)}
            </button>`
          ).join('');
          errHtml += `<div class="mt-1">${btns}</div>`;
        }
        if (els.error) {
          els.error.innerHTML = errHtml;
          els.error.style.display = 'block';
          els.error.querySelectorAll('.scv-git-pick-single').forEach(b => {
            b.addEventListener('click', () => {
              setUrlInputLocked(false);
              if (els.urlInput) els.urlInput.value = b.dataset.url || '';
              runEvaluation('rule_basic', false);
            });
          });
        }
        return;
      }

      if (data.evaluation.githubUrl && els.urlInput) {
        els.urlInput.value = data.evaluation.githubUrl;
      }
      // Khóa ô URL đúng theo link bóc từ CV ứng viên ở chế độ chấm ứng viên (chỉ mở nếu CV chưa có link hoặc ở chế độ độc lập/Studio)
      setUrlInputLocked(state.mode === 'candidate' && data.evaluation.cvHasGitLink === true);

      renderResult(data.evaluation, !!data.fromCache, (data.evaluation.metrics || {}).defaultView || 'profile');

      if (state.mode === 'candidate') {
        updateCandidateBadgesInDom(state.applicationId, data.evaluation.overallScore);
        if (typeof state.onCandidateEvaluated === 'function') {
          state.onCandidateEvaluated(state.applicationId, data.evaluation);
        }
      }
    } catch (err) {
      if (els.error) {
        els.error.textContent = 'Lỗi kết nối khi đánh giá Git: ' + err.message;
        els.error.style.display = 'block';
      }
    } finally {
      state.busy = false;
      setButtonsDisabled(false);
      if (els.loading) els.loading.style.display = 'none';
    }
  }

  function closeModal() {
    const els = getEls();
    if (els.modal) els.modal.style.display = 'none';
  }

  function openForCandidate(opts) {
    const els = getEls();
    if (!els.modal) return;
    state.mode = 'candidate';
    state.applicationId = Number(opts?.applicationId || 0);
    state.candidateName = opts?.candidateName || 'Ứng viên';
    state.onCandidateEvaluated = opts?.onEvaluated || null;

    setUrlInputLocked(false);
    if (els.kicker) els.kicker.innerHTML = '<i class="fa-brands fa-github me-1"></i> Đánh giá GitHub / GitLab ứng viên';
    if (els.title) els.title.textContent = `${state.candidateName} — 4 trụ cột · 12 tiêu chí`;
    if (els.footerHint) els.footerHint.innerHTML = '<i class="fa-solid fa-shield-halved text-primary me-1"></i> Điểm tự động lưu bộ nhớ đệm 24 giờ cho hồ sơ ứng tuyển này.';
    if (els.urlInput) els.urlInput.value = '';
    if (els.error) els.error.style.display = 'none';
    if (els.result) els.result.innerHTML = '';

    els.modal.style.display = 'flex';
    runEvaluation('auto', false);
  }

  function openStandalone() {
    const els = getEls();
    if (!els.modal) return;
    state.mode = 'standalone';
    state.applicationId = 0;
    state.resumeId = 0;
    state.candidateName = '';

    setUrlInputLocked(false);
    if (els.kicker) els.kicker.innerHTML = '<i class="fa-brands fa-github me-1"></i> Đánh giá GitHub / GitLab độc lập';
    if (els.title) els.title.textContent = 'Kiểm tra nhanh bất kỳ kho mã nguồn nào (không ảnh hưởng ứng viên)';
    if (els.footerHint) els.footerHint.innerHTML = '<i class="fa-solid fa-circle-info text-primary me-1"></i> Chế độ kiểm tra độc lập: kết quả tuyệt đối không ghi đè điểm của bất kỳ ứng viên nào.';
    if (els.urlInput) {
      els.urlInput.value = '';
      setTimeout(() => els.urlInput.focus(), 60);
    }
    if (els.error) els.error.style.display = 'none';
    if (els.result) els.result.innerHTML = '';

    els.modal.style.display = 'flex';
  }

  function openForStudio(opts) {
    const els = getEls();
    if (!els.modal) return;
    state.mode = 'studio';
    state.resumeId = Number(opts?.resumeId || global.CANVAS_STUDIO_CONFIG?.resumeId || 0);

    setUrlInputLocked(false);
    if (els.kicker) els.kicker.innerHTML = '<i class="fa-brands fa-github me-1"></i> Tự kiểm tra GitHub / GitLab trước khi nộp CV';
    if (els.title) els.title.textContent = 'Đánh giá 4 trụ cột · 12 tiêu chí (chuẩn Doanh nghiệp)';
    if (els.footerHint) els.footerHint.innerHTML = '<i class="fa-solid fa-lightbulb text-warning me-1"></i> Mẹo: Hoàn thiện README, .gitignore, nhánh feat/fix và commit rõ nghĩa trước khi gửi CV.';

    els.modal.style.display = 'flex';
    if (state.studioCacheEval) {
      renderResult(state.studioCacheEval, true, state.activeView);
    } else {
      runEvaluation('auto', false);
    }
  }

  function bindSharedModalEvents() {
    const els = getEls();
    if (!els.modal || els.modal.dataset.gitBound === '1') return;
    els.modal.dataset.gitBound = '1';

    els.btnClose?.addEventListener('click', closeModal);
    els.btnCancel?.addEventListener('click', closeModal);
    els.modal.addEventListener('click', (e) => { if (e.target === els.modal) closeModal(); });

    els.btnRule?.addEventListener('click', () => runEvaluation('rule_basic', false));
    els.btnDeep?.addEventListener('click', () => runEvaluation('ai_deep', false));
    els.btnRefresh?.addEventListener('click', () => {
      const curMode = (state.lastEval && state.lastEval.evalMode === 'ai_deep') ? 'ai_deep' : 'rule_basic';
      runEvaluation(curMode, true);
    });

    // Tự gắn nút trong Canvas Studio nếu có
    document.getElementById('btnSbGitSelfCheck')?.addEventListener('click', () => {
      openForStudio({ resumeId: global.CANVAS_STUDIO_CONFIG?.resumeId || 0 });
    });

    // Tự gắn nút Đánh giá GitHub độc lập trên thanh công cụ /Jobs/Candidates
    document.getElementById('btnStandaloneGitEval')?.addEventListener('click', () => {
      openStandalone();
    });

    // Tự gắn nút trên /Jobs/Candidates (cả Kanban & Bảng) bằng delegation
    document.addEventListener('click', (e) => {
      const btn = e.target.closest('.js-open-git-eval');
      if (!btn) return;
      e.preventDefault();
      e.stopPropagation();
      openForCandidate({
        applicationId: Number(btn.dataset.appId || 0),
        candidateName: btn.dataset.candidate || 'Ứng viên'
      });
    });
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', bindSharedModalEvents);
  } else {
    bindSharedModalEvents();
  }

  global.SmartCvGitEvalModal = {
    openForCandidate,
    openStandalone,
    openForStudio,
    close: closeModal
  };
})(window);
