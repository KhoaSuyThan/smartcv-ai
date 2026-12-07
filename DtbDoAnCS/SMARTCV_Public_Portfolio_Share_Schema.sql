-- =========================================================================
-- SMARTCV PUBLIC PORTFOLIO & CV SHARE SECURITY SCHEMA
-- Bổ sung Passcode (Hash), Token Version (Thu hồi link), Robots/NoIndex
-- và Filtered Unique Index cho Resumes.Slug (Idempotent)
-- =========================================================================

IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Resumes')
BEGIN
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Resumes') AND name = 'SharePasscodeHash')
        ALTER TABLE [dbo].[Resumes] ADD [SharePasscodeHash] NVARCHAR(255) NULL;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Resumes') AND name = 'ShareTokenVersion')
        ALTER TABLE [dbo].[Resumes] ADD [ShareTokenVersion] INT NOT NULL CONSTRAINT [DF_Resumes_ShareTokenVersion] DEFAULT 1;

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Resumes') AND name = 'AllowSearchIndexing')
        ALTER TABLE [dbo].[Resumes] ADD [AllowSearchIndexing] BIT NOT NULL CONSTRAINT [DF_Resumes_AllowSearchIndexing] DEFAULT 0;

    -- Dọn chuỗi rỗng thành NULL trước khi đánh Filtered Unique Index
    UPDATE [dbo].[Resumes]
    SET [Slug] = NULL
    WHERE [Slug] IS NOT NULL AND LTRIM(RTRIM([Slug])) = '';

    -- Khử trùng Slug cũ (nếu tồn tại dữ liệu trùng trước đó) bằng cách nối thêm -ResumeID
    ;WITH DuplicateSlugs AS (
        SELECT
            [ResumeID],
            [Slug],
            ROW_NUMBER() OVER (PARTITION BY [Slug] ORDER BY [ResumeID]) AS [RowNum]
        FROM [dbo].[Resumes]
        WHERE [Slug] IS NOT NULL
    )
    UPDATE r
    SET r.[Slug] = LEFT(d.[Slug], 235) + '-' + CAST(r.[ResumeID] AS NVARCHAR(15))
    FROM [dbo].[Resumes] r
    INNER JOIN DuplicateSlugs d ON r.[ResumeID] = d.[ResumeID]
    WHERE d.[RowNum] > 1;

    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'UX_Resumes_Slug' AND object_id = OBJECT_ID('Resumes'))
        CREATE UNIQUE NONCLUSTERED INDEX [UX_Resumes_Slug]
        ON [dbo].[Resumes]([Slug])
        WHERE [Slug] IS NOT NULL;
END
GO
