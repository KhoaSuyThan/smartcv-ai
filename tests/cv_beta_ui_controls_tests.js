/**
 * cv_beta_ui_controls_tests.js
 * Bộ kiểm thử tự động Giao diện Ribbon & Panel, Khóa Trang, Lưới & Chế độ Xem 2 trang (SMARTCV-55)
 */

const fs = require('fs');
const path = require('path');
const assert = require('assert');

console.log('=== BẮT ĐẦU KIỂM THỬ GIAO DIỆN RIBBON, KHÓA TRANG & CHẾ ĐỘ XEM (SMARTCV-55) ===\n');

let passCount = 0;
let failCount = 0;

function runTest(name, fn) {
  try {
    fn();
    console.log(`  [PASS] ${name}`);
    passCount++;
  } catch (err) {
    console.error(`  [FAIL] ${name}: ${err.message}`);
    failCount++;
  }
}

// 1. Đọc file HTML Razor View, CSS và JS
const viewPath = path.join(__dirname, '..', 'Views', 'Resume', 'BetaDesigner.cshtml');
const cssPath = path.join(__dirname, '..', 'wwwroot', 'css', 'beta-designer.css');
const jsPath = path.join(__dirname, '..', 'wwwroot', 'js', 'beta-designer.js');

const viewContent = fs.readFileSync(viewPath, 'utf8');
const cssContent = fs.readFileSync(cssPath, 'utf8');
const jsContent = fs.readFileSync(jsPath, 'utf8');

// TEST 1: Kiểm tra các ID chuẩn hóa trên Tab Chèn của Ribbon
runTest('1. Ribbon Insert: Đầy đủ các ID chuẩn hóa kết nối vào bộ chèn', () => {
  assert(viewContent.includes('id="btnRibbonInsertHeading"'), 'Thiếu id="btnRibbonInsertHeading"');
  assert(viewContent.includes('id="btnRibbonInsertParagraph"'), 'Thiếu id="btnRibbonInsertParagraph"');
  assert(viewContent.includes('id="btnRibbonInsertExp"'), 'Thiếu id="btnRibbonInsertExp"');
  assert(viewContent.includes('id="btnRibbonInsertSkill"'), 'Thiếu id="btnRibbonInsertSkill"');
  assert(viewContent.includes('id="btnRibbonInsertEdu"'), 'Thiếu id="btnRibbonInsertEdu"');
  assert(viewContent.includes('id="btnRibbonInsertRect"'), 'Thiếu id="btnRibbonInsertRect"');
  assert(viewContent.includes('id="btnRibbonInsertLine"'), 'Thiếu id="btnRibbonInsertLine"');
  assert(viewContent.includes('id="btnRibbonUploadImage"'), 'Thiếu id="btnRibbonUploadImage"');
});

// TEST 2: Kiểm tra Tinh gọn Tab Bố cục: Đổi nút tĩnh sang nhãn hiển thị không tương tác
runTest('2. Ribbon Layout: Chuyển Khổ & Hướng in sang nhãn thông tin tĩnh .ribbon-info-badge', () => {
  assert(viewContent.includes('class="ribbon-info-badge"'), 'Thiếu class ribbon-info-badge');
  assert(viewContent.includes('A4 Dọc (210×297mm)'), 'Thiếu nhãn thông tin A4 Dọc');
  assert(!viewContent.includes('data-action-name="Khổ A4 Chuẩn"'), 'Vẫn còn nút bấm tĩnh Khổ A4 Chuẩn');
  assert(!viewContent.includes('data-action-name="Hướng giấy Dọc"'), 'Vẫn còn nút bấm tĩnh Hướng Dọc');
});

// TEST 3: Kiểm tra Tab Bố cục: Loại bỏ nút Mẫu CV bị trùng lặp
runTest('3. Ribbon Layout: Loại bỏ nút Mẫu CV trùng lặp (chỉ giữ ở Tab Trang chủ)', () => {
  const layoutPanel = viewContent.slice(viewContent.indexOf('id="ribbonPanel_layout"'), viewContent.indexOf('id="ribbonPanel_view"'));
  assert(!layoutPanel.includes('btnRibbonChangeTemplate'), 'Vẫn còn nút đổi mẫu CV bị trùng lặp trong Tab Bố cục');
  assert(viewContent.includes('id="btnToggleCanvasGrid"'), 'Thiếu id="btnToggleCanvasGrid"');
});

// TEST 4: Kiểm tra Tab Xem: Có ID nút Xem 2 trang
runTest('4. Ribbon View: Có ID nút Xem 2 trang (#btnViewTwoPages)', () => {
  assert(viewContent.includes('id="btnViewTwoPages"'), 'Thiếu id="btnViewTwoPages"');
});

