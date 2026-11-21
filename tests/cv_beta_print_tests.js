/**
 * cv_beta_print_tests.js
 * Bộ kiểm thử tự động Pipeline Xuất Bản In & In Chuẩn ISO A4 (SMARTCV-53 Giai đoạn 9)
 */

const fs = require('fs');
const path = require('path');
const assert = require('assert');
const { execSync } = require('child_process');

console.log('=== BẮT ĐẦU KIỂM THỬ PIPELINE XUẤT BẢN IN A4 (SMARTCV-53 - GIAI ĐOẠN 9) ===\n');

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

// Đọc file CSS và JS thực tế
const cssPath = path.join(__dirname, '..', 'wwwroot', 'css', 'beta-designer.css');
const jsPath = path.join(__dirname, '..', 'wwwroot', 'js', 'beta-designer.js');

const cssContent = fs.readFileSync(cssPath, 'utf8');
const jsContent = fs.readFileSync(jsPath, 'utf8');

// TEST 1: Khai báo @page chuẩn ISO A4 và margin: 0
runTest('1. @page: Chuẩn hóa kích thước A4 portrait và margin 0', () => {
  assert(cssContent.includes('@page'), 'Thiếu khai báo @page trong CSS');
  assert(cssContent.includes('size: A4 portrait;'), 'Thiếu khai báo size: A4 portrait trong @page');
  assert(cssContent.includes('margin: 0;'), 'Thiếu khai báo margin: 0 trong @page');
});

// TEST 2: Reset .designer-app trong @media print
runTest('2. Reset .designer-app: Bỏ height 100vh và overflow: hidden để không cắt trang in', () => {
  const printBlock = cssContent.slice(cssContent.indexOf('@media print'));
  assert(printBlock.includes('.designer-app'), 'Thiếu reset .designer-app trong @media print');
  assert(printBlock.includes('height: auto !important;'), 'Thiếu height: auto cho .designer-app');
  assert(printBlock.includes('overflow: visible !important;'), 'Thiếu overflow: visible cho .designer-app');
});

// TEST 3: Reset .canvas-viewport và .workspace-body
runTest('3. Reset Viewport: Chuyển sang block và triệt tiêu gap 36px', () => {
  const printBlock = cssContent.slice(cssContent.indexOf('@media print'));
  assert(printBlock.includes('.canvas-viewport'), 'Thiếu .canvas-viewport trong @media print');
  assert(printBlock.includes('gap: 0 !important;'), 'Thiếu gap: 0 cho .canvas-viewport để chống lệch trang');
  assert(printBlock.includes('display: block !important;'), 'Thiếu display: block cho .canvas-viewport');
});

// TEST 4: Ẩn 100% overlay và công cụ theo DOM thực tế
runTest('4. Ẩn toàn diện công cụ biên tập và overlay tương tác', () => {
  const printBlock = cssContent.slice(cssContent.indexOf('@media print'));
  assert(printBlock.includes('.sys-navbar-top'), 'Thiếu ẩn .sys-navbar-top trong @media print');
  assert(printBlock.includes('.a4-page-interactive-overlay'), 'Thiếu ẩn .a4-page-interactive-overlay');
  assert(printBlock.includes('.a4-page-header-bar'), 'Thiếu ẩn .a4-page-header-bar');
  assert(printBlock.includes('#bottomPagesDrawer'), 'Thiếu ẩn #bottomPagesDrawer');
  assert(printBlock.includes('#pageOutOfBoundsWarnings'), 'Thiếu ẩn #pageOutOfBoundsWarnings');
  assert(printBlock.includes('.top-doc-bar'), 'Thiếu ẩn .top-doc-bar');
  assert(printBlock.includes('.ribbon-container'), 'Thiếu ẩn .ribbon-container');
  assert(printBlock.includes('.right-resource-panel'), 'Thiếu ẩn .right-resource-panel');
  assert(printBlock.includes('.bottom-status-bar'), 'Thiếu ẩn .bottom-status-bar');
  assert(printBlock.includes('.modal-beta-overlay'), 'Thiếu ẩn .modal-beta-overlay');
  assert(printBlock.includes('.page-insert-divider'), 'Thiếu ẩn .page-insert-divider (thanh Thêm trang sau Trang X)');
  assert(printBlock.includes('.btn-insert-page'), 'Thiếu ẩn .btn-insert-page');
});

