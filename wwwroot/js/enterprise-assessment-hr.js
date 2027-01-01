/**
 * SmartCV PHẦN IV (4D) — Module Quản lý Đề Phỏng vấn Online Doanh nghiệp dành cho HR
 * Dùng chung cho /Jobs/Candidates (Kanban & Bảng), /SmartMatch và Modal Chấm Git Gen-2.
 */
(function (global) {
  'use strict';

  const state = {
    applicationId: null,
    jobId: null,
    resumeId: null,
    candidateName: '',
    draft: null,
    latestSubmitted: null,
    adminPolicy: { maxOutCount: 3, maxOutSeconds: 30 }
  };

  function esc(v) {
    return String(v ?? '').replace(/[&<>"']/g, c => ({
      '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
    }[c]));
  }

  function getCsrfToken() {
    return document.querySelector('#antiForgeryForm input[name="__RequestVerificationToken"]')?.value
      || document.querySelector('#gitEvalCsrfHolder input[name="__RequestVerificationToken"]')?.value
      || document.querySelector('meta[name="csrf-token"]')?.getAttribute('content')
      || document.querySelector('input[name="__RequestVerificationToken"]')?.value
      || (typeof global.getSmartCvCsrfToken === 'function' ? global.getSmartCvCsrfToken() : '')
      || '';
  }

  function showModalAlert(msg, tone = 'success') {
    const el = document.getElementById('eaHrToastAlert');
    if (!el) return;
    el.className = `alert alert-${tone} py-2 px-3 small mb-3`;
    el.textContent = msg;
    el.classList.remove('d-none');
    clearTimeout(el._t);
    el._t = setTimeout(() => el.classList.add('d-none'), 5000);
  }

  function updateCandidatePvBadges(target, assessment) {
    if (!target || !target.applicationId || !assessment) return;
    const total = Number(assessment.totalQuestions || 0);
    const status = assessment.status || 'draft';
    document.querySelectorAll(`.js-open-ea-modal[data-app-id="${target.applicationId}"]`).forEach(btn => {
      if (status === 'submitted' || status === 'disqualified') {
        btn.innerHTML = `<i class="fas fa-shield-alt me-1"></i>PV: ${assessment.overallScore ?? 0}đ`;
      } else if (status === 'sent' || status === 'in_progress') {
        btn.innerHTML = `<i class="fas fa-paper-plane me-1"></i>PV đã gửi (${total})`;
      } else {
        btn.innerHTML = `<i class="fas fa-clipboard-list me-1"></i>PV Online (${total})`;
      }
    });
  }

  function renderQuestionCard(q) {
    const p = q.payload || {};
    const srcMap = {
      github_live_code: 'GitHub Live Code',
      github_qa: 'Xoáy Code GitHub',
      cv_deep: 'Đào sâu CV',
      hr_custom: 'HR tự thêm'
    };
    const srcLabel = srcMap[q.sourceType] || q.sourceType;
    let detailHtml = '';
    if (q.roundType === 'live_code' && Array.isArray(p.codeLines)) {
      detailHtml = `
        <div class="mt-2 small">
          <div class="text-muted mb-1"><i class="fab fa-github me-1"></i>${esc(p.repo || '')} ${p.commitShaShort ? '@' + esc(p.commitShaShort) : ''} · ${esc(p.filePath || '')} (${esc(p.lineRange || '')})</div>
          <pre class="p-2 rounded bg-dark text-light mb-1" style="font-size:11px;max-height:140px;overflow:auto;"><code>${esc(p.codeLines.join('\n'))}</code></pre>
          <div class="text-success"><strong>Dòng lỗi #${p.bugLine || 1}:</strong> <code>${esc(p.mutatedLine || '')}</code> → <strong>Gốc:</strong> <code>${esc(p.originalLine || '')}</code></div>
        </div>`;
    } else if (q.roundType === 'quiz' && Array.isArray(p.options)) {
      const letters = ['A', 'B', 'C', 'D'];
      detailHtml = `<ul class="small mt-2 mb-0 ps-3">${p.options.map((o, i) => `<li class="${i === p.correctOptionIndex ? 'fw-bold text-success' : ''}">${letters[i]}. ${esc(o)}${i === p.correctOptionIndex ? ' ✓' : ''}</li>`).join('')}</ul>`;
    } else if (p.codeSnippet) {
      detailHtml = `<pre class="p-2 mt-2 rounded bg-dark text-light mb-0" style="font-size:11px;max-height:130px;overflow:auto;"><code>${esc(p.codeSnippet)}</code></pre>`;
    } else if (p.expectedInsight) {
      detailHtml = `<div class="small text-muted mt-2"><strong>Ý cần kiểm chứng:</strong> ${esc(p.expectedInsight)}</div>`;
    }

    return `
      <div class="ea-hr-qcard" data-qid="${q.id}">
        <div class="d-flex justify-content-between align-items-start gap-2">
          <div class="min-w-0 flex-grow-1">
            <div class="d-flex flex-wrap align-items-center gap-1 mb-1">
              <span class="badge bg-secondary-subtle text-secondary border" style="font-size:0.68rem;">${esc(q.roundTypeLabel)}</span>
              <span class="badge bg-info-subtle text-info border border-info-subtle" style="font-size:0.68rem;">${esc(srcLabel)}</span>
              ${q.topic ? `<span class="small text-muted text-truncate" style="max-width:220px;">· ${esc(q.topic)}</span>` : ''}
            </div>
            <div class="small fw-semibold text-dark">${esc(q.questionText)}</div>
          </div>
          <div class="d-flex align-items-center gap-1 flex-shrink-0">
            ${detailHtml ? `<button type="button" class="btn btn-xs btn-outline-secondary py-0 px-2 js-ea-toggle-detail" style="font-size:11px;">Xem</button>` : ''}
            <button type="button" class="btn btn-xs btn-outline-danger py-0 px-2 js-ea-remove-q" data-qid="${q.id}" title="Xóa khỏi hàng đợi" style="font-size:11px;"><i class="fas fa-trash"></i></button>
          </div>
        </div>
        ${detailHtml ? `<div class="js-ea-detail-box d-none">${detailHtml}</div>` : ''}
      </div>`;
  }

  function renderComposeView() {
    const draft = state.draft;
    const qs = Array.isArray(draft?.questions) ? draft.questions : [];
    const r1 = qs.filter(q => q.roundNumber === 1);
    const r2 = qs.filter(q => q.roundNumber === 2);

    const r1El = document.getElementById('eaHrR1List');
    const r2El = document.getElementById('eaHrR2List');
    const r1Cnt = document.getElementById('eaHrR1Count');
    const r2Cnt = document.getElementById('eaHrR2Count');
    const draftBadge = document.getElementById('eaHrDraftCountBadge');
    const sendBtn = document.getElementById('btnEaHrSendAssessment');
    const titleInp = document.getElementById('eaHrTitleInput');
    const minInp = document.getElementById('eaHrMinutesInput');
    const policyEl = document.getElementById('eaHrAdminPolicyNote');

    if (r1Cnt) r1Cnt.textContent = `${r1.length} câu`;
    if (r2Cnt) r2Cnt.textContent = `${r2.length} câu`;
    if (draftBadge) draftBadge.textContent = String(qs.length);
    if (r1El) r1El.innerHTML = r1.length > 0 ? r1.map(renderQuestionCard).join('') : '<div class="small text-muted fst-italic py-1">Chưa có câu Vòng 1 (sẽ tự bỏ qua vòng này nếu để trống).</div>';
    if (r2El) r2El.innerHTML = r2.length > 0 ? r2.map(renderQuestionCard).join('') : '<div class="small text-muted fst-italic py-1">Chưa có câu Vòng 2. Hãy gom từ GitHub, AI sâu CV hoặc tự thêm bên dưới.</div>';
    if (sendBtn) sendBtn.disabled = qs.length === 0;
    if (titleInp && draft?.title && !titleInp.dataset.dirty) titleInp.value = draft.title;
    if (minInp && draft?.timeLimitMinutes) minInp.value = draft.timeLimitMinutes;
    if (policyEl && state.adminPolicy) {
      policyEl.textContent = `Tối đa ${state.adminPolicy.maxOutCount} lần rời màn hình · Mỗi lần tối đa ${state.adminPolicy.maxOutSeconds} giây · Giám sát Camera 7 lớp & Fullscreen liên tục cả 2 vòng.`;
    }
  }

  function renderReportView() {
    const body = document.getElementById('eaHrReportBody');
    const badge = document.getElementById('eaHrReportStatusBadge');
    const a = state.latestSubmitted;
    if (!body) return;

    if (!a) {
      if (badge) { badge.className = 'badge bg-secondary ms-1'; badge.textContent = 'Chưa gửi'; }
      body.innerHTML = `<div class="text-center py-5 text-muted small">
        <i class="fas fa-inbox fa-2x mb-2 opacity-50"></i>
        <div>Chưa có đề Phỏng vấn Online nào được phát hành cho ứng viên này. Hãy soạn và phát hành ở tab bên cạnh.</div>
      </div>`;
      return;
    }

    const statusLabelMap = {
      sent: ['bg-info text-dark', 'Đã gửi'],
      in_progress: ['bg-warning text-dark', 'Đang làm'],
      submitted: ['bg-success', `Đã nộp · ${a.overallScore ?? 0}đ`],
      disqualified: ['bg-danger', 'Khóa gian lận']
    };
    const [bCls, bTxt] = statusLabelMap[a.status] || ['bg-secondary', a.status];
    if (badge) { badge.className = `badge ${bCls} ms-1`; badge.textContent = bTxt; }

    const verdictBadge = a.integrityVerdict === 'clean'
      ? '<span class="badge bg-success">Sạch (Clean)</span>'
      : (a.integrityVerdict === 'warning'
          ? '<span class="badge bg-warning text-dark">Cần lưu ý (Warning)</span>'
          : '<span class="badge bg-danger">Rủi ro cao (High Risk)</span>');

    const logs = Array.isArray(a.proctoringLogs) ? a.proctoringLogs : [];
    const snaps = Array.isArray(a.violationSnapshots) ? a.violationSnapshots : [];
    const qs = Array.isArray(a.questions) ? a.questions : [];
    const takeUrl = `/EnterpriseAssessment/Take/${a.id}`;

    body.innerHTML = `
      <div class="d-flex flex-wrap justify-content-between align-items-center gap-2 mb-3 p-3 rounded-3 border bg-body-tertiary">
        <div>
          <div class="fw-bold">${esc(a.title)} <span class="badge ${bCls} ms-1">${esc(bTxt)}</span></div>
          <div class="small text-muted">Gửi lúc: ${esc(a.sentAt || '—')} · Nộp lúc: ${esc(a.submittedAt || 'Chưa nộp')} · Hạn: ${esc(a.expiresAt || '—')}${a.submitReason ? ` · Lý do: <code>${esc(a.submitReason)}</code>` : ''}</div>
        </div>
        <div class="d-flex gap-2">
          <button type="button" class="btn btn-sm btn-outline-primary rounded-pill js-copy-take-link" data-link="${esc(takeUrl)}">
            <i class="fas fa-link me-1"></i>Chép link thi
          </button>
          <a href="${esc(takeUrl)}" target="_blank" class="btn btn-sm btn-outline-secondary rounded-pill">
            <i class="fas fa-external-link-alt me-1"></i>Mở trang thi
          </a>
        </div>
      </div>

      <div class="row g-2 text-center mb-3">
        <div class="col-6 col-md-3"><div class="p-3 rounded-3 border"><div class="small text-muted">Điểm Năng lực</div><div class="fs-3 fw-bold text-primary">${a.overallScore ?? '—'}</div></div></div>
        <div class="col-6 col-md-3"><div class="p-3 rounded-3 border"><div class="small text-muted">Vòng 1 (Code/Quiz)</div><div class="fs-3 fw-bold">${a.round1Score ?? '—'}</div></div></div>
        <div class="col-6 col-md-3"><div class="p-3 rounded-3 border"><div class="small text-muted">Vòng 2 (Tự luận)</div><div class="fs-3 fw-bold">${a.round2Score ?? '—'}</div></div></div>
        <div class="col-6 col-md-3"><div class="p-3 rounded-3 border"><div class="small text-muted">Toàn vẹn (Tách bạch)</div><div class="fs-3 fw-bold ${a.integrityScore >= 80 ? 'text-success' : (a.integrityScore >= 50 ? 'text-warning' : 'text-danger')}">${a.integrityScore}/100</div><div>${verdictBadge}</div></div></div>
      </div>

      <div class="row g-3 mb-3">
        <div class="col-lg-6">
          <div class="p-3 rounded-3 border h-100">
            <h6 class="fw-bold small mb-2"><i class="fas fa-list-ul text-warning me-1"></i>Nhật ký Giám sát Proctoring (${logs.length} sự kiện · Rời màn hình ${a.outOfFocusCount}/${a.maxOutCount} lần, tổng ${a.totalOutSeconds}s)</h6>
            ${logs.length === 0
              ? '<div class="small text-success"><i class="fas fa-check-circle me-1"></i>Không ghi nhận vi phạm trong suốt quá trình làm bài.</div>'
              : `<div style="max-height:220px;overflow:auto;"><ul class="small mb-0 ps-3">${logs.map(l => `<li class="mb-1"><span class="text-muted">[${esc(l.at)}]</span> <strong>${esc(l.type)}</strong>${l.penalty ? ` <span class="text-danger">(-${l.penalty}đ)</span>` : ''}: ${esc(l.detail)}</li>`).join('')}</ul></div>`}
          </div>
        </div>
        <div class="col-lg-6">
          <div class="p-3 rounded-3 border h-100">
            <h6 class="fw-bold small mb-2"><i class="fas fa-camera text-danger me-1"></i>Ảnh bằng chứng khoảnh khắc vi phạm (${snaps.length}/5)</h6>
            ${snaps.length === 0
              ? '<div class="small text-muted fst-italic">Không có ảnh vi phạm nào được ghi nhận.</div>'
              : `<div class="row g-2">${snaps.map(s => {
                  const snapSrc = s.image || s.dataUrl || '';
                  return snapSrc
                    ? `<div class="col-4"><img src="${esc(snapSrc)}" class="ea-hr-snap-img" title="${esc((s.at || '') + ' - ' + (s.detail || ''))}" onclick="window.open(this.src,'_blank')" /><div class="text-muted text-truncate" style="font-size:10px;">${esc(s.at || '')} · ${esc(s.type || '')}</div></div>`
                    : '';
                }).join('')}</div>`}
          </div>
        </div>
      </div>

      <div>
        <h6 class="fw-bold small mb-2"><i class="fas fa-file-signature text-primary me-1"></i>Đáp án chi tiết từng câu (${qs.length} câu)</h6>
        ${qs.map((q, idx) => {
          const ans = q.candidateAnswer || {};
          const ansDisplay = q.roundType === 'quiz'
            ? (ans.selectedOptionIndex !== undefined && ans.selectedOptionIndex !== null ? `Chọn phương án ${String.fromCharCode(65 + Number(ans.selectedOptionIndex))}` : 'Bỏ trống')
            : (q.roundType === 'live_code'
                ? `Chọn dòng lỗi: #${ans.selectedBugLine ?? '—'} · Phương án: ${ans.selectedOptionIndex != null ? String.fromCharCode(65 + Number(ans.selectedOptionIndex)) : '—'} · Dòng sửa: <code>${esc(ans.fixedCodeLine || '—')}</code>`
                : esc(ans.textAnswer || 'Chưa trả lời'));
          return `
            <div class="p-3 mb-2 rounded-3 border small">
              <div class="d-flex justify-content-between align-items-center gap-2 mb-1">
                <strong>Câu ${idx + 1} (Vòng ${q.roundNumber} · ${esc(q.roundTypeLabel)})</strong>
                <span class="badge ${(q.aiScore ?? 0) >= 70 ? 'bg-success' : ((q.aiScore ?? 0) >= 40 ? 'bg-warning text-dark' : 'bg-secondary')}">${q.aiScore !== null && q.aiScore !== undefined ? `${q.aiScore}/100` : 'Chưa chấm'}</span>
              </div>
              <div class="fw-semibold mb-1">${esc(q.questionText)}</div>
              <div class="p-2 rounded bg-body-tertiary mb-1"><strong>Trả lời ứng viên:</strong> ${ansDisplay}</div>
              ${q.aiFeedback ? `<div class="text-muted"><strong>Nhận xét chấm điểm:</strong> ${esc(q.aiFeedback)}</div>` : ''}
            </div>`;
        }).join('')}
      </div>`;
  }

  async function refreshQueue(openReportIfNoDraft = false) {
    const loadEl = document.getElementById('eaHrLoading');
    const tabContent = document.getElementById('eaHrTabContent');
    if (loadEl) loadEl.classList.remove('d-none');
    if (tabContent) tabContent.classList.add('d-none');

    try {
      const qs = new URLSearchParams();
      if (state.applicationId) qs.set('applicationId', String(state.applicationId));
      if (state.jobId) qs.set('jobId', String(state.jobId));
      if (state.resumeId) qs.set('resumeId', String(state.resumeId));

      const res = await fetch(`/EnterpriseAssessment/GetQueue?${qs.toString()}`);
      const data = await res.json().catch(() => ({}));
      if (!res.ok || !data.success) {
        showModalAlert(data.message || 'Không tải được dữ liệu Đề Phỏng vấn Online.', 'danger');
        return;
      }

      state.draft = data.assessment || null;
      state.latestSubmitted = data.latestSubmitted || null;
      if (data.adminPolicy) state.adminPolicy = data.adminPolicy;

      const titleInp = document.getElementById('eaHrTitleInput');
      if (titleInp) {
        titleInp.dataset.dirty = '';
        titleInp.value = state.draft?.title || `Phỏng vấn Online — ${data.jobTitle || ''}`;
      }

      renderComposeView();
      renderReportView();
      updateCandidatePvBadges(state, state.draft || state.latestSubmitted);

      if (openReportIfNoDraft && !state.draft && state.latestSubmitted) {
        bootstrap.Tab.getOrCreateInstance(document.getElementById('eaHrTabReportBtn')).show();
      } else {
        bootstrap.Tab.getOrCreateInstance(document.getElementById('eaHrTabComposeBtn')).show();
      }
    } catch (err) {
      showModalAlert('Lỗi kết nối máy chủ: ' + (err?.message || ''), 'danger');
    } finally {
      if (loadEl) loadEl.classList.add('d-none');
      if (tabContent) tabContent.classList.remove('d-none');
    }
  }

  async function openModal(target) {
    state.applicationId = target?.applicationId ? Number(target.applicationId) : null;
    state.jobId = target?.jobId ? Number(target.jobId) : null;
    state.resumeId = target?.resumeId ? Number(target.resumeId) : null;
    state.candidateName = target?.candidateName || 'Ứng viên';

    const titleEl = document.getElementById('eaHrModalTitle');
    if (titleEl) titleEl.textContent = `Đề Phỏng vấn Trực tuyến — ${state.candidateName}`;

    const modalEl = document.getElementById('enterpriseAssessmentModal');
    if (!modalEl) return;
    bootstrap.Modal.getOrCreateInstance(modalEl).show();
    await refreshQueue(true);
  }

  async function addSingleQuestion(target, item, btnEl) {
    const oldHtml = btnEl ? btnEl.innerHTML : '';
    if (btnEl) { btnEl.disabled = true; btnEl.innerHTML = '<i class="fas fa-spinner fa-spin me-1"></i>Đang lưu...'; }
    try {
      const payload = Object.assign({
        applicationId: target?.applicationId ? Number(target.applicationId) : null,
        jobId: target?.jobId ? Number(target.jobId) : null,
        resumeId: target?.resumeId ? Number(target.resumeId) : null
      }, item);

      const res = await fetch('/EnterpriseAssessment/AddQuestion', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': getCsrfToken() },
        body: JSON.stringify(payload)
      });
      const data = await res.json().catch(() => ({}));
      if (!res.ok || !data.success) {
        alert(data.message || 'Không thể lưu câu hỏi vào Đề PV Online.');
        if (btnEl) { btnEl.disabled = false; btnEl.innerHTML = oldHtml; }
        return false;
      }
      if (data.assessment) updateCandidatePvBadges(target, data.assessment);
      if (btnEl) {
        btnEl.classList.remove('btn-outline-primary', 'btn-outline-success');
        btnEl.classList.add('btn-success');
        btnEl.innerHTML = '<i class="fas fa-check me-1"></i>Đã lưu vào PV';
      }
      return true;
    } catch {
      if (btnEl) { btnEl.disabled = false; btnEl.innerHTML = oldHtml; }
      return false;
    }
  }

  async function addBatchQuestions(target, items, btnEl) {
    if (!Array.isArray(items) || items.length === 0) return false;
    const oldHtml = btnEl ? btnEl.innerHTML : '';
    if (btnEl) { btnEl.disabled = true; btnEl.innerHTML = '<i class="fas fa-spinner fa-spin me-1"></i>Đang gom...'; }
    try {
      const res = await fetch('/EnterpriseAssessment/AddQuestionsBatch', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': getCsrfToken() },
        body: JSON.stringify({
          applicationId: target?.applicationId ? Number(target.applicationId) : null,
          jobId: target?.jobId ? Number(target.jobId) : null,
          resumeId: target?.resumeId ? Number(target.resumeId) : null,
          items
        })
      });
      const data = await res.json().catch(() => ({}));
      if (!res.ok || !data.success) {
        alert(data.message || 'Không thể gom câu hỏi vào Đề PV Online.');
        if (btnEl) { btnEl.disabled = false; btnEl.innerHTML = oldHtml; }
        return false;
      }
      if (data.assessment) updateCandidatePvBadges(target, data.assessment);
      if (btnEl) {
        btnEl.classList.remove('btn-outline-primary', 'btn-outline-danger', 'btn-outline-success');
        btnEl.classList.add('btn-success');
        btnEl.innerHTML = `<i class="fas fa-check-double me-1"></i>Đã gom (${data.addedCount || items.length})`;
      }
      return true;
    } catch {
      if (btnEl) { btnEl.disabled = false; btnEl.innerHTML = oldHtml; }
      return false;
    }
  }

  // Gắn sự kiện nội bộ trong Modal Đề PV Online
  document.addEventListener('click', async (e) => {
    const openBtn = e.target.closest('.js-open-ea-modal');
    if (openBtn) {
      openModal({
        applicationId: openBtn.dataset.appId ? Number(openBtn.dataset.appId) : null,
        jobId: openBtn.dataset.jobId ? Number(openBtn.dataset.jobId) : null,
        resumeId: openBtn.dataset.resumeId ? Number(openBtn.dataset.resumeId) : null,
        candidateName: openBtn.dataset.candidate || 'Ứng viên'
      });
      return;
    }

    const togBtn = e.target.closest('.js-ea-toggle-detail');
    if (togBtn) {
      const box = togBtn.closest('.ea-hr-qcard')?.querySelector('.js-ea-detail-box');
      if (box) {
        const hidden = box.classList.toggle('d-none');
        togBtn.textContent = hidden ? 'Xem' : 'Ẩn';
      }
      return;
    }

    const remBtn = e.target.closest('.js-ea-remove-q');
    if (remBtn) {
      const qid = Number(remBtn.dataset.qid || 0);
      if (!qid) return;
      remBtn.disabled = true;
      const res = await fetch(`/EnterpriseAssessment/RemoveQuestion/${qid}`, {
        method: 'POST',
        headers: { 'RequestVerificationToken': getCsrfToken() }
      });
      const data = await res.json().catch(() => ({}));
      if (res.ok && data.success) {
        state.draft = data.assessment || null;
        renderComposeView();
        updateCandidatePvBadges(state, state.draft);
        showModalAlert(data.message || 'Đã gỡ câu hỏi.', 'info');
      } else {
        remBtn.disabled = false;
        showModalAlert(data.message || 'Không thể gỡ câu hỏi.', 'danger');
      }
      return;
    }

    const copyBtn = e.target.closest('.js-copy-take-link');
    if (copyBtn) {
      const url = window.location.origin + (copyBtn.dataset.link || '');
      navigator.clipboard?.writeText(url).then(() => {
        const old = copyBtn.innerHTML;
        copyBtn.innerHTML = '<i class="fas fa-check me-1"></i>Đã chép';
        setTimeout(() => { copyBtn.innerHTML = old; }, 2000);
      });
    }
  });

  document.addEventListener('DOMContentLoaded', () => {
    document.getElementById('eaHrTitleInput')?.addEventListener('input', (e) => {
      e.target.dataset.dirty = '1';
    });

    // Tự thêm câu hỏi Vòng 1 (Trắc nghiệm)
    document.getElementById('btnEaHrAddR1')?.addEventListener('click', async () => {
      const qText = (document.getElementById('eaHrAddR1Text')?.value || '').trim();
      const opts = [0, 1, 2, 3].map(i => (document.getElementById(`eaHrAddR1Opt${i}`)?.value || '').trim()).filter(Boolean);
      if (qText.length < 8 || opts.length < 2) {
        showModalAlert('Vui lòng nhập câu hỏi (>= 8 ký tự) và ít nhất 2 đáp án cho câu Trắc nghiệm.', 'warning');
        return;
      }
      const correctIdx = Math.min(opts.length - 1, Number(document.getElementById('eaHrAddR1Correct')?.value || 0));
      const res = await fetch('/EnterpriseAssessment/AddQuestion', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': getCsrfToken() },
        body: JSON.stringify({
          applicationId: state.applicationId,
          jobId: state.jobId,
          resumeId: state.resumeId,
          sourceType: 'hr_custom',
          roundType: 'quiz',
          topic: (document.getElementById('eaHrAddR1Topic')?.value || '').trim(),
          questionText: qText,
          payload: { options: opts, correctOptionIndex: correctIdx }
        })
      });
      const data = await res.json().catch(() => ({}));
      if (res.ok && data.success) {
        state.draft = data.assessment;
        renderComposeView();
        updateCandidatePvBadges(state, state.draft);
        ['eaHrAddR1Topic', 'eaHrAddR1Text', 'eaHrAddR1Opt0', 'eaHrAddR1Opt1', 'eaHrAddR1Opt2', 'eaHrAddR1Opt3'].forEach(id => {
          const el = document.getElementById(id); if (el) el.value = '';
        });
        showModalAlert(data.message || 'Đã thêm vào Vòng 1.', 'success');
      } else {
        showModalAlert(data.message || 'Không thể thêm câu hỏi.', 'danger');
      }
    });

    // Tự thêm câu hỏi Vòng 2 (Tự luận / Tình huống)
    document.getElementById('btnEaHrAddR2')?.addEventListener('click', async () => {
      const qText = (document.getElementById('eaHrAddR2Text')?.value || '').trim();
      if (qText.length < 8) {
        showModalAlert('Vui lòng nhập nội dung câu hỏi Vòng 2 (>= 8 ký tự).', 'warning');
        return;
      }
      const res = await fetch('/EnterpriseAssessment/AddQuestion', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': getCsrfToken() },
        body: JSON.stringify({
          applicationId: state.applicationId,
          jobId: state.jobId,
          resumeId: state.resumeId,
          sourceType: 'hr_custom',
          roundType: document.getElementById('eaHrAddR2Type')?.value || 'star_qa',
          topic: (document.getElementById('eaHrAddR2Topic')?.value || '').trim(),
          questionText: qText
        })
      });
      const data = await res.json().catch(() => ({}));
      if (res.ok && data.success) {
        state.draft = data.assessment;
        renderComposeView();
        updateCandidatePvBadges(state, state.draft);
        ['eaHrAddR2Topic', 'eaHrAddR2Text'].forEach(id => {
          const el = document.getElementById(id); if (el) el.value = '';
        });
        showModalAlert(data.message || 'Đã thêm vào Vòng 2.', 'success');
      } else {
        showModalAlert(data.message || 'Không thể thêm câu hỏi.', 'danger');
      }
    });

    // Phát hành Đề 1 chạm (gửi Email + Thông báo chuông)
    document.getElementById('btnEaHrSendAssessment')?.addEventListener('click', async function () {
      const btn = this;
      if (!confirm('Phát hành Đề Phỏng vấn Online và gửi thông báo ngay tới ứng viên?')) return;
      const oldHtml = btn.innerHTML;
      btn.disabled = true;
      btn.innerHTML = '<span class="spinner-border spinner-border-sm me-2"></span>Đang phát hành...';
      try {
        const res = await fetch('/EnterpriseAssessment/Send', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': getCsrfToken() },
          body: JSON.stringify({
            applicationId: state.applicationId,
            jobId: state.jobId,
            resumeId: state.resumeId,
            assessmentId: state.draft?.id || null,
            title: (document.getElementById('eaHrTitleInput')?.value || '').trim(),
            timeLimitMinutes: Number(document.getElementById('eaHrMinutesInput')?.value || 25),
            expiresInDays: Number(document.getElementById('eaHrExpiresInput')?.value || 7)
          })
        });
        const data = await res.json().catch(() => ({}));
        if (res.ok && data.success) {
          state.latestSubmitted = data.assessment;
          state.draft = null;
          renderComposeView();
          renderReportView();
          updateCandidatePvBadges(state, state.latestSubmitted);
          showModalAlert(data.message || 'Đã phát hành Đề Phỏng vấn Online!', 'success');
          bootstrap.Tab.getOrCreateInstance(document.getElementById('eaHrTabReportBtn')).show();
        } else {
          showModalAlert(data.message || 'Không thể phát hành đề.', 'danger');
        }
      } catch (err) {
        showModalAlert('Lỗi kết nối máy chủ: ' + (err?.message || ''), 'danger');
      } finally {
        btn.disabled = false;
        btn.innerHTML = oldHtml;
      }
    });
  });

  global.EnterpriseAssessmentHr = {
    openModal,
    addSingleQuestion,
    addBatchQuestions
  };
})(window);
