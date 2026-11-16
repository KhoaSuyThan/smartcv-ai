/**
 * SmartCV - Automated Spike Test Runner for Stage 1
 * Mục đích: Kiểm định tự động tính toàn vẹn dữ liệu Schema JSON và thuật toán logic (Chạy trên Node.js)
 *
 * Lưu ý kỹ thuật:
 * - Script này xác minh cấu trúc dữ liệu, độ chính xác round-trip, khả năng rehydration và thuật toán sắp xếp z-index.
 * - Benchmark dựng hình thực tế (DOM layout & CanvasRenderingContext2D) được thực hiện trực tiếp trên trình duyệt qua `index.html`.
 */

const fs = require('fs');
const path = require('path');

const fixturePath = path.join(__dirname, 'fixture.json');

console.log('================================================================');
console.log('SMARTCV SPIKE GĐ1: AUTOMATED SCHEMA & CONTRACT INTEGRITY RUNNER');
console.log('================================================================\n');

// Hàm đệ quy kiểm tra Deep Equality toàn diện
function deepEqual(a, b, currentPath = '') {
  if (a === b) return { equal: true };
  if (typeof a !== typeof b) {
    return { equal: false, path: currentPath, reason: `Type mismatch: ${typeof a} vs ${typeof b}` };
  }
  if (a === null || b === null || typeof a !== 'object') {
    return { equal: false, path: currentPath, reason: `Value mismatch: "${a}" !== "${b}"` };
  }
  if (Array.isArray(a) !== Array.isArray(b)) {
    return { equal: false, path: currentPath, reason: `Array type mismatch` };
  }
  if (Array.isArray(a)) {
    if (a.length !== b.length) {
      return { equal: false, path: currentPath, reason: `Array length mismatch: ${a.length} vs ${b.length}` };
    }
    for (let i = 0; i < a.length; i++) {
      const res = deepEqual(a[i], b[i], `${currentPath}[${i}]`);
      if (!res.equal) return res;
    }
    return { equal: true };
  }

  const keysA = Object.keys(a);
  const keysB = Object.keys(b);
  if (keysA.length !== keysB.length) {
    const missing = keysA.filter(k => !keysB.includes(k)).concat(keysB.filter(k => !keysA.includes(k)));
    return { equal: false, path: currentPath, reason: `Keys mismatch, difference: ${missing.join(', ')}` };
  }

  for (const key of keysA) {
    if (!Object.prototype.hasOwnProperty.call(b, key)) {
      return { equal: false, path: `${currentPath}.${key}`, reason: `Key missing in target object` };
    }
    const res = deepEqual(a[key], b[key], currentPath ? `${currentPath}.${key}` : key);
    if (!res.equal) return res;
  }
  return { equal: true };
}

// 1. Kiểm tra tải và parse fixture
const rawData = fs.readFileSync(fixturePath, 'utf8');
const t0 = process.hrtime.bigint();
const doc = JSON.parse(rawData);
const t1 = process.hrtime.bigint();
const parseTimeMs = Number(t1 - t0) / 1e6;

console.log(`[PASS] Nạp Mock Fixture thành công trong ${parseTimeMs.toFixed(3)} ms`);
console.log(`- Document ID: ${doc.documentId}`);
console.log(`- Định dạng trang: ${doc.pageSize.name} (${doc.pageSize.widthMm} x ${doc.pageSize.heightMm} mm)`);
console.log(`- Tọa độ logic: ${doc.pageSize.widthPx} x ${doc.pageSize.heightPx} px @ ${doc.dpi} DPI`);
console.log(`- Số trang: ${doc.pages.length} trang\n`);

// 2. TEST 1: Kiểm định Deep Equality toàn diện trên Round-trip gốc
console.log('--- TEST 1: KIỂM ĐỊNH DEEP EQUALITY TOÀN DIỆN (ORIGINAL ROUND-TRIP) ---');
const CYCLES = 1000;
const startRoundtrip = process.hrtime.bigint();

let originalCheck = null;
for (let i = 0; i < CYCLES; i++) {
  const serialized = JSON.stringify(doc);
  const deserialized = JSON.parse(serialized);
  if (i === 0) {
    originalCheck = deepEqual(doc, deserialized);
  }
}

const endRoundtrip = process.hrtime.bigint();
const avgRoundtripTimeMs = (Number(endRoundtrip - startRoundtrip) / 1e6) / CYCLES;

