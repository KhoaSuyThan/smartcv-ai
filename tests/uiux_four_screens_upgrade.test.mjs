import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';

const root = process.cwd();
const read = (rel) => fs.readFileSync(path.join(root, rel), 'utf8');

test('1. /QuestionBank mở rộng chiều ngang chuẩn Admin, bỏ chữ thừa, thu gọn nút thao tác và mở rộng cột Câu hỏi', () => {
  const html = read('Views/QuestionBank/Index.cshtml');
  assert.match(html, /id="qbPortalPage"\s+class="container-fluid px-3 px-lg-4 py-4 scv-admin-page"/);
  assert.doesNotMatch(html, /class="qb-hero/);
  assert.match(html, /<th style="width:\s*44%;">Câu hỏi &amp; Chủ đề<\/th>/);
  assert.match(html, /<th style="width:\s*14%;" class="text-end text-nowrap">Thao tác<\/th>/);
  assert.match(html, /openVariantModal\(@item\.Id\)/);
  assert.match(html, /withdrawQuestion\(@item\.Id/);
  assert.doesNotMatch(html, />Biến thể AI</);
});

test('2. /Interview/Practice có 3 nguồn chọn gọn, 2 tab (2 vòng / Luyện đơn) và khóa thời gian theo Admin', () => {
  const html = read('Views/Interview/Practice.cshtml');
  assert.match(html, /id="btnModeCv"/);
  assert.match(html, /id="btnModeJd"/);
  assert.match(html, /id="btnModeTrack"/);
  assert.match(html, /id="tabBtnMultiRound"/);
  assert.match(html, /id="tabBtnSingleMode"/);
  assert.match(html, /id="paneMultiRound"/);
  assert.match(html, /id="paneSingleMode"/);
  assert.match(html, /id="singleDurationValue"/);
  assert.doesNotMatch(html, /name="durationMinutes"/);
});

test('3. Canvas Studio chuẩn hóa độ rộng hộp thoại AI + nút Mở rộng/Thu gọn và khôi phục bấm nút Chấm Git', () => {
  const studio = read('Views/Resume/Studio.cshtml');
  const aiMatch = read('Views/Resume/_StudioAiMatchModals.cshtml');
  const gitModal = read('Views/Shared/_GitEvaluationModal.cshtml');
  const gitJs = read('wwwroot/js/git-evaluation-modal.js');
  const aiJs = read('wwwroot/js/canvas-studio/studio-ai.js');

  assert.match(aiMatch, /id="modalAtsScanStudio"[\s\S]*?width:\s*960px/);
  assert.match(aiMatch, /id="modalJobMatchStudio"[\s\S]*?width:\s*980px/);
  assert.match(studio, /id="modalRewriteBulletStudio"[\s\S]*?width:\s*920px/);
  assert.match(studio, /id="modalCoverLetterStudio"[\s\S]*?width:\s*960px/);
  assert.match(studio, /id="modalTranslateStudio"[\s\S]*?width:\s*560px/);
  assert.match(studio, /id="modalTailorJdStudio"[\s\S]*?width:\s*600px/);
  assert.match(gitModal, /id="btnToggleGitModalExpand"/);
  assert.match(aiJs, /js-toggle-modal-expand/);

  // Xác minh đã nối lại đầy đủ 3 sự kiện click cho nút Chấm Git + thông báo lỗi rõ ràng
  assert.match(gitJs, /getElementById\('btnSbGitSelfCheck'\)\?\.addEventListener\('click'/);
  assert.match(gitJs, /getElementById\('btnStandaloneGitEval'\)\?\.addEventListener\('click'/);
  assert.match(gitJs, /e\.target\.closest\('\.js-open-git-eval'\)/);
  assert.match(gitJs, /res\.status === 403 \|\| res\.status === 429/);
  assert.match(gitJs, /tạm ngưng|tạm gián đoạn/);
});

test('4. /Jobs/Candidates mặc định mở Bảng, Kanban rút gọn 4 cột Tiềm năng và chống tràn chữ ngang', () => {
  const html = read('Views/Jobs/Candidates.cshtml');
  assert.match(html, /id="atsKanbanSection" class="mb-5 d-none"/);
  assert.match(html, /id="atsTableSection" class="card border-0 shadow-sm rounded-4 overflow-hidden mb-5"/);
  assert.match(html, /let savedMode = 'table';/);
  assert.match(html, /id="atsBulkActionBar"/);
  assert.match(html, /js-promote-potential/);
  assert.match(html, /grid-template-columns:\s*repeat\(4,\s*minmax\(0,\s*1fr\)\)/);
  assert.match(html, /overflow-x:\s*hidden;/);
  assert.match(html, /max-width:\s*100%;\s*\r?\n\s*overflow:\s*hidden;/);
  assert.match(html, /\("reviewing",\s*"Reviewing",\s*"Tiềm năng"/);
  assert.match(html, /\("accepted",\s*"Accepted",\s*"Đã nhận việc"/);
  assert.doesNotMatch(html, /\("pending",\s*"Pending",\s*"Chờ xử lý"/);
});

test('5. /QuestionBank nạp từng trang qua AJAX (/QuestionBank/ApprovedPage) & Studio tự chấm Git không sinh câu hỏi PV của HR', () => {
  const qbCtrl = read('Controllers/QuestionBankController.cs');
  const qbView = read('Views/QuestionBank/Index.cshtml');
  const gitCtrl = read('Controllers/GitEvaluationController.cs');
  const gitSvc = read('Services/GitEvaluationService.cs');
  const gitJs = read('wwwroot/js/git-evaluation-modal.js');

  assert.match(qbCtrl, /\[HttpGet\("\/QuestionBank\/ApprovedPage"\)\]/);
  assert.match(qbView, /\/QuestionBank\/ApprovedPage\?/);
  assert.match(qbView, /js-qb-page-btn/);

  assert.match(gitCtrl, /IncludeInterviewQuestions\s*=\s*false/);
  assert.match(gitSvc, /GitSelfCheckSystemPrompt/);
  assert.match(gitJs, /const isRecruiterEval = state\.mode !== 'studio'/);
  assert.match(gitJs, /isRecruiterEval \? renderLiveCodeChallengesSection/);
  assert.match(gitJs, /isRecruiterEval \? round2QuestionsHtml/);
});
