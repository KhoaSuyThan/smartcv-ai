import test from 'node:test';
import assert from 'node:assert/strict';
import { createRequire } from 'node:module';

const require = createRequire(import.meta.url);
const StudioRichText = require('../wwwroot/js/canvas-studio/studio-rich-text.js');
const CanvasDataAdapter = require('../wwwroot/js/canvas-studio/canvas-data-adapter.js');

function createSampleTextElement(text = 'Sinh viên năm 4 ngành CNTT, chuyên C#/.NET và Python.') {
  return {
    id: 'el_summary',
    type: 'text',
    x: 100,
    y: 200,
    width: 420,
    height: 60,
    text,
    fontFamily: 'Inter, sans-serif',
    fontSize: 12,
    fontWeight: 'normal',
    fontStyle: 'normal',
    textDecoration: 'none',
    color: '#0f172a'
  };
}

test('Inline rich text: in đậm, nghiêng, gạch chân, cỡ chữ, kiểu chữ và màu chữ chỉ trên một phần đoạn văn bản', () => {
  const el = createSampleTextElement('Sinh viên năm 4 ngành CNTT, chuyên C#/.NET và Python.');

  // Bôi đen "CNTT": in đậm + đổi màu xanh
  const idxCntt = el.text.indexOf('CNTT');
  assert.equal(StudioRichText.toggleStyleInRange(el, idxCntt, idxCntt + 4, 'fontWeight'), true);
  assert.equal(StudioRichText.applyStyleToRange(el, idxCntt, idxCntt + 4, 'color', '#2563eb'), true);

  // Bôi đen "C#/.NET": nghiêng + gạch chân + cỡ chữ 16 + font JetBrains Mono
  const idxNet = el.text.indexOf('C#/.NET');
  assert.equal(StudioRichText.toggleStyleInRange(el, idxNet, idxNet + 7, 'fontStyle'), true);
  assert.equal(StudioRichText.toggleStyleInRange(el, idxNet, idxNet + 7, 'textDecoration'), true);
  assert.equal(StudioRichText.applyStyleToRange(el, idxNet, idxNet + 7, 'fontSize', 16), true);
  assert.equal(StudioRichText.applyStyleToRange(el, idxNet, idxNet + 7, 'fontFamily', 'JetBrains Mono, monospace'), true);

  assert.equal(StudioRichText.hasValidRuns(el), true);
  assert.equal(el.runs.map(r => r.t).join(''), el.text);

  // Kiểm tra trạng thái từng phần độc lập nhau
  const stPlain = StudioRichText.getRangeFormatState(el, 0, 9);
  assert.equal(stPlain.isBold, false);
  assert.equal(stPlain.isItalic, false);
  assert.equal(stPlain.fontSize, 12);
  assert.equal(stPlain.fontFamily, 'Inter, sans-serif');

  const stCntt = StudioRichText.getRangeFormatState(el, idxCntt, idxCntt + 4);
  assert.equal(stCntt.isBold, true);
  assert.equal(stCntt.isItalic, false);
  assert.equal(stCntt.color, '#2563eb');

  const stNet = StudioRichText.getRangeFormatState(el, idxNet, idxNet + 7);
  assert.equal(stNet.isBold, false);
  assert.equal(stNet.isItalic, true);
  assert.equal(stNet.isUnderline, true);
  assert.equal(stNet.fontSize, 16);
  assert.equal(stNet.fontFamily, 'JetBrains Mono, monospace');

  // Phần "Python." ở cuối vẫn giữ nguyên mặc định
  const idxPy = el.text.indexOf('Python');
  const stPy = StudioRichText.getRangeFormatState(el, idxPy, idxPy + 6);
  assert.equal(stPy.isBold, false);
  assert.equal(stPy.isItalic, false);
  assert.equal(stPy.fontSize, 12);
});

test('Inline rich text: tắt lại định dạng sẽ tự dọn sạch el.runs về trạng thái chuẩn', () => {
  const el = createSampleTextElement('Lập trình Backend ASP.NET Core');
  const idx = el.text.indexOf('Backend');
  StudioRichText.toggleStyleInRange(el, idx, idx + 7, 'fontWeight');
  assert.ok(Array.isArray(el.runs) && el.runs.length === 3);

  // Bấm B lần nữa để bỏ in đậm -> runs rỗng (xóa khỏi object cho gọn JSON)
  StudioRichText.toggleStyleInRange(el, idx, idx + 7, 'fontWeight');
  assert.equal(el.runs, undefined);
});

