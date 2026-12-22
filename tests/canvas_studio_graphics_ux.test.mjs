import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import vm from 'node:vm';
import { execFileSync } from 'node:child_process';
import { createRequire } from 'node:module';

const require = createRequire(import.meta.url);
const repoRoot = path.resolve('.');

const readText = (relPath) => fs.readFileSync(path.join(repoRoot, relPath), 'utf8');

function createMockElement(tag = 'div', attrs = {}) {
  const classes = new Set((attrs.className || '').split(/\s+/).filter(Boolean));
  const listeners = new Map();
  const children = [];
  const style = {};
  return {
    tagName: tag.toUpperCase(),
    id: attrs.id || '',
    dataset: { ...(attrs.dataset || {}) },
    style,
    children,
    value: '',
    textContent: '',
    innerHTML: '',
    loading: '',
    draggable: false,
    classList: {
      add: (...cs) => cs.forEach(c => classes.add(c)),
      remove: (...cs) => cs.forEach(c => classes.delete(c)),
      contains: (c) => classes.has(c),
      toggle: (c, force) => {
        if (force === undefined) {
          if (classes.has(c)) { classes.delete(c); return false; }
          classes.add(c); return true;
        }
        if (force) classes.add(c); else classes.delete(c);
        return Boolean(force);
      }
    },
    addEventListener: (ev, cb) => {
      if (!listeners.has(ev)) listeners.set(ev, []);
      listeners.get(ev).push(cb);
    },
    removeEventListener: (ev, cb) => {
      if (!listeners.has(ev)) return;
      listeners.set(ev, listeners.get(ev).filter(f => f !== cb));
    },
    click: () => {
      for (const cb of (listeners.get('click') || [])) cb({ stopPropagation() {}, preventDefault() {} });
    },
    appendChild: (ch) => { children.push(ch); return ch; },
    querySelector: () => null,
    querySelectorAll: () => [],
    setAttribute: () => {},
    getAttribute: () => null
  };
}

test('1. Cả 20/20 mẫu CV không vượt mép in A4 và không biến dạng khung avatar trên cả 3 kịch bản liên kết IT', () => {
  const engine = require(path.join(repoRoot, 'wwwroot/js/canvas-studio/canvas-blueprint-engine.js'));
  const tplDir = path.join(repoRoot, 'Data/CanvasTemplates');
  const files = fs.readdirSync(tplDir).filter(f => f.endsWith('.json')).sort();
  assert.equal(files.length, 20, `Kỳ vọng đúng 20 mẫu CV, nhận ${files.length}`);

  const scenarios = [
    null,
    { github: 'https://github.com/KhoaSuyThan', portfolio: '', linkedin: '' },
    { github: 'https://github.com/KhoaSuyThan', portfolio: 'https://portfolio.dev', linkedin: 'https://linkedin.com/in/khoa' }
  ];

  const targetAvatarTemplates = new Set([
    'tran-hoai-thu.json',
    'creative-timeline.json',
    'professional-two-column.json',
    'do-quynh-an-nhien.json'
  ]);
  let checkedAvatarTemplates = 0;

  for (const f of files) {
    const tpl = JSON.parse(fs.readFileSync(path.join(tplDir, f), 'utf8'));
    const origById = new Map((tpl.blueprint?.staticElements || []).filter(e => e.id).map(e => [e.id, e]));
    if (targetAvatarTemplates.has(f)) checkedAvatarTemplates++;

    for (const ov of scenarios) {
      const general = { ...(tpl.sampleData?.general || {}) };
      if (ov) Object.assign(general, { email: 'sv@student.smartcv.vn' }, ov);
      const compiled = engine.compileBlueprint(tpl, general, tpl.sampleData?.sections || {}, 3);

      for (const p of compiled.pages) {
        for (const el of p.elements) {
          const right = (el.x || 0) + (el.width || 0);
          const bottom = (el.y || 0) + (el.height || 0);
          assert.ok(
            (el.x || 0) >= 0 && (el.y || 0) >= 0 && right <= 794 && bottom <= 1123,
            `${f} P${p.pageIndex} ${el.id} vượt mép A4 (${el.x},${el.y},${el.width}x${el.height})`
          );

          const idL = String(el.id || '').toLowerCase();
          const grpL = String(el.groupId || '').toLowerCase();
          if (idL.includes('avatar') || grpL.includes('avatar')) {
            const orig = origById.get(el.id);
            if (orig) {
              assert.equal(el.width, orig.width, `${f} ${el.id} bị đổi width`);
              assert.equal(el.height, orig.height, `${f} ${el.id} bị kéo dẹt height`);
            }
          }
        }
      }
    }
  }
  assert.equal(checkedAvatarTemplates, 4, 'Phải kiểm tra đủ 4 mẫu từng gặp lỗi méo avatar');
});

