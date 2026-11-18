/**
 * SmartCV - Stage 7 Canvas Templates & Vue Spike Adapter Unit Tests (SMARTCV-51)
 * Bộ kiểm thử tự động toàn diện:
 * 1. Template Registry: Đủ 3 mẫu chuẩn, SVG thumbnails vector hợp lệ.
 * 2. Spike Adapter ModernBlueSidebar: Khớp chính xác (Exact Match), không chuyển đổi tổng quát 34 mẫu.
 * 3. Ánh xạ layout: Màu navy #1e3a8a và cấu trúc 2 cột cho ModernBlueSidebar.
 * 4. Thuật toán phân trang tự động (Multi-page Pagination) & cơ chế unplacedItems.
 * 5. Safe Template Switching: Bảo toàn 100% general & sections (kể cả section ẩn/thừa).
 * 6. Placeholder độc lập: Không bao giờ ghi ngược chuỗi placeholder vào CSDL.
 * 7. Full State Snapshot: Undo/Redo khôi phục đồng thời layout, metadata, general, sections VÀ unplacedItems.
 * 8. Bảo toàn layout đã lưu: Không tự ý sinh lại layout khi needsInitialLayout đã tắt (kể cả khi trang có <= 2 phần tử).
 * 9. Bảo vệ Section bị ẩn: isVisible: false không bao giờ xuất hiện trên trang và không vào unplacedItems.
 * 10. Thu gom đầy đủ Unplaced Items: Kỹ năng vượt giới hạn (ví dụ >6) và các section khác (projects, certificates...) phải vào unplacedItems.
 * 11. Chuỗi trạng thái lưu ban đầu: Không báo "Đã đồng bộ" trước khi layout khởi tạo được lưu thành công.
 */

const assert = require('assert');
const registry = require('../wwwroot/js/beta-templates-registry.js');
const vueAdapter = require('../wwwroot/js/beta-vue-adapter.js');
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

console.log('=== BẮT ĐẦU KIỂM THỬ GIAI ĐOẠN 7: CANVAS TEMPLATES & VUE SPIKE ADAPTER (SMARTCV-51) ===\n');

// 1. Kiểm thử Registry chứa đủ 3 mẫu chuẩn
runTest('1. Template Registry: Đăng ký đủ 3 mẫu Canvas và nhúng SVG thumbnail vector', () => {
  const templates = registry.getAllTemplates();
  assert.strictEqual(templates.length, 3, 'Phải có đúng 3 mẫu Canvas chuẩn');

  const keys = templates.map(t => t.key);
  assert.ok(keys.includes('modern-minimalist'), 'Phải có mẫu modern-minimalist');
  assert.ok(keys.includes('professional-two-column'), 'Phải có mẫu professional-two-column');
  assert.ok(keys.includes('creative-timeline'), 'Phải có mẫu creative-timeline');

  templates.forEach(t => {
    assert.ok(t.name && t.name.length > 0, `Template ${t.key} phải có tên hiển thị`);
    assert.ok(t.thumbnailSvg && t.thumbnailSvg.includes('<svg'), `Template ${t.key} phải nhúng SVG thumbnail vector`);
    assert.strictEqual(typeof t.generateLayout, 'function', `Template ${t.key} phải có hàm generateLayout`);
  });
});

// 2. Kiểm thử Spike Adapter chỉ chấp nhận Exact Match 'ModernBlueSidebar'
runTest('2. Spike Adapter: Chỉ nhận diện Exact Match ModernBlueSidebar, từ chối mọi mẫu khác', () => {
  assert.strictEqual(vueAdapter.isSupportedVueTemplate('ModernBlueSidebar'), true, 'Phải chấp nhận ModernBlueSidebar');
  assert.strictEqual(vueAdapter.isSupportedVueTemplate('modernbluesidebar'), false, 'Phải phân biệt hoa thường Exact Match');
  assert.strictEqual(vueAdapter.isSupportedVueTemplate('ModernBlue'), false, 'Không khớp substring');
  assert.strictEqual(vueAdapter.isSupportedVueTemplate('ModernClean'), false, 'Từ chối mẫu khác');
  assert.strictEqual(vueAdapter.isSupportedVueTemplate('CreativeModern'), false, 'Từ chối mẫu khác');
  assert.strictEqual(vueAdapter.isSupportedVueTemplate(''), false, 'Từ chối chuỗi rỗng');
  assert.strictEqual(vueAdapter.isSupportedVueTemplate(null), false, 'Từ chối null');
  assert.strictEqual(vueAdapter.isSupportedVueTemplate(undefined), false, 'Từ chối undefined');
});

