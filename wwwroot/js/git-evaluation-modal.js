/**
 * SmartCV — Module dùng chung: git-evaluation-modal.js (Thế hệ 2 — SMARTCV-77, 78 & Phần III 3A)
 * Hỗ trợ:
 *  - Nhà tuyển dụng chấm Git ứng viên trên /Jobs/Candidates (Kanban & Bảng)
 *  - Ứng viên tự kiểm tra GitHub/GitLab trong Canvas Studio (/Resume/Studio) + nút Luyện PV xoáy code
 *  - Khối Tiến trình Commit Evolution 2 cột (4 thẻ 2x2 + biểu đồ cột ngày dd/MM + Stylometry)
 *  - Bằng chứng AST @ Commit SHA (độ phủ kép 70/30, collapsible Kiểm chứng kỹ năng trong code thật)
 *  - Vòng 1 Live Code Săn lỗi Đột biến (3 bước + 4 đáp án A/B/C/D + dòng gốc) & Vòng 2 Tự luận 1-1
 *  - Nút gạt Chế độ PV Live (ẩn ghi chú nội bộ HR khi chia sẻ màn hình)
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
    jobId: 0,
    applicationId: 0,
    candidateName: '',
    busy: false,
    liveInterviewMode: false,
    lastEval: null,
    lastFromCache: false,
    activeView: 'profile',
    studioCacheEval: null,
    onCandidateEvaluated: null
  };

  function canQueueToEnterpriseAssessment() {
    return state.mode === 'candidate'
      && (state.applicationId > 0 || (state.jobId > 0 && state.resumeId > 0))
      && !!global.EnterpriseAssessmentHr;
  }

  function buildEnterpriseHrTarget() {
    return state.applicationId > 0
      ? { applicationId: state.applicationId, jobId: state.jobId || undefined, resumeId: state.resumeId || undefined, candidateName: state.candidateName }
      : { jobId: state.jobId, resumeId: state.resumeId, candidateName: state.candidateName };
  }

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
      btnLiveMode: document.getElementById('btnToggleGitLiveMode'),
      btnExpand: document.getElementById('btnToggleGitModalExpand'),
      dialog: document.querySelector('#modalGitEvaluationShared .scv-git-dialog'),
      btnClose: document.getElementById('btnCloseGitEvalModal'),
      btnCancel: document.getElementById('btnCancelGitEvalModal')
    };
  }

  function applyLiveModeUi() {
    const els = getEls();
    if (els.modal) {
      els.modal.classList.toggle('scv-git-live-mode-active', !!state.liveInterviewMode);
    }
    if (els.btnLiveMode) {
      els.btnLiveMode.classList.toggle('btn-warning', !!state.liveInterviewMode);
      els.btnLiveMode.classList.toggle('text-dark', !!state.liveInterviewMode);
      els.btnLiveMode.classList.toggle('btn-outline-light', !state.liveInterviewMode);
      els.btnLiveMode.innerHTML = state.liveInterviewMode
        ? '<i class="fa-solid fa-eye me-1"></i>PV Live: Đang ẩn ghi chú HR'
        : '<i class="fa-solid fa-eye-slash me-1"></i>Chế độ PV Live';
    }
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

  function renderCommitEvolutionSection(evo, stylometry, auth) {
    if (!evo) return '';
    const paceBadgeCls = evo.paceLevel === 'steady'
      ? 'bg-success-subtle text-success border border-success-subtle'
      : (evo.paceLevel === 'rushed'
          ? 'bg-danger-subtle text-danger border border-danger-subtle'
          : 'bg-warning-subtle text-warning-emphasis border border-warning-subtle');

    const timeline = Array.isArray(evo.dailyTimeline) ? evo.dailyTimeline : [];
    const maxCommits = Math.max(1, ...timeline.map(p => Number(p.commits || 0)));
    const barsHtml = timeline.length > 0
      ? timeline.map(pt => {
          const cnt = Number(pt.commits || 0);
          const pct = Math.max(10, Math.round((cnt / maxCommits) * 74));
          return `<div class="scv-git-evo-bar-col" title="${escHtml(pt.date)}: ${cnt} commit">
            <span class="scv-git-evo-bar-count">${cnt}</span>
            <div class="scv-git-evo-bar-fill" style="height:${pct}px;"></div>
            <span class="scv-git-evo-bar-date">${escHtml(pt.date)}</span>
          </div>`;
        }).join('')
      : '<div class="text-secondary small m-auto">Chưa đủ dữ liệu ngày commit để vẽ biểu đồ.</div>';

    const churnDisplay = evo.churnRatioPct !== null && evo.churnRatioPct !== undefined
      ? `${evo.churnRatioPct}%`
      : '—';
    const churnSub = (evo.sampledAdditions != null && evo.sampledDeletions != null)
      ? `+${evo.sampledAdditions} / -${evo.sampledDeletions} dòng`
      : 'Chưa lấy mẫu diff';

    let styHtml = '';
    if (stylometry && stylometry.summaryNote) {
      const shiftCls = stylometry.styleShiftDetected
        ? 'bg-warning-subtle text-warning-emphasis border-warning-subtle'
        : 'bg-body-tertiary text-secondary';
      styHtml = `<div class="mt-2 p-2 px-3 rounded-3 border small ${shiftCls}">
        <i class="fa-solid fa-fingerprint me-1"></i><strong>Văn phong mã nguồn (Stylometry):</strong> ${escHtml(stylometry.summaryNote)}
      </div>`;
    }

    let authHtml = '';
    if (auth && (auth.maskedSecretCount > 0 || auth.promptInjectionCount > 0 || auth.verdictLevel === 'verify_in_interview')) {
      const aCls = auth.verdictLevel === 'integrity_alert' ? 'alert-danger' : 'alert-warning';
      const sigList = Array.isArray(auth.signals) && auth.signals.length > 0
        ? `<ul class="mb-0 mt-1 ps-3">${auth.signals.map(s => `<li>${escHtml(s)}</li>`).join('')}</ul>`
        : '';
      authHtml = `<div class="alert ${aCls} py-2 px-3 mt-2 mb-0 small">
        <i class="fa-solid fa-shield-halved me-1"></i><strong>${escHtml(auth.verdictLabel || 'Tín hiệu Forensics')}</strong>${sigList}
      </div>`;
    }

    return `<div class="scv-git-card p-3 mb-3">
      <div class="d-flex flex-wrap justify-content-between align-items-center gap-2 mb-2">
        <span class="fw-bold text-dark small"><i class="fa-solid fa-chart-column text-primary me-1"></i>Tiến trình Commit &amp; Độ chi tiết</span>
        <span class="badge ${paceBadgeCls}">${escHtml(evo.paceLabel || '')}</span>
      </div>
      <div class="row g-2 align-items-stretch">
        <div class="col-md-5">
          <div class="row g-2 h-100">
            <div class="col-6">
              <div class="scv-git-evo-metric h-100">
                <div class="text-secondary" style="font-size:10.5px;">Khoảng thời gian</div>
                <div class="fw-bold text-dark fs-6">${evo.projectSpanDays || 0} ngày</div>
                <div class="text-secondary" style="font-size:10px;">${escHtml(evo.firstCommitDate || '')} → ${escHtml(evo.lastCommitDate || '')}</div>
              </div>
            </div>
            <div class="col-6">
              <div class="scv-git-evo-metric h-100">
                <div class="text-secondary" style="font-size:10.5px;">Ngày có commit</div>
                <div class="fw-bold text-dark fs-6">${evo.activeDaysCount || 0} ngày</div>
                <div class="text-secondary" style="font-size:10px;">${evo.totalCommitsSampled || 0} commit gần nhất</div>
              </div>
            </div>
            <div class="col-6">
              <div class="scv-git-evo-metric h-100">
                <div class="text-secondary" style="font-size:10.5px;">Đỉnh đẩy 1 ngày</div>
                <div class="fw-bold ${(evo.peakDaySharePct || 0) >= 80 ? 'text-danger' : 'text-dark'} fs-6">${evo.peakDaySharePct || 0}%</div>
                <div class="text-secondary" style="font-size:10px;">Tối đa ${evo.maxSingleDayCommits || 0} commit/ngày</div>
              </div>
            </div>
            <div class="col-6">
              <div class="scv-git-evo-metric h-100">
                <div class="text-secondary" style="font-size:10.5px;">Tỷ lệ sửa mã (Churn)</div>
                <div class="fw-bold text-dark fs-6">${escHtml(churnDisplay)}</div>
                <div class="text-secondary" style="font-size:10px;">${escHtml(churnSub)}</div>
              </div>
            </div>
          </div>
        </div>
        <div class="col-md-7 d-flex flex-column">
          <div class="scv-git-evo-chart flex-grow-1">${barsHtml}</div>
          <div class="text-secondary mt-1" style="font-size:11px;">${escHtml(evo.summaryNote || '')}</div>
        </div>
      </div>
      ${styHtml}
      ${authHtml}
    </div>`;
  }

  function renderCodeEvidenceCollapsible(codeEv, criteriaSource) {
    if (!codeEv || !Array.isArray(codeEv.skillEvidences) || codeEv.skillEvidences.length === 0) return '';
    const rows = codeEv.skillEvidences.map(sk => {
      const badge = sk.status === 'execution_proof'
        ? '<span class="badge bg-success-subtle text-success border border-success-subtle">Mã thực thi</span>'
        : (sk.status === 'config_only'
            ? '<span class="badge bg-warning-subtle text-warning-emphasis border border-warning-subtle">Chỉ cấu hình</span>'
            : '<span class="badge bg-secondary-subtle text-secondary border">Chưa thấy</span>');
      const ev0 = Array.isArray(sk.evidences) && sk.evidences.length > 0 ? sk.evidences[0] : null;
      const linkHtml = ev0 && ev0.blobUrl
        ? `<a href="${escHtml(ev0.blobUrl)}" target="_blank" rel="noopener noreferrer" class="small text-decoration-none ms-1"><i class="fa-solid fa-up-right-from-square"></i> ${escHtml(ev0.filePath)} (${escHtml(ev0.lineRange)})</a>`
        : '';
      const snipHtml = ev0 && ev0.snippet
        ? `<pre class="scv-git-code-box"><code>${escHtml(ev0.snippet)}</code></pre>`
        : '';
      return `<div class="scv-git-sub-item mb-2">
        <div class="d-flex flex-wrap justify-content-between align-items-center gap-1">
          <div><strong>${escHtml(sk.skill)}</strong> ${badge}${linkHtml}</div>
          <span class="text-secondary" style="font-size:10.5px;">${sk.priority === 'required' ? 'Bắt buộc' : 'Ưu tiên'}</span>
        </div>
        <div class="text-secondary mt-1" style="font-size:11px;">${escHtml(sk.note || '')}</div>
        ${snipHtml}
      </div>`;
    }).join('');

    return `<details class="scv-git-card mb-3">
      <summary class="p-3 fw-bold text-dark d-flex flex-wrap justify-content-between align-items-center gap-2" style="list-style:none;cursor:pointer;font-size:12.5px;">
        <span><i class="fa-solid fa-code text-primary me-1"></i>Kiểm chứng kỹ năng trong code thật <span class="badge bg-primary bg-opacity-10 text-primary border ms-1">${codeEv.executionProvenCount || 0} thực thi · ${codeEv.configOnlyCount || 0} cấu hình · ${codeEv.missingCount || 0} thiếu</span></span>
        <span class="small text-secondary fw-normal">${escHtml(criteriaSource || '')} <i class="fa-solid fa-chevron-down ms-1"></i></span>
      </summary>
      <div class="px-3 pb-3 pt-2 border-top">${rows}</div>
    </details>`;
  }

  function renderLiveCodeChallengesSection(challenges) {
    if (!Array.isArray(challenges) || challenges.length === 0) return '';
    const letters = ['A', 'B', 'C', 'D'];
    const canQueueHr = canQueueToEnterpriseAssessment();
    const cards = challenges.map((ch, idx) => {
      const startLn = Number(ch.startLineNumber || 1);
      const bugIdx = Number(ch.bugLine || 1) - 1;
      const codeLinesHtml = (ch.codeLines || []).map((ln, i) => `
        <div class="scv-git-code-line" data-bug-line="${i === bugIdx ? '1' : '0'}">
          <span class="scv-git-code-ln">${startLn + i}</span>
          <span>${escHtml(ln)}</span>
        </div>`).join('');

      const optsHtml = (ch.options || []).map((opt, oi) => `
        <div class="p-2 rounded-2 border mb-1 small scv-live-opt" data-correct="${oi === ch.correctOptionIndex ? '1' : '0'}">
          <strong>${letters[oi] || (oi + 1)}.</strong> ${escHtml(opt)}
        </div>`).join('');

      return `<div class="scv-git-livecode-card mb-3" data-livecode-idx="${idx}">
        <div class="scv-git-livecode-head d-flex flex-wrap justify-content-between align-items-center gap-2">
          <div class="d-flex flex-wrap align-items-center gap-2 small">
            <span class="badge bg-danger">Vòng 1 · Live Code #${idx + 1}</span>
            <strong class="text-dark">${escHtml(ch.symbolName || ch.filePath)}</strong>
            <span class="text-secondary">${escHtml(ch.repo)}${ch.commitShaShort ? ' @' + escHtml(ch.commitShaShort) : ''} · ${escHtml(ch.filePath)} (${escHtml(ch.lineRange)})</span>
          </div>
          <div class="d-flex align-items-center gap-1">
            ${ch.blobUrl ? `<a href="${escHtml(ch.blobUrl)}" target="_blank" rel="noopener noreferrer" class="btn btn-xs btn-outline-secondary py-0 px-2" style="font-size:11px;"><i class="fa-solid fa-up-right-from-square me-1"></i>Code gốc</a>` : ''}
            ${canQueueHr ? `<button type="button" class="btn btn-xs btn-outline-success py-0 px-2 scv-btn-queue-livecode scv-hr-private-note" data-lc-idx="${idx}" style="font-size:11px;"><i class="fa-solid fa-plus me-1"></i>Lưu vào PV</button>` : ''}
            <button type="button" class="btn btn-xs btn-outline-primary py-0 px-2 scv-btn-reveal-livecode scv-hr-private-note" style="font-size:11px;">
              <i class="fa-solid fa-key me-1"></i>Xem đáp án HR
            </button>
          </div>
        </div>
        <div class="p-3">
          <div class="small text-secondary mb-2">${escHtml(ch.prompt || '')}</div>
          <div class="small fw-semibold text-dark mb-1">Bước 1: Tìm dòng lỗi trong đoạn mã đã tiêm đột biến:</div>
          <div class="scv-git-code-box">${codeLinesHtml}</div>
          <div class="small fw-semibold text-dark mt-3 mb-1">Bước 2: Chọn hậu quả / nguyên nhân kỹ thuật đúng (A/B/C/D):</div>
          <div>${optsHtml}</div>
          <div class="small fw-semibold text-dark mt-2">Bước 3: Viết lại dòng mã sửa chuẩn (so khớp dòng gốc tại &#64;${escHtml(ch.commitShaShort || 'SHA')}).</div>
          <div class="scv-livecode-answer alert alert-success py-2 px-3 mt-2 mb-0 small d-none scv-hr-private-note">
            <div><strong>Đáp án chuẩn (Dòng ${ch.absoluteBugLine || (startLn + bugIdx)} · Phương án ${letters[ch.correctOptionIndex] || 'A'}):</strong></div>
            <div class="mt-1"><strong>Dòng gốc:</strong> <code>${escHtml(ch.originalLine)}</code></div>
            <div><strong>Dòng lỗi:</strong> <code>${escHtml(ch.mutatedLine)}</code></div>
            <div class="mt-1">${escHtml(ch.explanation || '')}</div>
          </div>
        </div>
      </div>`;
    }).join('');

    return `<div class="mb-3">
      <div class="d-flex flex-wrap justify-content-between align-items-center gap-2 mb-2">
        <div class="small fw-bold text-dark"><i class="fa-solid fa-bug text-danger me-1"></i>Vòng 1 · Live Code Săn lỗi Đột biến từ chính mã nguồn ứng viên (${challenges.length} bài)</div>
        ${canQueueHr ? `<button type="button" class="btn btn-xs btn-outline-danger py-0 px-2 fw-semibold scv-btn-queue-all-v1 scv-hr-private-note" style="font-size:11px;"><i class="fa-solid fa-layer-group me-1"></i>Lưu tất cả V1 (${challenges.length})</button>` : ''}
      </div>
      ${cards}
    </div>`;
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
          headCommitShort: found.headCommitShort || '',
          subtitle: `${found.language || 'Khác'} · ${found.commitCount || 0} commit · ${found.branchCount || 0} nhánh · ${found.prCount || 0} PR`,
          url: found.url || ev.githubUrl,
          linkLabel: found.fullName,
          pillars: found.pillars || [],
          strengths: found.highlights || [],
          risks: found.warnings || [],
          codeEvidence: found.codeEvidence || m.codeEvidence || null,
          commitEvolution: found.commitEvolution || m.commitEvolution || null,
          authenticity: found.authenticity || m.authenticity || null
        };
      }
    }

    const ai = ev.aiReview || null;
    if (!viewData) {
      viewData = {
        isProfile: details.length > 0,
        score: (details.length > 0 && m.profileWeightedScore !== undefined) ? m.profileWeightedScore : ev.overallScore,
        grade: (details.length > 0 && m.profileGrade) ? m.profileGrade : ev.grade,
        headCommitShort: m.headCommitShort || '',
        subtitle: m.profileNote || '',
        url: (details.length > 0 && m.profileHtmlUrl) ? m.profileHtmlUrl : (m.repoHtmlUrl || ev.githubUrl),
        linkLabel: (details.length > 0 && m.profileOwner) ? ('github.com/' + m.profileOwner) : (m.evaluatedRepo || 'Mở kho mã nguồn'),
        pillars: (details.length > 0 && Array.isArray(m.profilePillars)) ? m.profilePillars : (m.pillars || []),
        strengths: (ai && Array.isArray(ai.strengths) && ai.strengths.length) ? ai.strengths : (m.profileHighlights || m.highlights || []),
        risks: (ai && Array.isArray(ai.risks) && ai.risks.length) ? ai.risks : (m.profileWarnings || m.warnings || []),
        codeEvidence: m.codeEvidence || null,
        commitEvolution: m.commitEvolution || null,
        authenticity: m.authenticity || null
      };
    }

    if (els.btnLiveMode) {
      els.btnLiveMode.style.display = state.mode === 'studio' ? 'none' : 'inline-flex';
      applyLiveModeUi();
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
          ${escHtml(r.name)}${r.headCommitShort ? ' @' + escHtml(r.headCommitShort) : ''}${r.language ? ' · ' + escHtml(r.language) : ''}${r.inCv ? ' <span class="badge bg-success ms-1">CV</span>' : ''}${r.isPinned ? ' <span class="badge bg-warning text-dark ms-1">Ghim</span>' : ''} · <strong>${r.overallScore}đ</strong>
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

    // 4 Trụ cột · 12 tiêu chí con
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

    // Vòng 2: Nhận xét AI + Điểm mạnh / Cần lưu ý + Câu hỏi Tự luận 1-1 (chỉ gắn code khi citationVerified)
    let aiSummaryHtml = '';
    let round2QuestionsHtml = '';
    if (ai) {
      aiSummaryHtml = `<div class="scv-git-ai-box p-3 mb-3">
        <div class="d-flex flex-wrap justify-content-between align-items-center gap-2 mb-2">
          <span class="fw-bold text-primary"><i class="fa-solid fa-wand-magic-sparkles me-1"></i>Nhận xét AI chuyên sâu</span>
          <div class="d-flex align-items-center gap-2">
            <button type="button" id="btnCopyGitAiReview" class="btn btn-xs btn-outline-primary py-0 px-2 fw-semibold" style="font-size:11px;">
              <i class="fa-regular fa-copy me-1"></i>Sao chép
            </button>
            <span class="small text-secondary">${ev.evaluatedAt ? escHtml(ev.evaluatedAt) : ''}</span>
          </div>
        </div>
        <p class="mb-2 text-dark">${escHtml(ai.executiveSummary)}</p>
        ${ai.cvConsistencyVerdict ? `<div class="scv-git-ai-inner"><strong>Đối chiếu CV:</strong> ${escHtml(ai.cvConsistencyVerdict)}</div>` : ''}
      </div>`;

      const isRecruiterView = state.mode !== 'studio';
      const qsList = isRecruiterView && Array.isArray(ai.interviewQuestions) ? ai.interviewQuestions : [];
      const canQueueHr = canQueueToEnterpriseAssessment();
      if (qsList.length > 0) {
        const qItems = qsList.map((q, qi) => {
          const hasVerifiedCode = q.citationVerified === true && q.codeSnippet;
          const codeHtml = hasVerifiedCode
            ? `<div class="mt-2">
                <div class="d-flex flex-wrap justify-content-between align-items-center gap-1" style="font-size:11px;">
                  <span class="text-secondary"><i class="fa-solid fa-code me-1"></i>${escHtml(q.repo || '')}${q.commitShaShort ? ' @' + escHtml(q.commitShaShort) : ''} · <strong>${escHtml(q.filePath)}</strong> (${escHtml(q.lineRange || '')})</span>
                  ${q.blobUrl ? `<a href="${escHtml(q.blobUrl)}" target="_blank" rel="noopener noreferrer" class="text-decoration-none">Mở dòng gốc <i class="fa-solid fa-up-right-from-square"></i></a>` : ''}
                </div>
                <pre class="scv-git-code-box"><code>${escHtml(q.codeSnippet)}</code></pre>
              </div>`
            : '';
          return `<div class="scv-git-ai-inner mb-2">
            <div class="d-flex justify-content-between align-items-start gap-2">
              <div class="fw-bold text-dark">${qi + 1}. ${escHtml(q.question)}</div>
              ${canQueueHr ? `<button type="button" class="btn btn-xs btn-outline-primary py-0 px-2 flex-shrink-0 scv-btn-queue-v2 scv-hr-private-note" data-q-idx="${qi}" style="font-size:11px;"><i class="fa-solid fa-plus me-1"></i>Lưu vào PV</button>` : ''}
            </div>
            ${codeHtml}
            ${q.reason ? `<div class="text-secondary fst-italic mt-1 scv-hr-private-note" style="font-size:11px;"><i class="fa-solid fa-bullseye me-1"></i>Mục đích kiểm chứng: ${escHtml(q.reason)}</div>` : ''}
            ${q.expectedInsight ? `<div class="text-success mt-1 scv-hr-private-note" style="font-size:11px;"><i class="fa-solid fa-ear-listen me-1"></i>Ý cốt lõi cần lắng nghe: ${escHtml(q.expectedInsight)}</div>` : ''}
          </div>`;
        }).join('');
        round2QuestionsHtml = `<div class="scv-git-card p-3 mb-3">
          <div class="d-flex flex-wrap justify-content-between align-items-center gap-2 mb-2">
            <div class="small fw-bold text-dark"><i class="fa-solid fa-comments text-primary me-1"></i>Vòng 2 · Câu hỏi Tự luận 1-1 xoáy trực tiếp vào mã nguồn (${qsList.length} câu)</div>
            ${canQueueHr ? `<button type="button" class="btn btn-xs btn-outline-primary py-0 px-2 fw-semibold scv-btn-queue-all-v2 scv-hr-private-note" style="font-size:11px;"><i class="fa-solid fa-layer-group me-1"></i>Lưu tất cả V2 (${qsList.length})</button>` : ''}
          </div>
          ${qItems}
        </div>`;
      }
    }

    const codeEv = viewData.codeEvidence;
    const covBadges = codeEv && (codeEv.criteriaCount > 0 || codeEv.filesAnalyzed > 0)
      ? `<span class="badge bg-success-subtle text-success border border-success-subtle" title="Độ phủ mã thực thi công thức 70/30 (không tính khai báo config)">Mã thực thi: ${codeEv.executionCoveragePct ?? 0}%</span>
         <span class="badge bg-info-subtle text-info border border-info-subtle" title="Tổng độ phủ gồm cả khai báo/cấu hình">Hiện diện: ${codeEv.techPresencePct ?? 0}%</span>`
      : '';

    // Chế độ sinh viên tự chấm trong Studio chỉ hiển thị điểm & góp ý cải thiện (không hiện Live Code / câu hỏi PV của HR)
    const isRecruiterEval = state.mode !== 'studio';
    const canQueueAllBanner = canQueueToEnterpriseAssessment();
    const totalQueueableCount = (Array.isArray(codeEv?.liveCodeChallenges) ? codeEv.liveCodeChallenges.length : 0)
      + (Array.isArray(ai?.interviewQuestions) ? ai.interviewQuestions.length : 0);
    const hrQuickQueueBannerBtns = canQueueAllBanner
      ? `${totalQueueableCount > 0
          ? `<button type="button" class="btn btn-sm btn-success fw-semibold scv-btn-queue-all-both scv-hr-private-note">
               <i class="fa-solid fa-layer-group me-1"></i>Lưu tất cả vào PV (${totalQueueableCount})
             </button>`
          : ''}
         <button type="button" class="btn btn-sm btn-outline-primary fw-semibold scv-btn-open-ea-from-git scv-hr-private-note">
           <i class="fa-solid fa-clipboard-list me-1"></i>Mở Đề PV Online
         </button>`
      : '';
    const studioPracticeBtn = '';

    const riskHeading = state.mode === 'studio' ? 'Cần cải thiện trước khi nộp CV' : 'Điểm cần lưu ý / xác minh thêm';

    els.result.innerHTML = `
      <div class="scv-git-score-banner d-flex flex-wrap justify-content-between align-items-center gap-2 mb-3">
        <div class="flex-grow-1">
          <div class="d-flex align-items-center gap-1 position-relative">
            <span class="text-secondary fw-semibold" style="font-size:11px;text-transform:uppercase;">${viewData.isProfile ? 'Tổng điểm Hồ sơ GitHub' : 'Điểm dự án'}</span>
            ${viewData.headCommitShort ? `<span class="badge bg-dark text-info ms-1" style="font-size:10px;">@${escHtml(viewData.headCommitShort)}</span>` : ''}
            <div class="position-relative d-inline-flex align-items-center">
              <button type="button" id="btnGitEvalInfo" class="btn btn-sm p-0 rounded-circle text-secondary d-inline-flex align-items-center justify-content-center" style="width:22px;height:22px;font-size:13px;" title="Xem cách tính điểm &amp; trọng số">
                <i class="fa-solid fa-circle-info"></i>
              </button>
              <div id="gitEvalInfoBox" class="scv-git-info-popover">
                <div class="fw-bold text-dark pb-1 mb-1 border-bottom d-flex justify-content-between">
                  <span>Cách tính điểm Git Gen-2</span>
                  <span class="badge bg-secondary bg-opacity-10 text-secondary border">${ev.evalMode === 'ai_deep' ? 'Phân tích AI sâu' : 'Chấm định lượng'}</span>
                </div>
                <div>• Top 3–5 dự án chính chủ (40/25/20/8/7%) khóa tại Commit SHA bất biến.</div>
                <div>• 4 trụ cột: Tiến trình (25%) · Đóng góp (25%) · Kiến trúc (30%) · Tài liệu (20%).</div>
                <div>• Độ phủ kép 70/30 tách bạch Mã thực thi (AST) vs Khai báo cấu hình.</div>
              </div>
            </div>
          </div>
          <div class="d-flex align-items-baseline gap-2 flex-wrap">
            <span class="fw-bold text-dark" style="font-size:28px;">${viewData.score}</span>
            <span class="text-secondary">/ 100</span>
            <span class="badge bg-primary bg-opacity-10 text-primary border border-primary border-opacity-25">${escHtml(viewData.grade)}</span>
            ${covBadges}
            ${fromCache ? '<span class="badge bg-success bg-opacity-10 text-success border border-success border-opacity-25">Đã lưu 24h</span>' : ''}
          </div>
          ${!viewData.isProfile && viewData.subtitle ? `<div class="text-secondary" style="font-size:11.5px;">${escHtml(viewData.subtitle)}</div>` : ''}
        </div>
        <div class="d-flex flex-wrap gap-2">
          ${studioPracticeBtn}
          ${hrQuickQueueBannerBtns}
          <a href="${escHtml(viewData.url)}" target="_blank" rel="noopener noreferrer" class="btn btn-sm btn-outline-dark fw-semibold">
            <i class="fa-brands ${m.platform === 'gitlab' ? 'fa-gitlab' : 'fa-github'} me-1"></i>${escHtml(viewData.linkLabel)}
          </a>
        </div>
      </div>

      ${topHtml}
      ${renderCommitEvolutionSection(viewData.commitEvolution, codeEv?.stylometry, viewData.authenticity)}

      <div class="d-flex justify-content-between align-items-center mb-2">
        <span class="small fw-bold text-secondary"><i class="fa-solid fa-list-check me-1"></i>Chi tiết 4 trụ cột · 12 tiêu chí con</span>
        <button type="button" id="btnToggleAllGitPillars" class="btn btn-xs btn-outline-secondary py-0 px-2 fw-semibold" style="font-size:11px;" data-expanded="0">
          <i class="fa-solid fa-angles-down me-1"></i>Mở rộng tất cả
        </button>
      </div>
      <div class="row g-2 mb-3 align-items-start">${pillarsHtml}</div>

      ${aiSummaryHtml}
      <div class="row g-2 mb-3">
        ${viewData.strengths.length ? `<div class="col-md-6"><div class="scv-git-pro-box h-100"><div class="fw-bold text-success mb-1"><i class="fa-solid fa-circle-check me-1"></i>Điểm cộng</div><ul class="mb-0 ps-3">${viewData.strengths.map(x => `<li>${escHtml(x)}</li>`).join('')}</ul></div></div>` : ''}
        ${viewData.risks.length ? `<div class="col-md-6"><div class="scv-git-risk-box h-100"><div class="fw-bold text-danger mb-1"><i class="fa-solid fa-triangle-exclamation me-1"></i>${riskHeading}</div><ul class="mb-0 ps-3">${viewData.risks.map(x => `<li>${escHtml(x)}</li>`).join('')}</ul></div></div>` : ''}
      </div>

      ${renderCodeEvidenceCollapsible(codeEv, m.criteriaSource)}
      ${isRecruiterEval ? renderLiveCodeChallengesSection(codeEv?.liveCodeChallenges) : ''}
      ${isRecruiterEval ? round2QuestionsHtml : ''}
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

    // Nút xem đáp án HR cho từng bài Live Code Đột biến
    els.result.querySelectorAll('.scv-btn-reveal-livecode').forEach(btn => {
      btn.addEventListener('click', () => {
        const card = btn.closest('.scv-git-livecode-card');
        if (!card) return;
        const ans = card.querySelector('.scv-livecode-answer');
        const showing = ans && !ans.classList.contains('d-none');
        if (ans) ans.classList.toggle('d-none', showing);
        card.querySelectorAll('.scv-git-code-line[data-bug-line="1"]').forEach(ln => ln.classList.toggle('is-bug-highlight', !showing));
        card.querySelectorAll('.scv-live-opt[data-correct="1"]').forEach(opt => {
          opt.classList.toggle('border-success', !showing);
          opt.classList.toggle('bg-success', !showing);
          opt.classList.toggle('bg-opacity-10', !showing);
        });
        btn.innerHTML = showing
          ? '<i class="fa-solid fa-key me-1"></i>Xem đáp án HR'
          : '<i class="fa-solid fa-eye-slash me-1"></i>Ẩn đáp án';
      });
    });

    // Nút gom đề PV Online Doanh nghiệp (Vòng 1 Live Code & Vòng 2 Tự luận 1-1 — hỗ trợ cả /Jobs/Candidates lẫn /SmartMatch)
    if (canQueueToEnterpriseAssessment()) {
      const hrTarget = buildEnterpriseHrTarget();
      const liveChallenges = Array.isArray(codeEv?.liveCodeChallenges) ? codeEv.liveCodeChallenges : [];
      const v2Questions = Array.isArray(ai?.interviewQuestions) ? ai.interviewQuestions : [];

      const mapLiveCodeItem = (ch) => ({
        sourceType: 'github_live_code',
        roundType: 'live_code',
        topic: `${ch.symbolName || ch.filePath} (${ch.matchedSkill || 'Live Code'})`,
        questionText: ch.prompt || `Tìm và sửa lỗi đột biến trong ${ch.filePath} (${ch.lineRange})`,
        payload: ch
      });

      const mapV2Item = (q) => ({
        sourceType: 'github_qa',
        roundType: 'star_qa',
        topic: q.filePath ? `Xoáy code: ${q.filePath}` : 'Phỏng vấn dự án GitHub',
        questionText: q.question,
        payload: q.citationVerified === true ? {
          repo: q.repo,
          commitShaShort: q.commitShaShort,
          filePath: q.filePath,
          symbolName: q.symbolName,
          lineRange: q.lineRange,
          blobUrl: q.blobUrl,
          codeSnippet: q.codeSnippet,
          expectedInsight: q.expectedInsight || ''
        } : { expectedInsight: q.expectedInsight || '' }
      });

      els.result.querySelectorAll('.scv-btn-queue-livecode').forEach(btn => {
        btn.addEventListener('click', () => {
          const ch = liveChallenges[Number(btn.dataset.lcIdx)];
          if (ch) global.EnterpriseAssessmentHr.addSingleQuestion(hrTarget, mapLiveCodeItem(ch), btn);
        });
      });

      els.result.querySelector('.scv-btn-queue-all-v1')?.addEventListener('click', (e) => {
        global.EnterpriseAssessmentHr.addBatchQuestions(hrTarget, liveChallenges.map(mapLiveCodeItem), e.currentTarget);
      });

      els.result.querySelectorAll('.scv-btn-queue-v2').forEach(btn => {
        btn.addEventListener('click', () => {
          const q = v2Questions[Number(btn.dataset.qIdx)];
          if (q) global.EnterpriseAssessmentHr.addSingleQuestion(hrTarget, mapV2Item(q), btn);
        });
      });

      els.result.querySelector('.scv-btn-queue-all-v2')?.addEventListener('click', (e) => {
        global.EnterpriseAssessmentHr.addBatchQuestions(hrTarget, v2Questions.map(mapV2Item), e.currentTarget);
      });

      els.result.querySelector('.scv-btn-queue-all-both')?.addEventListener('click', (e) => {
        const allItems = [
          ...liveChallenges.map(mapLiveCodeItem),
          ...v2Questions.map(mapV2Item)
        ];
        global.EnterpriseAssessmentHr.addBatchQuestions(hrTarget, allItems, e.currentTarget);
      });

      els.result.querySelector('.scv-btn-open-ea-from-git')?.addEventListener('click', () => {
        closeModal();
        global.EnterpriseAssessmentHr.openModal(hrTarget);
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
        if (state.mode !== 'studio' && Array.isArray(ai.interviewQuestions) && ai.interviewQuestions.length > 0) {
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
        } catch { /* bỏ qua */ }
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
      if (state.mode === 'studio') {
        els.loadingText.textContent = evalMode === 'ai_deep'
          ? 'Đang quét mã nguồn & gọi AI nhận xét hồ sơ GitHub (~15–20 giây)...'
          : 'Đang quét song song các dự án tiêu biểu & tính điểm 4 trụ cột · 12 tiêu chí...';
      } else {
        els.loadingText.textContent = evalMode === 'ai_deep'
          ? 'Đang quét AST @SHA, sinh Live Code & gọi AI phân tích sâu (~15–20 giây)...'
          : 'Đang quét song song các dự án tiêu biểu, trích AST @SHA & tính Tiến trình Commit...';
      }
    }
    if (els.loading) els.loading.style.display = 'block';

    try {
      const endpoint = state.mode === 'candidate'
        ? '/Jobs/EvaluateCandidateGit'
        : (state.mode === 'standalone' ? '/Jobs/EvaluateStandaloneGit' : '/api/canvas-studio/git-self-check');

      const body = state.mode === 'candidate'
        ? {
            applicationId: state.applicationId || 0,
            jobId: state.jobId || null,
            resumeId: state.resumeId || null,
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
        let fallbackMsg = 'Chưa tìm thấy liên kết GitHub/GitLab trong CV. Hãy dán link trực tiếp vào ô phía trên rồi bấm Chấm nhanh.';
        if (res.status === 404) {
          fallbackMsg = 'Chức năng chấm GitHub hiện đang tạm ngưng hoặc chưa được bật trên máy chủ.';
        } else if (res.status === 403 || res.status === 429) {
          fallbackMsg = 'GitHub API đang tạm hết hạn mức truy vấn (60 lượt/giờ khi chưa có Token). Vui lòng thử lại sau ít phút hoặc bổ sung GitHub PAT tại trang Cấu hình AI của Admin.';
        } else if (res.status >= 500) {
          fallbackMsg = 'Dịch vụ phân tích GitHub/AI hiện đang tạm gián đoạn. Vui lòng thử lại sau ít phút.';
        }
        let errHtml = `<div><i class="fa-solid fa-circle-exclamation me-1"></i>${escHtml(data.message || fallbackMsg)}</div>`;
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
        els.error.innerHTML = `<i class="fa-solid fa-triangle-exclamation me-1"></i>Chức năng đánh giá GitHub hiện không thể kết nối tới máy chủ hoặc đang tạm gián đoạn (${escHtml(err?.message || 'Lỗi mạng')}). Vui lòng kiểm tra kết nối và thử lại sau.`;
        els.error.style.display = 'block';
      }
    } finally {
      state.busy = false;
      setButtonsDisabled(false);
      if (els.loading) els.loading.style.display = 'none';
    }
  }

  function setModalExpanded(expanded) {
    const els = getEls();
    if (!els.dialog) return;
    els.dialog.classList.toggle('is-modal-expanded', !!expanded);
    if (els.btnExpand) {
      els.btnExpand.innerHTML = expanded
        ? '<i class="fa-solid fa-compress me-1"></i>Thu gọn'
        : '<i class="fa-solid fa-expand me-1"></i>Mở rộng';
      els.btnExpand.title = expanded ? 'Thu gọn hộp thoại về kích thước chuẩn' : 'Mở rộng hộp thoại tối đa màn hình';
    }
  }

  function closeModal() {
    const els = getEls();
    if (els.modal) els.modal.style.display = 'none';
    setModalExpanded(false);
  }

  function openForCandidate(opts) {
    const els = getEls();
    if (!els.modal) return;
    state.mode = 'candidate';
    state.applicationId = Number(opts?.applicationId || 0);
    state.jobId = Number(opts?.jobId || 0);
    state.resumeId = Number(opts?.resumeId || 0);
    state.candidateName = opts?.candidateName || 'Ứng viên';
    state.onCandidateEvaluated = opts?.onEvaluated || null;
    state.liveInterviewMode = false;

    setUrlInputLocked(false);
    if (els.kicker) els.kicker.innerHTML = '<i class="fa-brands fa-github me-1"></i> Đánh giá GitHub / GitLab ứng viên · Gen-2 (AST @SHA)';
    if (els.title) els.title.textContent = `${state.candidateName} — 4 trụ cột · Tiến trình & Live Code`;
    if (els.footerHint) els.footerHint.innerHTML = '<i class="fa-solid fa-shield-halved text-primary me-1"></i> Tự động khóa Commit SHA, lưu cache 24h và hỗ trợ Chế độ PV Live khi chia sẻ màn hình.';
    if (els.urlInput) els.urlInput.value = '';
    if (els.error) els.error.style.display = 'none';
    if (els.result) els.result.innerHTML = '';
    els.modal.style.display = 'flex';
    runEvaluation('auto', false);
  }

  function openStandalone(opts) {
    const els = getEls();
    if (!els.modal) return;
    state.mode = 'standalone';
    state.applicationId = 0;
    state.candidateName = opts?.label || 'Kiểm tra Git độc lập';
    state.liveInterviewMode = false;

    setUrlInputLocked(false);
    if (els.kicker) els.kicker.innerHTML = '<i class="fa-brands fa-github me-1"></i> Chấm GitHub / GitLab độc lập · Gen-2';
    if (els.title) els.title.textContent = '4 trụ cột · AST @SHA · Commit Evolution & Live Code';
    if (els.footerHint) els.footerHint.innerHTML = '<i class="fa-solid fa-lightbulb text-warning me-1"></i> Dán link GitHub Profile (tối thiểu 3 repo) hoặc link 1 repo cụ thể rồi bấm Chấm nhanh.';
    if (els.urlInput) els.urlInput.value = opts?.initialUrl || '';
    if (els.error) els.error.style.display = 'none';
    if (els.result) els.result.innerHTML = '';
    els.modal.style.display = 'flex';
    if (opts?.initialUrl) runEvaluation('auto', false);
  }

  function openForStudio(opts) {
    const els = getEls();
    if (!els.modal) return;
    state.mode = 'studio';
    state.resumeId = Number(opts?.resumeId || global.CanvasStudio?.appState?.resumeId || 0);
    state.liveInterviewMode = false;

    setUrlInputLocked(false);
    if (els.kicker) els.kicker.innerHTML = '<i class="fa-brands fa-github me-1"></i> Tự chấm điểm GitHub / GitLab';
    if (els.title) els.title.textContent = '4 trụ cột · 12 tiêu chí · Tiến trình Commit & Kiểm chứng mã nguồn';
    if (els.footerHint) els.footerHint.innerHTML = '<i class="fa-solid fa-lightbulb text-warning me-1"></i> Hoàn thiện README, .gitignore, chia nhánh đều và kiểm thử để nâng điểm kỹ thuật.';
    if (els.error) els.error.style.display = 'none';
    els.modal.style.display = 'flex';

    if (state.studioCacheEval) {
      if (els.urlInput && state.studioCacheEval.githubUrl) els.urlInput.value = state.studioCacheEval.githubUrl;
      renderResult(state.studioCacheEval, true, state.activeView || 'profile');
      return;
    }

    if (els.result) els.result.innerHTML = '';
    runEvaluation('auto', false);
  }

  function bindEvents() {
    const els = getEls();
    if (!els.modal || els.modal.dataset.scvGitBound === '1') return;
    els.modal.dataset.scvGitBound = '1';

    els.btnClose?.addEventListener('click', closeModal);
    els.btnCancel?.addEventListener('click', closeModal);
    els.modal.addEventListener('click', (e) => {
      if (e.target === els.modal) closeModal();
    });
    document.addEventListener('keydown', (e) => {
      if (e.key === 'Escape' && els.modal.style.display === 'flex') closeModal();
    });

    els.btnRule?.addEventListener('click', () => runEvaluation('rule_basic', false));
    els.btnDeep?.addEventListener('click', () => runEvaluation('ai_deep', false));
    els.btnRefresh?.addEventListener('click', () => runEvaluation('rule_basic', true));
    els.btnLiveMode?.addEventListener('click', () => {
      state.liveInterviewMode = !state.liveInterviewMode;
      applyLiveModeUi();
    });
    els.btnExpand?.addEventListener('click', () => {
      const isExp = els.dialog?.classList.contains('is-modal-expanded');
      setModalExpanded(!isExp);
    });

    // Nối nút mở hộp thoại Chấm Git trong Canvas Studio & trang Danh sách Ứng viên (/Jobs/Candidates)
    document.getElementById('btnSbGitSelfCheck')?.addEventListener('click', () => {
      openForStudio({ resumeId: global.CanvasStudio?.appState?.resumeId || global.CANVAS_STUDIO_CONFIG?.resumeId || 0 });
    });
    document.getElementById('btnStandaloneGitEval')?.addEventListener('click', () => {
      openStandalone();
    });
    document.addEventListener('click', (e) => {
      const btn = e.target.closest('.js-open-git-eval');
      if (!btn) return;
      e.preventDefault();
      openForCandidate({
        applicationId: Number(btn.dataset.appId || 0),
        jobId: Number(btn.dataset.jobId || 0),
        resumeId: Number(btn.dataset.resumeId || 0),
        candidateName: btn.dataset.candidate || 'Ứng viên'
      });
    });
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', bindEvents);
  } else {
    bindEvents();
  }

  global.SmartCvGitEvalModal = {
    openForCandidate,
    openStandalone,
    openForStudio,
    closeModal,
    runEvaluation
  };
})(window);