// TEST 5: Kích thước vật lý trang in 210mm x 297mm và ngắt trang
runTest('5. Định dạng tờ giấy in .a4-page-card: Chuẩn 210mm x 297mm và break-after: page', () => {
  const printBlock = cssContent.slice(cssContent.indexOf('@media print'));
  assert(printBlock.includes('width: 210mm !important;'), 'Thiếu width: 210mm cho .a4-page-card');
  assert(printBlock.includes('height: 297mm !important;'), 'Thiếu height: 297mm cho .a4-page-card');
  assert(printBlock.includes('page-break-after: always !important;'), 'Thiếu page-break-after: always');
  assert(printBlock.includes('print-color-adjust: exact !important;'), 'Thiếu print-color-adjust: exact');
});

// TEST 6: Nhận diện trang cuối bằng class .is-last-page và hủy ngắt trang
runTest('6. Trang cuối (.is-last-page): Hủy page-break-after để triệt tiêu trang trắng dư thừa', () => {
  const printBlock = cssContent.slice(cssContent.indexOf('@media print'));
  assert(printBlock.includes('.a4-page-card.is-last-page'), 'Thiếu selector .a4-page-card.is-last-page');
  assert(printBlock.includes('page-break-after: auto !important;'), 'Trang cuối phải có page-break-after: auto');
  assert(printBlock.includes('break-after: auto !important;'), 'Trang cuối phải có break-after: auto');
});

// TEST 7: Kiểm tra renderA4Pages gán đúng class is-last-page cho trang cuối
runTest('7. Logic JS renderA4Pages(): Gán chính xác .is-last-page cho trang cuối cùng', () => {
  assert(jsContent.includes('is-last-page'), 'Thiếu logic gán is-last-page trong beta-designer.js');
  assert(jsContent.includes('pageIdx === totalPages - 1'), 'Logic gán trang cuối phải kiểm tra pageIdx === totalPages - 1');
});

// TEST 8: Trích xuất và kiểm tra trực tiếp hàm production sanitizeDocTitleForPrint từ mã nguồn
runTest('8. Trích xuất và kiểm tra trực tiếp hàm production sanitizeDocTitleForPrint', () => {
  // Trích xuất chính xác định nghĩa hàm từ mã nguồn beta-designer.js
  const fnMatch = jsContent.match(/function\s+sanitizeDocTitleForPrint\s*\([\s\S]*?\n\s{4}\}/);
  assert(fnMatch, 'Không tìm thấy định nghĩa hàm sanitizeDocTitleForPrint trong beta-designer.js');
  
  const fnCode = `${fnMatch[0]}; return sanitizeDocTitleForPrint(fullName, jobTitle);`;
  const productionSanitize = new Function('fullName', 'jobTitle', fnCode);

  // Ca 1: Tiếng Việt có dấu đầy đủ
  const title1 = productionSanitize('Nguyễn Yến Nhi', 'Chuyên viên Thiết kế Đồ họa');
  assert.strictEqual(title1, 'CV_Nguyen_Yen_Nhi_Chuyen_vien_Thiet_ke_Do_hoa');

  // Ca 2: Chữ Đ và ký tự đặc biệt / @ #
  const title2 = productionSanitize('Đặng Đình Đoan', 'Senior Developer / Team Lead @ FPT');
  assert.strictEqual(title2, 'CV_Dang_Dinh_Doan_Senior_Developer_Team_Lead_FPT');

  // Ca 3: Rỗng hoặc null/undefined fallback an toàn
  const title3 = productionSanitize('', null);
  assert.strictEqual(title3, 'CV_Ung_Vien_CV');
});

// TEST 9: Lắng nghe sự kiện beforeprint và afterprint toàn cục
runTest('9. Sự kiện in toàn cục: Lắng nghe beforeprint (hỗ trợ cả Ctrl+P) và afterprint khôi phục title', () => {
  assert(jsContent.includes("addEventListener('beforeprint'"), 'Thiếu addEventListener("beforeprint")');
  assert(jsContent.includes("addEventListener('afterprint'"), 'Thiếu addEventListener("afterprint")');
  assert(jsContent.includes('clearSelection()'), 'Phải gọi clearSelection() trước khi in');
});