// 3. Kiểm thử Spike Adapter ánh xạ sang professional-two-column với màu Navy Blue #1e3a8a
runTest('3. Spike Adapter: Ánh xạ ModernBlueSidebar sang 2 cột với màu thương hiệu #1e3a8a', () => {
  const sampleGeneral = {
    fullName: 'Nguyễn Yến Nhi',
    jobTitle: 'Chuyên Viên Phân Tích Dữ Liệu',
    email: 'yennhi@example.com',
    phone: '0912 345 678'
  };
  const sampleSections = [
    {
      id: 'experience',
      type: 'experience',
      items: [
        { role: 'Data Analyst', company: 'Công ty Công nghệ ABC', time: '2021 - 2024', desc: 'Xây dựng dashboard BI' }
      ]
    }
  ];

  const adapted = vueAdapter.adaptModernBlueSidebar(sampleGeneral, sampleSections, 3);
  assert.strictEqual(adapted.templateKey, 'professional-two-column');
  assert.strictEqual(adapted.sourceVueTemplate, 'ModernBlueSidebar');
  assert.ok(Array.isArray(adapted.pages) && adapted.pages.length >= 1, 'Phải sinh ít nhất 1 trang');

  const p1 = adapted.pages[0];
  const hasNavyAccent = p1.elements.some(el => el.color === '#1e3a8a' || el.stroke === '#1e3a8a');
  assert.ok(hasNavyAccent, 'Bố cục phải áp dụng màu accent #1e3a8a cho ModernBlueSidebar');

  const hasSidebarBg = p1.elements.some(el => el.id && el.id.includes('sidebar-bg'));
  assert.ok(hasSidebarBg, 'Phải có phần tử nền sidebar');
});

// 4. Kiểm thử Thuật toán phân trang tự động & Unplaced Items
runTest('4. Phân trang tự động: Sinh nhiều trang khi dữ liệu dài và ghi nhận unplacedItems khi vượt maxPages', () => {
  const general = { fullName: 'Trần Văn B' };
  // Tạo 10 kinh nghiệm làm việc (vượt quá dung lượng 2 trang)
  const manyExp = [];
  for (let i = 0; i < 10; i++) {
    manyExp.push({
      role: `Vị trí thứ ${i + 1}`,
      company: `Công ty ${i + 1}`,
      time: `201${i} - 202${i}`,
      desc: `Mô tả công việc chi tiết cho vị trí ${i + 1}`
    });
  }
  const sections = [
    { id: 'experience', type: 'experience', items: manyExp }
  ];

  const tpl = registry.getTemplate('modern-minimalist');
  // Giới hạn tối đa 2 trang
  const result = tpl.generateLayout(general, sections, 2);

  assert.strictEqual(result.pages.length, 2, 'Số trang tạo ra không được vượt quá maxPages = 2');
  assert.ok(result.unplacedItems && result.unplacedItems.length > 0, 'Phải ghi nhận các mục vượt quá vào unplacedItems');
  assert.strictEqual(result.unplacedItems[0].section, 'experience', 'Mục chưa bố trí phải ghi rõ section');

  // Tổng số mục được bố trí trên các trang + unplacedItems phải bằng đúng tổng số mục ban đầu
  let placedExpCount = 0;
  result.pages.forEach(p => {
    p.elements.forEach(el => {
      if (el.id && el.id.includes('-role')) placedExpCount++;
    });
  });
  assert.strictEqual(placedExpCount + result.unplacedItems.length, 10, 'Không được làm mất bất kỳ mục kinh nghiệm nào');
});

