/**
 * SmartCV - Stage 6 Adapter & Binding Unit Tests (SMARTCV-50)
 * Kiểm chứng tính đúng đắn của BetaDesignerAdapter:
 * - Chuyển đổi 2 chiều giữa Persistence Envelope (Stage 0) và Runtime State
 * - Đồng bộ two-way binding giữa text elements và general/sections
 * - Unpack và Pack thuộc tính style
 * - Sinh root skills và root work projections
 */

const assert = require('assert');
const adapter = require('../wwwroot/js/beta-designer-adapter.js');

let totalTests = 0;
let passedTests = 0;

function runTest(testName, testFn) {
  totalTests++;
  try {
    testFn();
    passedTests++;
    console.log(`  [PASS] ${testName}`);
  } catch (err) {
    console.error(`  [FAIL] ${testName}: ${err.message}`);
  }
}

console.log('=== BẮT ĐẦU KIỂM THỬ BETA DESIGNER ADAPTER (STAGE 6 - SMARTCV-50) ===\n');

// 1. Kiểm thử toRuntimeState: unpack style và chuẩn hóa pageSize
runTest('toRuntimeState: Chuẩn hóa khổ giấy và unpack style lồng nhau thành thuộc tính phẳng', () => {
  const persistedEnvelope = {
    schemaVersion: 1,
    editor: 'canvas-beta',
    general: {
      fullName: 'Nguyễn Văn An',
      jobTitle: 'Kỹ Sư Phần Mềm'
    },
    designDocument: {
      pageSize: 'A4',
      width: 794,
      height: 1123,
      unit: 'px',
      pages: [
        {
          id: 'page-1',
          pageNumber: 1,
          background: { color: '#f8fafc' },
          isLocked: true,
          elements: [
            {
              id: 'el-name',
              type: 'text',
              x: 48,
              y: 40,
              width: 500,
              height: 40,
              style: {
                fontFamily: 'Inter, sans-serif',
                fontSize: 26,
                fontWeight: 'bold',
                color: '#0f172a'
              },
              binding: { target: 'general.fullName', mode: 'two-way' }
            }
          ]
        }
      ]
    }
  };

  const runtime = adapter.toRuntimeState(persistedEnvelope);
  assert.ok(runtime, 'Runtime state không được null');
  assert.strictEqual(runtime.documentData.pageSize.widthPx, 794);
  assert.strictEqual(runtime.documentData.pageSize.heightPx, 1123);
  assert.strictEqual(runtime.documentData.pages.length, 1);

  const p1 = runtime.documentData.pages[0];
  assert.strictEqual(p1.id, 'page-1');
  assert.strictEqual(p1.pageIndex, 1);
  assert.strictEqual(p1.background, '#f8fafc');
  assert.strictEqual(p1.isLocked, true);

  const el = p1.elements[0];
  assert.strictEqual(el.fontSize, 26, 'fontSize phải được unpack phẳng');
  assert.strictEqual(el.fontFamily, 'Inter, sans-serif', 'fontFamily phải được unpack phẳng');
  assert.strictEqual(el.color, '#0f172a', 'color phải được unpack phẳng');
  assert.strictEqual(el.text, 'Nguyễn Văn An', 'text phải được nạp từ general.fullName theo binding');
});

// 2. Kiểm thử toPersistenceEnvelope: pack style và two-way binding sync ngược
runTest('toPersistenceEnvelope: Sync ngược text đã sửa về general và pack lại style', () => {
  const runtimeDoc = {
    pageSize: { widthMm: 210, heightMm: 297, widthPx: 794, heightPx: 1123 },
    pages: [
      {
        id: 'page-1',
        pageIndex: 1,
        background: '#ffffff',
        isLocked: false,
        elements: [
          {
            id: 'el-name',
            type: 'text',
            x: 48,
            y: 40,
            width: 500,
            height: 40,
            fontSize: 28,
            fontFamily: 'Inter, sans-serif',
            fontWeight: 'bold',
            color: '#1e293b',
            text: 'TRẦN THỊ BÌNH (ĐÃ SỬA TRÊN CANVAS)',
            binding: { target: 'general.fullName', mode: 'two-way' }
          }
        ]
      }
    ]
  };

  const generalData = { fullName: 'Nguyễn Văn An Cũ', jobTitle: 'Dev' };
  const sectionsData = [];
  const metaData = { templateKey: 'canvas-modern-clean' };

  const envelope = adapter.toPersistenceEnvelope(runtimeDoc, generalData, sectionsData, metaData);

  assert.strictEqual(envelope.schemaVersion, 1);
  assert.strictEqual(envelope.editor, 'canvas-beta');
  assert.strictEqual(envelope.general.fullName, 'TRẦN THỊ BÌNH (ĐÃ SỬA TRÊN CANVAS)', 'general.fullName phải được cập nhật ngược từ bound text');

  const persistedEl = envelope.designDocument.pages[0].elements[0];
  assert.ok(persistedEl.style, 'Phải có object style lồng nhau');
  assert.strictEqual(persistedEl.style.fontSize, 28);
  assert.strictEqual(persistedEl.style.color, '#1e293b');
});

