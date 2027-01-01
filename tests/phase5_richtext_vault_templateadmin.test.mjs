import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { execFileSync } from 'node:child_process';

const repoRoot = process.cwd();
const readText = (rel) => fs.readFileSync(path.join(repoRoot, rel), 'utf8');

test('5A. Inline Rich Text Runs được nạp & tích hợp xuyên suốt Studio, PublicViewerCanvas và PrintRender PDF Vector', () => {
    const studioHtml = readText('Views/Resume/Studio.cshtml');
    const printHtml = readText('Views/Resume/PrintRender.cshtml');
    const publicHtml = readText('Views/Resume/PublicViewerCanvas.cshtml');
    const rendererJs = readText('wwwroot/js/canvas-studio/studio-renderer.js');
    const interJs = readText('wwwroot/js/canvas-studio/studio-interactions.js');
    const panelsJs = readText('wwwroot/js/canvas-studio/studio-ui-panels.js');
    const stateJs = readText('wwwroot/js/canvas-studio/studio-state.js');
    const adapterJs = readText('wwwroot/js/canvas-studio/canvas-data-adapter.js');

    assert.match(studioHtml, /studio-rich-text\.js/);
    assert.match(printHtml, /studio-rich-text\.js/);
    assert.match(printHtml, /StudioRichText\.renderElementContent/);
    assert.match(publicHtml, /studio-rich-text\.js/);
    assert.match(publicHtml, /StudioRichText\.renderElementContent/);

    assert.match(stateJs, /inlineSelection:\s*null/);
    assert.match(rendererJs, /StudioRichText\.renderElementContent/);
    assert.match(interJs, /applyInlineRangeAction/);
    assert.match(interJs, /getActiveInlineRange/);
    assert.match(interJs, /extractRunsFromNode/);
    assert.match(interJs, /restoreSelectionOffsets/);
    assert.match(panelsJs, /applyInlineRangeAction/);
    assert.match(panelsJs, /clearStyleOverrideInRuns/);
    assert.match(panelsJs, /getRangeFormatState/);
    assert.match(adapterJs, /Array\.isArray\(el\.runs\)/);
});

test('5B. Kho cá nhân Vault v2 cho phép nhiều mục ưu tiên/nhóm, chống nhận nhầm năm học thành SĐT và 20/20 mẫu CV đủ projects + experience', () => {
    const pbCtrl = readText('Controllers/ProfileBlocksController.cs');
    const pbJs = readText('wwwroot/js/canvas-studio/studio-profile-blocks.js');

    // Không nhận nhầm mốc năm "2022 - 2026" thành SĐT, không tự chèn mới Portfolio/LinkedIn, tính neededShift chống khoảng trống thừa
    assert.match(pbCtrl, /isYearRange/);
    assert.match(pbCtrl, /prioritySlotTracker/);
    assert.match(pbCtrl, /neededShift/);
    assert.match(pbCtrl, /"certifications",\s*"certificates"/);
    assert.match(pbCtrl, /el\.Remove\("runs"\)/);

    assert.match(pbJs, /vaultContactAutoApplied/);
    assert.match(pbJs, /neededShift/);
    assert.match(pbJs, /sectionAliasesMap/);
    assert.match(pbJs, /measureAndReflowAllPages/);
    assert.match(pbJs, /delete el\.runs/);

    // Kiểm chứng 20/20 mẫu JSON đều có projects trong sampleData/flows và vẫn giữ blueprint experience
    const tplDir = path.join(repoRoot, 'Data/CanvasTemplates');
    const files = fs.readdirSync(tplDir).filter(f => f.endsWith('.json')).sort();
    assert.equal(files.length, 20);
    for (const f of files) {
        const d = JSON.parse(fs.readFileSync(path.join(tplDir, f), 'utf8'));
        const flowKeys = (d.blueprint?.flows || []).flatMap(fl => (fl.sections || []).map(s => s.sectionKey));
        assert.ok(flowKeys.includes('projects'), `${f} thiếu section blueprint projects`);
        assert.ok(flowKeys.includes('experience'), `${f} thiếu section blueprint experience`);
        assert.ok(d.sampleData?.sections?.projects, `${f} thiếu sampleData.sections.projects`);
    }

    // Kiểm tra cú pháp JS
    execFileSync(process.execPath, ['--check', path.join(repoRoot, 'wwwroot/js/canvas-studio/studio-profile-blocks.js')], { stdio: 'pipe' });
    execFileSync(process.execPath, ['--check', path.join(repoRoot, 'wwwroot/js/canvas-studio/studio-rich-text.js')], { stdio: 'pipe' });
});

test('5C. Trang Quản trị Mẫu CV (/TemplateAdmin) có Live Preview A4, Modal 2 bước, Dark Mode và phân quyền Admin', () => {
    const ctrl = readText('Controllers/TemplateAdminController.cs');
    const view = readText('Views/TemplateAdmin/Index.cshtml');
    const layout = readText('Views/Shared/_Layout.cshtml');
    const svc = readText('Services/CanvasTemplateService.cs');

    assert.match(ctrl, /\[Authorize\(Roles\s*=\s*"Admin"\)\]/);
    assert.match(ctrl, /GetAllTemplatesAsync/);
    assert.match(ctrl, /CanvasTemplateService\.InvalidateCache\(\)/);
    assert.match(ctrl, /activeCount\s*<=\s*1/);
    assert.match(ctrl, /TrySyncTemplateJsonMetadata/);

    assert.match(svc, /GetAllTemplatesAsync/);
    assert.match(view, /canvas-mini-preview\.js/);
    assert.match(view, /id="templateDetailModal"/);
    assert.match(view, /id="btnSwitchToEdit"/);
    assert.match(view, /id="btnCancelEdit"/);
    assert.match(view, /id="btnSaveTemplate"/);
    assert.match(view, /\[data-bs-theme="dark"\]/);
    assert.match(view, /force-light-card/);
    assert.match(view, /registry:\s*window\.CanvasTemplatesRegistry/);

    assert.match(layout, /href="\/TemplateAdmin"/);
    assert.match(layout, /currentController == "TemplateAdmin"/);
});
