import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import test from 'node:test';

const repoRoot = path.resolve(path.dirname(new URL(import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1')), '..');
const viewPath = path.join(repoRoot, 'Views', 'Admin', 'GeminiConfig.cshtml');
const catalogCsPath = path.join(repoRoot, 'Services', 'AiProviderCatalog.cs');
const serviceCsPath = path.join(repoRoot, 'Services', 'GeminiService.cs');
const sqlSchemaPath = path.join(repoRoot, 'DtbDoAnCS', 'SMARTCV_MultiProvider_AI_Schema.sql');
const createTablesPath = path.join(repoRoot, 'DtbDoAnCS', 'CreateTables.sql');
const initCsPath = path.join(repoRoot, 'Services', 'AiConfigDatabaseInitializer.cs');

const appRuntimeHelperPath = path.join(repoRoot, 'Services', 'AppRuntimeHelper.cs');
const smartMatchCsPath = path.join(repoRoot, 'Controllers', 'SmartMatchController.cs');
const interviewCsPath = path.join(repoRoot, 'Controllers', 'InterviewController.cs');
const practiceViewPath = path.join(repoRoot, 'Views', 'Interview', 'Practice.cshtml');
const practiceChatViewPath = path.join(repoRoot, 'Views', 'Interview', 'PracticeChat.cshtml');
const practiceQuizViewPath = path.join(repoRoot, 'Views', 'Interview', 'PracticeQuiz.cshtml');

const viewContent = fs.readFileSync(viewPath, 'utf8');
const catalogCs = fs.readFileSync(catalogCsPath, 'utf8');
const serviceCs = fs.readFileSync(serviceCsPath, 'utf8');
const appRuntimeHelperCs = fs.readFileSync(appRuntimeHelperPath, 'utf8');
const sqlSchema = fs.readFileSync(sqlSchemaPath, 'utf8');
const createTables = fs.readFileSync(createTablesPath, 'utf8');
const initCs = fs.readFileSync(initCsPath, 'utf8');
const smartMatchCs = fs.readFileSync(smartMatchCsPath, 'utf8');
const interviewCs = fs.readFileSync(interviewCsPath, 'utf8');
const practiceView = fs.readFileSync(practiceViewPath, 'utf8');
const practiceChatView = fs.readFileSync(practiceChatViewPath, 'utf8');
const practiceQuizView = fs.readFileSync(practiceQuizViewPath, 'utf8');

test('1. Giao diện GeminiConfig không còn model đã tắt (gemini-2.0, mixtral-8x7b) và Gemini chỉ dùng Free Tier', () => {
    assert.ok(!viewContent.includes('gemini-2.0-flash'), 'Không được chứa model đã tắt gemini-2.0-flash');
    assert.ok(!viewContent.includes('mixtral-8x7b-32768'), 'Không được chứa model đã tắt mixtral-8x7b-32768');
    assert.ok(!viewContent.includes('gemini-4-'), 'Gemini chỉ dùng Free Tier, không chứa dòng paid gemini-4-*');
    assert.ok(viewContent.includes('gemini-3.5-flash-lite'), 'Phải có gemini-3.5-flash-lite');
    assert.ok(viewContent.includes('gemini-3.8-flash'), 'Phải có gemini-3.8-flash');
    assert.ok(viewContent.includes('openai/gpt-oss-120b'), 'Phải có model Groq Production openai/gpt-oss-120b');
    assert.ok(viewContent.includes('deepseek-flash'), 'Phải có DeepSeek deepseek-flash');
    assert.ok(viewContent.includes('grok-4.7'), 'Phải có xAI Grok grok-4.7');
    assert.ok(viewContent.includes('claude-sonnet-5-5'), 'Phải có Anthropic Claude claude-sonnet-5-5');
    assert.ok(viewContent.includes('qwen2.5:3b'), 'Phải hỗ trợ chạy song song Local Ollama');
});

test('2. Giao diện Provider Pills giữ đủ 5 input API Key trong form và dùng đúng CSRF header RequestVerificationToken', () => {
    for (const field of ['name="ApiKey"', 'name="GroqApiKey"', 'name="DeepSeekApiKey"', 'name="GrokApiKey"', 'name="ClaudeApiKey"', 'name="ChatbotApiKey"']) {
        assert.ok(viewContent.includes(field), `Thiếu input ${field} trong form`);
    }
    assert.ok(viewContent.includes('name="ModelName"'), 'Thiếu hidden input ModelName');
    assert.ok(viewContent.includes('name="ProModelName"'), 'Thiếu hidden input ProModelName');
    assert.ok(viewContent.includes("'RequestVerificationToken'"), 'Phải dùng đúng header CSRF RequestVerificationToken khớp Program.cs');
    assert.ok(!viewContent.includes('X-CSRF-TOKEN'), 'Không dùng header CSRF sai X-CSRF-TOKEN');
    assert.ok(!viewContent.includes('\\$0'), 'Không để lọt ký tự escape Markdown \\$0 trong HTML Razor');
});

test('3. Đồng bộ 4 bước db-sync cho các cột API Key mới và EnableCloudFallback', () => {
    for (const col of ['DeepSeekApiKey', 'GrokApiKey', 'ClaudeApiKey', 'EnableCloudFallback']) {
        assert.ok(sqlSchema.includes(col), `SMARTCV_MultiProvider_AI_Schema.sql thiếu cột ${col}`);
        assert.ok(createTables.includes(col), `CreateTables.sql thiếu cột ${col}`);
        assert.ok(initCs.includes(col), `AiConfigDatabaseInitializer.cs thiếu cột ${col}`);
    }
    assert.ok(sqlSchema.includes('IF NOT EXISTS'), 'Script SQL phải có kiểm tra idempotent IF NOT EXISTS');
});

test('4. Tầng dịch vụ GeminiService & AiProviderCatalog hỗ trợ đủ 6 nhà cung cấp (Local Ollama + 5 Cloud API)', () => {
    for (const endpoint of [
        'generativelanguage.googleapis.com',
        'api.groq.com/openai/v1/chat/completions',
        'api.deepseek.com/v1/chat/completions',
        'api.x.ai/v1/chat/completions',
        'api.anthropic.com/v1/messages',
        'http://127.0.0.1:11434'
    ]) {
        assert.ok(
            catalogCs.includes(endpoint) || serviceCs.includes(endpoint) || appRuntimeHelperCs.includes(endpoint),
            `Thiếu cấu hình endpoint: ${endpoint}`
        );
    }
    assert.ok(serviceCs.includes('anthropic-version'), 'Nhánh Claude phải gửi header anthropic-version');
    assert.ok(serviceCs.includes('x-api-key'), 'Nhánh Claude phải gửi header x-api-key');
    assert.ok(serviceCs.includes('TestProviderConnectionAsync'), 'Phải cài đặt TestProviderConnectionAsync cho nút Test Key');
});

test('5. Tách cứng danh sách Free (3 hãng $0) vs Pro (6 hãng), gỡ preset 1.5B trên UI và kiểm tra cú pháp catalog', () => {
    assert.ok(viewContent.includes('const FREE_TIER_PROVIDERS = ["ollama", "groq", "gemini"]'), 'Tier FREE phải khóa cứng 3 hãng $0');
    assert.ok(viewContent.includes('const PRO_TIER_PROVIDERS  = ["ollama", "groq", "gemini", "deepseek", "grok", "claude"]'), 'Tier PRO phải có đủ 6 hãng');
    assert.ok(!viewContent.includes('id: "qwen2.5:1.5b"'), 'Phải gỡ preset qwen2.5:1.5b khỏi dropdown UI');
    assert.ok(viewContent.includes('id="EnableCloudFallback"'), 'Phải có công tắc tổng Dự phòng Cloud AI (Groq)');

    const match = viewContent.match(/const AI_PROVIDER_CATALOG = (\{[\s\S]*?\n    \});/);
    assert.ok(match, 'Không tìm thấy đối tượng AI_PROVIDER_CATALOG trong script');
    const catalog = new Function(`return (${match[1]});`)();
    const providers = Object.keys(catalog);
    assert.deepEqual(providers, ['ollama', 'gemini', 'groq', 'deepseek', 'grok', 'claude']);

    const freeAllowed = new Set(['ollama', 'groq', 'gemini']);
    for (const p of providers) {
        if (freeAllowed.has(p)) {
            assert.ok(catalog[p].freeModels.length >= 1 && catalog[p].freeModels.length <= 4, `Free models của ${p} phải có 1-4 mục`);
        } else {
            assert.equal(catalog[p].freeModels.length, 0, `Hãng trả phí ${p} không được có model trong nhóm Free`);
        }
        assert.ok(catalog[p].proModels.length >= 2 && catalog[p].proModels.length <= 4, `Pro models của ${p} phải gọn (2-4 mục)`);
        if (catalog[p].requiresKey) {
            assert.ok(viewContent.includes(`id="${catalog[p].keyInputId}"`), `Thiếu input id=${catalog[p].keyInputId}`);
            assert.ok(viewContent.includes(`id="dot-${p}"`), `Thiếu dot trạng thái cho ${p}`);
            assert.ok(viewContent.includes(`id="test-result-${p}"`), `Thiếu vùng hiển thị kết quả test cho ${p}`);
        }
    }
});

test('6. Kiểm tra logic tương thích ngược suy luận Provider và chuẩn hóa Model đã tắt trong AiProviderCatalog.cs', () => {
    assert.ok(catalogCs.includes('["gemini-2.0-flash"]'), 'Phải có fallback cho gemini-2.0-flash');
    assert.ok(catalogCs.includes('["gemini-2.0-flash-001"]'), 'Phải có fallback cho gemini-2.0-flash-001');
    assert.ok(catalogCs.includes('["mixtral-8x7b-32768"]'), 'Phải có fallback cho mixtral-8x7b-32768');
    assert.ok(catalogCs.includes('InferProviderFromModelId'), 'Phải có suy luận provider ngược cho DB cũ');
    assert.ok(catalogCs.includes('openai/gpt-oss-'), 'Phải suy luận đúng openai/gpt-oss-* về groq');
});

test('7. Kiểm tra Controller AdminController mã hóa/giải mã đủ 6 API Key và hỗ trợ Test FREE/PRO', () => {
    const adminCs = fs.readFileSync(path.join(repoRoot, 'Controllers', 'AdminController.cs'), 'utf8');
    for (const prop of ['ApiKey', 'GroqApiKey', 'DeepSeekApiKey', 'GrokApiKey', 'ClaudeApiKey', 'ChatbotApiKey']) {
        assert.ok(adminCs.includes(`config.${prop} = _encryptionService.Encrypt`), `UpdateConfig phải mã hóa ${prop}`);
        assert.ok(adminCs.includes(`${prop} = _encryptionService.Decrypt`), `GeminiConfig GET phải giải mã ${prop}`);
    }
    assert.ok(adminCs.includes('public async Task<IActionResult> TestProviderKey'), 'Thiếu action TestProviderKey');
    assert.ok(adminCs.includes('GenerateContentWithMetadataAsync(prompt, isPro: isPro)'), 'TestGemini phải hỗ trợ chọn tier FREE/PRO kèm metadata');
    assert.ok(adminCs.includes('config.EnableCloudFallback = model.EnableCloudFallback'), 'UpdateConfig phải lưu EnableCloudFallback');
    assert.ok(adminCs.includes('IsAllowedForFreeTier'), 'UpdateConfig phải kiểm tra khóa cứng Tier FREE phía server');
});

test('8. Đồng bộ toàn hệ thống AI: SmartMatch Vòng 3 cố định Local smartcv-ats-3b, Phỏng vấn STAR giữ nháp lỗi & Trắc nghiệm fallback đề tĩnh', () => {
    assert.ok(smartMatchCs.includes('new[] { "smartcv-ats-3b", "qwen2.5:3b" }'), 'SmartMatch Vòng 3 phải cố định ưu tiên smartcv-ats-3b cục bộ');
    assert.ok(smartMatchCs.includes('IsCloudFallbackEnabledAsync()'), 'SmartMatch Vòng 3 phải tôn trọng công tắc tổng EnableCloudFallback');
    assert.ok(practiceView.includes('Dự phòng Cloud AI (Groq) khi Local AI bận'), 'Practice.cshtml phải cập nhật nhãn công tắc sang Groq');
    assert.ok(!practiceView.includes('Dự phòng Cloud AI (Gemini)'), 'Practice.cshtml không còn nhãn cũ Gemini');
    assert.ok(practiceChatView.includes('restoreDraftOnAiError'), 'PracticeChat.cshtml phải khôi phục nháp và báo lỗi khi AI lỗi');
    assert.ok(practiceQuizView.includes('TempData["WarningMessage"]'), 'PracticeQuiz.cshtml phải hiển thị banner cảnh báo khi fallback đề tĩnh');
    assert.ok(interviewCs.includes('Offline Technical Template'), 'Bộ 2 Trắc nghiệm phải giữ nhánh fallback Offline Technical Template');
});
