import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';

const root = process.cwd();
const read = (rel) => fs.readFileSync(path.join(root, rel), 'utf8');

test('1. Hệ thống CSS phẳng Admin & Sidebar hợp nhất duy nhất mục Quản lý mẫu CV', () => {
  const css = read('wwwroot/css/admin-unified.css');
  const layout = read('Views/Shared/_Layout.cshtml');

  assert.match(css, /\.scv-admin-page\s*\{\s*max-width:\s*1760px;/);
  assert.match(css, /--bs-modal-width:\s*min\(1140px,\s*94vw\)/);
  assert.match(css, /--bs-modal-width:\s*min\(1420px,\s*95vw\)/);
  assert.match(css, /\[data-bs-theme="dark"\]\s+\.scv-admin-table/);
  assert.match(css, /\[data-bs-theme="dark"\]\s+\.scv-admin-modal\s+input\.form-control:disabled/);
  assert.match(css, /\[data-bs-theme="dark"\]\s+\.scv-admin-modal\s+\.btn-close/);
  assert.match(layout, /admin-unified\.css/);
  assert.match(layout, /window\.scvAdminToast\s*=/);
  assert.match(layout, /href="\/TemplateAdmin"[^>]*>[\s\S]*?Quản lý mẫu CV<\/a>/);
  assert.doesNotMatch(layout, /href="\/Admin\/CanvasTemplates"/);
  assert.doesNotMatch(layout, /Quản lý mẫu CV \(Live A4\)/);
});

test('2. /TemplateAdmin hợp nhất tạo mới, mở Studio, nhãn PRO (IsPremium) và xóa có bảo vệ UsageCount', () => {
  const ctrl = read('Controllers/TemplateAdminController.cs');
  const view = read('Views/TemplateAdmin/Index.cshtml');

  assert.match(ctrl, /public async Task<IActionResult> Create\(/);
  assert.match(ctrl, /public async Task<IActionResult> Delete\(/);
  assert.match(ctrl, /IsPremium/);
  assert.match(view, /id="createTemplateModal"/);
  assert.match(view, /btn-delete-tpl/);
  assert.match(view, /id="btnModalOpenStudio"/);
  assert.match(view, /id="editTplPremium"/);
});

test('3. 5 trang quản trị dữ liệu đồng bộ bảng phẳng .scv-admin-page, Modal 2 bước Xem -> Sửa và đủ cột nghiệp vụ', () => {
  const vueView = read('Views/Admin/VueTemplates.cshtml');
  const jobsView = read('Views/Admin/Jobs.cshtml');
  const compView = read('Views/Admin/Companies.cshtml');
  const upgView = read('Views/Admin/UpgradeRequests.cshtml');
  const usersView = read('Views/Admin/Users.cshtml');

  for (const [name, html] of [
    ['VueTemplates', vueView],
    ['Jobs', jobsView],
    ['Companies', compView],
    ['UpgradeRequests', upgView],
    ['Users', usersView]
  ]) {
    assert.match(html, /scv-admin-page/, `${name} thiếu class scv-admin-page`);
    assert.match(html, /scv-admin-table/, `${name} thiếu class scv-admin-table`);
    assert.doesNotMatch(html, /Quay về Dashboard/, `${name} còn nút thừa Quay về Dashboard`);
  }

  assert.match(vueView, /scv-admin-thumb/);
  assert.match(jobsView, /SaveJobAdmin/);
  assert.match(compView, /TaxCode/);
  assert.match(compView, /Industry/);
  assert.match(upgView, /OrderCode/);
  assert.match(upgView, /PackageType/);
  assert.match(upgView, /ExpectedAmount/);
  assert.match(usersView, /ToggleLockUser/);
  assert.match(usersView, /IsLocked|Đang khóa/);
});

test('4. /QuestionBank đồng bộ dải Badge Header gọn, Modal Xem/Sửa 2 bước và nút Tạm rút 1 chạm', () => {
  const ctrl = read('Controllers/QuestionBankController.cs');
  const view = read('Views/QuestionBank/Index.cshtml');

  assert.match(ctrl, /WithdrawFromExam/);
  assert.match(view, /openQuestionModal\(/);
  assert.match(view, /withdrawQuestion\(/);
  assert.match(view, /id="qbViewPane"/);
  assert.match(view, /id="qbEditPane"/);
});

test('5. /Admin/TestingDashboard nâng cấp 4 trụ cột hạ tầng, 6 kịch bản E2E Playwright và nút khôi phục kịch bản chuẩn', () => {
  const runner = read('Services/AutomationTestRunner.cs');
  const seeder = read('Services/TestingDatabaseInitializer.cs');
  const view = read('Views/Admin/TestingDashboard.cshtml');

  assert.match(runner, /Ollama Local SLM/);
  assert.match(runner, /AI Gateway/);
  assert.match(runner, /PerformSafePostLogoutAsync/);
  assert.match(runner, /test_e2e_fixture_/);

  for (const scenario of [
    'Auth E2E',
    'Jobs E2E',
    'Auth Validation E2E',
    'Jobs Validation E2E',
    'Canvas CV E2E',
    'Interview Practice E2E'
  ]) {
    assert.ok(seeder.includes(scenario), `Seeder thiếu kịch bản ${scenario}`);
    assert.ok(view.includes(scenario), `TestingDashboard thiếu kịch bản ${scenario}`);
  }

  assert.match(view, /ResetDefaultTestSteps/);
  assert.match(view, /scv-admin-page/);
});

test('6. Kiểm chứng AI (/Admin/AiShowcase) nằm trọn trong Hệ thống Admin (5 tab NCKH chi tiết) và ngắt hoàn toàn khỏi Nhà tuyển dụng', () => {
  const layout = read('Views/Shared/_Layout.cshtml');
  const smartMatchView = read('Views/SmartMatch/Index.cshtml');
  const smartMatchCtrl = read('Controllers/SmartMatchController.cs');
  const showcaseView = read('Views/Admin/AiShowcase.cshtml');

  assert.match(layout, /href="\/Admin\/AiShowcase"/);
  assert.doesNotMatch(layout, /AiShowcase"[^>]*style="color:\s*#4f46e5/);
  assert.doesNotMatch(layout, /href="\/SmartMatch\/AiShowcase"/);
  assert.doesNotMatch(smartMatchView, /AiShowcase/);
  assert.match(smartMatchCtrl, /RedirectToAction\("AiShowcase",\s*"Admin"\)/);

  assert.match(showcaseView, /scv-admin-page/);
  assert.match(showcaseView, /id="pane-overview"/);
  assert.match(showcaseView, /id="pane-pii"/);
  assert.match(showcaseView, /id="pane-rq1"/);
  assert.match(showcaseView, /id="pane-rq2"/);
  assert.match(showcaseView, /id="pane-rq34"/);
  assert.match(showcaseView, /\/Admin\/AiLiveTelemetry/);
});

test('7. Trang Đánh giá trang web (/Admin/Feedbacks) đồng bộ bảng phẳng, bộ lọc, Modal chi tiết lớn và Dark Mode sắc nét', () => {
  const ctrl = read('Controllers/AdminController.cs');
  const view = read('Views/Admin/Feedbacks.cshtml');

  assert.match(ctrl, /public async Task<IActionResult> Feedbacks\(string\? q = null,\s*string\? rating = null,\s*string\? comment = null/);
  assert.match(ctrl, /public async Task<IActionResult> DeleteFeedback\(/);
  assert.match(view, /scv-admin-page/);
  assert.match(view, /scv-admin-table/);
  assert.match(view, /id="feedbackDetailModal"/);
  assert.match(view, /\[data-bs-theme="dark"\]\s+\.fb-rating-pill/);
  assert.doesNotMatch(view, /admin-feedback-wrapper/);
});