test('2. Đồng bộ co giãn cặp el-avatar & el-avatar-ring, bo tròn 50% mượt và img.loading = eager', () => {
  const interactionsJs = readText('wwwroot/js/canvas-studio/studio-interactions.js');
  const rendererJs = readText('wwwroot/js/canvas-studio/studio-renderer.js');
  const miniJs = readText('wwwroot/js/canvas-studio/canvas-mini-preview.js');

  assert.match(interactionsJs, /avatarPartner/);
  assert.match(interactionsJs, /partnerPads/);
  assert.match(interactionsJs, /borderRadius\s*=\s*'50%'/);
  assert.match(rendererJs, /isAvatarRing/);
  assert.match(rendererJs, /isRoundImg/);
  assert.match(rendererJs, /img\.loading\s*=\s*'eager'/);
  assert.match(miniJs, /isAvRing/);
  assert.match(miniJs, /node\.style\.borderRadius\s*=\s*'50%'/);

  // Thực thi trực tiếp initiateElementResize trong VM với cặp el-avatar + el-avatar-ring
  const avatarEl = { id: 'el-avatar', type: 'image', groupId: 'grp-avatar', x: 68, y: 42, width: 128, height: 128, borderRadius: 64, isLocked: false };
  const ringEl = { id: 'el-avatar-ring', type: 'shape', shapeType: 'rectangle', groupId: 'grp-avatar', x: 64, y: 38, width: 136, height: 136, borderRadius: 68, isLocked: false };
  const imgChild = { style: {} };
  const avatarNode = { style: {}, querySelector: (sel) => sel === 'img' ? imgChild : null };
  const ringNode = { style: {}, querySelector: () => null };
  const bBoxNode = { style: {} };
  const winListeners = new Map();

  const windowObj = {
    CanvasStudio: {
      appState: { zoom: 1, documentData: { pages: [{ id: 'page-1', elements: [ringEl, avatarEl] }] } },
      activeBenchmark: { isInteracting: false, execTimes: [] },
      takeSnapshot: () => '{}',
      pushUndoSnapshot: () => {},
      getPageSurfaceMetrics: () => ({ scaleX: 1, scaleY: 1, rect: { left: 0, top: 0, width: 794, height: 1123 } })
    },
    CanvasMathCore: {
      normalizeZoomDelta: (d, s) => d / s,
      projectPointerToLocal: (dx, dy) => ({ localDx: dx, localDy: dy }),
      computeResizeWithAnchor: (x, y, w, h, dx, dy) => ({ x, y, width: w + dx, height: h + dy })
    },
    cycleMockSaveState: () => {},
    addEventListener: (ev, cb) => winListeners.set(ev, cb),
    removeEventListener: (ev) => winListeners.delete(ev)
  };
  const docObj = {
    getElementById: (id) => {
      if (id === 'node_el-avatar') return avatarNode;
      if (id === 'node_el-avatar-ring') return ringNode;
      if (id === 'bBox_page-1') return bBoxNode;
      return null;
    }
  };
  vm.runInNewContext(interactionsJs, {
    window: windowObj,
    document: docObj,
    performance: { now: () => 0 },
    console,
    setTimeout,
    requestAnimationFrame: () => 0
  });

  windowObj.CanvasStudio.initiateElementResize({ clientX: 100, clientY: 100 }, avatarEl, 'se', 'page-1');
  const onMove = winListeners.get('mousemove');
  const onUp = winListeners.get('mouseup');
  assert.equal(typeof onMove, 'function');
  onMove({ clientX: 140, clientY: 120, shiftKey: false });
  onUp();

  assert.equal(avatarEl.width, 168);
  assert.equal(avatarEl.height, 148);
  assert.equal(avatarEl.borderRadius, 999);
  assert.equal(avatarNode.style.borderRadius, '50%');
  assert.equal(imgChild.style.borderRadius, '50%');

  // Khung viền el-avatar-ring co giãn đồng bộ đúng lề pad 4px mọi cạnh
  assert.equal(ringEl.x, 64);
  assert.equal(ringEl.y, 38);
  assert.equal(ringEl.width, 176);
  assert.equal(ringEl.height, 156);
  assert.equal(ringEl.borderRadius, 999);
  assert.equal(ringNode.style.borderRadius, '50%');
  assert.equal(ringNode.style.width, '176px');
  assert.equal(ringNode.style.height, '156px');
});

