using System.Threading.Tasks;
using DoAnCS.Data;
using Microsoft.EntityFrameworkCore;

namespace DoAnCS.Services
{
    /// <summary>
    /// Đồng bộ cột SpeechMetricsJson (SMARTCV-24) cho bảng InterviewMessages khi khởi chạy ứng dụng.
    /// </summary>
    public static class VoiceMetricsDatabaseInitializer
    {
        public static async Task EnsureSchemaAsync(AppDbContext context)
        {
            await context.Database.ExecuteSqlRawAsync(@"
                IF COL_LENGTH('InterviewMessages', 'SpeechMetricsJson') IS NULL
                BEGIN
                    ALTER TABLE InterviewMessages ADD SpeechMetricsJson NVARCHAR(MAX) NULL;
                END
            ");
        }
    }
}
