/**
 * SmartCV Zero-AI Client Code Runner (100% Browser Sandbox - 0% Server CPU)
 * - JavaScript: Chạy trong Web Worker cô lập với timeout cứng 1500ms chống vòng lặp vô hạn.
 * - SQL: Nạp lười (lazy-load) sql.js (SQLite WebAssembly) và đối chiếu cột/dòng dữ liệu.
 */
(function (global) {
    'use strict';

    const SQL_JS_CDN = 'https://cdn.jsdelivr.net/npm/sql.js@1.10.3/dist';
    const PYODIDE_CDN = 'https://cdn.jsdelivr.net/pyodide/v0.26.4/full';
    let sqlEnginePromise = null;
    let pyodideEnginePromise = null;

    // So sánh sâu hỗ trợ mảng, object, null, số thực sai số nhỏ
    function deepEqual(a, b) {
        if (a === b) return true;
        if (typeof a === 'number' && typeof b === 'number') {
            if (Number.isNaN(a) && Number.isNaN(b)) return true;
            return Math.abs(a - b) < 1e-6;
        }
        if (a === null || b === null || typeof a !== 'object' || typeof b !== 'object') {
            return false;
        }
        if (Array.isArray(a) !== Array.isArray(b)) return false;
        if (Array.isArray(a)) {
            if (a.length !== b.length) return false;
            for (let i = 0; i < a.length; i++) {
                if (!deepEqual(a[i], b[i])) return false;
            }
            return true;
        }
        const keysA = Object.keys(a);
        const keysB = Object.keys(b);
        if (keysA.length !== keysB.length) return false;
        for (const k of keysA) {
            if (!Object.prototype.hasOwnProperty.call(b, k)) return false;
            if (!deepEqual(a[k], b[k])) return false;
        }
        return true;
    }

    // Tạo mã nguồn Blob cho Web Worker chạy JS an toàn (che các API mạng)
    function createJsWorkerBlobUrl() {
        const workerSource = `
            function deepEqual(a, b) {
                if (a === b) return true;
                if (typeof a === 'number' && typeof b === 'number') {
                    if (Number.isNaN(a) && Number.isNaN(b)) return true;
                    return Math.abs(a - b) < 1e-6;
                }
                if (a === null || b === null || typeof a !== 'object' || typeof b !== 'object') return false;
                if (Array.isArray(a) !== Array.isArray(b)) return false;
                if (Array.isArray(a)) {
                    if (a.length !== b.length) return false;
                    for (let i = 0; i < a.length; i++) {
                        if (!deepEqual(a[i], b[i])) return false;
                    }
                    return true;
                }
                const ka = Object.keys(a), kb = Object.keys(b);
                if (ka.length !== kb.length) return false;
                for (let i = 0; i < ka.length; i++) {
                    const k = ka[i];
                    if (!Object.prototype.hasOwnProperty.call(b, k)) return false;
                    if (!deepEqual(a[k], b[k])) return false;
                }
                return true;
            }

            self.onmessage = function (ev) {
                const { code, functionName, testCases } = ev.data;
                const results = [];
                let passed = 0;

                try {
                    const logs = [];
                    const safeConsole = {
                        log: function () {
                            if (logs.length < 30) {
                                logs.push(Array.from(arguments).map(x => typeof x === 'object' ? JSON.stringify(x) : String(x)).join(' '));
                            }
                        }
                    };

                    // Che mạng & API nhạy cảm trong phạm vi hàm người dùng
                    const factory = new Function(
                        'console', 'fetch', 'XMLHttpRequest', 'WebSocket', 'importScripts', 'EventSource',
                        '"use strict";\\n' + code + '\\n;return typeof ' + functionName + ' === "function" ? ' + functionName + ' : null;'
                    );
                    const userFn = factory(safeConsole, undefined, undefined, undefined, undefined, undefined);

                    if (typeof userFn !== 'function') {
                        self.postMessage({
                            passed: 0,
                            total: testCases.length,
                            error: 'Không tìm thấy hàm "' + functionName + '". Hãy giữ nguyên tên hàm theo đề bài.',
                            results: []
                        });
                        return;
                    }

                    for (let i = 0; i < testCases.length; i++) {
                        const tc = testCases[i];
                        logs.length = 0;
                        try {
                            const clonedArgs = JSON.parse(JSON.stringify(tc.input || []));
                            const rawActual = userFn.apply(null, clonedArgs);
                            const normalizedActual = rawActual === undefined ? undefined : JSON.parse(JSON.stringify(rawActual));
                            const ok = deepEqual(normalizedActual, tc.expected);
                            if (ok) passed++;
                            results.push({
                                index: i + 1,
                                hidden: !!tc.hidden,
                                passed: ok,
                                input: tc.hidden ? null : tc.input,
                                expected: tc.hidden ? null : tc.expected,
                                actual: tc.hidden ? null : normalizedActual,
                                logs: logs.slice(0, 5),
                                error: null
                            });
                        } catch (caseErr) {
                            results.push({
                                index: i + 1,
                                hidden: !!tc.hidden,
                                passed: false,
                                input: tc.hidden ? null : tc.input,
                                expected: tc.hidden ? null : tc.expected,
                                actual: null,
                                logs: logs.slice(0, 5),
                                error: String(caseErr && caseErr.message ? caseErr.message : caseErr)
                            });
                        }
                    }

                    self.postMessage({
                        passed: passed,
                        total: testCases.length,
                        error: null,
                        results: results
                    });
                } catch (syntaxErr) {
                    self.postMessage({
                        passed: 0,
                        total: testCases.length,
                        error: 'Lỗi biên dịch/cú pháp: ' + String(syntaxErr && syntaxErr.message ? syntaxErr.message : syntaxErr),
                        results: []
                    });
                }
            };
        `;
        const blob = new Blob([workerSource], { type: 'application/javascript' });
        return URL.createObjectURL(blob);
    }

    /**
     * Chạy toàn bộ test cases của 1 bài JavaScript trong Web Worker với timeout cứng.
     */
    function runJavaScriptTests(code, functionName, testCases, timeoutMs) {
        const limit = typeof timeoutMs === 'number' && timeoutMs > 0 ? timeoutMs : 1500;
        const cases = Array.isArray(testCases) ? testCases : [];

        return new Promise((resolve) => {
            if (!code || !code.trim()) {
                resolve({ passed: 0, total: cases.length, error: 'Chưa nhập mã JavaScript.', results: [] });
                return;
            }

            let blobUrl = null;
            let worker = null;
            let settled = false;

            const cleanup = () => {
                if (worker) {
                    try { worker.terminate(); } catch { }
                    worker = null;
                }
                if (blobUrl) {
                    try { URL.revokeObjectURL(blobUrl); } catch { }
                    blobUrl = null;
                }
            };

            const timer = setTimeout(() => {
                if (settled) return;
                settled = true;
                cleanup();
                resolve({
                    passed: 0,
                    total: cases.length,
                    error: `Quá thời gian thực thi (${limit}ms). Kiểm tra vòng lặp vô hạn hoặc thuật toán quá chậm.`,
                    results: []
                });
            }, limit);

            try {
                blobUrl = createJsWorkerBlobUrl();
                worker = new Worker(blobUrl);

                worker.onmessage = (ev) => {
                    if (settled) return;
                    settled = true;
                    clearTimeout(timer);
                    cleanup();
                    resolve(ev.data);
                };

                worker.onerror = (err) => {
                    if (settled) return;
                    settled = true;
                    clearTimeout(timer);
                    cleanup();
                    resolve({
                        passed: 0,
                        total: cases.length,
                        error: 'Lỗi thực thi Worker: ' + (err.message || 'Không xác định'),
                        results: []
                    });
                };

                worker.postMessage({ code, functionName, testCases: cases });
            } catch (ex) {
                if (!settled) {
                    settled = true;
                    clearTimeout(timer);
                    cleanup();
                    resolve({
                        passed: 0,
                        total: cases.length,
                        error: 'Trình duyệt không khởi tạo được Sandbox Worker: ' + (ex.message || ex),
                        results: []
                    });
                }
            }
        });
    }

    // Nạp lười sql.js (WASM) một lần duy nhất khi có bài SQL cần chạy
    function ensureSqlJsLoaded() {
        if (sqlEnginePromise) return sqlEnginePromise;

        sqlEnginePromise = new Promise((resolve, reject) => {
            const initEngine = () => {
                if (typeof global.initSqlJs !== 'function') {
                    reject(new Error('Không tải được thư viện sql.js WASM.'));
                    return;
                }
                global.initSqlJs({
                    locateFile: (file) => `${SQL_JS_CDN}/${file}`
                }).then(resolve).catch(reject);
            };

            if (typeof global.initSqlJs === 'function') {
                initEngine();
                return;
            }

            const script = document.createElement('script');
            script.src = `${SQL_JS_CDN}/sql-wasm.js`;
            script.async = true;
            script.onload = initEngine;
            script.onerror = () => reject(new Error('Không kết nối được CDN để nạp SQLite WASM.'));
            document.head.appendChild(script);
        }).catch((err) => {
            sqlEnginePromise = null;
            throw err;
        });

        return sqlEnginePromise;
    }

    function normalizeSqlCell(val) {
        if (val === null || val === undefined) return null;
        if (typeof val === 'number') {
            return Number.isInteger(val) ? val : Math.round(val * 100) / 100;
        }
        return val;
    }

    function normalizeSqlRows(rows) {
        return (rows || []).map((r) => (r || []).map(normalizeSqlCell));
    }

    function evaluateSqlAgainstDataset(SQL, userSql, setupSql, expectedColumns, expectedRows, orderSensitive) {
        const db = new SQL.Database();
        try {
            db.run(setupSql || '');
            const execResult = db.exec(userSql);
            if (!execResult || execResult.length === 0) {
                return {
                    isPass: false,
                    error: 'Câu truy vấn không trả về tập kết quả nào (0 dòng hoặc không có lệnh SELECT).',
                    actualColumns: [],
                    actualRows: [],
                    expectedColumns: expectedColumns || [],
                    expectedRows: normalizeSqlRows(expectedRows || [])
                };
            }

            const lastSet = execResult[execResult.length - 1];
            const actualColumns = lastSet.columns || [];
            const actualRows = normalizeSqlRows(lastSet.values || []);
            const expCols = expectedColumns || [];
            const expRows = normalizeSqlRows(expectedRows || []);

            // Đối chiếu số cột và tên cột (không phân biệt hoa/thường)
            const colsMatch = actualColumns.length === expCols.length &&
                actualColumns.every((c, idx) => String(c).toLowerCase() === String(expCols[idx]).toLowerCase());

            let rowsMatch = false;
            if (actualRows.length === expRows.length) {
                if (orderSensitive) {
                    rowsMatch = deepEqual(actualRows, expRows);
                } else {
                    const sortedActual = actualRows.map((r) => JSON.stringify(r)).sort();
                    const sortedExp = expRows.map((r) => JSON.stringify(r)).sort();
                    rowsMatch = deepEqual(sortedActual, sortedExp);
                }
            }

            const isPass = colsMatch && rowsMatch;
            let note = null;
            if (!isPass) {
                if (!colsMatch) {
                    note = `Tên/số cột chưa khớp. Kỳ vọng: [${expCols.join(', ')}], Thực tế: [${actualColumns.join(', ')}].`;
                } else if (actualRows.length !== expRows.length) {
                    note = `Số dòng trả về chưa khớp (Kỳ vọng ${expRows.length} dòng, Thực tế ${actualRows.length} dòng).`;
                } else {
                    note = orderSensitive
                        ? 'Dữ liệu hoặc thứ tự sắp xếp (ORDER BY) chưa khớp hoàn toàn với kết quả kỳ vọng.'
                        : 'Giá trị các dòng dữ liệu chưa khớp với kết quả kỳ vọng.';
                }
            }

            return {
                isPass,
                error: note,
                actualColumns,
                actualRows,
                expectedColumns: expCols,
                expectedRows: expRows
            };
        } catch (sqlErr) {
            return {
                isPass: false,
                error: 'Lỗi SQLite: ' + String(sqlErr && sqlErr.message ? sqlErr.message : sqlErr),
                actualColumns: [],
                actualRows: [],
                expectedColumns: expectedColumns || [],
                expectedRows: normalizeSqlRows(expectedRows || [])
            };
        } finally {
            try { db.close(); } catch { }
        }
    }

    /**
     * Chạy câu truy vấn SQL trên SQLite in-memory (WASM) và đối chiếu bộ dữ liệu công khai (+ bộ dữ liệu ẩn nếu có).
     */
    async function runSqlTest(userSql, setupSql, expectedColumns, expectedRows, orderSensitive, hiddenSetupSql, hiddenExpectedRows) {
        const hasHidden = !!(hiddenSetupSql && String(hiddenSetupSql).trim() && Array.isArray(hiddenExpectedRows));
        const total = hasHidden ? 2 : 1;

        if (!userSql || !userSql.trim()) {
            return {
                passed: 0,
                total,
                error: 'Vui lòng nhập câu truy vấn SQL (SELECT...).',
                actualColumns: [],
                actualRows: [],
                results: []
            };
        }

        const SQL = await ensureSqlJsLoaded();
        const pubRes = evaluateSqlAgainstDataset(SQL, userSql, setupSql, expectedColumns, expectedRows, orderSensitive);
        let passed = pubRes.isPass ? 1 : 0;
        const results = [
            { index: 1, hidden: false, passed: pubRes.isPass, label: 'Dữ liệu công khai' }
        ];

        let combinedError = pubRes.error;
        if (hasHidden) {
            // Không trả dữ liệu thực tế/kỳ vọng của bộ ẩn về giao diện để chống lộ đáp án
            const hidRes = evaluateSqlAgainstDataset(SQL, userSql, hiddenSetupSql, expectedColumns, hiddenExpectedRows, orderSensitive);
            if (hidRes.isPass) {
                passed++;
            } else if (!combinedError) {
                combinedError = 'Đạt dữ liệu công khai nhưng chưa khớp bộ dữ liệu ẩn. Kiểm tra điều kiện lọc/JOIN/GROUP BY hoặc trường hợp biên.';
            }
            results.push({ index: 2, hidden: true, passed: hidRes.isPass, label: 'Bộ dữ liệu ẩn' });
        }

        return {
            passed,
            total,
            error: combinedError,
            actualColumns: pubRes.actualColumns,
            actualRows: pubRes.actualRows,
            expectedColumns: pubRes.expectedColumns,
            expectedRows: pubRes.expectedRows,
            results
        };
    }

    // Nạp lười Pyodide (CPython WebAssembly) một lần duy nhất khi có bài Python cần chạy
    function ensurePyodideLoaded() {
        if (pyodideEnginePromise) return pyodideEnginePromise;

        pyodideEnginePromise = new Promise((resolve, reject) => {
            const initPy = () => {
                if (typeof global.loadPyodide !== 'function') {
                    reject(new Error('Không tải được trình thông dịch Python (Pyodide).'));
                    return;
                }
                global.loadPyodide({ indexURL: `${PYODIDE_CDN}/` })
                    .then(resolve)
                    .catch(reject);
            };

            if (typeof global.loadPyodide === 'function') {
                initPy();
                return;
            }

            const script = document.createElement('script');
            script.src = `${PYODIDE_CDN}/pyodide.js`;
            script.async = true;
            script.onload = initPy;
            script.onerror = () => reject(new Error('Không kết nối được CDN để nạp Python WebAssembly.'));
            document.head.appendChild(script);
        }).catch((err) => {
            pyodideEnginePromise = null;
            throw err;
        });

        return pyodideEnginePromise;
    }

    /**
     * Chạy toàn bộ test cases của 1 bài Python 3 trên trình duyệt qua Pyodide WASM.
     */
    async function runPythonTests(code, functionName, testCases) {
        const cases = Array.isArray(testCases) ? testCases : [];
        if (!code || !code.trim()) {
            return { passed: 0, total: cases.length, error: 'Chưa nhập mã Python.', results: [] };
        }

        try {
            const pyodide = await ensurePyodideLoaded();
            pyodide.globals.set('__scv_user_code', code);
            pyodide.globals.set('__scv_fn_name', functionName);
            pyodide.globals.set('__scv_cases_json', JSON.stringify(cases));

            const runnerPy = `
import json, copy

def __scv_exec_python_tests():
    cases = json.loads(__scv_cases_json)
    ns = {}
    try:
        exec(__scv_user_code, ns)
    except Exception as ex:
        return json.dumps({
            "passed": 0,
            "total": len(cases),
            "error": "Lỗi cú pháp / biên dịch Python: " + str(ex),
            "results": []
        })

    fn = ns.get(__scv_fn_name)
    if not callable(fn):
        return json.dumps({
            "passed": 0,
            "total": len(cases),
            "error": f'Không tìm thấy hàm "{__scv_fn_name}". Hãy giữ nguyên tên hàm theo đề bài.',
            "results": []
        })

    results = []
    passed = 0
    for idx, tc in enumerate(cases):
        hidden = bool(tc.get("hidden", False))
        try:
            args = copy.deepcopy(tc.get("input", []))
            actual = fn(*args)
            expected = tc.get("expected")
            ok = False
            if isinstance(actual, float) and isinstance(expected, (int, float)):
                ok = abs(actual - expected) < 1e-6
            else:
                ok = (actual == expected) and (type(actual) is not bool or type(expected) is bool)
            if ok:
                passed += 1
            results.append({
                "index": idx + 1,
                "hidden": hidden,
                "passed": ok,
                "input": None if hidden else tc.get("input"),
                "expected": None if hidden else expected,
                "actual": None if hidden else actual,
                "error": None
            })
        except Exception as case_ex:
            results.append({
                "index": idx + 1,
                "hidden": hidden,
                "passed": False,
                "input": None if hidden else tc.get("input"),
                "expected": None if hidden else tc.get("expected"),
                "actual": None,
                "error": str(case_ex)
            })

    return json.dumps({
        "passed": passed,
        "total": len(cases),
        "error": None,
        "results": results
    }, default=str)

__scv_exec_python_tests()
`;
            const rawJson = await pyodide.runPythonAsync(runnerPy);
            return JSON.parse(rawJson);
        } catch (pyErr) {
            return {
                passed: 0,
                total: cases.length,
                error: 'Lỗi thực thi Python: ' + String(pyErr && pyErr.message ? pyErr.message : pyErr),
                results: []
            };
        }
    }

    global.SmartCvCodeRunner = {
        runJavaScriptTests,
        runPythonTests,
        runSqlTest,
        deepEqual
    };
})(window);
