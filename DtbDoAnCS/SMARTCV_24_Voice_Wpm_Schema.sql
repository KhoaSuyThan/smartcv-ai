-- SMARTCV-24: Bổ sung cột lưu chỉ số tốc độ nói WPM & thời lượng nói thực cho InterviewMessages
IF COL_LENGTH('InterviewMessages', 'SpeechMetricsJson') IS NULL
BEGIN
    ALTER TABLE InterviewMessages ADD SpeechMetricsJson NVARCHAR(MAX) NULL;
END
GO