test('3. Tự tạo node el-avatar lồng khít bên trong khung viền khi CV bị thiếu node ảnh', () => {
  const ioJs = readText('wwwroot/js/canvas-studio/studio-io.js');
  const windowObj = {
    CanvasStudio: { appState: { documentId: 1, documentData: { pages: [] } } },
    CANVAS_STUDIO_CONFIG: {},
    addEventListener: () => {}
  };
  vm.runInNewContext(ioJs, {
    window: windowObj,
    document: { querySelector: () => null, getElementById: () => null, addEventListener: () => {} },
    fetch: async () => ({ ok: false }),
    console,
    setTimeout,
    clearTimeout,
    URLSearchParams
  });

  // Case A: có el-avatar-ring, thiếu el-avatar
  const pageA = {
    id: 'page-1',
    elements: [
      { id: 'el-avatar-ring', type: 'shape', shapeType: 'rectangle', groupId: 'grp-avatar', x: 64, y: 38, width: 136, height: 136, zIndex: 2, borderRadius: 68 }
    ]
  };
  const created = windowObj.CanvasStudio.ensureAvatarNodeInRing(pageA, '/uploads/avatar.png');
  assert.ok(created, 'Phải tạo node ảnh mới');
  assert.equal(created.id, 'el-avatar');
  assert.equal(created.type, 'image');
  assert.equal(created.x, 68);
  assert.equal(created.y, 42);
  assert.equal(created.width, 128);
  assert.equal(created.height, 128);
  assert.equal(created.borderRadius, 64);
  assert.equal(created.src, '/uploads/avatar.png');
  assert.equal(created.zIndex, 4);
  assert.equal(created.binding.target, 'general.avatar');

  // Case B: template cũ đặt id hình tròn là el-avatar -> đổi tên ring tránh trùng ID DOM
  const pageB = {
    id: 'page-1',
    elements: [
      { id: 'el-avatar', type: 'shape', shapeType: 'rectangle', x: 60, y: 40, width: 120, height: 120, zIndex: 2, borderRadius: 60 }
    ]
  };
  const createdB = windowObj.CanvasStudio.ensureAvatarNodeInRing(pageB, '/uploads/b.png');
  assert.equal(createdB.id, 'el-avatar');
  assert.equal(pageB.elements[0].id, 'el-avatar-ring');
  assert.equal(new Set(pageB.elements.map(e => e.id)).size, 2, 'Không được trùng ID giữa ring và image');
});

