-- =========================================================================
-- SMARTCV: Bổ sung hỗ trợ Đa nhà cung cấp AI (Multi-Provider API Keys)
-- Bảng mục tiêu: GeminiConfigs
-- Mục đích: Lưu trữ mã hóa AES thêm 3 khóa API (DeepSeek, xAI Grok, Claude)
--           phục vụ kiến trúc chạy song song Local Ollama + Cloud Multi-Provider.
-- An toàn chạy lại nhiều lần (Idempotent), không làm mất dữ liệu hiện có.
-- =========================================================================

IF EXISTS (SELECT * FROM sys.tables WHERE name = 'GeminiConfigs')
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('GeminiConfigs') AND name = 'DeepSeekApiKey')
    BEGIN
        ALTER TABLE [GeminiConfigs] ADD [DeepSeekApiKey] NVARCHAR(MAX) NULL;
    END

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('GeminiConfigs') AND name = 'GrokApiKey')
    BEGIN
        ALTER TABLE [GeminiConfigs] ADD [GrokApiKey] NVARCHAR(MAX) NULL;
    END

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('GeminiConfigs') AND name = 'ClaudeApiKey')
    BEGIN
        ALTER TABLE [GeminiConfigs] ADD [ClaudeApiKey] NVARCHAR(MAX) NULL;
    END

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('GeminiConfigs') AND name = 'EnableCloudFallback')
    BEGIN
        ALTER TABLE [GeminiConfigs] ADD [EnableCloudFallback] BIT NOT NULL CONSTRAINT [DF_GeminiConfigs_EnableCloudFallback] DEFAULT 1;
    END

    -- Tự động nâng cấp các Model ID đã bị hãng tắt hoàn toàn (2025-2026) sang bản kế nhiệm tương ứng
    UPDATE [GeminiConfigs]
    SET [ModelName] = 'gemini::gemini-3.5-flash-lite'
    WHERE [ModelName] IN ('gemini-2.0-flash', 'gemini-2.0-flash-001', 'gemini::gemini-2.0-flash', 'gemini::gemini-2.0-flash-001');

    UPDATE [GeminiConfigs]
    SET [ModelName] = 'groq::llama-3.3-70b-versatile'
    WHERE [ModelName] IN ('mixtral-8x7b-32768', 'groq::mixtral-8x7b-32768');

    UPDATE [GeminiConfigs]
    SET [ProModelName] = 'gemini::gemini-3.8-flash'
    WHERE [ProModelName] IN ('gemini-2.0-flash', 'gemini-2.0-flash-001', 'gemini::gemini-2.0-flash', 'gemini::gemini-2.0-flash-001');

    UPDATE [GeminiConfigs]
    SET [ProModelName] = 'groq::llama-3.3-70b-versatile'
    WHERE [ProModelName] IN ('mixtral-8x7b-32768', 'groq::mixtral-8x7b-32768');
END
GO
