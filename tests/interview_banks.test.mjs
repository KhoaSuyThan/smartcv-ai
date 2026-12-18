import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import vm from 'node:vm';

const BANK_DIR = path.resolve('Data/InterviewBanks');

function readJson(fileName) {
  const fullPath = path.join(BANK_DIR, fileName);
  assert.ok(fs.existsSync(fullPath), `Thiếu file ngân hàng đề: ${fullPath}`);
  return JSON.parse(fs.readFileSync(fullPath, 'utf8'));
}

test('1. Đủ 6 file ngân hàng đề với tổng 543 bài và ID không trùng lặp', () => {
  const jsBank = readJson('code_js_bank.json');
  const pyBank = readJson('code_python_bank.json');
  const sqlBank = readJson('code_sql_bank.json');
  const bugBank = readJson('bughunt_bank.json');
  const caseBank = readJson('casestudy_bank.json');
  const mcqBank = readJson('mcq_it_bank.json');

  assert.equal(jsBank.length, 35, 'code_js_bank.json phải có đúng 35 bài');
  assert.equal(pyBank.length, 30, 'code_python_bank.json phải có đúng 30 bài');
  assert.equal(sqlBank.length, 30, 'code_sql_bank.json phải có đúng 30 bài');
  assert.equal(bugBank.length, 85, 'bughunt_bank.json phải có đúng 85 bài');
  assert.equal(caseBank.length, 63, 'casestudy_bank.json phải có đúng 63 kịch bản');
  assert.equal(mcqBank.length, 300, 'mcq_it_bank.json phải có đúng 300 câu Trắc nghiệm IT');

  const allIds = [...jsBank, ...pyBank, ...sqlBank, ...bugBank, ...caseBank, ...mcqBank].map((x) => x.id);
  const uniqueIds = new Set(allIds);
  assert.equal(uniqueIds.size, 543, 'Tất cả 543 ID trên 6 file phải duy nhất');
});

test('2. Toàn bộ 35 bài Code JS có solutionCode chạy PASS 100% testCases (public + hidden)', () => {
  const jsBank = readJson('code_js_bank.json');

  for (const item of jsBank) {
    assert.ok(item.title && item.prompt && item.functionName && item.starterCode && item.solutionCode, `Thiếu trường bắt buộc ở ${item.id}`);
    assert.ok(Array.isArray(item.testCases) && item.testCases.length >= 2, `${item.id} cần ít nhất 2 testCases`);

    const sandbox = { console: { log() {} } };
    const ctx = vm.createContext(sandbox);
    const wrapped = `${item.solutionCode}\n;globalThis.__fn = ${item.functionName};`;
    vm.runInContext(wrapped, ctx, { timeout: 500 });
    assert.equal(typeof sandbox.__fn, 'function', `${item.id}: Không tìm thấy hàm ${item.functionName}`);

    for (let idx = 0; idx < item.testCases.length; idx++) {
      const tc = item.testCases[idx];
      const argsClone = JSON.parse(JSON.stringify(tc.input));
      const actual = sandbox.__fn(...argsClone);
      const normalizedActual = actual === undefined ? undefined : JSON.parse(JSON.stringify(actual));
      assert.deepEqual(
        normalizedActual,
        tc.expected,
        `${item.id} test #${idx + 1} thất bại: expected ${JSON.stringify(tc.expected)}, actual ${JSON.stringify(normalizedActual)}`
      );
    }
  }
});

test('3. Toàn bộ 30 bài Code Python có đủ cấu trúc, starterCode sạch và testCases (public + hidden)', () => {
  const pyBank = readJson('code_python_bank.json');

  for (const item of pyBank) {
    assert.ok(item.title && item.prompt && item.functionName && item.starterCode && item.solutionCode && item.explanation, `Thiếu trường ở ${item.id}`);
    assert.ok(item.starterCode.includes(`def ${item.functionName}(`), `${item.id}: starterCode thiếu def ${item.functionName}`);
    assert.ok(item.solutionCode.includes(`def ${item.functionName}(`), `${item.id}: solutionCode thiếu def ${item.functionName}`);
    assert.notEqual(item.starterCode.trim(), item.solutionCode.trim(), `${item.id}: starterCode không được trùng solutionCode`);
    assert.ok(Array.isArray(item.testCases) && item.testCases.length >= 3, `${item.id} cần ít nhất 3 testCases`);
    assert.ok(item.testCases.some((t) => t.hidden === true), `${item.id} cần ít nhất 1 hidden test`);
  }
});

test('4. Toàn bộ 30 bài Code SQL có schema hợp lệ, starterSql sạch và expectedColumns/expectedRows', () => {
  const sqlBank = readJson('code_sql_bank.json');

  for (const item of sqlBank) {
    assert.ok(item.title && item.prompt && item.setupSql && item.starterSql && item.solutionSql, `Thiếu trường ở ${item.id}`);
    assert.ok(Array.isArray(item.expectedColumns) && item.expectedColumns.length > 0, `${item.id} thiếu expectedColumns`);
    assert.ok(Array.isArray(item.expectedRows) && item.expectedRows.length > 0, `${item.id} thiếu expectedRows`);
    assert.notEqual(item.starterSql.trim(), item.solutionSql.trim(), `${item.id}: starterSql không được trùng solutionSql`);
  }
});

