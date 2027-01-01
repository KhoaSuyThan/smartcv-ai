import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import vm from 'node:vm';
import { createRequire } from 'node:module';

const require = createRequire(import.meta.url);
const dataAdapter = require('../wwwroot/js/canvas-studio/canvas-data-adapter.js');
const blueprintEngine = require('../wwwroot/js/canvas-studio/canvas-blueprint-engine.js');
const miniPreview = require('../wwwroot/js/canvas-studio/canvas-mini-preview.js');

// Gắn CanvasDataAdapter lên globalThis để canvas-mini-preview dùng chung chuẩn như trên trình duyệt
globalThis.CanvasDataAdapter = dataAdapter;
globalThis.CanvasTemplatesRegistry = blueprintEngine;

const templatesDir = path.resolve('Data/CanvasTemplates');
const templateFiles = fs.readdirSync(templatesDir).filter(f => f.endsWith('.json'));

test('1. Cả 20 mẫu JSON trong Data/CanvasTemplates đều biên dịch thành Live Mini A4 (794x1123) đầy đủ nội dung mẫu', () => {
  assert.ok(templateFiles.length >= 20, `Kỳ vọng >= 20 mẫu JSON, nhận ${templateFiles.length}`);

  for (const file of templateFiles) {
    const raw = JSON.parse(fs.readFileSync(path.join(templatesDir, file), 'utf8'));
    assert.ok(raw.metadata && raw.metadata.templateKey, `${file} thiếu metadata.templateKey`);
    assert.ok(raw.sampleData && raw.sampleData.general && raw.sampleData.general.fullName, `${file} thiếu sampleData.general.fullName`);
    assert.ok(raw.blueprint, `${file} thiếu blueprint`);

    const compiled = miniPreview.compileSampleFirstPage(raw, blueprintEngine);
    assert.ok(compiled && compiled.page, `${file} không biên dịch được trang 1 A4`);
    assert.ok(Array.isArray(compiled.page.elements) && compiled.page.elements.length >= 10, `${file} có quá ít phần tử (${compiled.page.elements?.length})`);

    // Đảm bảo các phần tử không tràn vượt chiều rộng khổ giấy A4 (794px)
    for (const el of compiled.page.elements) {
      const rightEdge = (Number(el.x) || 0) + (Number(el.width) || 0);
      assert.ok(rightEdge <= 796, `${file} có phần tử '${el.id}' tràn khỏi khổ A4 (${rightEdge}px > 794px)`);
    }

    // Đảm bảo có phần tử text thật mang dữ liệu mẫu (không phải wireframe trống) và đã bind tên nhân vật mẫu
    const textEls = compiled.page.elements.filter(e => e.type === 'text' && typeof e.text === 'string' && e.text.trim().length > 0);
    assert.ok(textEls.length >= 10, `${file} có quá ít phần tử văn bản mẫu (${textEls.length})`);
    const expectedName = raw.sampleData.general.fullName.trim().toLowerCase();
    const hasBoundName = textEls.some(e => e.text.trim().toLowerCase().includes(expectedName));
    assert.equal(hasBoundName, true, `${file} chưa bind được tên mẫu "${raw.sampleData.general.fullName}" vào trang A4`);
  }
});

test('2. 3 mẫu gốc (modern-minimalist, professional-two-column, creative-timeline) có sampleData đầy đặn (>= 2 dự án/kinh nghiệm, >= 4 nhóm kỹ năng) và đủ blueprint projects + experience', () => {
  for (const fname of ['modern-minimalist.json', 'professional-two-column.json', 'creative-timeline.json']) {
    const raw = JSON.parse(fs.readFileSync(path.join(templatesDir, fname), 'utf8'));
    const primaryBlock = raw.sampleData.sections.projects || raw.sampleData.sections.experience;
    assert.ok(primaryBlock && primaryBlock.items.length >= 2, `${fname} cần >= 2 mốc dự án hoặc kinh nghiệm`);
    assert.ok(raw.sampleData.sections.skills.items.length >= 4, `${fname} cần >= 4 mục/nhóm kỹ năng`);
    const flowKeys = (raw.blueprint?.flows || []).flatMap(fl => (fl.sections || []).map(s => s.sectionKey));
    assert.ok(flowKeys.includes('projects') && flowKeys.includes('experience'), `${fname} phải giữ sẵn cả blueprint projects và experience`);
  }
});

