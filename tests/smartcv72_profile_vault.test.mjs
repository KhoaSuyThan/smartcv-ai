import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { execFileSync } from 'node:child_process';
import { createRequire } from 'node:module';

const require = createRequire(import.meta.url);
const repoRoot = process.cwd();

function readText(relPath) {
    return fs.readFileSync(path.join(repoRoot, relPath), 'utf8');
}

// Kiểm tra va chạm hộp chữ (AABB) có nới biên dung sai 1px cho phần tử văn bản
function boxesOverlap(a, b) {
    const tol = 1;
    const ax1 = (a.x || 0) + tol;
    const ay1 = (a.y || 0) + tol;
    const ax2 = (a.x || 0) + (a.width || 0) - tol;
    const ay2 = (a.y || 0) + (a.height || 0) - tol;

    const bx1 = (b.x || 0) + tol;
    const by1 = (b.y || 0) + tol;
    const bx2 = (b.x || 0) + (b.width || 0) - tol;
    const by2 = (b.y || 0) + (b.height || 0) - tol;

    return ax1 < bx2 && ax2 > bx1 && ay1 < by2 && ay2 > by1;
}

test('P2-9. CanvasPayloadValidator cho phép URL ảnh avatar từ Kho cá nhân (/api/profile-blocks/avatar/)', () => {
    const validator = readText('Services/CanvasPayloadValidator.cs');
    assert.match(validator, /\/api\/profile-blocks\/avatar\//);
    assert.match(validator, /javascript:/);
});

test('P2-10. Cả 20/20 mẫu CV Canvas biên dịch sạch liên kết IT (GitHub, Portfolio, LinkedIn) và tự ẩn trường trống', () => {
    const engine = require(path.join(repoRoot, 'wwwroot/js/canvas-studio/canvas-blueprint-engine.js'));
    const tplDir = path.join(repoRoot, 'Data/CanvasTemplates');
    const files = fs.readdirSync(tplDir).filter(f => f.endsWith('.json')).sort();
    assert.equal(files.length, 20, `Kỳ vọng đủ 20 mẫu CV, thấy ${files.length}`);

    for (const f of files) {
        const tpl = JSON.parse(fs.readFileSync(path.join(tplDir, f), 'utf8'));
        const generalFull = {
            ...(tpl.sampleData?.general || {}),
            email: 'sv@hutech.edu.vn',
            github: 'https://github.com/KhoaSuyThan',
            portfolio: 'https://khoa.dev',
            linkedin: ''
        };
        const compiled = engine.compileBlueprint(tpl, generalFull, tpl.sampleData?.sections || {}, 2);
        const els = compiled.pages[0]?.elements || [];
        const ghEl = els.find(e => e.binding?.target === 'general.github');
        const pfEl = els.find(e => e.binding?.target === 'general.portfolio');
        const liEl = els.find(e => e.binding?.target === 'general.linkedin');

        assert.ok(ghEl && ghEl.text === 'github.com/KhoaSuyThan', `${f}: thiếu hoặc sai phần tử general.github`);
        assert.ok(pfEl && pfEl.text === 'khoa.dev', `${f}: thiếu hoặc sai phần tử general.portfolio`);
        assert.equal(liEl, undefined, `${f}: trường LinkedIn để trống phải tự ẩn, không được render`);
    }
});

test('P2-11. Đồng bộ 2 chiều Liên kết IT giữa /Account/Profile, Kho cá nhân CV Studio và Dự phòng Chấm Git', () => {
    const accCtrl = readText('Controllers/AccountController.cs');
    const pbCtrl = readText('Controllers/ProfileBlocksController.cs');
    const helperCs = readText('Services/ProfileContactLinksHelper.cs');
    const pbJs = readText('wwwroot/js/canvas-studio/studio-profile-blocks.js');
    const gitSvc = readText('Services/GitEvaluationService.cs');
    const studioHtml = readText('Views/Resume/Studio.cshtml');
    const rendererJs = readText('wwwroot/js/canvas-studio/studio-renderer.js');
    const adapterJs = readText('wwwroot/js/canvas-studio/canvas-data-adapter.js');
    const uiPanelsJs = readText('wwwroot/js/canvas-studio/studio-ui-panels.js');
    const ioJs = readText('wwwroot/js/canvas-studio/studio-io.js');

    assert.match(accCtrl, /LoadEffectiveLinksAsync/);
    assert.match(accCtrl, /SyncFromUserProfileToVaultAsync/);
    assert.match(pbCtrl, /\/api\/profile-blocks\/contact-links/);
    assert.match(pbCtrl, /ContactLinksCategory/);
    assert.match(pbCtrl, /CanvasDocument/);
    assert.match(helperCs, /BuildMergedPortfolioLinks/);
    assert.match(pbJs, /extractItLinksFromCurrentCanvas/);
    assert.match(pbJs, /\/api\/profile-blocks\/contact-links/);
    assert.match(pbJs, /vaultPriorityApplied/);
    assert.match(gitSvc, /GetSavedGithubLinkFromProfileAsync/);

    // Kiểm tra giao diện Studio & Dark Mode
    assert.match(studioHtml, /data-sidebar-tab="vault"/);
    assert.match(studioHtml, /id="sidebarPane_vault"/);
    assert.match(studioHtml, /id="modalSaveToProfileBlock"/);
    assert.match(studioHtml, /id="modalEditItLinks"/);
    assert.match(studioHtml, /\[data-bs-theme="dark"\] \.pb-vault-profile-card/);
    assert.match(studioHtml, /href="\/Account\/Profile"/);
    assert.match(studioHtml, /studio-profile-blocks\.js/);

    // Kiểm tra nút Lưu Kho trên thanh nổi + loading eager + sourceBlockId + hooks
    assert.match(rendererJs, /bb-float-vault/);
    assert.match(rendererJs, /openSaveSelectedToVaultModal/);
    assert.match(rendererJs, /img\.loading\s*=\s*'eager'/);
    assert.match(adapterJs, /sourceBlockId/);
    assert.match(adapterJs, /sourceBlockRole/);
    assert.match(uiPanelsJs, /refreshVaultTab/);
    assert.match(ioJs, /onDocumentLoaded/);

    // Kiểm tra cú pháp JS
    for (const rel of [
        'wwwroot/js/canvas-studio/studio-profile-blocks.js',
        'wwwroot/js/canvas-studio/canvas-blueprint-engine.js',
        'wwwroot/js/canvas-studio/canvas-data-adapter.js',
        'wwwroot/js/canvas-studio/studio-renderer.js',
        'wwwroot/js/canvas-studio/studio-ui-panels.js',
        'wwwroot/js/canvas-studio/studio-io.js'
    ]) {
        execFileSync(process.execPath, ['--check', path.join(repoRoot, rel)], { stdio: 'pipe' });
    }
});

test('P2-12. Cả 20/20 mẫu CV với 0/1/3 liên kết IT: 0 vượt mép A4, 0 chồng chữ liên kết IT và giữ nguyên tỷ lệ khung avatar', () => {
    const engine = require(path.join(repoRoot, 'wwwroot/js/canvas-studio/canvas-blueprint-engine.js'));
    const tplDir = path.join(repoRoot, 'Data/CanvasTemplates');
    const files = fs.readdirSync(tplDir).filter(f => f.endsWith('.json')).sort();
    assert.equal(files.length, 20);

    const scenarios = [
        { label: '0-links', override: { email: 'sv@smartcv.local', github: '', portfolio: '', linkedin: '' } },
        { label: '1-link', override: { email: 'sv@smartcv.local', github: 'https://github.com/KhoaSuyThan', portfolio: '', linkedin: '' } },
        { label: '3-links', override: { email: 'sv@smartcv.local', github: 'https://github.com/KhoaSuyThan', portfolio: 'https://portfolio.dev', linkedin: 'https://linkedin.com/in/khoa' } }
    ];

    for (const f of files) {
        const tpl = JSON.parse(fs.readFileSync(path.join(tplDir, f), 'utf8'));
        const origById = new Map((tpl.blueprint?.staticElements || []).filter(e => e.id).map(e => [e.id, e]));
        for (const sc of scenarios) {
            const general = { ...(tpl.sampleData?.general || {}), ...sc.override };
            const compiled = engine.compileBlueprint(tpl, general, tpl.sampleData?.sections || {}, 3);

            // Kiểm tra không tràn mép A4 & không méo avatar
            for (const p of compiled.pages) {
                for (const el of p.elements) {
                    const right = (el.x || 0) + (el.width || 0);
                    const bottom = (el.y || 0) + (el.height || 0);
                    assert.ok((el.x || 0) >= 0 && (el.y || 0) >= 0 && right <= 794 && bottom <= 1123,
                        `${f} [${sc.label}] P${p.pageIndex} ${el.id} vượt mép A4 (${el.x},${el.y},${el.width}x${el.height})`);

                    const idL = String(el.id || '').toLowerCase();
                    const grpL = String(el.groupId || '').toLowerCase();
                    if (idL.includes('avatar') || grpL.includes('avatar')) {
                        const orig = origById.get(el.id);
                        if (orig) {
                            assert.equal(el.width, orig.width, `${f} [${sc.label}] ${el.id} bị đổi width`);
                            assert.equal(el.height, orig.height, `${f} [${sc.label}] ${el.id} bị kéo dẹt height`);
                        }
                    }
                }
            }

            // Kiểm tra không chồng chữ giữa các phần tử liên kết IT vừa chèn và các phần tử text khác trên trang 1
            const p1Texts = (compiled.pages[0]?.elements || []).filter(e => e.type === 'text');
            const itEls = p1Texts.filter(e => ['general.github', 'general.portfolio', 'general.linkedin'].includes(e.binding?.target));
            for (const itEl of itEls) {
                for (const other of p1Texts) {
                    if (other === itEl || other.id === itEl.id) continue;
                    assert.equal(boxesOverlap(itEl, other), false,
                        `${f} [${sc.label}] chồng chữ giữa ${itEl.id} (${itEl.x},${itEl.y},${itEl.width}x${itEl.height}) và ${other.id} (${other.x},${other.y},${other.width}x${other.height})`);
                }
            }
        }
    }
});

test('P2-24. Thẻ lọc ngành (Role Tags) và SQL Schema UserProfileBlocks đồng bộ đúng quy chuẩn DoAnCS', () => {
    const sqlSchema = readText('DtbDoAnCS/SMARTCV_72_Profile_Vault_Schema.sql');
    const createTables = readText('DtbDoAnCS/CreateTables.sql');
    const initCs = readText('Services/ProfileBlocksDatabaseInitializer.cs');
    const programCs = readText('Program.cs');
    const pbCtrl = readText('Controllers/ProfileBlocksController.cs');
    const studioHtml = readText('Views/Resume/Studio.cshtml');
    const pbJs = readText('wwwroot/js/canvas-studio/studio-profile-blocks.js');

    assert.match(sqlSchema, /CREATE TABLE \[UserProfileBlocks\]/);
    assert.match(sqlSchema, /ON DELETE CASCADE/);
    assert.match(createTables, /CREATE TABLE \[UserProfileBlocks\]/);
    assert.match(initCs, /UserProfileBlocks/);
    assert.match(programCs, /ProfileBlocksDatabaseInitializer\.EnsureSchemaAsync/);

    assert.match(pbCtrl, /public List<string>\? RoleTags/);
    assert.match(pbCtrl, /MergeRoleTagsIntoContentJson/);
    assert.match(pbCtrl, /ExtractRoleTags/);
    assert.match(pbCtrl, /\[FromQuery\] string\? roleTag = null/);
    assert.match(studioHtml, /id="vaultRoleFilterBar"/);
    assert.match(studioHtml, /id="btnRefreshProfileBlocks"/);
    assert.match(studioHtml, /id="spbRoleTagsWrap"/);
    assert.doesNotMatch(studioHtml, /id="btnToggleAddRoleTag"/);
    assert.match(pbJs, /renderVaultRoleFilterBar/);
    assert.match(pbJs, /getSelectedModalRoleTags/);
});
