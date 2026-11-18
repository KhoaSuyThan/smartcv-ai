import keywords from '../../AiMatchService/tech_keywords.json' with { type: 'json' }

// Chỉ gộp tên viết tắt tương đương. Ví dụ Docker và container không đồng nghĩa.
const aliases = {
  'C#': ['CSharp', 'C-Sharp'], '.NET': ['dotnet'], 'ASP.NET Core': ['ASPNet Core'],
  'Vue': ['Vue.js', 'VueJS'], 'React': ['ReactJS', 'React.js'], 'Node.js': ['NodeJS'],
  'Kubernetes': ['K8s'], 'SQL Server': ['MSSQL', 'Microsoft SQL Server'],
  'PostgreSQL': ['Postgres'], 'Go': ['Golang'], 'REST API': ['RESTful API'],
  'GCP': ['Google Cloud', 'Google Cloud Platform'], 'AWS': ['Amazon Web Services'],
  'CI/CD': ['CI-CD'], 'C++': ['CPP'], 'Kiểm thử tự động': ['Automation testing'],
}
const extraKeywords = ['Power BI', 'Excel', 'Figma', 'Giao tiếp', 'Làm việc nhóm', 'Phân tích dữ liệu']
const catalog = new Map()
for (const name of [...keywords, ...extraKeywords]) catalog.set(name.toLowerCase(), name)
for (const [name, variants] of Object.entries(aliases)) {
  for (const variant of [name, ...variants]) catalog.set(variant.toLowerCase(), name)
}

const markers = {
  unspecified: 'không (?:bắt buộc|yêu cầu|ưu tiên)|(?:is |are )?not (?:required|mandatory)|optional',
  preferred: 'ưu tiên|là (?:một )?(?:lợi thế|điểm cộng)|điểm cộng|nice[- ]to[- ]have|preferred|(?:is |are )?a plus|bonus',
  required: 'bắt buộc|yêu cầu|cần có|must[- ]have|required|mandatory|requirements?',
}
const markerPattern = Object.entries(markers).map(([kind, pattern]) => `(?<${kind}>${pattern})`).join('|')
const cue = new RegExp(`(?<![\\p{L}\\d])(?:${markerPattern})(?![\\p{L}\\d])`, 'giu')
const rank = { required: 0, preferred: 1, unspecified: 2 }
const action = /(?:xây dựng|thiết kế|viết|kiểm thử|phát triển|triển khai|tích hợp|tối ưu|quản lý|dùng|sử dụng|đóng gói|tạo|cấu hình|tự động hóa|implemented|developed|built|deployed|used|tested|designed|integrated|managed)/iu
const uncertain = /(?:chưa|không (?:dùng|sử dụng|có)|muốn học|dự định|kế hoạch|mong muốn|never|not used|did not|plan to|learning)/iu
const lines = text => text.split(/\r?\n|[;；]|(?<=[.!?])\s+(?!\d)/u).map(s => s.trim()).filter(Boolean)

function plain(value) {
  if (typeof value !== 'string') return ''
  if (!/[<&]/.test(value)) return value.trim()
  // Đọc rich text trong template trơ để giữ nội dung hiển thị và ngắt đoạn của CV.
  const template = document.createElement('template')
  template.innerHTML = value
  for (const node of template.content.querySelectorAll('script,style')) node.remove()
  for (const node of template.content.querySelectorAll('br,p,div,li')) node.after('\n')
  return template.content.textContent.replaceAll('\u00a0', ' ').trim()
}

export function collectCvEvidence(resume) {
  const entries = []
  function add(value, section, contextual = false, skill = false) {
    for (const quote of lines(plain(value))) entries.push({ section, quote, contextual, skill })
  }
  const sections = resume.sections || []
  add(resume.general?.jobTitle, 'Vị trí ứng tuyển')
  if (sections.find(s => s.id === 'summary')?.isVisible !== false) add(resume.general?.summary, 'Mục tiêu nghề nghiệp')
  for (const section of sections.filter(s => s.isVisible && s.id !== 'references')) {
    for (const item of section.items || []) {
      for (const key of ['name', 'role', 'company', 'school', 'major', 'desc', 'info']) {
        const contextual = ['experience', 'project'].includes(section.id) && key === 'desc'
        add(item[key], plain(section.title) || section.id, contextual,
          key === 'name' && ['skills', 'it_skills', 'languages'].includes(section.id))
      }
    }
  }
  return entries
}

