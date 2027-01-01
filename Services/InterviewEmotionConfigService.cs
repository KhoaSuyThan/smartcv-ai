using System;
using System.IO;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace DoAnCS.Services
{
    public interface IInterviewEmotionConfigService
    {
        bool IsEmotionTrackingEnabled();
        void SetEmotionTrackingEnabled(bool enabled);
    }

    /// <summary>
    /// Quản lý công tắc Admin `EnableEmotionTracking` cho Multimodal Delivery Coach
    /// thông qua tệp runtime `Data/interview-settings.json` (mặc định đọc từ `appsettings.json`, 0 sửa schema DB).
    /// </summary>
    public class InterviewEmotionConfigService : IInterviewEmotionConfigService
    {
        private readonly object _syncLock = new();
        private readonly string _settingsFilePath;
        private readonly bool _defaultEnabled;
        private bool? _cachedEnabled;

        public InterviewEmotionConfigService(IConfiguration configuration, IHostEnvironment? env = null)
        {
            _defaultEnabled = configuration.GetValue<bool>("Interview:EnableEmotionTracking", true);
            string? contentRoot = env?.ContentRootPath;
            if (string.IsNullOrWhiteSpace(contentRoot))
            {
                contentRoot = AppRuntimeHelper.ContentRootPath;
            }
            if (string.IsNullOrWhiteSpace(contentRoot))
            {
                contentRoot = AppContext.BaseDirectory;
            }
            _settingsFilePath = Path.Combine(contentRoot, "Data", "interview-settings.json");
        }

        public bool IsEmotionTrackingEnabled()
        {
            lock (_syncLock)
            {
                if (_cachedEnabled.HasValue) return _cachedEnabled.Value;
                _cachedEnabled = ReadFromDiskOrDefault();
                return _cachedEnabled.Value;
            }
        }

        public void SetEmotionTrackingEnabled(bool enabled)
        {
            lock (_syncLock)
            {
                _cachedEnabled = enabled;
                try
                {
                    var dir = Path.GetDirectoryName(_settingsFilePath);
                    if (!string.IsNullOrWhiteSpace(dir) && !Directory.Exists(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }
                    var payload = new InterviewSettingsFile
                    {
                        EnableEmotionTracking = enabled,
                        UpdatedAtUtc = DateTime.UtcNow
                    };
                    string json = JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
                    File.WriteAllText(_settingsFilePath, json);
                }
                catch
                {
                    // Giữ trạng thái trong RAM nếu môi trường triển khai đặt thư mục ở chế độ chỉ đọc
                }
            }
        }

        private bool ReadFromDiskOrDefault()
        {
            try
            {
                if (File.Exists(_settingsFilePath))
                {
                    string json = File.ReadAllText(_settingsFilePath);
                    var parsed = JsonSerializer.Deserialize<InterviewSettingsFile>(json);
                    if (parsed != null) return parsed.EnableEmotionTracking;
                }
            }
            catch
            {
                // Fallback về giá trị mặc định trong appsettings.json
            }
            return _defaultEnabled;
        }

        private sealed class InterviewSettingsFile
        {
            public bool EnableEmotionTracking { get; set; } = true;
            public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
        }
    }
}
