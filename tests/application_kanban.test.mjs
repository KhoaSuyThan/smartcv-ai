import assert from 'node:assert/strict'
import test from 'node:test'
import { createRequire } from 'node:module'

const require = createRequire(import.meta.url)
const core = require('../wwwroot/js/kanban-core.js')

test('1. Định nghĩa đúng 5 cột Kanban theo đúng thứ tự quy trình tuyển dụng', () => {
  assert.deepEqual(
    core.KANBAN_COLUMNS.map(c => [c.key, c.label]),
    [
      ['Interested', 'Đang quan tâm'],
      ['Applied', 'Đã nộp'],
      ['Interview', 'Phỏng vấn'],
      ['Offer', 'Offer / Đã nhận'],
      ['Closed', 'Từ chối / Đã đóng'],
    ]
  )
})

test('2. Ánh xạ tự động chính xác mọi trạng thái chính thức sang cột Kanban', () => {
  assert.equal(core.mapOfficialStatusToKanban('Pending'), 'Applied')
  assert.equal(core.mapOfficialStatusToKanban('Reviewing'), 'Applied')
  assert.equal(core.mapOfficialStatusToKanban('Interviewing'), 'Interview')
  assert.equal(core.mapOfficialStatusToKanban('Offered'), 'Offer')
  assert.equal(core.mapOfficialStatusToKanban('Accepted'), 'Offer')
  assert.equal(core.mapOfficialStatusToKanban('Rejected'), 'Closed')
  assert.equal(core.mapOfficialStatusToKanban('Từ chối'), 'Closed')
  assert.equal(core.mapOfficialStatusToKanban('DeclinedOffer'), 'Closed')
})

test('3. Phát hiện chính xác thẻ vừa tự động chuyển cột khi đồng bộ realtime', () => {
  const prev = [
    { trackerId: 1, jobTitle: 'Backend .NET', kanbanStatus: 'Applied' },
    { trackerId: 2, jobTitle: 'Frontend Vue', kanbanStatus: 'Interested' },
  ]
  const next = [
    { trackerId: 1, jobTitle: 'Backend .NET', kanbanStatus: 'Interview' },
    { trackerId: 2, jobTitle: 'Frontend Vue', kanbanStatus: 'Interested' },
    { trackerId: 3, jobTitle: 'AI Engineer', kanbanStatus: 'Applied' },
  ]
  assert.deepEqual(core.detectAutoMovedCards(prev, next), [
    { trackerId: 1, jobTitle: 'Backend .NET', fromStatus: 'Applied', toStatus: 'Interview' },
  ])
})

test('4. Bộ lọc filterKanbanCards lọc chính xác theo CV, chưa gắn CV, Job, từ khóa và trạng thái NTD', () => {
  const cards = [
    { trackerId: 1, jobId: 101, jobTitle: 'Backend .NET Developer', companyName: 'FPT Software', resumeId: 10, resumeTitle: 'CV .NET Master', applicationId: 501, interviewSchedule: { locationType: 'Online' }, jobOffer: null, notes: 'Ưu tiên cao' },
    { trackerId: 2, jobId: 102, jobTitle: 'Frontend VueJS', companyName: 'Viettel', resumeId: null, resumeTitle: null, applicationId: null, interviewSchedule: null, jobOffer: null, notes: 'Cân nhắc' },
    { trackerId: 3, jobId: 103, jobTitle: 'AI Engineer', companyName: 'VNG', resumeId: 20, resumeTitle: 'CV Python AI', applicationId: 502, interviewSchedule: null, jobOffer: { salary: '30M' }, notes: 'Offer tốt' },
  ]

  assert.deepEqual(core.filterKanbanCards(cards, { resumeId: '10' }).map(c => c.trackerId), [1])
  assert.deepEqual(core.filterKanbanCards(cards, { resumeId: 'unlinked' }).map(c => c.trackerId), [2])
  assert.deepEqual(core.filterKanbanCards(cards, { jobId: '103' }).map(c => c.trackerId), [3])
  assert.deepEqual(core.filterKanbanCards(cards, { searchText: 'viettel' }).map(c => c.trackerId), [2])
  assert.deepEqual(core.filterKanbanCards(cards, { officialFilter: 'has_interview' }).map(c => c.trackerId), [1])
  assert.deepEqual(core.filterKanbanCards(cards, { officialFilter: 'has_offer' }).map(c => c.trackerId), [3])
  assert.deepEqual(core.filterKanbanCards(cards, { officialFilter: 'personal_only' }).map(c => c.trackerId), [2])
  assert.deepEqual(core.filterKanbanCards(cards, { officialFilter: 'official_only', searchText: 'python' }).map(c => c.trackerId), [3])
})

test('5. Tạo monogram công ty gọn đẹp khi thiếu logo', () => {
  assert.equal(core.getCompanyInitials('Rsm Us Llp.'), 'RL')
  assert.equal(core.getCompanyInitials('Lenovo'), 'LE')
  assert.equal(core.getCompanyInitials(''), 'CV')
})

test('6. Phòng chống XSS (escapeHtml) và chặn URL độc hại (isSafeHttpUrl)', () => {
  assert.equal(core.escapeHtml('<script>alert("x")</script>'), '&lt;script&gt;alert(&quot;x&quot;)&lt;/script&gt;')
  assert.equal(core.isSafeHttpUrl('https://meet.google.com/abc-xyz'), true)
  assert.equal(core.isSafeHttpUrl('/Home/Details/12'), true)
  assert.equal(core.isSafeHttpUrl('javascript:alert(1)'), false)
  assert.equal(core.isSafeHttpUrl('//evil.example.com'), false)
  assert.equal(core.isSafeHttpUrl(''), false)
})
