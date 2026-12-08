using System;
using System.Collections.Generic;

namespace DoAnCS.Models.Dtos
{
    public sealed class CvViewRecordOutcome
    {
        public bool Recorded { get; init; }
        public bool CountedTotal { get; init; }
        public bool CountedUnique { get; init; }
        public string SkipReason { get; init; } = "none";
        public string RegionBucket { get; init; } = "disabled";
    }

    public sealed class CvAnalyticsResumeItemDto
    {
        public int ResumeId { get; init; }
        public string Title { get; init; } = string.Empty;
        public string? JobTitle { get; init; }
        public bool IsPublic { get; init; }
        public string? Slug { get; init; }
        public int ViewCount { get; init; }
        public int UniqueViewCount { get; init; }
        public bool AllowViewAnalytics { get; init; }
        public bool AllowRegionAggregation { get; init; }
    }

    public sealed class CvAnalyticsDailyPointDto
    {
        public string Date { get; init; } = string.Empty;
        public string Label { get; init; } = string.Empty;
        public int TotalViews { get; init; }
        public int UniqueViews { get; init; }
    }

    public sealed class CvAnalyticsBreakdownItemDto
    {
        public string Key { get; init; } = string.Empty;
        public string Label { get; init; } = string.Empty;
        public int TotalViews { get; init; }
        public int UniqueViews { get; init; }
        public double Percent { get; init; }
    }

    public sealed class CvAnalyticsSummaryResponse
    {
        public bool Success { get; init; } = true;
        public int? ResumeId { get; init; }
        public string SelectedTitle { get; init; } = "Tất cả CV";
        public int RangeDays { get; init; } = 30;

        public int LifetimeTotalViews { get; init; }
        public int LifetimeUniqueViews { get; init; }
        public int PeriodTotalViews { get; init; }
        public int PeriodUniqueViews { get; init; }
        public int RecruiterViews { get; init; }
        public double UniqueRatePercent { get; init; }
        public int HistoricalUntrackedViews { get; init; }

        public string TopChannelKey { get; init; } = "none";
        public string TopChannelLabel { get; init; } = "Chưa có dữ liệu";

        public bool AllowViewAnalytics { get; init; } = true;
        public bool AllowRegionAggregation { get; init; } = false;

        public int RetentionDailyDays { get; init; } = 90;
        public int RetentionDedupHours { get; init; } = 48;
        public int KAnonymityThreshold { get; init; } = 3;

        public List<CvAnalyticsDailyPointDto> DailySeries { get; init; } = new();
        public List<CvAnalyticsBreakdownItemDto> Channels { get; init; } = new();
        public List<CvAnalyticsBreakdownItemDto> Referrers { get; init; } = new();
        public List<CvAnalyticsBreakdownItemDto> ViewerTypes { get; init; } = new();
        public List<CvAnalyticsBreakdownItemDto> Regions { get; init; } = new();
        public List<CvAnalyticsResumeItemDto> Resumes { get; init; } = new();
    }

    public sealed class UpdateAnalyticsPrivacyRequest
    {
        public int ResumeId { get; set; }
        public bool AllowViewAnalytics { get; set; }
        public bool AllowRegionAggregation { get; set; }
    }

    public sealed class ClearAnalyticsRequest
    {
        public int ResumeId { get; set; }
    }

    public sealed class SetPrivacyConsentRequest
    {
        public string? ConsentLevel { get; set; }
    }
}