// 3. Kiểm thử sinh phép chiếu (Projections): root skills, work, và aliases
runTest('toPersistenceEnvelope: Tự động sinh root.skills, root.work và alias time/desc + period/description', () => {
  const runtimeDoc = { pages: [] };
  const generalData = {};
  const sectionsData = [
    {
      id: 'skills',
      type: 'skills',
      title: 'Kỹ năng',
      items: [
        { name: 'C# / ASP.NET Core', level: 'Thành thạo' },
        { name: 'Vue 3 / TypeScript', level: 'Tốt' }
      ]
    },
    {
      id: 'experience',
      type: 'experience',
      title: 'Kinh nghiệm làm việc',
      items: [
        {
          role: 'Tech Lead',
          company: 'VinaTech',
          time: '2022 - Hiện tại',
          desc: 'Quản lý kiến trúc hệ thống phân tán microservices'
        }
      ]
    }
  ];

  const envelope = adapter.toPersistenceEnvelope(runtimeDoc, generalData, sectionsData, {});

  // Kiểm tra root.skills
  assert.strictEqual(envelope.skills.length, 2);
  assert.strictEqual(envelope.skills[0].name, 'C# / ASP.NET Core');

  // Kiểm tra root.work
  assert.strictEqual(envelope.work.length, 1);
  assert.strictEqual(envelope.work[0].position, 'Tech Lead');
  assert.strictEqual(envelope.work[0].summary, 'Quản lý kiến trúc hệ thống phân tán microservices');

  // Kiểm tra alias trong sections items
  const expItem = envelope.sections[1].items[0];
  assert.strictEqual(expItem.time, '2022 - Hiện tại');
  assert.strictEqual(expItem.period, '2022 - Hiện tại', 'Phải có alias period cho SmartMatch');
  assert.strictEqual(expItem.desc, expItem.description, 'time/desc và period/description phải khớp nhau');
});

// 4. Kiểm thử getNestedValue và setNestedValue
runTest('Helper: getNestedValue và setNestedValue đọc/ghi chính xác đường dẫn sâu', () => {
  const obj = { a: { b: { c: 'hello' } }, list: [{ val: 123 }] };
  assert.strictEqual(adapter.getNestedValue(obj, 'a.b.c'), 'hello');
  assert.strictEqual(adapter.getNestedValue(obj, 'a.b.x'), undefined);

  adapter.setNestedValue(obj, 'a.b.c', 'world');
  assert.strictEqual(adapter.getNestedValue(obj, 'a.b.c'), 'world');

  adapter.setNestedValue(obj, 'general.email', 'test@domain.com');
  assert.strictEqual(obj.general.email, 'test@domain.com');
});

// 5. Kiểm thử Stage 0 Education: major ↔ degree alias hai chiều (SMARTCV-51)
runTest('Stage 0 Education: Hỗ trợ alias hai chiều major ↔ degree và không tạo degree rỗng thừa', () => {
  const stage0Sections = [
    {
      id: 'education',
      type: 'education',
      items: [
        {
          school: 'Đại học Bách Khoa Hà Nội',
          major: 'Computer Science',
          time: '2017 - 2021'
        }
      ]
    }
  ];

  // 1. Đọc qua target "major" canonical chuẩn Stage 0
  const resolvedMajor = adapter.getNestedValue({ sections: stage0Sections }, 'sections.education.items.0.major');
  assert.strictEqual(resolvedMajor, 'Computer Science', 'getNestedValue phải đọc được major');

  // 2. Đọc qua target "degree" (alias) trên nguồn dữ liệu chỉ có "major"
  const resolvedDegreeAlias = adapter.getNestedValue({ sections: stage0Sections }, 'sections.education.items.0.degree');
  assert.strictEqual(resolvedDegreeAlias, 'Computer Science', 'getNestedValue với degree alias phải resolve được giá trị của major');

  // 3. Cập nhật qua major: bảo toàn đối tượng gốc không bị tạo thêm key "degree" thừa
  const stateCopy = JSON.parse(JSON.stringify({ sections: stage0Sections }));
  adapter.setNestedValue(stateCopy, 'sections.education.items.0.major', 'Software Engineering');
  assert.strictEqual(stateCopy.sections[0].items[0].major, 'Software Engineering');
  assert.strictEqual(stateCopy.sections[0].items[0].degree, undefined, 'Tuyệt đối không tự ý tạo thêm degree: "" khi đối tượng gốc chỉ dùng major canonical');

  // 4. Cập nhật qua degree (nếu layout cũ dùng degree): đồng bộ cả major và degree
  const legacyState = JSON.parse(JSON.stringify({ sections: stage0Sections }));
  adapter.setNestedValue(legacyState, 'sections.education.items.0.degree', 'Data Science');
  assert.strictEqual(legacyState.sections[0].items[0].major, 'Data Science', 'Sửa qua degree phải đồng bộ sang major cho Stage 0 consumers');
  assert.strictEqual(legacyState.sections[0].items[0].degree, 'Data Science', 'degree phải được lưu giá trị mới');
});

console.log(`\n=== KẾT QUẢ: ${passedTests}/${totalTests} TESTS PASS (100%) ===\n`);
if (passedTests !== totalTests) {
  process.exit(1);
}