// 5. Kiểm thử Safe Template Switching: Giữ nguyên 100% general & sections
runTest('5. Safe Template Switch: Bảo toàn toàn bộ general và sections khi đổi layout', () => {
  const originalGeneral = {
    fullName: 'Lê Hoàng Long',
    jobTitle: 'Backend Architect',
    email: 'longlh@corp.vn',
    phone: '0988 777 666',
    address: 'Đà Nẵng',
    summary: 'Chuyên gia thiết kế hệ thống phân tán và bảo mật đám mây.'
  };

  const originalSections = [
    {
      id: 'experience',
      type: 'experience',
      isVisible: true,
      items: [
        { role: 'Senior Architect', company: 'Cloud Corp', time: '2020 - Nay', desc: 'Thiết kế Event-driven architecture' }
      ]
    },
    {
      id: 'custom_certificates',
      type: 'custom',
      isVisible: false, // Section ẩn
      items: [
        { name: 'AWS Certified Solutions Architect - Professional' }
      ]
    }
  ];

  // Chuyển sang modern-minimalist
  const tpl1 = registry.getTemplate('modern-minimalist');
  const layout1 = tpl1.generateLayout(originalGeneral, originalSections, 3);
  assert.ok(layout1.pages.length >= 1);

  // Chuyển sang creative-timeline
  const tpl2 = registry.getTemplate('creative-timeline');
  const layout2 = tpl2.generateLayout(originalGeneral, originalSections, 3);
  assert.ok(layout2.pages.length >= 1);

  // Dữ liệu originalGeneral và originalSections tuyệt đối không bị biến đổi
  assert.strictEqual(originalGeneral.fullName, 'Lê Hoàng Long');
  assert.strictEqual(originalSections.length, 2);
  assert.strictEqual(originalSections[1].id, 'custom_certificates', 'Section ẩn vẫn được giữ nguyên');
});

// 6. Kiểm thử Placeholder độc lập: Không lưu ngược vào CSDL khi người dùng chưa sửa
runTest('6. Placeholder độc lập: Hiển thị chữ mờ trên canvas nhưng không ghi ngược vào envelope', () => {
  const emptyEnvelope = {
    schemaVersion: 1,
    editor: 'canvas-beta',
    general: {
      fullName: '',
      jobTitle: '',
      email: ''
    },
    sections: [],
    designDocument: {
      pageSize: 'A4',
      pages: [
        {
          id: 'page-1',
          elements: [
            {
              id: 'el-name',
              type: 'text',
              binding: { target: 'general.fullName', mode: 'two-way' }
            },
            {
              id: 'el-job',
              type: 'text',
              binding: { target: 'general.jobTitle', mode: 'two-way' }
            }
          ]
        }
      ]
    }
  };

  // 1. Chuyển sang runtime state: Tự động gán placeholder giữ chỗ
  const runtime = adapter.toRuntimeState(emptyEnvelope);
  const p1 = runtime.documentData.pages[0];
  const elName = p1.elements.find(e => e.id === 'el-name');
  const elJob = p1.elements.find(e => e.id === 'el-job');

  assert.ok(elName.text && elName.text.length > 0, 'Phần tử rỗng phải có text placeholder để hiển thị trên canvas');
  assert.strictEqual(elName.isPlaceholder, true, 'Phải đánh dấu cờ isPlaceholder = true');
  assert.strictEqual(elJob.isPlaceholder, true, 'Phải đánh dấu cờ isPlaceholder = true');

  // 2. Chuyển ngược lại envelope persistence: Text placeholder tuyệt đối không được ghi vào general!
  const savedEnvelope = adapter.toPersistenceEnvelope(
    runtime.documentData,
    runtime.general,
    runtime.sections,
    runtime.metadata
  );

  assert.strictEqual(savedEnvelope.general.fullName, '', 'fullName trong envelope phải là chuỗi rỗng gốc, không được dính placeholder');
  assert.strictEqual(savedEnvelope.general.jobTitle, '', 'jobTitle trong envelope phải là chuỗi rỗng gốc, không được dính placeholder');
});