test('5. Toàn bộ 85 bài Săn lỗi đa ngôn ngữ hợp lệ (bao gồm C#, JS, Python, SQL, OWASP, Java, C++, TS/React, Ops)', () => {
  const bugBank = readJson('bughunt_bank.json');
  const languages = new Set();

  for (const item of bugBank) {
    assert.ok(item.title && item.language && item.prompt && item.fixedCode && item.explanation, `Thiếu trường ở ${item.id}`);
    assert.ok(Array.isArray(item.codeLines) && item.codeLines.length >= 2, `${item.id} thiếu codeLines`);
    assert.ok(item.bugLine >= 1 && item.bugLine <= item.codeLines.length, `${item.id}: bugLine=${item.bugLine} vượt ngoài [1..${item.codeLines.length}]`);
    assert.ok(Array.isArray(item.options) && item.options.length === 4, `${item.id} phải có đúng 4 đáp án`);
    assert.ok(item.correctOptionIndex >= 0 && item.correctOptionIndex <= 3, `${item.id}: correctOptionIndex không hợp lệ`);
    languages.add(item.language.toLowerCase());
  }

  for (const requiredLang of ['csharp', 'javascript', 'python', 'sql', 'java', 'cpp', 'typescript', 'dockerfile']) {
    assert.ok(languages.has(requiredLang), `Thiếu nhóm ngôn ngữ Săn lỗi: ${requiredLang}`);
  }
});

test('6. Toàn bộ 63 kịch bản Case Study hợp lệ (3 bước, 4 phương án/bước, điểm 4 trụ cột 0..100, không có backtick rỗng)', () => {
  const caseBank = readJson('casestudy_bank.json');
  // Regex bắt chính xác cặp backtick rỗng `` nhưng không bắt nhầm khối ```...```
  const emptyBacktickRe = /(?<!`)``(?!`)/;

  for (const item of caseBank) {
    assert.ok(item.title && item.domain && item.context && item.bestSummary, `Thiếu trường ở ${item.id}`);
    assert.ok(Array.isArray(item.constraints) && item.constraints.length >= 2, `${item.id} thiếu constraints`);
    assert.ok(Array.isArray(item.steps) && item.steps.length === 3, `${item.id} phải có đúng 3 bước xử lý`);
    assert.ok(!emptyBacktickRe.test(item.context) && !emptyBacktickRe.test(item.bestSummary), `${item.id} chứa backtick rỗng ở context/bestSummary`);

    for (let sIdx = 0; sIdx < item.steps.length; sIdx++) {
      const step = item.steps[sIdx];
      assert.ok(step.question && Array.isArray(step.options) && step.options.length === 4, `${item.id} bước ${sIdx + 1} phải có 4 lựa chọn`);
      assert.ok(!emptyBacktickRe.test(step.question), `${item.id} bước ${sIdx + 1} câu hỏi chứa backtick rỗng`);
      for (const opt of step.options) {
        assert.ok(opt.text && opt.consequence && opt.scores, `${item.id} bước ${sIdx + 1} thiếu dữ liệu lựa chọn`);
        assert.ok(!emptyBacktickRe.test(opt.text) && !emptyBacktickRe.test(opt.consequence), `${item.id} bước ${sIdx + 1} phương án chứa backtick rỗng`);
        for (const k of ['analysis', 'feasibility', 'risk', 'impact']) {
          const v = opt.scores[k];
          assert.ok(typeof v === 'number' && v >= 0 && v <= 100, `${item.id} bước ${sIdx + 1} điểm ${k}=${v} không hợp lệ`);
        }
      }
    }
  }
});

test('7. Toàn bộ 300 câu Trắc nghiệm IT (mcq_it_bank.json) đủ cấu trúc, 4 đáp án và correctIndex hợp lệ', () => {
  const mcqBank = readJson('mcq_it_bank.json');
  assert.equal(mcqBank.length, 300, 'mcq_it_bank.json phải có đúng 300 câu');

  for (const item of mcqBank) {
    assert.ok(item.id && item.topic && item.question && item.explanation, `Thiếu trường bắt buộc ở ${item.id}`);
    assert.ok(Array.isArray(item.options) && item.options.length === 4, `${item.id} phải có đúng 4 đáp án`);
    assert.ok(item.options.every((o) => typeof o === 'string' && o.trim().length > 0), `${item.id} có đáp án rỗng`);
    assert.ok(Number.isInteger(item.correctIndex) && item.correctIndex >= 0 && item.correctIndex <= 3, `${item.id}: correctIndex=${item.correctIndex} không hợp lệ`);
    assert.ok(Array.isArray(item.tags) && item.tags.length >= 1, `${item.id} thiếu tags`);
  }
});
