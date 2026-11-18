<script setup>
import { computed, ref, shallowRef } from 'vue'
import { analyzeKeywordGap } from '../keywordGap.js'

const props = defineProps({ entries: Array, hints: Array })
const jd = defineModel({ type: String })
const result = shallowRef(null)
const validation = ref('')
const priorityLabel = { required: 'Bắt buộc', preferred: 'Ưu tiên', unspecified: 'Chưa nêu rõ' }
const evidenceLabel = { example: 'Có ví dụ sử dụng', mentioned: 'Chỉ được nhắc đến', missing: 'Chưa tìm thấy trong CV' }
const snapshot = computed(() => JSON.stringify([jd.value.trim(), props.entries, props.hints]))
const stale = computed(() => result.value && result.value.snapshot !== snapshot.value)

function analyze() {
  validation.value = !jd.value.trim() ? 'Hãy dán mô tả công việc để phân tích.'
    : !props.entries.length ? 'Hãy thêm kỹ năng, kinh nghiệm hoặc dự án vào CV trước khi phân tích.' : ''
  if (validation.value) {
    result.value = null
    return
  }
  result.value = { snapshot: snapshot.value, rows: analyzeKeywordGap(jd.value, props.entries, props.hints) }
}
</script>

<template>
  <div class="kg-panel">
    <div class="kg-columns">
      <div class="kg-input">
        <label for="kg-jd">Mô tả công việc</label>
        <textarea id="kg-jd" v-model="jd" placeholder="Dán JD, bao gồm phần yêu cầu và kỹ năng ưu tiên…" @input="validation = ''"></textarea>
        <button type="button" class="kg-submit" @click="analyze">{{ result ? 'Phân tích lại' : 'Phân tích từ khóa' }}</button>
        <p v-if="validation" role="alert" class="kg-warning">{{ validation }}</p>
      </div>
      <div class="kg-output" aria-live="polite">
        <div class="kg-title"><h3>Đối chiếu từ khóa</h3><span v-if="result && !stale">{{ result.rows.length }} kỹ năng</span></div>
        <p v-if="stale" class="kg-warning">Đầu vào đã thay đổi. Chọn “Phân tích lại” để cập nhật bằng chứng.</p>
        <p v-else-if="!result" class="kg-empty">Dán JD để đối chiếu từng yêu cầu với nội dung đang hiển thị trong CV.</p>
        <p v-else-if="!result.rows.length" class="kg-empty">Chưa nhận diện được từ khóa kỹ năng trong JD này. Hãy bổ sung đoạn yêu cầu tuyển dụng cụ thể.</p>
        <template v-else>
          <p class="kg-note">“Chưa tìm thấy” chỉ mô tả nội dung của bản CV hiện tại.</p>
          <ol class="kg-rows">
            <li v-for="row in result.rows" :key="row.name">
              <div class="kg-row-head"><strong>{{ row.name }}</strong><span class="kg-tag" :class="row.priority">{{ priorityLabel[row.priority] }}</span></div>
              <div class="kg-quote"><b>JD</b><span><template v-if="row.heading">{{ row.heading }} </template>{{ row.jdQuote }}</span></div>
              <div class="kg-state" :class="row.state"><i aria-hidden="true"></i>{{ evidenceLabel[row.state] }}</div>
              <div v-if="row.cvQuote" class="kg-quote"><b>{{ row.section }}</b><span>{{ row.cvQuote }}</span></div>
            </li>
          </ol>
        </template>
      </div>
    </div>
  </div>
</template>

<style>
.kg-panel {
  --kg-surface: #fff; --kg-bg: #f5f8fc; --kg-border: #cbd5e1; --kg-ink: #16283e;
  --kg-muted: #475569; --kg-blue: #1e40af; --kg-blue-bg: #e8efff;
  --kg-warm: #86410f; --kg-warm-bg: #fff1db; --kg-green: #166248;
  overflow: auto; min-height: 0; color: var(--kg-ink); background: var(--kg-bg);
}
[data-bs-theme="dark"] .kg-panel {
  --kg-surface: #192536; --kg-bg: #101a29; --kg-border: #415168; --kg-ink: #f1f5f9;
  --kg-muted: #c1cddd; --kg-blue: #c5d7ff; --kg-blue-bg: #24385e;
  --kg-warm: #ffd29f; --kg-warm-bg: #493422; --kg-green: #90e5bd;
}
.kg-columns { display: grid; grid-template-columns: minmax(220px, 0.8fr) minmax(0, 1.35fr); gap: 24px; padding: clamp(16px, 3vw, 32px); align-items: start; }
.kg-input, .kg-output { min-width: 0; }
.kg-input label, .kg-title h3 { display: block; color: var(--kg-ink); font-size: 1.05rem; font-weight: 750; margin: 0; }
.kg-input textarea { display: block; width: 100%; min-height: 155px; height: clamp(155px, 28vh, 280px); resize: vertical; margin: 12px 0; border: 1px solid var(--kg-border); border-radius: 12px; background: var(--kg-surface); padding: 14px; color: var(--kg-ink); font: inherit; line-height: 1.55; }
.kg-input textarea:focus-visible, .kg-submit:focus-visible { outline: 3px solid #568af4; outline-offset: 2px; }
.kg-submit { padding: 10px 20px; border: 0; border-radius: 10px; font-weight: 700; color: #fff; background: #234caa; cursor: pointer; }
.kg-submit:hover { background: #193b86; }
.kg-title, .kg-row-head { display: flex; align-items: baseline; flex-wrap: wrap; justify-content: space-between; gap: 8px; }
.kg-title > span, .kg-note, .kg-empty, .kg-quote { color: var(--kg-muted); font-size: .88rem; }
.kg-empty { padding: 22px; border: 1px dashed var(--kg-border); border-radius: 12px; background: var(--kg-surface); margin: 12px 0 0; }
.kg-note { margin: 6px 0 12px; }
.kg-warning { color: var(--kg-warm); background: var(--kg-warm-bg); border-radius: 8px; padding: 10px 14px; margin-top: 12px; }
.kg-rows { margin: 0; padding: 0; list-style: none; display: grid; gap: 10px; }
.kg-rows li { border: 1px solid var(--kg-border); border-radius: 12px; background: var(--kg-surface); padding: 15px 18px; overflow-wrap: anywhere; }
.kg-row-head strong { font-size: 1rem; }
.kg-tag { border-radius: 20px; padding: 3px 10px; background: var(--kg-bg); color: var(--kg-muted); font-size: .75rem; font-weight: 700; }
.kg-tag.required { background: var(--kg-blue-bg); color: var(--kg-blue); }
.kg-tag.preferred { background: var(--kg-warm-bg); color: var(--kg-warm); }
.kg-quote { margin: 7px 0 0; line-height: 1.5; }
.kg-quote b { margin-right: 8px; }
.kg-state { display: flex; align-items: center; gap: 7px; color: var(--kg-muted); margin-top: 10px; font-size: .85rem; font-weight: 700; }
.kg-state i { width: 7px; height: 7px; border-radius: 50%; background: currentColor; }
.kg-state.example { color: var(--kg-green); }
.kg-state.mentioned { color: var(--kg-blue); }
@media (max-width: 760px) { .kg-columns { grid-template-columns: 1fr; gap: 18px; } }
</style>