function listedSkills(jd) {
  const terms = []
  let inList = false
  for (const line of lines(jd)) {
    // JD có thể nêu tên công nghệ mới, ngoài danh mục, ngay dưới một tiêu đề yêu cầu.
    const label = line.match(/^(?:[-•*]\s*)?(?:(?:kỹ năng|công nghệ|technical skills)\s+)?(?:bắt buộc|ưu tiên|yêu cầu|không bắt buộc|must[- ]have|nice[- ]to[- ]have|required|preferred|requirements?)\s*:\s*(.*)$/iu)
    const bullet = /^[-•*]\s+/.test(line)
    if (!label && !(inList && bullet)) { inList = false; continue }
    if (label) inList = !label[1]
    const list = label ? label[1] : line.replace(/^[-•*]\s+/, '')
    for (const part of list.split(/[,;]|\s+(?:và|and|or|hoặc)\s+/iu)) {
      const name = part.trim().replace(/[.!;]$/, '')
      // Các tên ngắn như Elixir hoặc Apache Kafka. Không lấy cả câu làm tên kỹ năng.
      if (/^[A-Za-z][A-Za-z0-9+#.-]*(?: [A-Z][A-Za-z0-9+#.-]*){0,2}$/.test(name)) terms.push(name)
    }
  }
  return terms
}

function vocabulary(jd, entries, hints) {
  const names = new Map(catalog)
  const candidates = [...listedSkills(jd), ...entries.filter(e => e.skill).map(e => e.quote), ...hints]
    .filter(term => typeof term === 'string').flatMap(term => term.split(/,|\s+(?:và|and|[&/])\s+/iu))
  for (const term of candidates) {
    if (!term.trim() || term.length > 80) continue
    const key = term.trim().toLowerCase()
    if (!names.has(key)) names.set(key, term.trim())
  }
  return names
}

function skillPattern(terms) {
  const alternatives = terms.sort((a,b) => b.length - a.length)
    .map(name => name.replace(/[.*+?^${}()|[\]\\]/g, '\\$&'))
  return `(?<![\\p{L}\\p{N}_])(?:${alternatives.join('|')})(?![\\p{L}\\p{N}_+#])`
}

function requirements(jd, names) {
  const found = new Map()
  const pattern = new RegExp(skillPattern([...names.keys()]), 'giu')
  let heading = null
  for (const line of lines(jd)) {
    const cues = [...line.matchAll(cue)].map(m => ({
      kind: Object.keys(markers).find(k => m.groups[k]), index: m.index, end: m.index + m[0].length,
    }))
    const skills = [...line.matchAll(pattern)].map(m => ({ name: names.get(m[0].toLowerCase()), index: m.index }))
    if (!skills.length) {
      const headingOnly = /^(?:(?:kỹ năng|yêu cầu|điều kiện|qualifications?|skills?)\s+)?$/iu
      if (cues.length === 1 && (line.endsWith(':') || (
        headingOnly.test(line.slice(0, cues[0].index)) && !line.slice(cues[0].end).trim()
      ))) {
        heading = { kind: cues[0].kind, quote: line }
      } else if (line.endsWith(':') || !/^[-•*]/.test(line)) heading = null
      continue
    }
    // “Ưu tiên Docker” và “Docker là một lợi thế” gắn yêu cầu ở hai phía khác nhau.
    for (const marker of cues) {
      const before = line.slice(0, marker.index).trimEnd()
      const after = line.slice(marker.end).trimStart()
      marker.postfix = skills.some(skill => skill.index < marker.index)
        && !/(?:[,;:]|\b(?:và|and|or|hoặc|nhưng|but))$/iu.test(before)
        && (!after || /^[.,;)]/.test(after) || /^(?:là |is |are )/iu.test(line.slice(marker.index)))
    }
    for (const [i, skill] of skills.entries()) {
      const previous = cues.filter(c => !c.postfix && c.index <= skill.index).at(-1)
      const nextSkill = skills[i + 1]?.index ?? line.length
      const postfix = cues.find(c => c.postfix && c.index > skill.index && c.index < nextSkill)
      const local = postfix || previous
      const priority = local?.kind ?? heading?.kind ?? 'unspecified'
      const prior = found.get(skill.name)
      if (!prior || rank[priority] < rank[prior.priority]) {
        found.set(skill.name, { name: skill.name, priority, jdQuote: line, heading: local ? '' : heading?.quote || '' })
      }
    }
  }
  return [...found.values()].sort((a,b) => rank[a.priority] - rank[b.priority])
}

export function analyzeKeywordGap(jd, entries, hints = []) {
  // Các danh sách AI chỉ bổ sung tên để dò. Cả JD và CV đều được đối chiếu lại.
  const names = vocabulary(jd, entries, hints)
  return requirements(jd, names).map(row => {
    const spellings = [...names.keys()].filter(term => names.get(term) === row.name)
    const pattern = new RegExp(skillPattern(spellings), 'iu')
    const mentions = entries.filter(entry => pattern.test(entry.quote))
    const example = mentions.find(entry => entry.contextual && action.test(entry.quote) && !uncertain.test(entry.quote))
    const source = example || mentions[0]
    if (!source) return { ...row, state: 'missing' }
    return { ...row, state: example ? 'example' : 'mentioned', section: source.section, cvQuote: source.quote }
  })
}