test('Inline rich text: đổi chữ HOA / Đầu từ / Thường (Aa) chỉ trên phần bôi đen và giữ nguyên style của nó', () => {
  const el = createSampleTextElement('Em muốn thực tập backend developer tại công ty.');
  const idx = el.text.indexOf('backend developer');
  const len = 'backend developer'.length;

  StudioRichText.applyStyleToRange(el, idx, idx + len, 'fontWeight', 'bold');
  StudioRichText.applyStyleToRange(el, idx, idx + len, 'fontSize', 15);

  // Lần 1: thành CHỮ HOA
  assert.equal(StudioRichText.transformCaseInRange(el, idx, idx + len), true);
  assert.equal(el.text, 'Em muốn thực tập BACKEND DEVELOPER tại công ty.');
  assert.equal(StudioRichText.getRangeFormatState(el, idx, idx + len).isBold, true);
  assert.equal(StudioRichText.getRangeFormatState(el, idx, idx + len).fontSize, 15);

  // Lần 2: thành Viết Hoa Đầu Từ
  assert.equal(StudioRichText.transformCaseInRange(el, idx, idx + len), true);
  assert.equal(el.text, 'Em muốn thực tập Backend Developer tại công ty.');

  // Lần 3: thành Câu thường
  assert.equal(StudioRichText.transformCaseInRange(el, idx, idx + len), true);
  assert.equal(el.text, 'Em muốn thực tập Backend developer tại công ty.');
  // Phần ngoài vùng bôi đen không hề bị ảnh hưởng
  assert.ok(el.text.startsWith('Em muốn thực tập '));
  assert.ok(el.text.endsWith(' tại công ty.'));
});

test('Inline rich text: đổi thuộc tính cả khung xóa override tương ứng nhưng giữ các định dạng cục bộ khác', () => {
  const el = createSampleTextElement('Thiết kế RESTful API & SQL');
  const idx = el.text.indexOf('RESTful API');
  StudioRichText.applyStyleToRange(el, idx, idx + 11, 'fontWeight', 'bold');
  StudioRichText.applyStyleToRange(el, idx, idx + 11, 'fontFamily', 'Roboto, sans-serif');

  // Người dùng đổi font cả khung sang Be Vietnam Pro -> xóa override ff, vẫn giữ in đậm
  el.fontFamily = 'Be Vietnam Pro, sans-serif';
  StudioRichText.clearStyleOverrideInRuns(el, 'fontFamily');

  const st = StudioRichText.getRangeFormatState(el, idx, idx + 11);
  assert.equal(st.fontFamily, 'Be Vietnam Pro, sans-serif');
  assert.equal(st.isBold, true);
});

test('CanvasDataAdapter round-trip bảo toàn el.runs và tự động fallback nếu el.text bị ghi đè ngoài luồng', () => {
  const el = createSampleTextElement('Kỹ năng C# & .NET Core');
  const idx = el.text.indexOf('C# & .NET');
  StudioRichText.applyStyleToRange(el, idx, idx + 9, 'fontWeight', 'bold');
  StudioRichText.applyStyleToRange(el, idx, idx + 9, 'fontSize', 14);

  const runtimeDoc = {
    pageSize: { widthMm: 210, heightMm: 297, widthPx: 794, heightPx: 1123 },
    pages: [{ id: 'page-1', pageIndex: 1, background: '#ffffff', elements: [el] }]
  };

  const envelope = CanvasDataAdapter.toPersistenceEnvelope(runtimeDoc, {}, [], { templateKey: 'modern-minimalist' });
  const persistedEl = envelope.designDocument.pages[0].elements[0];
  assert.ok(Array.isArray(persistedEl.runs) && persistedEl.runs.length === 3);

  // Mô phỏng HtmlSanitizer encode '&' -> '&amp;' trước khi trả về client
  persistedEl.text = persistedEl.text.replace(/&/g, '&amp;');
  persistedEl.runs[1].t = persistedEl.runs[1].t.replace(/&/g, '&amp;');

  const restored = CanvasDataAdapter.toRuntimeState(envelope);
  const restoredEl = restored.documentData.pages[0].elements[0];
  assert.ok(Array.isArray(restoredEl.runs));
  assert.equal(StudioRichText.hasValidRuns(restoredEl), true);
  assert.equal(StudioRichText.getRangeFormatState(restoredEl, idx, idx + 9).isBold, true);
  assert.equal(StudioRichText.getRangeFormatState(restoredEl, idx, idx + 9).fontSize, 14);

  // Nếu nguồn ngoài sửa el.text khác hoàn toàn -> tự bỏ runs lệch
  restoredEl.text = 'Nội dung mới do AI viết lại hoàn toàn';
  assert.equal(StudioRichText.hasValidRuns(restoredEl), false);
});