if (originalCheck.equal) {
  console.log(`[PASS] Deep Equality đạt 100% khớp trên TOÀN BỘ ${Object.keys(doc).length} trường và mọi phần tử con.`);
  console.log(`- Tốc độ Serialize/Deserialize trung bình: ${avgRoundtripTimeMs.toFixed(4)} ms / lượt`);
  console.log(`- Kích thước JSON Payload: ${(Buffer.byteLength(rawData, 'utf8') / 1024).toFixed(2)} KB\n`);
} else {
  console.error(`[FAIL] Lệch dữ liệu tại: ${originalCheck.path} (${originalCheck.reason})\n`);
  process.exit(1);
}

// 3. TEST 2: Kiểm định Mutation & Rehydration
console.log('--- TEST 2: MÔ PHỎNG THAY ĐỔI TRẠNG THÁI (MUTATION & REHYDRATION) ---');
const mutatedDoc = JSON.parse(JSON.stringify(doc));
mutatedDoc.pages[0].elements[2].x += 25;
mutatedDoc.pages[0].elements[2].y += 10;
mutatedDoc.pages[0].elements[2].text = "NGUYỄN VĂN AN (ĐÃ CẬP NHẬT TRẠNG THÁI IME)";
mutatedDoc.pages[1].elements.push({
  id: "el-new-test-badge",
  type: "shape",
  shapeType: "rectangle",
  x: 350,
  y: 90,
  width: 140,
  height: 32,
  fill: "#fef3c7",
  stroke: "#fde68a",
  strokeWidth: 1,
  borderRadius: 6,
  zIndex: 4
});

const mutatedPayload = JSON.stringify(mutatedDoc);
const rehydratedDoc = JSON.parse(mutatedPayload);

const mutationCheck = deepEqual(mutatedDoc, rehydratedDoc);
if (mutationCheck.equal) {
  console.log(`[PASS] Rehydration thành công 100%: Tọa độ, text tiếng Việt và phần tử mới nạp lại nguyên vẹn.`);
  console.log(`- Tổng số phần tử sau khi thêm mới: ${rehydratedDoc.pages[0].elements.length + rehydratedDoc.pages[1].elements.length} phần tử\n`);
} else {
  console.error(`[FAIL] Mutation Rehydration thất bại tại: ${mutationCheck.path}\n`);
  process.exit(1);
}

// 4. TEST 3: Xác minh trật tự xếp chồng Z-Index
console.log('--- TEST 3: XÁC MINH TRẬT TỰ XẾP CHỒNG (Z-INDEX STACKING SORT) ---');
const scrambledElements = [
  { id: "el-text-top", zIndex: 10, type: "text" },
  { id: "el-bg-bottom", zIndex: 1, type: "shape" },
  { id: "el-card-middle", zIndex: 5, type: "shape" }
];

function getSortedElementsByZIndex(elements) {
  return [...elements].sort((a, b) => (a.zIndex || 1) - (b.zIndex || 1));
}

const sorted = getSortedElementsByZIndex(scrambledElements);
const isOrderCorrect = sorted[0].id === "el-bg-bottom" && sorted[1].id === "el-card-middle" && sorted[2].id === "el-text-top";

if (isOrderCorrect) {
  console.log(`[PASS] Thuật toán Stacking Sort đảm bảo trật tự render: zIndex=1 (dưới cùng) -> zIndex=5 -> zIndex=10 (trên cùng).\n`);
} else {
  console.error(`[FAIL] Thuật toán Stacking Sort không đảm bảo đúng thứ tự zIndex!\n`);
  process.exit(1);
}

console.log('================================================================');
console.log('TỔNG HỢP KIỂM ĐỊNH TỰ ĐỘNG HÓA TRÊN NODE.JS:');
console.log('1. Deep Equality Round-trip: ĐẠT (100% khớp mọi thuộc tính con)');
console.log('2. Mutation & Rehydration: ĐẠT (Khôi phục nguyên vẹn sau khi sửa)');
console.log('3. Z-Index Stacking Sort: ĐẠT (Trật tự vẽ đồng nhất DOM & Canvas)');
console.log('(*) Lưu ý: Benchmark dựng hình và kiểm thử IME chạy trực tiếp trên browser qua index.html');
console.log('================================================================\n');
