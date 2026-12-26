/**
 * SmartCV Canvas Studio - Module: studio-rich-text.js
 * Chức năng: Quản lý định dạng văn bản cục bộ (Inline Rich Text Runs) trong cùng 1 phần tử chữ.
 * Hỗ trợ: In đậm, Nghiêng, Gạch chân, Chữ HOA/Đầu từ/Thường, Cỡ chữ, Kiểu chữ, Màu chữ theo vùng bôi đen.
 * Tương thích: Trình duyệt (Canvas Studio, PublicViewerCanvas & PrintRender PDF) và Node.js (Unit Test).
 */
(function (root, factory) {
  const api = factory();
  if (typeof module === 'object' && module.exports) {
    module.exports = api;
  }
  if (root) {
    root.StudioRichText = api;
  }
})(typeof globalThis !== 'undefined' ? globalThis : this, function () {
  'use strict';

  // Ánh xạ giữa tên thuộc tính chuẩn của phần tử và khóa rút gọn trong từng run
  const PROP_TO_RUN_KEY = {
    fontWeight: 'fw',
    fontStyle: 'fs',
    textDecoration: 'td',
    fontSize: 'fz',
    fontFamily: 'ff',
    color: 'c'
  };

  const RUN_STYLE_KEYS = ['fw', 'fs', 'td', 'fz', 'ff', 'c'];

  /**
   * Giải mã các thực thể HTML phổ biến trước khi gán textContent (chống hiển thị &amp; thô sau HtmlSanitizer)
   */
  function decodeEntities(str) {
    if (typeof str !== 'string') return '';
    return str
      .replace(/&amp;/g, '&')
      .replace(/&lt;/g, '<')
      .replace(/&gt;/g, '>')
      .replace(/&quot;/g, '"')
      .replace(/&#39;/g, "'");
  }

  /**
   * Kiểm tra giá trị fontWeight có phải in đậm hay không
   */
  function isBoldWeight(val) {
    if (val === undefined || val === null) return false;
    const s = String(val).trim().toLowerCase();
    if (s === 'bold' || s === 'bolder') return true;
    const n = parseInt(s, 10);
    return !isNaN(n) && n >= 600;
  }

  /**
   * Chuẩn hóa giá trị thuộc tính trước khi so sánh hoặc lưu vào run
   */
  function normalizeStyleValue(key, val) {
    if (val === undefined || val === null || val === '') return undefined;
    if (key === 'fw') {
      return isBoldWeight(val) ? 'bold' : 'normal';
    }
    if (key === 'fs') {
      return String(val).trim().toLowerCase() === 'italic' ? 'italic' : 'normal';
    }
    if (key === 'td') {
      return String(val).toLowerCase().includes('underline') ? 'underline' : 'none';
    }
    if (key === 'fz') {
      const n = Number(val);
      if (!isFinite(n) || n <= 0) return undefined;
      return Math.max(8, Math.min(96, Math.round(n * 10) / 10));
    }
    if (key === 'ff') {
      const cleaned = decodeEntities(String(val)).trim();
      return cleaned.length > 0 ? cleaned : undefined;
    }
    if (key === 'c') {
      const cleaned = String(val).trim();
      return cleaned.length > 0 ? cleaned : undefined;
    }
    return undefined;
  }

  /**
   * Lấy giá trị định dạng mặc định (cấp phần tử) của một khóa run
   */
  function getBaseValue(el, key) {
    const st = el?.style || {};
    if (key === 'fw') return normalizeStyleValue('fw', el?.fontWeight ?? st.fontWeight ?? 'normal');
    if (key === 'fs') return normalizeStyleValue('fs', el?.fontStyle ?? st.fontStyle ?? 'normal');
    if (key === 'td') return normalizeStyleValue('td', el?.textDecoration ?? st.textDecoration ?? 'none');
    if (key === 'fz') return normalizeStyleValue('fz', el?.fontSize ?? st.fontSize ?? 12);
    if (key === 'ff') return normalizeStyleValue('ff', el?.fontFamily ?? st.fontFamily ?? 'Inter, sans-serif');
    if (key === 'c') return normalizeStyleValue('c', el?.color ?? st.color ?? '#000000');
    return undefined;
  }

  /**
   * So sánh 2 đối tượng run có giống hệt style override hay không
   */
  function sameRunStyle(a, b) {
    for (let i = 0; i < RUN_STYLE_KEYS.length; i++) {
      const k = RUN_STYLE_KEYS[i];
      if ((a[k] ?? undefined) !== (b[k] ?? undefined)) return false;
    }
    return true;
  }

  /**
   * Kiểm tra run có chứa ít nhất 1 thuộc tính override khác mặc định của el hay không
   */
  function runHasAnyStyle(run) {
    for (let i = 0; i < RUN_STYLE_KEYS.length; i++) {
      if (run[RUN_STYLE_KEYS[i]] !== undefined) return true;
    }
    return false;
  }

  /**
   * Làm sạch mảng runs khi tải từ JSON hoặc trước khi lưu DB (không phụ thuộc baseEl)
   */
  function sanitizeRunsArray(runs) {
    if (!Array.isArray(runs) || runs.length === 0) return null;
    const cleaned = [];
    for (let i = 0; i < runs.length; i++) {
      const r = runs[i];
      if (!r || typeof r !== 'object') continue;
      const text = typeof r.t === 'string' ? decodeEntities(r.t) : '';
      if (text.length === 0) continue;
      const item = { t: text };
      RUN_STYLE_KEYS.forEach(k => {
        const v = normalizeStyleValue(k, r[k]);
        if (v !== undefined) item[k] = v;
      });
      if (cleaned.length > 0 && sameRunStyle(cleaned[cleaned.length - 1], item)) {
        cleaned[cleaned.length - 1].t += item.t;
      } else {
        cleaned.push(item);
      }
    }
    return cleaned.length > 0 ? cleaned : null;
  }

  /**
   * Chuẩn hóa runs theo thuộc tính gốc của baseEl:
   * - Xóa các override trùng với thuộc tính gốc của baseEl
   * - Gộp các run liền kề cùng style
   * - Trả null nếu toàn bộ không còn định dạng cục bộ nào
   */
  function normalizeRuns(runs, baseEl) {
    if (!Array.isArray(runs) || runs.length === 0) return null;
    const merged = [];
    let hasOverride = false;

    for (let i = 0; i < runs.length; i++) {
      const raw = runs[i];
      if (!raw || typeof raw !== 'object') continue;
      const t = typeof raw.t === 'string' ? raw.t : '';
      if (t.length === 0) continue;

      const clean = { t };
      for (let j = 0; j < RUN_STYLE_KEYS.length; j++) {
        const k = RUN_STYLE_KEYS[j];
        const v = normalizeStyleValue(k, raw[k]);
        if (v === undefined) continue;
        const baseVal = baseEl ? getBaseValue(baseEl, k) : undefined;
        // Chỉ lưu khi khác giá trị gốc của phần tử (so sánh màu không phân biệt hoa/thường)
        const isSameAsBase = k === 'c' && typeof v === 'string' && typeof baseVal === 'string'
          ? v.toLowerCase() === baseVal.toLowerCase()
          : v === baseVal;
        if (!isSameAsBase) {
          clean[k] = v;
          hasOverride = true;
        }
      }

      if (merged.length > 0 && sameRunStyle(merged[merged.length - 1], clean)) {
        merged[merged.length - 1].t += clean.t;
      } else {
        merged.push(clean);
      }
    }

    return hasOverride && merged.length > 0 ? merged : null;
  }

  /**
   * Kiểm tra el.runs có hợp lệ và khớp với el.text hiện tại hay không.
   * Nếu AI/Dịch CV hoặc thao tác cũ sửa el.text trực tiếp làm lệch tổng text -> trả false để fallback sạch.
   */
  function hasValidRuns(el) {
    if (!el || !Array.isArray(el.runs) || el.runs.length === 0) return false;
    const joined = el.runs.map(r => (r && typeof r.t === 'string' ? decodeEntities(r.t) : '')).join('');
    const plain = decodeEntities(typeof el.text === 'string' ? el.text : (typeof el.content === 'string' ? el.content : ''));
    return joined === plain;
  }

  /**
   * Lấy danh sách runs đầy đủ để thao tác (nếu chưa có runs hợp lệ thì bọc el.text thành 1 run mặc định)
   */
  function getEffectiveRuns(el) {
    if (hasValidRuns(el)) {
      return el.runs.map(r => {
        const copy = { t: decodeEntities(r.t || '') };
        RUN_STYLE_KEYS.forEach(k => {
          const v = normalizeStyleValue(k, r[k]);
          if (v !== undefined) copy[k] = v;
        });
        return copy;
      });
    }
    const plain = decodeEntities(typeof el?.text === 'string' ? el.text : '');
    return plain.length > 0 ? [{ t: plain }] : [];
  }

  /**
   * Chuyển mã màu rgb(...) trình duyệt sang #rrggbb
   */
  function cssColorToHex(colorStr) {
    if (!colorStr || typeof colorStr !== 'string') return undefined;
    const s = colorStr.trim();
    if (/^#[0-9a-fA-F]{6}$/.test(s)) return s.toLowerCase();
    if (/^#[0-9a-fA-F]{3}$/.test(s)) {
      return ('#' + s[1] + s[1] + s[2] + s[2] + s[3] + s[3]).toLowerCase();
    }
    const m = s.match(/^rgba?\(\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)/i);
    if (!m) return undefined;
    const hex = (n) => Math.max(0, Math.min(255, parseInt(n, 10))).toString(16).padStart(2, '0');
    return `#${hex(m[1])}${hex(m[2])}${hex(m[3])}`;
  }

  /**
   * Dựng nội dung văn bản (thuần hoặc có nhiều run định dạng riêng) vào DOM node an toàn XSS 100%
   */
  function renderElementContent(node, el, options) {
    if (!node) return;
    const doc = node.ownerDocument || (typeof document !== 'undefined' ? document : null);
    if (!doc) return;

    const plain = decodeEntities(typeof el?.text === 'string' ? el.text : (typeof el?.content === 'string' ? el.content : ''));
    if (!hasValidRuns(el)) {
      node.textContent = plain;
      return;
    }

    const fontFallback = options && options.fontFallback ? options.fontFallback : '';
    node.textContent = '';
    const frag = doc.createDocumentFragment();

    el.runs.forEach(run => {
      if (!run || typeof run.t !== 'string' || run.t.length === 0) return;
      const textVal = decodeEntities(run.t);
      const hasStyle = runHasAnyStyle(run);
      if (!hasStyle) {
        frag.appendChild(doc.createTextNode(textVal));
        return;
      }
      const span = doc.createElement('span');
      span.setAttribute('data-rt-run', '1');
      if (run.fw !== undefined) span.style.fontWeight = run.fw;
      if (run.fs !== undefined) span.style.fontStyle = run.fs;
      if (run.td !== undefined) span.style.textDecoration = run.td;
      if (run.fz !== undefined) span.style.fontSize = `${run.fz}px`;
      if (run.ff !== undefined) {
        span.style.fontFamily = fontFallback ? `${run.ff}, ${fontFallback}` : run.ff;
      }
      if (run.c !== undefined) span.style.color = run.c;
      span.textContent = textVal;
      frag.appendChild(span);
    });

    node.appendChild(frag);
  }

  /**
   * Đọc style override từ một DOM element con bên trong contenteditable
   */
  function deriveChildStyle(domEl, inheritedStyle) {
    const next = Object.assign({}, inheritedStyle);
    const tag = (domEl.tagName || '').toUpperCase();
    if (tag === 'B' || tag === 'STRONG') next.fw = 'bold';
    if (tag === 'I' || tag === 'EM') next.fs = 'italic';
    if (tag === 'U') next.td = 'underline';

    const st = domEl.style;
    if (st) {
      if (st.fontWeight) next.fw = normalizeStyleValue('fw', st.fontWeight);
      if (st.fontStyle) next.fs = normalizeStyleValue('fs', st.fontStyle);
      if (st.textDecoration || st.textDecorationLine) {
        next.td = normalizeStyleValue('td', st.textDecoration || st.textDecorationLine);
      }
      if (st.fontSize && st.fontSize.endsWith('px')) {
        const parsed = parseFloat(st.fontSize);
        if (isFinite(parsed) && parsed > 0) next.fz = normalizeStyleValue('fz', parsed);
      }
      if (st.fontFamily) {
        next.ff = normalizeStyleValue('ff', st.fontFamily);
      }
      if (st.color) {
        const hex = cssColorToHex(st.color) || st.color;
        next.c = normalizeStyleValue('c', hex);
      }
    }
    return next;
  }

  /**
   * Trích xuất lại { text, runs } từ DOM đang chỉnh sửa contenteditable, bảo toàn toàn bộ định dạng cục bộ & xuống dòng
   */
  function extractRunsFromNode(rootNode, baseEl) {
    const rawRuns = [];
    const BLOCK_TAGS = { DIV: true, P: true, LI: true };

    function pushText(str, style) {
      if (!str) return;
      const cleaned = str.replace(/\r/g, '');
      if (!cleaned) return;
      const run = Object.assign({ t: cleaned }, style);
      rawRuns.push(run);
    }

    function walk(node, inheritedStyle) {
      if (!node) return;
      if (node.nodeType === 3) {
        // Text node
        pushText(node.nodeValue || '', inheritedStyle);
        return;
      }
      if (node.nodeType !== 1) return;

      const tag = (node.tagName || '').toUpperCase();
      if (tag === 'BR') {
        pushText('\n', inheritedStyle);
        return;
      }

      const nextStyle = node === rootNode ? inheritedStyle : deriveChildStyle(node, inheritedStyle);
      const isBlock = node !== rootNode && BLOCK_TAGS[tag];

      // Nếu là thẻ block (div/p) do Enter tạo ra và trước đó đã có nội dung chưa kết thúc bằng \n -> thêm \n
      if (isBlock && rawRuns.length > 0) {
        const lastText = rawRuns[rawRuns.length - 1].t;
        if (!lastText.endsWith('\n')) {
          pushText('\n', inheritedStyle);
        }
      }

      const children = node.childNodes;
      for (let i = 0; i < children.length; i++) {
        walk(children[i], nextStyle);
      }
    }

    walk(rootNode, {});

    // Gỡ đúng 1 ký tự \n treo cuối cùng do contenteditable tự chèn thẻ <br> rỗng
    if (rawRuns.length > 0) {
      const last = rawRuns[rawRuns.length - 1];
      if (last.t === '\n' && rawRuns.length > 1) {
        const lastChild = rootNode.lastChild;
        if (lastChild && lastChild.nodeType === 1 && lastChild.tagName === 'BR') {
          rawRuns.pop();
        }
      }
    }

    const fullText = rawRuns.map(r => r.t).join('');
    const normalized = normalizeRuns(rawRuns, baseEl);
    return {
      text: fullText,
      runs: normalized
    };
  }

  /**
   * Tính tổng độ dài ký tự phẳng của 1 node DOM (text node + <br> + block boundary)
   */
  function computeFlatLengthUpTo(rootNode, targetNode, targetOffset) {
    let count = 0;
    let found = false;
    const BLOCK_TAGS = { DIV: true, P: true, LI: true };

    function walk(node) {
      if (found || !node) return;

      if (node === targetNode) {
        if (node.nodeType === 3) {
          count += Math.min(targetOffset, (node.nodeValue || '').length);
          found = true;
          return;
        }
        // Element node: cộng độ dài của targetOffset phần tử con đầu tiên
        const children = node.childNodes;
        const limit = Math.min(targetOffset, children.length);
        for (let i = 0; i < limit; i++) {
          walk(children[i]);
          if (found) return;
        }
        found = true;
        return;
      }

      if (node.nodeType === 3) {
        count += (node.nodeValue || '').length;
        return;
      }
      if (node.nodeType !== 1) return;

      const tag = (node.tagName || '').toUpperCase();
      if (tag === 'BR') {
        count += 1;
        return;
      }

      const isBlock = node !== rootNode && BLOCK_TAGS[tag];
      if (isBlock && count > 0) {
        count += 1;
      }

      const children = node.childNodes;
      for (let i = 0; i < children.length; i++) {
        walk(children[i]);
        if (found) return;
      }
    }

    walk(rootNode);
    return count;
  }

  /**
   * Đọc khoảng bôi đen { start, end } theo chỉ số ký tự phẳng bên trong rootNode
   */
  function getSelectionOffsets(rootNode) {
    if (!rootNode || typeof window === 'undefined' || !window.getSelection) return null;
    const sel = window.getSelection();
    if (!sel || sel.rangeCount === 0) return null;
    const range = sel.getRangeAt(0);
    if (!rootNode.contains(range.startContainer) || !rootNode.contains(range.endContainer)) {
      return null;
    }
    const start = computeFlatLengthUpTo(rootNode, range.startContainer, range.startOffset);
    const end = computeFlatLengthUpTo(rootNode, range.endContainer, range.endOffset);
    return {
      start: Math.min(start, end),
      end: Math.max(start, end)
    };
  }

  /**
   * Khôi phục vùng bôi đen { start, end } trên các text node của rootNode (sau khi render lại runs)
   */
  function restoreSelectionOffsets(rootNode, start, end) {
    if (!rootNode || typeof document === 'undefined' || !window.getSelection) return false;
    const doc = rootNode.ownerDocument || document;
    const textNodes = [];

    function collect(node) {
      if (!node) return;
      if (node.nodeType === 3) {
        textNodes.push(node);
        return;
      }
      if (node.nodeType === 1) {
        for (let i = 0; i < node.childNodes.length; i++) {
          collect(node.childNodes[i]);
        }
      }
    }
    collect(rootNode);

    const totalLen = textNodes.reduce((acc, tn) => acc + (tn.nodeValue || '').length, 0);
    const s = Math.max(0, Math.min(start, totalLen));
    const e = Math.max(s, Math.min(end, totalLen));

    function locate(offset) {
      let acc = 0;
      for (let i = 0; i < textNodes.length; i++) {
        const len = (textNodes[i].nodeValue || '').length;
        if (offset <= acc + len) {
          return { node: textNodes[i], offset: offset - acc };
        }
        acc += len;
      }
      if (textNodes.length > 0) {
        const last = textNodes[textNodes.length - 1];
        return { node: last, offset: (last.nodeValue || '').length };
      }
      return { node: rootNode, offset: 0 };
    }

    const startPos = locate(s);
    const endPos = locate(e);
    const range = doc.createRange();
    range.setStart(startPos.node, startPos.offset);
    range.setEnd(endPos.node, endPos.offset);

    const sel = window.getSelection();
    sel.removeAllRanges();
    sel.addRange(range);
    return true;
  }

  /**
   * Tách mảng runs tại các ranh giới [start, end) và trả về mảng phân đoạn kèm cờ inRange
   */
  function splitRunsByRange(runs, start, end) {
    const pieces = [];
    let cursor = 0;

    for (let i = 0; i < runs.length; i++) {
      const r = runs[i];
      const text = r.t || '';
      const rStart = cursor;
      const rEnd = cursor + text.length;
      cursor = rEnd;

      if (rEnd <= start || rStart >= end) {
        pieces.push({ run: Object.assign({}, r), inRange: false });
        continue;
      }

      const localStart = Math.max(0, start - rStart);
      const localEnd = Math.min(text.length, end - rStart);

      if (localStart > 0) {
        pieces.push({ run: Object.assign({}, r, { t: text.slice(0, localStart) }), inRange: false });
      }
      if (localEnd > localStart) {
        pieces.push({ run: Object.assign({}, r, { t: text.slice(localStart, localEnd) }), inRange: true });
      }
      if (localEnd < text.length) {
        pieces.push({ run: Object.assign({}, r, { t: text.slice(localEnd) }), inRange: false });
      }
    }

    return pieces;
  }

  /**
   * Áp dụng một thuộc tính định dạng (fontWeight, fontStyle, textDecoration, fontSize, fontFamily, color)
   * chỉ cho đoạn văn bản trong khoảng [start, end)
   */
  function applyStyleToRange(el, start, end, prop, value) {
    if (!el || el.type !== 'text') return false;
    const runKey = PROP_TO_RUN_KEY[prop] || (RUN_STYLE_KEYS.includes(prop) ? prop : null);
    if (!runKey) return false;

    const runs = getEffectiveRuns(el);
    const totalLen = runs.reduce((acc, r) => acc + r.t.length, 0);
    const s = Math.max(0, Math.min(start, totalLen));
    const e = Math.max(s, Math.min(end, totalLen));
    if (s >= e) return false;

    const normalizedVal = normalizeStyleValue(runKey, value);
    if (normalizedVal === undefined) return false;

    const pieces = splitRunsByRange(runs, s, e);
    const nextRuns = pieces.map(p => {
      if (p.inRange) {
        p.run[runKey] = normalizedVal;
      }
      return p.run;
    });

    const cleaned = normalizeRuns(nextRuns, el);
    if (cleaned) {
      el.runs = cleaned;
    } else {
      delete el.runs;
    }
    return true;
  }

  /**
   * Đọc trạng thái định dạng hiện hành tại vùng bôi đen [start, end) hoặc tại vị trí con trỏ
   */
  function getRangeFormatState(el, start, end) {
    const base = {
      fontFamily: getBaseValue(el, 'ff'),
      fontSize: getBaseValue(el, 'fz'),
      isBold: getBaseValue(el, 'fw') === 'bold',
      isItalic: getBaseValue(el, 'fs') === 'italic',
      isUnderline: getBaseValue(el, 'td') === 'underline',
      color: getBaseValue(el, 'c')
    };

    if (!el || !hasValidRuns(el)) return base;

    const runs = getEffectiveRuns(el);
    const totalLen = runs.reduce((acc, r) => acc + r.t.length, 0);
    if (totalLen === 0) return base;

    // Nếu chỉ đặt con trỏ (start === end): đọc ký tự ngay trước con trỏ (hoặc đầu tiên nếu ở vị trí 0)
    const probeStart = start === end ? Math.max(0, Math.min(start > 0 ? start - 1 : 0, totalLen - 1)) : Math.max(0, Math.min(start, totalLen));
    const probeEnd = start === end ? Math.min(totalLen, probeStart + 1) : Math.max(probeStart, Math.min(end, totalLen));

    const pieces = splitRunsByRange(runs, probeStart, probeEnd).filter(p => p.inRange && p.run.t.length > 0);
    if (pieces.length === 0) return base;

    const first = pieces[0].run;
    const eff = (run, key) => (run[key] !== undefined ? run[key] : getBaseValue(el, key));

    return {
      fontFamily: eff(first, 'ff'),
      fontSize: eff(first, 'fz'),
      isBold: pieces.every(p => eff(p.run, 'fw') === 'bold'),
      isItalic: pieces.every(p => eff(p.run, 'fs') === 'italic'),
      isUnderline: pieces.every(p => eff(p.run, 'td') === 'underline'),
      color: eff(first, 'c')
    };
  }

  /**
   * Bật/tắt nhanh B / I / U cho đoạn văn bản trong khoảng [start, end)
   */
  function toggleStyleInRange(el, start, end, prop) {
    const state = getRangeFormatState(el, start, end);
    if (prop === 'fontWeight') {
      return applyStyleToRange(el, start, end, 'fontWeight', state.isBold ? 'normal' : 'bold');
    }
    if (prop === 'fontStyle') {
      return applyStyleToRange(el, start, end, 'fontStyle', state.isItalic ? 'normal' : 'italic');
    }
    if (prop === 'textDecoration') {
      return applyStyleToRange(el, start, end, 'textDecoration', state.isUnderline ? 'none' : 'underline');
    }
    return false;
  }

  /**
   * Chuyển đổi HOA / Viết Hoa Đầu Từ / Câu thường (Aa) CHỈ cho khoảng [start, end) đang bôi đen,
   * giữ nguyên toàn bộ kiểu chữ / in đậm / nghiêng / cỡ chữ của từng đoạn con
   */
  function transformCaseInRange(el, start, end) {
    if (!el || el.type !== 'text') return false;
    const runs = getEffectiveRuns(el);
    const totalLen = runs.reduce((acc, r) => acc + r.t.length, 0);
    const s = Math.max(0, Math.min(start, totalLen));
    const e = Math.max(s, Math.min(end, totalLen));
    if (s >= e) return false;

    const pieces = splitRunsByRange(runs, s, e);
    const selectedText = pieces.filter(p => p.inRange).map(p => p.run.t).join('');
    if (!selectedText.trim()) return false;

    const toTitleCase = (str) => str.replace(/(^|[\s\n•\-])(\S)/g, (m, p1, p2) => p1 + p2.toUpperCase());
    const toSentenceCase = (str) => {
      const lower = str.toLowerCase();
      return lower.replace(/(^\s*|[.!?]\s+|\n\s*•?\s*)(\S)/g, (m, p1, p2) => p1 + p2.toUpperCase());
    };

    const isAllUpper = selectedText === selectedText.toUpperCase() && selectedText !== selectedText.toLowerCase();
    let transformed;
    if (!isAllUpper && selectedText !== toTitleCase(selectedText.toLowerCase())) {
      transformed = selectedText.toUpperCase();
    } else if (isAllUpper) {
      transformed = toTitleCase(selectedText.toLowerCase());
    } else {
      transformed = toSentenceCase(selectedText);
    }

    // Phân bổ lại chuỗi đã chuyển hoa/thường theo đúng độ dài từng piece trong khoảng chọn (bảo toàn 100% style từng run)
    let offset = 0;
    const nextRuns = pieces.map(p => {
      if (p.inRange) {
        const len = p.run.t.length;
        p.run.t = transformed.slice(offset, offset + len);
        offset += len;
      }
      return p.run;
    });

    el.text = nextRuns.map(r => r.t).join('');
    el.isPlaceholder = false;
    const cleaned = normalizeRuns(nextRuns, el);
    if (cleaned) {
      el.runs = cleaned;
    } else {
      delete el.runs;
    }
    return true;
  }

  /**
   * Khi người dùng chỉnh 1 thuộc tính cho CẢ KHUNG CHỮ (không bôi đen bên trong):
   * xóa override của đúng thuộc tính đó trong el.runs để cả khung đồng bộ, vẫn giữ các định dạng cục bộ khác
   */
  function clearStyleOverrideInRuns(el, prop) {
    if (!el || !Array.isArray(el.runs) || el.runs.length === 0) return;
    const runKey = PROP_TO_RUN_KEY[prop] || (RUN_STYLE_KEYS.includes(prop) ? prop : null);
    if (!runKey) return;

    const updated = el.runs.map(r => {
      const copy = Object.assign({}, r);
      delete copy[runKey];
      return copy;
    });
    const cleaned = normalizeRuns(updated, el);
    if (cleaned) {
      el.runs = cleaned;
    } else {
      delete el.runs;
    }
  }

  return {
    decodeEntities,
    isBoldWeight,
    sanitizeRunsArray,
    normalizeRuns,
    hasValidRuns,
    getEffectiveRuns,
    renderElementContent,
    extractRunsFromNode,
    getSelectionOffsets,
    restoreSelectionOffsets,
    applyStyleToRange,
    toggleStyleInRange,
    transformCaseInRange,
    getRangeFormatState,
    clearStyleOverrideInRuns
  };
});