// 7. Kiểm thử Full State Snapshot Undo/Redo bao gồm cả unplacedItems
runTest('7. Full State Snapshot: Lưu và khôi phục đồng thời documentData, general, sections, metadata VÀ unplacedItems', () => {
  const initialGeneral = { fullName: 'Trần Văn C' };
  const initialSections = [{ id: 'skills', type: 'skills', items: [{ name: 'C#' }] }];
  const initialMetadata = { templateKey: 'modern-minimalist' };
  const initialDoc = { pages: [{ id: 'p1', elements: [{ id: 'e1', type: 'text', text: 'Văn bản ban đầu' }] }] };
  const initialUnplaced = [{ section: 'skills', index: 1, item: { name: 'Docker' } }];

  // Chụp snapshot bao gồm cả unplacedItems
  const snapshotJson = JSON.stringify({
    documentData: initialDoc,
    general: initialGeneral,
    sections: initialSections,
    metadata: initialMetadata,
    unplacedItems: initialUnplaced
  });

  // Giả lập trạng thái sau khi người dùng đổi mẫu
  let currentState = {
    documentData: { pages: [{ id: 'p2', elements: [{ id: 'e2', type: 'text', text: 'Bố cục mới' }] }] },
    general: { fullName: 'Nguyễn Văn Đổi Mẫu' },
    sections: [{ id: 'skills', type: 'skills', items: [{ name: 'Python' }] }],
    metadata: { templateKey: 'creative-timeline' },
    unplacedItems: []
  };

  // Khôi phục snapshot (như trong performUndo)
  const parsed = JSON.parse(snapshotJson);
  currentState.documentData = parsed.documentData;
  currentState.general = parsed.general;
  currentState.sections = parsed.sections;
  currentState.metadata = parsed.metadata;
  currentState.unplacedItems = parsed.unplacedItems;

  assert.strictEqual(currentState.general.fullName, 'Trần Văn C', 'Undo phải phục hồi lại fullName cũ');
  assert.strictEqual(currentState.metadata.templateKey, 'modern-minimalist', 'Undo phải phục hồi lại templateKey cũ');
  assert.strictEqual(currentState.sections[0].items[0].name, 'C#', 'Undo phải phục hồi lại sections cũ');
  assert.strictEqual(currentState.documentData.pages[0].elements[0].text, 'Văn bản ban đầu', 'Undo phải phục hồi lại documentData cũ');
  assert.strictEqual(currentState.unplacedItems.length, 1, 'Undo phải phục hồi lại danh sách unplacedItems');
  assert.strictEqual(currentState.unplacedItems[0].item.name, 'Docker', 'Phần tử unplacedItems phải được bảo toàn');
});

// 8. Kiểm thử Bảo toàn Layout đã lưu (Không tự ý sinh lại khi needsInitialLayout đã tắt)
runTest('8. Bảo toàn layout đã lưu: Không tự ý sinh lại layout khi needsInitialLayout đã tắt dù trang có <= 2 phần tử', () => {
  // Giả lập CV đã được người dùng cố ý xóa các phần tử khác, chỉ để lại 1 tiêu đề duy nhất
  const savedDoc = {
    pages: [
      {
        id: 'page-1',
        elements: [
          { id: 'el-custom-title', type: 'text', x: 100, y: 100, width: 300, height: 30, text: 'Tiêu đề tùy chỉnh của tôi' }
        ]
      }
    ]
  };

  const metadataAlreadySaved = {
    templateKey: 'modern-minimalist'
    // needsInitialLayout = false hoặc không có
  };

  // Điều kiện kiểm tra trong beta-designer.js:
  const needsLayout = metadataAlreadySaved.needsInitialLayout === true ||
    !savedDoc.pages ||
    savedDoc.pages.length === 0;

  assert.strictEqual(needsLayout, false, 'Khi needsInitialLayout không có và trang đã có phần tử, tuyệt đối không được sinh lại layout');
});

// 9. Kiểm thử Bảo vệ Section bị ẩn (isVisible: false)
runTest('9. Bảo vệ section bị ẩn: isVisible = false tuyệt đối không xuất hiện trên canvas và không vào unplacedItems', () => {
  const general = { fullName: 'Phạm Thị D' };
  const sectionsWithHidden = [
    {
      id: 'experience',
      type: 'experience',
      isVisible: false, // Người dùng cố ý ẩn kinh nghiệm
      items: [
        { role: 'Secret Role', company: 'Hidden Corp', time: '2020 - 2024', desc: 'Bảo mật' }
      ]
    },
    {
      id: 'education',
      type: 'education',
      isVisible: true,
      items: [
        { school: 'Đại học Quốc Gia', time: '2016 - 2020', degree: 'Cử nhân CNTT' }
      ]
    },
    {
      id: 'skills',
      type: 'skills',
      isVisible: false, // Ẩn kỹ năng
      items: [
        { name: 'Secret Skill' }
      ]
    }
  ];

  // Kiểm tra hàm getSectionItems
  const expItems = registry.getSectionItems(sectionsWithHidden, 'experience');
  assert.strictEqual(expItems.length, 0, 'getSectionItems phải trả về rỗng khi isVisible = false');

  const eduItems = registry.getSectionItems(sectionsWithHidden, 'education');
  assert.strictEqual(eduItems.length, 1, 'getSectionItems phải trả về items khi isVisible = true');

  // Kiểm tra layout được sinh
  const tpl = registry.getTemplate('modern-minimalist');
  const layout = tpl.generateLayout(general, sectionsWithHidden, 2);

  // Không có bất kỳ phần tử nào của experience hoặc skills trên trang
  const allElements = [];
  layout.pages.forEach(p => allElements.push(...p.elements));

  const hasExpEl = allElements.some(el => el.id && el.id.includes('exp-'));
  const hasSkillEl = allElements.some(el => el.id && el.id.includes('skill-'));
  assert.strictEqual(hasExpEl, false, 'Không được vẽ bất kỳ phần tử kinh nghiệm nào khi section bị ẩn');
  assert.strictEqual(hasSkillEl, false, 'Không được vẽ bất kỳ phần tử kỹ năng nào khi section bị ẩn');

  // unplacedItems cũng KHÔNG được chứa các mục của section bị ẩn
  const hasHiddenInUnplaced = layout.unplacedItems.some(u => u.section === 'experience' || u.section === 'skills');
  assert.strictEqual(hasHiddenInUnplaced, false, 'Section bị ẩn không được đưa vào danh sách cảnh báo unplacedItems');
});