test('4. Bổ sung mục Sở thích (hobbies) & nhận diện heading chuẩn không báo nhầm thân bài', () => {
  const stateJs = readText('wwwroot/js/canvas-studio/studio-state.js');
  const panelsJs = readText('wwwroot/js/canvas-studio/studio-ui-panels.js');

  assert.match(stateJs, /key:\s*'hobbies'/);
  assert.match(stateJs, /name:\s*'Sở Thích'/);
  assert.match(panelsJs, /target\.includes\('hobb'\)/);
  assert.match(panelsJs, /\(sở thích\|hobbies\|interests\)\/i\.test\(blob\)/);
  assert.match(panelsJs, /isShortSingleLine && looksLikeHeading/);
});

test('5. Ẩn động tab Thuộc tính (data-sidebar-tab="layers") và tự quay về tab Thiết kế khi bỏ chọn', () => {
  const studioHtml = readText('Views/Resume/Studio.cshtml');
  assert.match(studioHtml, /<button[^>]*class="rail-btn d-none"[^>]*data-sidebar-tab="layers"/);

  const panelsJs = readText('wwwroot/js/canvas-studio/studio-ui-panels.js');
  const layersBtn = createMockElement('button', { className: 'rail-btn active', dataset: { sidebarTab: 'layers' } });
  const designBtn = createMockElement('button', { className: 'rail-btn', dataset: { sidebarTab: 'design' } });
  let designClicked = false;
  designBtn.addEventListener('click', () => {
    designClicked = true;
    layersBtn.classList.remove('active');
    designBtn.classList.add('active');
  });

  const emptyState = createMockElement('div', { id: 'inspectorEmptyState' });
  const content = createMockElement('div', { id: 'inspectorContent' });
  let selectedEl = null;

  const windowObj = {
    CanvasStudio: {
      appState: { selectedElementId: null, documentData: { pages: [] } },
      getSelectedElement: () => selectedEl,
      isPageLocked: () => false
    }
  };
  const docObj = {
    querySelector: (sel) => {
      if (sel === '.sidebar-rail .rail-btn[data-sidebar-tab="layers"]') return layersBtn;
      if (sel === '.sidebar-rail .rail-btn[data-sidebar-tab="design"]') return designBtn;
      return null;
    },
    getElementById: (id) => {
      if (id === 'inspectorEmptyState') return emptyState;
      if (id === 'inspectorContent') return content;
      return null;
    }
  };
  vm.runInNewContext(panelsJs, {
    window: windowObj,
    document: docObj,
    console,
    setTimeout,
    clearTimeout,
    requestAnimationFrame: () => 0
  });

  // Bỏ chọn khi đang đứng ở tab Thuộc tính -> ẩn tab & tự quay về tab Thiết kế
  selectedEl = null;
  windowObj.CanvasStudio.syncInspectorWithSelectedElement();
  assert.equal(layersBtn.classList.contains('d-none'), true);
  assert.equal(designClicked, true);
  assert.equal(designBtn.classList.contains('active'), true);

  // Chọn 1 phần tử -> tab Thuộc tính hiện lại ngay lập tức
  selectedEl = { id: 'el-fullname', type: 'text', text: 'Nguyễn Văn A', x: 50, y: 40, width: 300, height: 30 };
  windowObj.CanvasStudio.syncInspectorWithSelectedElement();
  assert.equal(layersBtn.classList.contains('d-none'), false);
  assert.equal(content.style.display, 'block');
});

test('6. Kiểm tra cú pháp (node --check) cho toàn bộ 8 file JS Canvas Studio liên quan', () => {
  const jsFiles = [
    'wwwroot/js/canvas-studio/canvas-blueprint-engine.js',
    'wwwroot/js/canvas-studio/canvas-data-adapter.js',
    'wwwroot/js/canvas-studio/studio-interactions.js',
    'wwwroot/js/canvas-studio/studio-renderer.js',
    'wwwroot/js/canvas-studio/canvas-mini-preview.js',
    'wwwroot/js/canvas-studio/studio-state.js',
    'wwwroot/js/canvas-studio/studio-ui-panels.js',
    'wwwroot/js/canvas-studio/studio-io.js'
  ];
  for (const rel of jsFiles) {
    execFileSync(process.execPath, ['--check', path.join(repoRoot, rel)], { stdio: 'pipe' });
  }
});