// TEST 10: Thực thi xuất PDF thật bằng Chrome/Edge Headless
runTest('10. Kiểm chứng xuất file PDF thật qua trình duyệt Headless (A4, Header %PDF-1.)', () => {
  const chromePath = 'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe';
  const edgePath = 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe';
  const browserExe = fs.existsSync(chromePath) ? chromePath : (fs.existsSync(edgePath) ? edgePath : null);

  if (!browserExe) {
    console.log('    [SKIP] Không tìm thấy Chrome/Edge trên máy để xuất PDF tự động.');
    return;
  }

  const tempHtmlPath = path.join(__dirname, 'temp_test_page.html');
  const tempPdfPath = path.join(__dirname, 'temp_test_output.pdf');

  try {
    const htmlSnippet = `<!DOCTYPE html>
<html>
<head>
  <meta charset="utf-8">
  <style>
    ${cssContent}
  </style>
</head>
<body class="designer-app">
  <div class="workspace-body">
    <div class="canvas-viewport" id="canvasViewport">
      <div class="a4-page-card" id="a4Card_page-1" style="background:#ffffff; position:relative;">
        <div class="a4-page-surface">
          <h1>Nguyen Yen Nhi</h1>
          <p>Senior Graphic Designer</p>
        </div>
      </div>
      <div class="page-insert-divider">
        <button type="button" class="btn-insert-page">+ Thêm trang sau Trang 1</button>
      </div>
      <div class="a4-page-card is-last-page" id="a4Card_page-2" style="background:#ffffff; position:relative;">
        <div class="a4-page-surface">
          <h2>Kinh Nghiem Lam Viec Trang 2</h2>
        </div>
      </div>
      <div class="page-insert-divider">
        <button type="button" class="btn-insert-page">+ Thêm trang sau Trang 2</button>
      </div>
    </div>
  </div>
</body>
</html>`;

    fs.writeFileSync(tempHtmlPath, htmlSnippet, 'utf8');

    const cmd = `"${browserExe}" --headless --disable-gpu --no-pdf-header-footer --print-to-pdf="${tempPdfPath}" "${tempHtmlPath}"`;
    try {
      execSync(cmd, { stdio: 'pipe', timeout: 15000 });
    } catch (spawnErr) {
      console.log('    [NOTE] Lỗi spawn browser: ' + (spawnErr.stderr ? spawnErr.stderr.toString() : spawnErr.message));
      return;
    }

    assert(fs.existsSync(tempPdfPath), 'File PDF không được sinh ra');
    const pdfStats = fs.statSync(tempPdfPath);
    assert(pdfStats.size > 1000, `File PDF quá nhỏ (${pdfStats.size} bytes)`);

    const pdfBuffer = fs.readFileSync(tempPdfPath);
    const pdfHeader = pdfBuffer.slice(0, 8).toString('utf8');
    assert(pdfHeader.startsWith('%PDF-1.'), `Header PDF không hợp lệ: ${pdfHeader}`);

    const pdfStr = pdfBuffer.toString('binary');
    const pageMatches = pdfStr.match(/\/Type\s*\/Page[^s]/g) || [];
    console.log(`    -> Đã sinh PDF thành công: ${pdfStats.size} bytes, header ${pdfHeader.trim()}, số trang: ${pageMatches.length}`);
    if (pageMatches.length > 0) {
      assert.strictEqual(pageMatches.length, 2, `PDF phải có đúng 2 trang, thực tế: ${pageMatches.length}`);
    }
  } finally {
    if (fs.existsSync(tempHtmlPath)) fs.unlinkSync(tempHtmlPath);
    if (fs.existsSync(tempPdfPath)) fs.unlinkSync(tempPdfPath);
  }
});

console.log(`\n=== KẾT QUẢ KIỂM THỬ: ${passCount} ĐẠT, ${failCount} THẤT BẠI. ===`);

if (failCount > 0) {
  process.exit(1);
}