test('3. Trang CanvasTemplates.cshtml & templates.css dùng Live A4 khung 210:297, lưới 5 cột và hỗ trợ Dark Mode đầy đủ (tránh xung đột .template-card)', () => {
  const html = fs.readFileSync(path.resolve('Views/Resume/CanvasTemplates.cshtml'), 'utf8');
  const css = fs.readFileSync(path.resolve('wwwroot/css/pages/templates.css'), 'utf8');
  assert.match(html, /css\/pages\/templates\.css/);
  assert.match(html, /scv-tpl-canvas/);
  assert.match(html, /row-cols-lg-5/);
  assert.match(html, /scv-tpl-item-card/);
  assert.match(html, /data-a4-preview-key/);
  assert.match(html, /canvas-mini-preview\.js/);
  assert.doesNotMatch(html, /class="[^"]*template-card/);
  assert.doesNotMatch(html, /<h[25][^>]*text-dark/);
  assert.match(css, /aspect-ratio:\s*210\s*\/\s*297/);
  assert.match(css, /\[data-bs-theme="dark"\]\s+\.scv-tpl-canvas/);
  assert.match(css, /\.scv-tpl-page\s+\.scv-tpl-name/);
});

test('4. Studio.cshtml & canvas-studio.css có nút [Nội dung mẫu | Trống] và Dark Mode toàn diện (giữ giấy A4 thật)', () => {
  const studioHtml = fs.readFileSync(path.resolve('Views/Resume/Studio.cshtml'), 'utf8');
  const studioCss = fs.readFileSync(path.resolve('wwwroot/css/canvas-studio.css'), 'utf8');

  assert.match(studioHtml, /id="dataModeSwitch"/);
  assert.match(studioHtml, /id="btnDataModeSample"/);
  assert.match(studioHtml, /id="btnDataModeBlank"/);
  assert.match(studioHtml, /\[data-bs-theme="dark"\]\s+header\s+\.navbar-nav\s+\.nav-link/);

  assert.match(studioCss, /\[data-bs-theme="dark"\]\s+\.sidebar-left/);
  assert.match(studioCss, /\[data-bs-theme="dark"\]\s+\.top-editor-toolbar/);
  assert.match(studioCss, /\[data-bs-theme="dark"\]\s+\.panel-search-box/);
  assert.match(studioCss, /\[data-bs-theme="dark"\]\s+\.block-compact-icon/);
  assert.match(studioCss, /\[data-bs-theme="dark"\]\s+\.sb-toggle-row/);
  assert.match(studioCss, /\[data-bs-theme="dark"\]\s+\.btn-line-item-choice\s+span/);
  assert.match(studioCss, /\[data-bs-theme="dark"\]\s+\.btn-tb-back-builder/);
  assert.match(studioCss, /\[data-bs-theme="dark"\]\s+\.a4-page-surface/);
  assert.match(studioCss, /\.tb-segmented-switch/);
  assert.match(studioCss, /\.sb-template-a4-frame/);
});

test('5. Kiểm tra cú pháp JS các module Canvas Studio vừa thêm/chỉnh sửa', () => {
  const files = [
    'wwwroot/js/canvas-studio/canvas-mini-preview.js',
    'wwwroot/js/canvas-studio/studio-state.js',
    'wwwroot/js/canvas-studio/studio-ui-panels.js',
    'wwwroot/js/canvas-studio/studio-main.js',
    'wwwroot/js/canvas-studio/studio-io.js'
  ];
  for (const f of files) {
    const src = fs.readFileSync(path.resolve(f), 'utf8');
    new vm.Script(src, { filename: f });
  }
  // Đảm bảo đã xóa fixture mock cũ "NGUYỄN VĂN AN" khỏi studio-state.js
  const stateSrc = fs.readFileSync(path.resolve('wwwroot/js/canvas-studio/studio-state.js'), 'utf8');
  assert.doesNotMatch(stateSrc, /NGUYỄN VĂN AN/);
  assert.match(stateSrc, /defaultBlankDocument/);
});