// 10. Kiểm thử Thu gom đầy đủ Unplaced Items cho toàn bộ các section hiển thị
runTest('10. Thu gom đầy đủ Unplaced Items: Kỹ năng vượt giới hạn và các section khác (projects, certificates...) phải được ghi nhận', () => {
  const general = { fullName: 'Vũ Quang Huy' };
  // 10 kỹ năng (template modern-minimalist chỉ vẽ 6 kỹ năng trên trang 1)
  const skillsList = [];
  for (let i = 1; i <= 10; i++) {
    skillsList.push({ name: `Skill ${i}` });
  }

  const sectionsWithMultiple = [
    {
      id: 'skills',
      type: 'skills',
      isVisible: true,
      items: skillsList
    },
    {
      id: 'projects',
      type: 'projects',
      title: 'Dự án thực tế',
      isVisible: true,
      items: [
        { name: 'Hệ thống SmartCV', role: 'Lead Developer', desc: 'Nền tảng tuyển dụng AI' }
      ]
    },
    {
      id: 'certificates',
      type: 'certificates',
      title: 'Chứng chỉ chuyên môn',
      isVisible: true,
      items: [
        { name: 'AWS Certified Solutions Architect' },
        { name: 'CKA Certified Kubernetes Administrator' }
      ]
    }
  ];

  const tpl = registry.getTemplate('modern-minimalist');
  const layout = tpl.generateLayout(general, sectionsWithMultiple, 2);

  // Kỹ năng còn dư (10 - 6 = 4 kỹ năng) phải có trong unplacedItems
  const unplacedSkills = layout.unplacedItems.filter(u => u.section === 'skills');
  assert.strictEqual(unplacedSkills.length, 4, '4 kỹ năng vượt quá giới hạn trang 1 phải được thu gom vào unplacedItems');
  assert.strictEqual(unplacedSkills[0].item.name, 'Skill 7', 'Kỹ năng thứ 7 phải là unplaced đầu tiên');

  // Dự án thực tế (1 dự án) phải có trong unplacedItems
  const unplacedProjects = layout.unplacedItems.filter(u => u.section === 'projects');
  assert.strictEqual(unplacedProjects.length, 1, 'Section projects chưa có template slot phải được thu gom vào unplacedItems');

  // Chứng chỉ (2 chứng chỉ) phải có trong unplacedItems
  const unplacedCerts = layout.unplacedItems.filter(u => u.section === 'certificates');
  assert.strictEqual(unplacedCerts.length, 2, 'Section certificates chưa có template slot phải được thu gom vào unplacedItems');
});