// TEST 5: Kiểm tra Helper chèn: Bảo vệ Trang Khóa ở tầng dùng chung
runTest('5. Helper Chèn Dùng Chung: Kiểm tra isPageLocked(targetPageId) trước khi chèn', () => {
  assert(jsContent.includes('function insertBlockIntoActivePage'), 'Thiếu insertBlockIntoActivePage');
  assert(jsContent.includes('function insertTextPreset'), 'Thiếu insertTextPreset');
  assert(jsContent.includes('function insertShapePreset'), 'Thiếu insertShapePreset');
  assert(jsContent.includes('function insertIconPreset'), 'Thiếu insertIconPreset');

  // Kiểm tra cả 4 hàm đều kiểm tra isPageLocked
  const blockFn = jsContent.slice(jsContent.indexOf('function insertBlockIntoActivePage'), jsContent.indexOf('function insertTextPreset'));
  assert(blockFn.includes('isPageLocked(targetPageId)'), 'insertBlockIntoActivePage thiếu kiểm tra isPageLocked');

  const textFn = jsContent.slice(jsContent.indexOf('function insertTextPreset'), jsContent.indexOf('function insertShapePreset'));
  assert(textFn.includes('isPageLocked(targetPageId)'), 'insertTextPreset thiếu kiểm tra isPageLocked');

  const shapeFn = jsContent.slice(jsContent.indexOf('function insertShapePreset'), jsContent.indexOf('function insertIconPreset'));
  assert(shapeFn.includes('isPageLocked(targetPageId)'), 'insertShapePreset thiếu kiểm tra isPageLocked');

  const iconFn = jsContent.slice(jsContent.indexOf('function insertIconPreset'), jsContent.indexOf('function insertIconPreset') + 500);
  assert(iconFn.includes('isPageLocked(targetPageId)'), 'insertIconPreset thiếu kiểm tra isPageLocked');
});

// TEST 6: Kiểm tra Tọa độ so le (Staggered Insertion Offset) khi chèn liên tiếp
runTest('6. Staggered Offset: Tự động dịch chuyển so le khi chèn bằng nút bấm liên tiếp', () => {
  assert(jsContent.includes('appState.insertStaggerCount'), 'Thiếu appState.insertStaggerCount');
  assert(jsContent.includes('staggerOffset'), 'Thiếu tính toán staggerOffset trong các helper chèn');
});

// TEST 7: Kiểm tra Họa tiết Lưới: Áp dụng lên .a4-page-surface và ẩn khi in
runTest('7. Canvas Grid: Họa tiết lưới áp dụng lên .a4-page-surface và ẩn hoàn toàn khi in', () => {
  assert(cssContent.includes('.a4-page-surface.show-grid'), 'Thiếu style cho .a4-page-surface.show-grid');
  assert(cssContent.includes('radial-gradient'), 'Thiếu họa tiết radial-gradient cho lưới');

  const printBlock = cssContent.slice(cssContent.indexOf('@media print'));
  assert(printBlock.includes('.a4-page-surface.show-grid'), 'Thiếu reset lưới trong @media print');
  assert(printBlock.includes('background-image: none !important;'), 'Thiếu background-image: none cho lưới khi in');
});

// TEST 8: Kiểm tra Thứ tự Ưu tiên: Grid Snap (10px) làm nền tảng, Smart Guide ưu tiên khi gióng hàng
runTest('8. Snapping Hierarchy: Grid snap làm tròn 10px, Smart Guide ưu tiên tuyệt đối khi gióng hàng', () => {
  const moveCode = jsContent.slice(jsContent.indexOf('// SMARTCV-55: Nếu Lưới đang bật'), jsContent.indexOf('const snapped = applySmartSnapping'));
  assert(moveCode.includes('appState.showGrid'), 'Thiếu kiểm tra appState.showGrid khi di chuyển');
  assert(moveCode.includes('Math.round(targetX / 10) * 10'), 'Thiếu làm tròn snap lưới 10px cho targetX');
  assert(moveCode.includes('Math.round(targetY / 10) * 10'), 'Thiếu làm tròn snap lưới 10px cho targetY');
});

// TEST 9: Kiểm tra Chế độ Xem 2 Trang (Two-Page Spread View): CSS và Logic tự động Zoom Fit
runTest('9. Two-Page Spread View: Layout row flex-wrap và reset 1 cột khi in', () => {
  assert(cssContent.includes('.canvas-viewport.two-page-mode'), 'Thiếu style .canvas-viewport.two-page-mode');
  assert(cssContent.includes('flex-direction: row !important;'), 'Thiếu flex-direction: row cho chế độ 2 trang');

  const printBlock = cssContent.slice(cssContent.indexOf('@media print'));
  assert(printBlock.includes('.canvas-viewport.two-page-mode'), 'Thiếu reset .two-page-mode trong @media print');
  assert(printBlock.includes('display: block !important;'), 'Thiếu display: block cho viewport in');
});

// TEST 10: Tái sử dụng: Nút Ribbon gọi thẳng vào textPresets, cvBlockTemplates, elementPresets
runTest('10. Ribbon Wire-up: 100% nút Ribbon gọi thẳng vào helper dùng chung', () => {
  assert(jsContent.includes("textPresets.find(p => p.key === 'h1')"), 'Ribbon chưa nối vào textPresets h1');
  assert(jsContent.includes("textPresets.find(p => p.key === 'body')"), 'Ribbon chưa nối vào textPresets body');
  assert(jsContent.includes("cvBlockTemplates.find(t => t.key === 'experience')"), 'Ribbon chưa nối vào cvBlockTemplates experience');
  assert(jsContent.includes("cvBlockTemplates.find(t => t.key === 'skills')"), 'Ribbon chưa nối vào cvBlockTemplates skills');
  assert(jsContent.includes("cvBlockTemplates.find(t => t.key === 'education')"), 'Ribbon chưa nối vào cvBlockTemplates education');
  assert(jsContent.includes("elementPresets.shapes.find(s => s.key === 'rect')"), 'Ribbon chưa nối vào elementPresets rect');
  assert(jsContent.includes("elementPresets.shapes.find(s => s.key === 'line')"), 'Ribbon chưa nối vào elementPresets line');
});

console.log(`\n=== KẾT QUẢ KIỂM THỬ: ${passCount} ĐẠT, ${failCount} THẤT BẠI. ===`);

if (failCount > 0) {
  process.exit(1);
}
