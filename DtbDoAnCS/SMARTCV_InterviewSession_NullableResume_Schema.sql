-- =========================================================================
-- SMARTCV: Nới lỏng InterviewSessions.ResumeID sang INT NULL
-- Mục đích: Hỗ trợ chế độ Luyện phỏng vấn "Theo chuyên ngành" (2 vòng & luyện đơn)
--           cho cả tài khoản chưa tạo CV. Tương thích ngược 100%, giữ nguyên dữ liệu cũ.
-- Chạy an toàn nhiều lần (idempotent) trên SQL Server.
-- =========================================================================

IF EXISTS (
    SELECT 1
    FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.InterviewSessions')
      AND name = N'ResumeID'
      AND is_nullable = 0
)
BEGIN
    ALTER TABLE [dbo].[InterviewSessions] ALTER COLUMN [ResumeID] INT NULL;
    PRINT N'Đã cập nhật InterviewSessions.ResumeID sang INT NULL thành công.';
END
ELSE
BEGIN
    PRINT N'Cột InterviewSessions.ResumeID đã cho phép NULL hoặc bảng chưa tồn tại.';
END;