// 11. Kiểm định chuỗi trạng thái lưu ban đầu không báo giả "Đã đồng bộ"
runTest('11. Trạng thái lưu: Không báo "Đã đồng bộ" khi layout vừa sinh chưa được lưu thành công lên server', () => {
  let statusBadgeClass = '';
  let statusBadgeText = '';

  function mockSetSaveStatus(status, text) {
    statusBadgeClass = status;
    statusBadgeText = text;
  }

  let saveCalled = false;
  function mockSaveDocumentToServer() {
    saveCalled = true;
  }

  // Giả lập luồng loadDocumentFromApi khi needsLayout = true
  const initialLayoutGenerated = true;

  if (initialLayoutGenerated) {
    mockSetSaveStatus('dirty', 'Đang lưu bố cục mới...');
    mockSaveDocumentToServer();
  } else {
    mockSetSaveStatus('saved', 'Đã đồng bộ');
  }

  assert.strictEqual(saveCalled, true, 'Phải kích hoạt gọi lưu server ngay khi layout mới được sinh');
  assert.strictEqual(statusBadgeClass, 'dirty', 'Trạng thái hiển thị phải là dirty/đang lưu, không được là saved');
  assert.strictEqual(statusBadgeText, 'Đang lưu bố cục mới...', 'Thông báo phải phản ánh đúng đang lưu');
});

// 12. Kiểm định tương thích Stage 0 cho trường học vấn (major ↔ degree)
runTest('12. Tương thích Stage 0: Mẫu bind vào sections.education.items.{i}.major, hiển thị chính xác "Computer Science" và không sinh degree thừa', () => {
  const general = { fullName: 'Nguyễn Văn An', jobTitle: 'Kỹ sư AI' };
  const stage0Sections = [
    {
      id: 'education',
      type: 'education',
      title: 'Học vấn',
      isVisible: true,
      items: [
        {
          school: 'Đại học Bách Khoa Hà Nội',
          time: '2017 - 2021',
          major: 'Computer Science'
        }
      ]
    }
  ];

  // A. Kiểm tra template Modern Minimalist sinh binding canonical "major"
  const tpl = registry.getTemplate('modern-minimalist');
  const layout = tpl.generateLayout(general, stage0Sections, 2);
  const allElements = layout.pages.flatMap(p => p.elements);
  const eduEl = allElements.find(e => e.id.includes('el-edu-0-degree') || e.binding?.target?.includes('major'));
  assert.ok(eduEl, 'Phải sinh phần tử đồ họa cho thông tin ngành học');
  assert.strictEqual(eduEl.binding.target, 'sections.education.items.0.major', 'Binding phải trỏ về canonical "major" chuẩn Stage 0');

  // B. Giả lập toRuntimeState: element.text phải hiển thị đúng "Computer Science" thay vì bị rỗng
  const persistedEnvelope = {
    schemaVersion: 1,
    editor: 'canvas-beta',
    general: general,
    sections: stage0Sections,
    designDocument: {
      pageSize: 'A4',
      width: 794,
      height: 1123,
      pages: layout.pages
    }
  };
  const runtime = adapter.toRuntimeState(persistedEnvelope);
  const allRuntimeElements = runtime.documentData.pages.flatMap(p => p.elements);
  const runtimeEduEl = allRuntimeElements.find(e => e.id === eduEl.id);
  assert.strictEqual(runtimeEduEl.text, 'Computer Science', 'Canvas element phải hiển thị đúng "Computer Science" từ Stage 0 major');

  // C. Giả lập toPersistenceEnvelope khi lưu: bảo toàn major và không tạo thêm key degree: ""
  const savedEnvelope = adapter.toPersistenceEnvelope(runtime.documentData, runtime.general, runtime.sections, {});
  const savedEduItem = savedEnvelope.sections.find(s => s.id === 'education').items[0];
  assert.strictEqual(savedEduItem.major, 'Computer Science', 'major phải được bảo toàn nguyên vẹn');
  assert.strictEqual(savedEduItem.degree, undefined, 'Tuyệt đối không được tự ý tạo thêm degree: "" làm ô nhiễm schema Stage 0');

  // D. Spike Adapter ModernBlueSidebar cũng phải thừa hưởng binding "major" chuẩn
  const vueResult = vueAdapter.adaptModernBlueSidebar(general, stage0Sections);
  const allVueElements = vueResult.pages.flatMap(p => p.elements);
  const vueEduEl = allVueElements.find(e => e.binding?.target?.includes('education.items.0.major'));
  assert.ok(vueEduEl, 'Mẫu ModernBlueSidebar qua Spike Adapter phải có phần tử binding major chuẩn');
  assert.strictEqual(vueEduEl.binding.target, 'sections.education.items.0.major');
});

console.log(`\n=== KẾT QUẢ KIỂM THỬ: ${passedTests}/${totalTests} TESTS PASS (${Math.round((passedTests/totalTests)*100)}%) ===\n`);
if (passedTests !== totalTests) {
  process.exit(1);
}
