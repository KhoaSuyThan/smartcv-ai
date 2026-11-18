import assert from 'node:assert/strict'
import test from 'node:test'
import { analyzeKeywordGap, collectCvEvidence } from '../CVBuilderApp/src/keywordGap.js'

function analyze(jd, sections = [], hints = []) {
  const cv = { general: {}, sections: sections.map(s => ({ isVisible: true, ...s })) }
  return analyzeKeywordGap(jd, collectCvEvidence(cv), hints)
}

test('Ưu tiên lấy từ JD, độc lập với thứ tự và mức độ bằng chứng', () => {
  for (const jd of ['Yêu cầu SQL, ưu tiên Docker. Không bắt buộc AWS.',
                     'Không bắt buộc AWS. Docker là một lợi thế. SQL required.']) {
    assert.deepEqual(analyze(jd).map(r => [r.name, r.priority, r.state]), [
      ['SQL', 'required', 'missing'], ['Docker', 'preferred', 'missing'], ['AWS', 'unspecified', 'missing'],
    ])
  }
})

test('Giữ tiêu đề JD cho bullet, kết thúc phạm vi khi chuyển mục', () => {
  const rows = analyze('Kỹ năng bắt buộc:\n- C#\n- .NET\nNice-to-have:\n• K8s\nMô tả công việc:\nLàm việc với Docker.')
  assert.deepEqual(rows.map(r => [r.name,r.priority,r.heading]), [
    ['C#','required','Kỹ năng bắt buộc:'], ['.NET','required','Kỹ năng bắt buộc:'],
    ['Kubernetes','preferred','Nice-to-have:'], ['Docker','unspecified',''],
  ])
})

test('Chỉ trích đoạn thực có, lấy ví dụ sử dụng trước lời tự khai', () => {
  const sections = [
    { id:'skills', title:'Kỹ năng', items:[{name:'Docker'}, {name:'JavaScript'}] },
    { id:'project', title:'Dự án', items:[{desc:'Đóng gói API bằng Docker.'}, {desc:'Chưa sử dụng AWS.'}] },
    { id:'experience', title:'Kinh nghiệm', isVisible:false, items:[{desc:'Đã triển khai hệ thống bằng Java.'}] },
  ]
  const rows = analyze('Required: Docker, Java, JavaScript, AWS.', sections, ['Kỹ năng bịa', 'Java'])
  assert.deepEqual(rows.map(r=>r.state), ['example','missing','mentioned','mentioned'])
  assert.equal(rows[0].cvQuote, sections[1].items[0].desc)
  assert.equal(rows[0].section, 'Dự án')
  assert.ok(!rows[1].cvQuote)
  assert.equal(rows.length, 4)
})

test('Bí danh và từ khóa bổ sung phải đối chiếu ở cả hai phía', () => {
  const rows = analyze('Bắt buộc: C#, C++, K8s, Elixir.', [
    {id:'skills',title:'Kỹ năng',items:[{name:'CSharp và Kubernetes'}]},
  ], ['Elixir','Rust'])
  assert.deepEqual(rows.map(r=>[r.name,r.state]), [
    ['C#','mentioned'],['C++','missing'],['Kubernetes','mentioned'],['Elixir','missing'],
  ])
  assert.deepEqual(analyze(''), [])
  assert.deepEqual(analyze('Quyền lợi hấp dẫn.'), [])
})

test('Phân biệt hậu tố trong mệnh đề với yêu cầu cho kỹ năng tiếp theo', () => {
  assert.deepEqual(analyze('SQL required, Docker is a plus, AWS not required.')
    .map(r => [r.name, r.priority]), [['SQL','required'], ['Docker','preferred'], ['AWS','unspecified']])
})

test('Tên công nghệ cụ thể trong CV có thể chứa từ khóa JD độc lập', () => {
  const rows = analyze('Yêu cầu SQL và Java.', [
    {id:'project',title:'Dự án',items:[{desc:'Sử dụng SQL Server và JavaScript.'}]},
  ])
  assert.deepEqual(rows.map(r=>r.state), ['example', 'missing'])
})

test('Liệt kê được cả công nghệ mới chưa có trong CV và danh mục', () => {
  const rows = analyze('Bắt buộc:\n- Elixir\n- Apache Kafka\nƯu tiên: Oban.')
  assert.deepEqual(rows.map(r=>[r.name,r.priority,r.state]), [
    ['Elixir','required','missing'], ['Apache Kafka','required','missing'], ['Oban','preferred','missing'],
  ])
})
