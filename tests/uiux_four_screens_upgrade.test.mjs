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

  assert.match(aiMatch, /id="modalAtsScanStudio"[\s\S]*?width:\s*1160px/);
  assert.match(aiMatch, /id="modalJobMatchStudio"[\s\S]*?width:\s*1180px/);
  assert.match(studio, /id="modalRewriteBulletStudio"[\s\S]*?width:\s*1140px/);
  assert.match(studio, /id="modalCoverLetterStudio"[\s\S]*?width:\s*1160px/);
  assert.match(studio, /id="modalTranslateStudio"[\s\S]*?width:\s*720px/);
  assert.match(studio, /id="modalTailorJdStudio"[\s\S]*?width:\s*780px/);
  assert.match(gitModal, /id="btnToggleGitModalExpand"/);
  assert.match(aiJs, /js-toggle-modal-expand/);

  // Xác minh đã nối lại đầy đủ 3 sự kiện click cho nút Chấm Git + thông báo lỗi rõ ràng
  assert.match(gitJs, /getElementById\('btnSbGitSelfCheck'\)\?\.addEventListener\('click'/);
  assert.match(gitJs, /getElementById\('btnStandaloneGitEval'\)\?\.addEventListener\('click'/);
  assert.match(gitJs, /e\.target\.closest\('\.js-open-git-eval'\)/);
  assert.match(gitJs, /res\.status === 403 \|\| res\.status === 429/);
  assert.match(gitJs, /tạm ngưng|tạm gián đoạn/);
});

test('6. Canvas Studio Dark Mode 4 tầng, kéo Sidebar <= 1/3 màn hình, Mật độ 1 trang, Căn tâm ảnh & nâng cấp MyResumes', () => {
  const studioCss = read('wwwroot/css/canvas-studio.css');
  const gitCss = read('wwwroot/css/git-evaluation-modal.css');
  const studioHtml = read('Views/Resume/Studio.cshtml');
  const panelsJs = read('wwwroot/js/canvas-studio/studio-ui-panels.js');
  const adapterJs = read('wwwroot/js/canvas-studio/canvas-data-adapter.js');
  const myResumesHtml = read('Views/Resume/MyResumes.cshtml');
  const resumeCtrl = read('Controllers/ResumeController.cs');

  // 1. Dark Mode Slate Studio 4 tầng (bàn vẽ #263449 dịu mắt, tách rõ với Rail #151f32, Panel #1c2940, FormatBar #21304a)
  assert.match(studioCss, /\[data-bs-theme="dark"\]\s*\.canvas-viewport[\s\S]*?background-color:\s*#263449\s*!important/);
  assert.match(studioCss, /\[data-bs-theme="dark"\]\s*\.sidebar-rail[\s\S]*?background:\s*#151f32/);
  assert.match(studioCss, /\[data-bs-theme="dark"\]\s*\.studio-format-bar[\s\S]*?background:\s*#21304a\s*!important/);
  assert.match(gitCss, /\.scv-git-dialog\s*\{\s*width:\s*1180px/);
  assert.match(gitCss, /\[data-bs-theme="dark"\]\s*\.scv-git-card[\s\S]*?background:\s*#23344f/);

  // 2. Thanh bên trái kéo chỉnh độ rộng tối đa không quá 1/3 màn hình + lưới auto-fill
  assert.match(studioHtml, /id="sidebarResizeHandle"/);
  assert.match(studioCss, /max-width:\s*calc\(100%\s*\/\s*3\)/);
  assert.match(studioCss, /\.sb-bg-presets[\s\S]*?repeat\(auto-fill,\s*minmax\(56px,\s*1fr\)\)/);
  assert.match(studioCss, /\.sb-template-cards[\s\S]*?repeat\(auto-fill,\s*minmax\(134px,\s*1fr\)\)/);
  assert.match(panelsJs, /Math\.floor\(containerCssWidth\s*\/\s*3\)/);

  // 3. Mật độ 1 trang, Căn tâm ảnh chân dung (objectPosition) & Chia sẻ / Sao lưu JSON trong Studio
  assert.match(studioHtml, /id="sbDensityPresets"/);
  assert.match(studioHtml, /id="inspectorImgFocusGroup"/);
  assert.match(studioHtml, /id="modalShareBackupStudio"/);
  assert.match(adapterJs, /runtimeEl\.objectPosition/);
  assert.match(panelsJs, /btnStudioExportPersonalJson/);
  assert.match(panelsJs, /btnStudioImportPersonalJson/);

  // 4. Nâng cấp MyResumes: Tải PDF nhanh, Modal đổi tên (bỏ window.prompt) và Chuyển PDF sang Canvas
  assert.doesNotMatch(myResumesHtml, /prompt\("Nhập tên mới/);
  assert.match(myResumesHtml, /id="quickEditCvMetaModal"/);
  assert.match(myResumesHtml, /quickDownloadCanvasPdf\(/);
  assert.match(myResumesHtml, /convertPdfToCanvas\(/);
  assert.match(resumeCtrl, /ConvertPdfToCanvas\(int id\)/);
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
