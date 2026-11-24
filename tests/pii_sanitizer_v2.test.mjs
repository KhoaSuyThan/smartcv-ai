import assert from 'node:assert/strict';
import crypto from 'node:crypto';
import fs from 'node:fs';
import path from 'node:path';
import test from 'node:test';

const repoRoot = path.resolve(path.dirname(new URL(import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1')), '..');
const piiPyPath = path.join(repoRoot, 'AiMatchService', 'pii_extractor.py');
const guardCsPath = path.join(repoRoot, 'Services', 'PiiRedactionGuard.cs');
const geminiServicePath = path.join(repoRoot, 'Services', 'GeminiService.cs');
const auditJsonPath = path.join(repoRoot, 'tests', 'pii_audit_results_v2.json');
const cleanDatasetPath = path.join(repoRoot, 'Data', 'nckh', 'Clean_CVs_PII_v2.json');
const humanReviewSamplePath = path.join(repoRoot, 'Data', 'nckh', 'pii_audit_sample_100_for_human_review.json');
const bibPath = path.join(repoRoot, 'docs', 'nckh-plans', 'references_smartcv_nckh.bib');
const smartcv22Path = path.join(repoRoot, 'docs', 'reports', 'SMARTCV_22_TONG_QUAN_VA_PHUONG_PHAP_NGHIEN_CUU.md');

test('1. AiMatchService/pii_extractor.py v2 cài đặt đủ 7 lớp che PII và giữ tương thích ngược contract', () => {
    const src = fs.readFileSync(piiPyPath, 'utf8');
    for (const token of [
        '[ANONYMIZED_EMAIL]',
        '[ANONYMIZED_PHONE]',
        '[ANONYMIZED_ID]',
        '[ANONYMIZED_LINK]',
        '[ANONYMIZED_DOB]',
        '[ANONYMIZED_ADDRESS]',
        '[ANONYMIZED_REFERENCE]',
        '[ANONYMIZED_NAME]',
        'VN_SURNAMES_ASCII',
        'EDUCATION_OR_AWARD_GUARD',
        '"clean_text"',
        '"language"',
        '"word_count"',
        '"pii_counts"'
    ]) {
        assert.ok(src.includes(token), `Thiếu thành phần ${token} trong pii_extractor.py`);
    }
});

test('2. PiiRedactionGuard.cs được tích hợp vào GeminiService trước khi gọi Cloud API (không che Local Ollama)', () => {
    const guardCs = fs.readFileSync(guardCsPath, 'utf8');
    const svcCs = fs.readFileSync(geminiServicePath, 'utf8');
    assert.ok(guardCs.includes('SanitizeForCloud'), 'PiiRedactionGuard thiếu SanitizeForCloud');
    assert.ok(svcCs.includes('PiiRedactionGuard.SanitizeForCloud(prompt)'), 'GeminiService chưa gọi PiiRedactionGuard trước khi gửi Cloud API');
    const ollamaIdx = svcCs.indexOf('CallOllamaLocalAsync');
    const guardIdx = svcCs.indexOf('PiiRedactionGuard.SanitizeForCloud');
    assert.ok(ollamaIdx > 0 && guardIdx > ollamaIdx, 'PiiRedactionGuard phải chạy sau nhánh return của Local Ollama');
});

test('3. Kết quả kiểm toán PII v2 đạt chuẩn Gate Tuần 1 (Leak Rate < 2%, Tech Preservation >= 99.5%, khớp SHA-256)', () => {
    assert.ok(fs.existsSync(auditJsonPath), 'Thiếu file kết quả tests/pii_audit_results_v2.json');
    assert.ok(fs.existsSync(cleanDatasetPath), 'Thiếu tập dữ liệu Data/nckh/Clean_CVs_PII_v2.json');

    const audit = JSON.parse(fs.readFileSync(auditJsonPath, 'utf8'));
    assert.equal(audit.metadata.total_cvs, 3320, 'Phải xử lý đủ 3.320 CV');
    assert.equal(audit.metadata.stratified_sample_size, 100, 'Mẫu phân tầng phải đúng 100 CV');
    assert.equal(audit.metadata.sample_seed, 42, 'Seed cố định phải là 42');

    // Xác minh SHA-256 toàn vẹn của tập Clean_CVs_PII_v2.json
    const rawBytes = fs.readFileSync(cleanDatasetPath);
    const actualSha = crypto.createHash('sha256').update(rawBytes).digest('hex');
    assert.equal(actualSha, audit.metadata.output_dataset_sha256, 'SHA-256 của Clean_CVs_PII_v2.json không khớp báo cáo kiểm toán');

    // Kiểm tra Gate Tuần 1: Leak Rate < 2% trên 100 CV mẫu, < 0.5% toàn kho 3.320 CV và 0% Email/SĐT trên mẫu
    const full = audit.full_corpus_3320_audit;
    const sample = audit.stratified_100_sample_audit;
    assert.equal(sample.email.v2_leak_rate_pct, 0, 'Email leak rate sau v2 phải = 0%');
    assert.equal(sample.phone.v2_leak_rate_pct, 0, 'Phone leak rate sau v2 phải = 0%');
    assert.ok(sample.any_pii.v2_leak_rate_pct < 2.0, `Any-PII residual leak rate (${sample.any_pii.v2_leak_rate_pct}%) vượt ngưỡng Gate < 2%`);
    assert.ok(full.any_pii.v2_leak_rate_pct < 0.5, `Any-PII toàn kho 3.320 CV (${full.any_pii.v2_leak_rate_pct}%) vượt ngưỡng 0.5%`);
    assert.ok(Array.isArray(audit.residual_v2_cases_full_corpus), 'Thiếu danh sách truy vết residual_v2_cases_full_corpus');
    assert.equal(audit.residual_v2_cases_full_corpus.length, full.any_pii.v2_leaked_cvs, 'Số lượng trường hợp tồn dư phải khớp với báo cáo full corpus');

    // Kiểm tra bảo toàn Tech Keywords trên cả toàn kho 3.320 CV và 100 CV phân tầng
    const techFull = audit.tech_keyword_preservation_full_3320;
    const techSample = audit.tech_keyword_preservation_100_sample;
    assert.ok(techFull && techFull.total_tech_keywords_before > 40000, 'Phải đo Tech Keyword Preservation trên toàn bộ 3.320 CV');
    assert.ok(techFull.preservation_rate_pct >= 99.5, `Tỷ lệ bảo toàn Tech Keywords toàn kho 3.320 CV (${techFull.preservation_rate_pct}%) thấp hơn 99.5%`);
    assert.ok(techSample.preservation_rate_pct >= 99.5, `Tỷ lệ bảo toàn Tech Keywords mẫu 100 CV (${techSample.preservation_rate_pct}%) thấp hơn 99.5%`);

    // Xác minh file mẫu 100 CV phân tầng phục vụ Human Spot-Check (gitignored)
    assert.ok(fs.existsSync(humanReviewSamplePath), 'Thiếu file mẫu rà soát thủ công Data/nckh/pii_audit_sample_100_for_human_review.json');
    const humanSample = JSON.parse(fs.readFileSync(humanReviewSamplePath, 'utf8'));
    assert.equal(humanSample.length, 100, 'File mẫu rà soát thủ công phải chứa đúng 100 CV');
    assert.equal(humanSample[0].human_audit_status, 'PENDING', 'Mục rà soát thủ công phải có trạng thái ban đầu PENDING');
});

test('4. Chuẩn hóa 20 tài liệu tham khảo BibTeX và sửa lỗi sai mã arXiv Qwen2.5 (2409.12191 -> 2412.15115)', () => {
    const bib = fs.readFileSync(bibPath, 'utf8');
    const entries = bib.match(/^@(?:article|inproceedings)\{/gm) || [];
    assert.equal(entries.length, 20, `Thư viện BibTeX phải có đủ 20 nguồn, hiện có ${entries.length}`);
    assert.ok(bib.includes('2412.15115'), 'BibTeX phải chứa mã đúng arXiv:2412.15115 cho Qwen2.5');
    assert.ok(!bib.includes('2409.12191'), 'BibTeX không được chứa mã sai 2409.12191 (Qwen2-VL)');

    const s22 = fs.readFileSync(smartcv22Path, 'utf8');
    assert.ok(s22.includes('arXiv:2412.15115'), 'SMARTCV_22 phải có mã đúng arXiv:2412.15115');
    assert.ok(s22.includes('references_smartcv_nckh.bib'), 'SMARTCV_22 phải liên kết tới file BibTeX chuẩn');
});
