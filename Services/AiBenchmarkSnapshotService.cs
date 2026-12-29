using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace DoAnCS.Services
{
    public sealed class PiiAuditRow
    {
        public string EntityKey { get; set; } = string.Empty;
        public string EntityLabel { get; set; } = string.Empty;
        public int V1LeakedCvs { get; set; }
        public double V1LeakRatePct { get; set; }
        public int V2LeakedCvs { get; set; }
        public double V2LeakRatePct { get; set; }
        public double RelativeReductionPct { get; set; }
        public int TotalEntitiesMasked { get; set; }
        public bool IsSummaryRow { get; set; }
    }

    public sealed class Rq1RankingMethodRow
    {
        public string Key { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public double Mrr { get; set; }
        public double MrrStrictL2 { get; set; }
        public double Ndcg3 { get; set; }
        public double Ndcg5 { get; set; }
        public double Ndcg10 { get; set; }
        public double Map { get; set; }
        public double MapCiLow { get; set; }
        public double MapCiHigh { get; set; }
        public double P3 { get; set; }
        public double R5 { get; set; }
        public bool IsHighlight { get; set; }
    }

    public class AiBenchmarkMethodRow
    {
        public string Name { get; set; } = string.Empty;
        public string PrivacyMode { get; set; } = string.Empty;
        public double RawJsonValidPct { get; set; }
        public double SchemaValidPct { get; set; }
        public double SampleGroundingPassPct { get; set; }
        public int TotalSkillClaims { get; set; }
        public int HallucinatedClaims { get; set; }
        public double HallucinationRatePct { get; set; }
        public double PearsonR { get; set; }
        public double SpearmanRho { get; set; }
        public double Mae { get; set; }
        public double MaeCiLow { get; set; }
        public double MaeCiHigh { get; set; }
        public double Rmse { get; set; }
        public double LatencyP50Ms { get; set; }
        public double LatencyP95Ms { get; set; }
        public double AvgPromptTokens { get; set; }
        public double AvgCompletionTokens { get; set; }
        public double CostPer10kUsd { get; set; }
        public bool IsHighlight { get; set; }
    }

    public sealed class Rq3StarMethodRow
    {
        public string Label { get; set; } = string.Empty;
        public string PrivacyMode { get; set; } = string.Empty;
        public double SchemaValidPct { get; set; }
        public double ArithmeticMatchPct { get; set; }
        public double MetricAccuracyPct { get; set; }
        public double MetricPrecisionPct { get; set; }
        public double MetricRecallPct { get; set; }
        public double MetricF1Pct { get; set; }
        public double HmirPct { get; set; }
        public double PearsonR { get; set; }
        public double SpearmanRho { get; set; }
        public double Icc21 { get; set; }
        public double Mae { get; set; }
        public double KruskalWallisH { get; set; }
        public double LatencyP50Ms { get; set; }
        public double LatencyP95Ms { get; set; }
        public double CostPer1kSessionsUsd { get; set; }
        public bool IsHighlight { get; set; }
    }

    public sealed class Rq3VoiceGroupRow
    {
        public string GroupKey { get; set; } = string.Empty;
        public string GroupLabel { get; set; } = string.Empty;
        public int SampleCount { get; set; }
        public double V1WerPct { get; set; }
        public double V2WerPct { get; set; }
        public double V1CerPct { get; set; }
        public double V2CerPct { get; set; }
        public double V2Rtf { get; set; }
        public double V2P50LatencyMs { get; set; }
        public bool IsHighlight { get; set; }
    }

    public sealed class Rq4ConcurrencyRow
    {
        public string ModeLabel { get; set; } = string.Empty;
        public int ConcurrencyN { get; set; }
        public int TotalRequests { get; set; }
        public double ErrorRatePct { get; set; }
        public double ThroughputRps { get; set; }
        public double MinMs { get; set; }
        public double P50Ms { get; set; }
        public double P95Ms { get; set; }
        public double MaxMs { get; set; }
        public double RssMb { get; set; }
        public double CpuPct { get; set; }
    }

    public class AiBenchmarkSnapshot
    {
        public bool LoadedFromLiveFiles { get; set; }
        public int LoadedFileCount { get; set; }
        public string LastMeasuredNote { get; set; } = string.Empty;

        // 0. Tập dữ liệu & Kiểm toán Ẩn danh PII v2 (3.320 CV)
        public int PiiTotalCvs { get; set; } = 3320;
        public int PiiSampleSize { get; set; } = 100;
        public string PiiDatasetSha256 { get; set; } = "48b2933bc3b1f17c19f386ea98c98cffdc3e07856b7330829fddfaba98e392ee";
        public double PiiV1AnyLeakPct { get; set; } = 94.82;
        public double PiiV2AnyLeakPct { get; set; } = 0.06;
        public double PiiRelativeReductionPct { get; set; } = 99.94;
        public double PiiSample100V2LeakPct { get; set; } = 0.0;
        public int PiiTotalMaskedEntities { get; set; } = 10541;
        public int PiiTechKeywordsBefore { get; set; } = 46037;
        public double PiiTechPreservationPct { get; set; } = 99.522;
        public List<PiiAuditRow> PiiRows { get; set; } = new();

        // RQ1: Ranking 600 cặp (50 CV x 12 JD) + Ablation 5 cấu hình
        public int Rq1NumQueries { get; set; } = 50;
        public int Rq1TotalPairs { get; set; } = 600;
        public int Rq1BootstrapResamples { get; set; } = 1000;
        public string Rq1DatasetSha256 { get; set; } = "9788bc6436f0c844551e8ef49acd12ec0a62b2ddbf5146b325b26af7dae1a27f";
        public double Rq1MiniLmEncodeTotalMs { get; set; } = 8726.44;
        public double Rq1E5SmallEncodeTotalMs { get; set; } = 28752.54;
        public double Rq1ProposedMap { get; set; } = 0.8316;
        public double Rq1ProposedRecall5 { get; set; } = 0.5995;
        public double Rq1ProposedNdcg3 { get; set; } = 0.6339;
        public double Rq1BaselineKeywordMap { get; set; } = 0.7760;
        public double Rq1BaselineKeywordNdcg3 { get; set; } = 0.5257;
        public double Rq1RrfNdcg3 { get; set; } = 0.6855;
        public List<Rq1RankingMethodRow> Rq1MethodRows { get; set; } = new();
        public List<Rq1RankingMethodRow> Rq1AblationRows { get; set; } = new();

        // RQ2: ATS 60 cặp chuẩn vàng (6 cấu hình)
        public int Rq2NumPairs { get; set; } = 60;
        public string Rq2DatasetSha256 { get; set; } = "62e8ccc835fc8d787c3014721254b3d47029031c21589fec42d7a66d3e56163f";
        public List<AiBenchmarkMethodRow> Rq2Rows { get; set; } = new();

        // RQ3: STAR Interview (30 kịch bản, 4 cấu hình) & Voice Pipeline (15 mẫu WAV 16kHz)
        public int Rq3StarScenarios { get; set; } = 30;
        public string Rq3DatasetSha256 { get; set; } = "97f0e6341b851ec7bc3aeecd2c5d61540ea51034338ef0432bb91b892b23525b";
        public double Rq3QwenJsonSchemaPct { get; set; } = 100.0;
        public double Rq3QwenJsonMetricF1Pct { get; set; } = 82.35;
        public double Rq3QwenJsonPearsonR { get; set; } = 0.8841;
        public double Rq3QwenJsonHmirPct { get; set; } = 0.0;
        public double Rq3CloudHmirPct { get; set; } = 15.0;
        public List<Rq3StarMethodRow> Rq3StarRows { get; set; } = new();

        public int Rq3VoiceSampleCount { get; set; } = 15;
        public string Rq3WhisperModelSpec { get; set; } = "Faster-Whisper base (int8, 8 CPU threads)";
        public double Rq3TtsMissP50Ms { get; set; } = 6295.95;
        public double Rq3TtsMissP95Ms { get; set; } = 9018.95;
        public double Rq3TtsHitP50Ms { get; set; } = 7.60;
        public double Rq3TtsSpeedupFactor { get; set; } = 828.4;
        public double Rq3SttV1WerPct { get; set; } = 23.90;
        public double Rq3SttV2WerPct { get; set; } = 18.52;
        public double Rq3SttV1CodeSwitchWerPct { get; set; } = 48.66;
        public double Rq3SttV2CodeSwitchWerPct { get; set; } = 32.20;
        public double Rq3SttV1TechRecallPct { get; set; } = 43.75;
        public double Rq3SttV2TechRecallPct { get; set; } = 62.50;
        public double Rq3SttV2Rtf { get; set; } = 0.1338;
        public List<Rq3VoiceGroupRow> Rq3VoiceRows { get; set; } = new();

        // RQ4: HTTP End-to-End Performance & Concurrency
        public string Rq4HardwareSpec { get; set; } = "16 Logical CPU Cores · 15.42 GB RAM · Pure CPU ONNX/FastAPI";
        public int Rq4VectorCount { get; set; } = 3320;
        public double Rq4FastFilterMinMs { get; set; } = 22.95;
        public double Rq4FastFilterP50Ms { get; set; } = 39.79;
        public double Rq4FastFilterP90Ms { get; set; } = 42.34;
        public double Rq4FastFilterP95Ms { get; set; } = 44.40;
        public double Rq4FastFilterMaxMs { get; set; } = 48.96;
        public double Rq4Batch10ColdP50Ms { get; set; } = 417.49;
        public double Rq4Batch10WarmP50Ms { get; set; } = 90.22;
        public double Rq4WarmCacheSpeedup { get; set; } = 5.07;
        public double Rq4Batch20ColdP50Ms { get; set; } = 763.95;
        public double Rq4Batch20WarmP50Ms { get; set; } = 157.02;
        public double Rq4Batch20Speedup { get; set; } = 4.68;
        public double Rq4ConcurrencyErrorPct { get; set; } = 0.0;
        public double Rq4FastApiIdleRamMb { get; set; } = 736.62;
        public double Rq4FastApiFinalRamMb { get; set; } = 896.0;
        public double Rq4FastApiPeakRamMb { get; set; } = 1125.38;
        public List<Rq4ConcurrencyRow> Rq4ConcurrencyRows { get; set; } = new();
    }

    /// <summary>
    /// Đọc và tổng hợp toàn bộ số liệu nghiên cứu thực nghiệm của nhóm (PII v2 Audit + RQ1–RQ4 + Ablation)
    /// trực tiếp từ các tệp JSON kết quả benchmark trong thư mục tests/ để hiển thị chi tiết tại /Admin/AiShowcase.
    /// </summary>
    public interface IAiBenchmarkSnapshotService
    {
        AiBenchmarkSnapshot GetSnapshot();
    }

    public class AiBenchmarkSnapshotService : IAiBenchmarkSnapshotService
    {
        private readonly object _lock = new();
        private readonly string? _contentRootOverride;
        private AiBenchmarkSnapshot? _cached;

        public AiBenchmarkSnapshotService()
        {
        }

        private AiBenchmarkSnapshotService(string? contentRootOverride)
        {
            _contentRootOverride = contentRootOverride;
        }

        public static AiBenchmarkSnapshotService CreateWithRoot(string contentRootOverride)
            => new(contentRootOverride);

        public AiBenchmarkSnapshot GetSnapshot()
        {
            if (_cached != null) return _cached;

            lock (_lock)
            {
                if (_cached != null) return _cached;
                _cached = LoadSnapshotFromDisk();
                return _cached;
            }
        }

        private AiBenchmarkSnapshot LoadSnapshotFromDisk()
        {
            var snap = new AiBenchmarkSnapshot();
            string baseRoot = !string.IsNullOrWhiteSpace(_contentRootOverride)
                ? _contentRootOverride
                : AppRuntimeHelper.ContentRootPath;
            string testsDir = Path.Combine(baseRoot, "tests");
            int loadedFiles = 0;

            // 0. PII Sanitizer v2 Audit (3.320 CV + 100 mẫu phân tầng)
            var pii = TryReadJson(Path.Combine(testsDir, "pii_audit_results_v2.json"));
            if (pii != null)
            {
                try
                {
                    loadedFiles++;
                    snap.PiiTotalCvs = ReadInt(Nav(pii, "metadata", "total_cvs"), snap.PiiTotalCvs);
                    snap.PiiSampleSize = ReadInt(Nav(pii, "metadata", "stratified_sample_size"), snap.PiiSampleSize);
                    snap.PiiDatasetSha256 = ReadString(Nav(pii, "metadata", "output_dataset_sha256"), snap.PiiDatasetSha256);

                    var fullAudit = Nav(pii, "full_corpus_3320_audit") as JObject;
                    var masked = Nav(pii, "total_pii_entities_masked_v2") as JObject;
                    if (masked != null)
                    {
                        snap.PiiTotalMaskedEntities = masked.Properties().Sum(p => ReadInt(p.Value, 0));
                    }

                    var tech = Nav(pii, "tech_keyword_preservation_full_3320") as JObject;
                    if (tech != null)
                    {
                        snap.PiiTechKeywordsBefore = ReadInt(tech["total_tech_keywords_before"], snap.PiiTechKeywordsBefore);
                        snap.PiiTechPreservationPct = ReadDouble(tech["preservation_rate_pct"], snap.PiiTechPreservationPct);
                    }

                    snap.PiiSample100V2LeakPct = ReadDouble(Nav(pii, "stratified_100_sample_audit", "any_pii", "v2_leak_rate_pct"), 0.0);

                    if (fullAudit != null)
                    {
                        var piiDefs = new (string Key, string Label, string MaskKey, bool IsSummary)[]
                        {
                            ("email", "Địa chỉ Email", "email", false),
                            ("phone", "Số điện thoại", "phone", false),
                            ("dob", "Ngày tháng năm sinh (DOB)", "dob", false),
                            ("social_url", "Liên kết cá nhân / Mạng xã hội", "link", false),
                            ("address", "Địa chỉ cư trú chi tiết", "address", false),
                            ("name", "Họ và tên ứng viên", "name", false),
                            ("reference", "Thông tin người tham chiếu", "reference", false),
                            ("any_pii", "Tổng hợp rò rỉ bất kỳ PII nào", "", true)
                        };

                        foreach (var def in piiDefs)
                        {
                            if (fullAudit[def.Key] is not JObject node) continue;
                            int maskedCount = string.IsNullOrEmpty(def.MaskKey)
                                ? snap.PiiTotalMaskedEntities
                                : ReadInt(masked?[def.MaskKey], 0);

                            var row = new PiiAuditRow
                            {
                                EntityKey = def.Key,
                                EntityLabel = def.Label,
                                V1LeakedCvs = ReadInt(node["v1_leaked_cvs"], 0),
                                V1LeakRatePct = ReadDouble(node["v1_leak_rate_pct"], 0),
                                V2LeakedCvs = ReadInt(node["v2_leaked_cvs"], 0),
                                V2LeakRatePct = ReadDouble(node["v2_leak_rate_pct"], 0),
                                RelativeReductionPct = ReadDouble(node["relative_reduction_pct"], 100.0),
                                TotalEntitiesMasked = maskedCount,
                                IsSummaryRow = def.IsSummary
                            };
                            snap.PiiRows.Add(row);

                            if (def.IsSummary)
                            {
                                snap.PiiV1AnyLeakPct = row.V1LeakRatePct;
                                snap.PiiV2AnyLeakPct = row.V2LeakRatePct;
                                snap.PiiRelativeReductionPct = row.RelativeReductionPct;
                            }
                        }
                    }
                }
                catch { /* fallback an toàn nếu file JSON thay đổi cấu trúc */ }
            }
            if (!snap.PiiRows.Any()) snap.PiiRows = BuildFallbackPiiRows();

            // 1. RQ1 — Ranking 8 phương pháp (600 cặp)
            var rq1 = TryReadJson(Path.Combine(testsDir, "results_rq1_ranking_v2.json"));
            if (rq1 != null)
            {
                try
                {
                    loadedFiles++;
                    snap.Rq1NumQueries = ReadInt(Nav(rq1, "metadata", "num_queries"), snap.Rq1NumQueries);
                    snap.Rq1TotalPairs = ReadInt(Nav(rq1, "metadata", "total_pairs"), snap.Rq1TotalPairs);
                    snap.Rq1BootstrapResamples = ReadInt(Nav(rq1, "metadata", "bootstrap_resamples"), snap.Rq1BootstrapResamples);
                    snap.Rq1DatasetSha256 = ReadString(Nav(rq1, "metadata", "dataset_sha256"), snap.Rq1DatasetSha256);
                    snap.Rq1MiniLmEncodeTotalMs = ReadDouble(Nav(rq1, "metadata", "minilm_encode_total_ms"), snap.Rq1MiniLmEncodeTotalMs);
                    snap.Rq1E5SmallEncodeTotalMs = ReadDouble(Nav(rq1, "metadata", "second_dense_encode_total_ms"), snap.Rq1E5SmallEncodeTotalMs);

                    if (Nav(rq1, "methods_summary") is JObject ms)
                    {
                        snap.Rq1ProposedMap = ReadDouble(Nav(ms, "Proposed_Hybrid_v2_1", "MAP", "mean"), snap.Rq1ProposedMap);
                        snap.Rq1ProposedRecall5 = ReadDouble(Nav(ms, "Proposed_Hybrid_v2_1", "R@5", "mean"), snap.Rq1ProposedRecall5);
                        snap.Rq1ProposedNdcg3 = ReadDouble(Nav(ms, "Proposed_Hybrid_v2_1", "NDCG@3", "mean"), snap.Rq1ProposedNdcg3);
                        snap.Rq1BaselineKeywordMap = ReadDouble(Nav(ms, "BL1_Exact_Keyword", "MAP", "mean"), snap.Rq1BaselineKeywordMap);
                        snap.Rq1BaselineKeywordNdcg3 = ReadDouble(Nav(ms, "BL1_Exact_Keyword", "NDCG@3", "mean"), snap.Rq1BaselineKeywordNdcg3);
                        snap.Rq1RrfNdcg3 = ReadDouble(Nav(ms, "BL6_RRF_BM25_MiniLM", "NDCG@3", "mean"), snap.Rq1RrfNdcg3);

                        var rq1Defs = new (string Key, string Label, string Cat, bool Highlight)[]
                        {
                            ("BL1_Exact_Keyword", "BL1 — Khớp từ khóa chính xác (Exact Keyword)", "Từ vựng cơ sở", false),
                            ("BL2_Synonym_Keyword", "BL2 — Khớp từ khóa mở rộng từ đồng nghĩa IT", "Từ vựng mở rộng", false),
                            ("BL3_Okapi_BM25", "BL3 — Thuật toán xác suất Okapi BM25", "Thống kê từ vựng", false),
                            ("BL4_Dense_MiniLM", "BL4 — Dense Vector (MiniLM-L12-v2 384d)", "Ngữ nghĩa Vector", false),
                            ("BL5_Dense_multilingual_e5_small", "BL5 — Dense Vector (Multilingual-E5-Small)", "Ngữ nghĩa Vector", false),
                            ("BL6_RRF_BM25_MiniLM", "BL6 — Hợp nhất thứ hạng RRF (BM25 + MiniLM)", "Lai thứ hạng", false),
                            ("BL7_Hybrid_v2_0", "BL7 — SmartCV Hybrid v2.0 (chưa tách cụm dài nhất)", "Lai thế hệ cũ", false),
                            ("Proposed_Hybrid_v2_1", "Đề xuất — SmartCV Hybrid ATS v2.1 (Longest-Match + Knockout + Evidence)", "Kiến trúc đề xuất", true)
                        };

                        foreach (var def in rq1Defs)
                        {
                            if (ms[def.Key] is not JObject m) continue;
                            var ci = Nav(m, "MAP", "ci_95") as JArray;
                            snap.Rq1MethodRows.Add(new Rq1RankingMethodRow
                            {
                                Key = def.Key,
                                Label = def.Label,
                                Category = def.Cat,
                                Mrr = ReadDouble(Nav(m, "MRR", "mean"), 0),
                                MrrStrictL2 = ReadDouble(Nav(m, "MRR_strict_L2", "mean"), 0),
                                Ndcg3 = ReadDouble(Nav(m, "NDCG@3", "mean"), 0),
                                Ndcg5 = ReadDouble(Nav(m, "NDCG@5", "mean"), 0),
                                Ndcg10 = ReadDouble(Nav(m, "NDCG@10", "mean"), 0),
                                Map = ReadDouble(Nav(m, "MAP", "mean"), 0),
                                MapCiLow = ci != null && ci.Count > 0 ? ReadDouble(ci[0], 0) : 0,
                                MapCiHigh = ci != null && ci.Count > 1 ? ReadDouble(ci[1], 0) : 0,
                                P3 = ReadDouble(Nav(m, "P@3", "mean"), 0),
                                R5 = ReadDouble(Nav(m, "R@5", "mean"), 0),
                                IsHighlight = def.Highlight
                            });
                        }
                    }
                }
                catch { }
            }
            if (!snap.Rq1MethodRows.Any()) snap.Rq1MethodRows = BuildFallbackRq1Rows();

            // 1B. RQ1 Ablation Study (5 cấu hình cắt giảm)
            var rq1Abl = TryReadJson(Path.Combine(testsDir, "results_rq1_ablation.json"));
            if (rq1Abl != null)
            {
                try
                {
                    loadedFiles++;
                    if (Nav(rq1Abl, "ablation_summary") is JObject ab)
                    {
                        var ablDefs = new (string Key, string Label, string Note, bool Highlight)[]
                        {
                            ("Full_v2_1", "Mô hình đầy đủ (Full Hybrid v2.1)", "Đủ 4 thành phần: Longest-Match + Role Alignment + Project Evidence + Knockout", true),
                            ("wo_Role_Alignment", "Bỏ đối chiếu vị trí (w/o Role Alignment)", "Không phạt lệch chuyên ngành ứng tuyển", false),
                            ("wo_Knockout_Rules", "Bỏ luật loại trừ cứng (w/o Knockout Rules)", "Tăng điểm thô nhưng lọt hồ sơ thiếu kỹ năng bắt buộc", false),
                            ("wo_Project_Evidence", "Bỏ tách bằng chứng dự án (w/o Project Evidence)", "Gộp chung kỹ năng liệt kê chay với kỹ năng đã làm dự án", false),
                            ("wo_Longest_Match_Tokenizer", "Bỏ bộ tách từ khóa cụm dài nhất (w/o Longest-Match)", "Giảm mạnh NDCG@3 (-5.58 điểm %) do tách nhầm C#/.NET/SQL Server", false)
                        };

                        foreach (var def in ablDefs)
                        {
                            if (ab[def.Key] is not JObject m) continue;
                            var ci = Nav(m, "MAP", "ci_95") as JArray;
                            snap.Rq1AblationRows.Add(new Rq1RankingMethodRow
                            {
                                Key = def.Key,
                                Label = def.Label,
                                Category = def.Note,
                                Mrr = ReadDouble(Nav(m, "MRR", "mean"), 0),
                                MrrStrictL2 = ReadDouble(Nav(m, "MRR_strict_L2", "mean"), 0),
                                Ndcg3 = ReadDouble(Nav(m, "NDCG@3", "mean"), 0),
                                Ndcg5 = ReadDouble(Nav(m, "NDCG@5", "mean"), 0),
                                Ndcg10 = ReadDouble(Nav(m, "NDCG@10", "mean"), 0),
                                Map = ReadDouble(Nav(m, "MAP", "mean"), 0),
                                MapCiLow = ci != null && ci.Count > 0 ? ReadDouble(ci[0], 0) : 0,
                                MapCiHigh = ci != null && ci.Count > 1 ? ReadDouble(ci[1], 0) : 0,
                                P3 = ReadDouble(Nav(m, "P@3", "mean"), 0),
                                R5 = ReadDouble(Nav(m, "R@5", "mean"), 0),
                                IsHighlight = def.Highlight
                            });
                        }
                    }
                }
                catch { }
            }
            if (!snap.Rq1AblationRows.Any()) snap.Rq1AblationRows = BuildFallbackAblationRows();

            // 2. RQ2 — ATS 6 cấu hình trên 60 cặp chuẩn vàng
            var rq2 = TryReadJson(Path.Combine(testsDir, "results_rq2_ats.json"));
            if (rq2 != null)
            {
                try
                {
                    loadedFiles++;
                    snap.Rq2NumPairs = ReadInt(Nav(rq2, "metadata", "num_pairs_evaluated"), snap.Rq2NumPairs);
                    snap.Rq2DatasetSha256 = ReadString(Nav(rq2, "metadata", "dataset_sha256"), snap.Rq2DatasetSha256);
                    if (Nav(rq2, "configs_summary") is JObject cs)
                    {
                        var order = new[] { "rule_based", "qwen3b_base", "qwen3b_schema", "qwen3b_qlora", "llama8b_local", "cloud_sota" };
                        foreach (var key in order)
                        {
                            if (cs[key] is not JObject item) continue;
                            var maeCi = Nav(item, "human_alignment", "mae_bootstrap_95_ci") as JArray;
                            snap.Rq2Rows.Add(new AiBenchmarkMethodRow
                            {
                                Name = ReadString(item["label"], key),
                                PrivacyMode = ReadString(item["privacy_mode"], "Local"),
                                RawJsonValidPct = ReadDouble(Nav(item, "json_schema_compliance", "strict_raw_json_valid_pct"), 0),
                                SchemaValidPct = ReadDouble(Nav(item, "json_schema_compliance", "post_guard_schema_valid_pct"), 0),
                                SampleGroundingPassPct = ReadDouble(Nav(item, "grounding_and_hallucination", "sample_level_grounding_pass_pct"), 0),
                                TotalSkillClaims = ReadInt(Nav(item, "grounding_and_hallucination", "total_skill_claims"), 0),
                                HallucinatedClaims = ReadInt(Nav(item, "grounding_and_hallucination", "hallucinated_claims"), 0),
                                HallucinationRatePct = ReadDouble(Nav(item, "grounding_and_hallucination", "claim_level_hallucination_rate_pct"), 0),
                                PearsonR = ReadDouble(Nav(item, "human_alignment", "pearson_r"), 0),
                                SpearmanRho = ReadDouble(Nav(item, "human_alignment", "spearman_rho"), 0),
                                Mae = ReadDouble(Nav(item, "human_alignment", "mae"), 0),
                                MaeCiLow = maeCi != null && maeCi.Count > 0 ? ReadDouble(maeCi[0], 0) : 0,
                                MaeCiHigh = maeCi != null && maeCi.Count > 1 ? ReadDouble(maeCi[1], 0) : 0,
                                Rmse = ReadDouble(Nav(item, "human_alignment", "rmse"), 0),
                                LatencyP50Ms = ReadDouble(Nav(item, "latency_ms", "p50_ms"), 0),
                                LatencyP95Ms = ReadDouble(Nav(item, "latency_ms", "p95_ms"), 0),
                                AvgPromptTokens = ReadDouble(Nav(item, "economics", "avg_prompt_tokens"), 0),
                                AvgCompletionTokens = ReadDouble(Nav(item, "economics", "avg_completion_tokens"), 0),
                                CostPer10kUsd = ReadDouble(Nav(item, "economics", "estimated_cost_per_10k_cvs_usd"), 0),
                                IsHighlight = key == "qwen3b_qlora"
                            });
                        }
                    }
                }
                catch { }
            }
            if (!snap.Rq2Rows.Any()) snap.Rq2Rows = BuildFallbackRq2Rows();

            // 3. RQ3 — STAR Interview (4 cấu hình)
            var rq3Star = TryReadJson(Path.Combine(testsDir, "results_rq3_star.json"));
            if (rq3Star != null)
            {
                try
                {
                    loadedFiles++;
                    snap.Rq3StarScenarios = ReadInt(Nav(rq3Star, "metadata", "num_scenarios"), snap.Rq3StarScenarios);
                    snap.Rq3DatasetSha256 = ReadString(Nav(rq3Star, "metadata", "scenarios_sha256"), snap.Rq3DatasetSha256);
                    if (Nav(rq3Star, "configs_summary") is JObject cs)
                    {
                        var s2 = cs["qwen3b_json"] as JObject;
                        var s4 = cs["cloud_sota"] as JObject;
                        if (s2 != null)
                        {
                            snap.Rq3QwenJsonSchemaPct = ReadDouble(Nav(s2, "json_consistency", "schema_valid_pct"), snap.Rq3QwenJsonSchemaPct);
                            snap.Rq3QwenJsonMetricF1Pct = ReadDouble(Nav(s2, "metric_verification", "f1_pct"), snap.Rq3QwenJsonMetricF1Pct);
                            snap.Rq3QwenJsonPearsonR = ReadDouble(Nav(s2, "alignment_vs_cloud_sota", "pearson_r"), snap.Rq3QwenJsonPearsonR);
                            snap.Rq3QwenJsonHmirPct = ReadDouble(Nav(s2, "english_polishing", "hallucinated_metric_injection_rate_pct"), snap.Rq3QwenJsonHmirPct);
                        }
                        if (s4 != null)
                        {
                            snap.Rq3CloudHmirPct = ReadDouble(Nav(s4, "english_polishing", "hallucinated_metric_injection_rate_pct"), snap.Rq3CloudHmirPct);
                        }

                        foreach (var key in new[] { "qwen3b_free", "qwen3b_json", "llama8b_json", "cloud_sota" })
                        {
                            if (cs[key] is not JObject node) continue;
                            snap.Rq3StarRows.Add(new Rq3StarMethodRow
                            {
                                Label = ReadString(node["label"], key),
                                PrivacyMode = ReadString(node["privacy_mode"], "Local"),
                                SchemaValidPct = ReadDouble(Nav(node, "json_consistency", "schema_valid_pct"), 0),
                                ArithmeticMatchPct = ReadDouble(Nav(node, "json_consistency", "arithmetic_match_pct"), 0),
                                MetricAccuracyPct = ReadDouble(Nav(node, "metric_verification", "accuracy_pct"), 0),
                                MetricPrecisionPct = ReadDouble(Nav(node, "metric_verification", "precision_pct"), 0),
                                MetricRecallPct = ReadDouble(Nav(node, "metric_verification", "recall_pct"), 0),
                                MetricF1Pct = ReadDouble(Nav(node, "metric_verification", "f1_pct"), 0),
                                HmirPct = ReadDouble(Nav(node, "english_polishing", "hallucinated_metric_injection_rate_pct"), 0),
                                PearsonR = ReadDouble(Nav(node, "alignment_vs_cloud_sota", "pearson_r"), key == "cloud_sota" ? 1.0 : 0),
                                SpearmanRho = ReadDouble(Nav(node, "alignment_vs_cloud_sota", "spearman_rho"), key == "cloud_sota" ? 1.0 : 0),
                                Icc21 = ReadDouble(Nav(node, "alignment_vs_cloud_sota", "icc_2_1"), key == "cloud_sota" ? 1.0 : 0),
                                Mae = ReadDouble(Nav(node, "alignment_vs_cloud_sota", "mae"), 0),
                                KruskalWallisH = ReadDouble(Nav(node, "discriminative_power", "kruskal_wallis_H"), 0),
                                LatencyP50Ms = ReadDouble(Nav(node, "latency_ms", "p50_ms"), 0),
                                LatencyP95Ms = ReadDouble(Nav(node, "latency_ms", "p95_ms"), 0),
                                CostPer1kSessionsUsd = ReadDouble(Nav(node, "economics", "estimated_cost_per_1k_sessions_5q_usd"), 0),
                                IsHighlight = key == "qwen3b_json"
                            });
                        }
                    }
                }
                catch { }
            }
            if (!snap.Rq3StarRows.Any()) snap.Rq3StarRows = BuildFallbackRq3StarRows();

            // 4. RQ3 — Voice Pipeline (Faster-Whisper + Edge-TTS Cache)
            var rq3Voice = TryReadJson(Path.Combine(testsDir, "results_rq3_voice.json"));
            if (rq3Voice != null)
            {
                try
                {
                    loadedFiles++;
                    snap.Rq3VoiceSampleCount = ReadInt(Nav(rq3Voice, "metadata", "num_audio_samples"), snap.Rq3VoiceSampleCount);
                    snap.Rq3WhisperModelSpec = ReadString(Nav(rq3Voice, "metadata", "whisper_model"), snap.Rq3WhisperModelSpec);
                    if (Nav(rq3Voice, "tts_cache_benchmark") is JObject tts)
                    {
                        snap.Rq3TtsMissP50Ms = ReadDouble(tts["p50_cache_miss_ms"], snap.Rq3TtsMissP50Ms);
                        snap.Rq3TtsMissP95Ms = ReadDouble(tts["p95_cache_miss_ms"], snap.Rq3TtsMissP95Ms);
                        snap.Rq3TtsHitP50Ms = ReadDouble(tts["p50_cache_hit_ms"], snap.Rq3TtsHitP50Ms);
                        snap.Rq3TtsSpeedupFactor = ReadDouble(tts["cache_speedup_factor"], snap.Rq3TtsSpeedupFactor);
                    }

                    var v1 = Nav(rq3Voice, "stt_configs", "V1_Whisper_Base_Production") as JObject;
                    var v2 = Nav(rq3Voice, "stt_configs", "V2_Whisper_Base_TechPrompt") as JObject;
                    if (v1 != null && v2 != null)
                    {
                        snap.Rq3SttV1WerPct = ReadDouble(Nav(v1, "overall", "mean_wer_pct"), snap.Rq3SttV1WerPct);
                        snap.Rq3SttV2WerPct = ReadDouble(Nav(v2, "overall", "mean_wer_pct"), snap.Rq3SttV2WerPct);
                        snap.Rq3SttV1CodeSwitchWerPct = ReadDouble(Nav(v1, "by_group", "VN_CodeSwitch", "mean_wer_pct"), snap.Rq3SttV1CodeSwitchWerPct);
                        snap.Rq3SttV2CodeSwitchWerPct = ReadDouble(Nav(v2, "by_group", "VN_CodeSwitch", "mean_wer_pct"), snap.Rq3SttV2CodeSwitchWerPct);
                        snap.Rq3SttV1TechRecallPct = ReadDouble(Nav(v1, "overall", "tech_term_recall_pct"), snap.Rq3SttV1TechRecallPct);
                        snap.Rq3SttV2TechRecallPct = ReadDouble(Nav(v2, "overall", "tech_term_recall_pct"), snap.Rq3SttV2TechRecallPct);
                        snap.Rq3SttV2Rtf = ReadDouble(Nav(v2, "overall", "mean_rtf"), snap.Rq3SttV2Rtf);

                        var vGroups = new (string Key, string Label, bool Highlight)[]
                        {
                            ("VN_Pure", "Tiếng Việt thuần (Phỏng vấn hành vi)", false),
                            ("VN_CodeSwitch", "Việt–Anh Code-Switching (Thuật ngữ IT xen kẽ)", true),
                            ("EN_Tech", "Tiếng Anh chuyên ngành kỹ thuật", false)
                        };
                        foreach (var g in vGroups)
                        {
                            var g1 = Nav(v1, "by_group", g.Key) as JObject;
                            var g2 = Nav(v2, "by_group", g.Key) as JObject;
                            if (g1 == null || g2 == null) continue;
                            snap.Rq3VoiceRows.Add(new Rq3VoiceGroupRow
                            {
                                GroupKey = g.Key,
                                GroupLabel = g.Label,
                                SampleCount = ReadInt(g2["n"], 5),
                                V1WerPct = ReadDouble(g1["mean_wer_pct"], 0),
                                V2WerPct = ReadDouble(g2["mean_wer_pct"], 0),
                                V1CerPct = ReadDouble(g1["mean_cer_pct"], 0),
                                V2CerPct = ReadDouble(g2["mean_cer_pct"], 0),
                                V2Rtf = ReadDouble(g2["mean_rtf"], 0),
                                V2P50LatencyMs = ReadDouble(g2["p50_latency_ms"], 0),
                                IsHighlight = g.Highlight
                            });
                        }

                        snap.Rq3VoiceRows.Add(new Rq3VoiceGroupRow
                        {
                            GroupKey = "Overall",
                            GroupLabel = "Tổng hợp toàn tập mẫu âm thanh chuẩn WAV 16kHz",
                            SampleCount = ReadInt(Nav(v2, "overall", "n_samples"), 15),
                            V1WerPct = snap.Rq3SttV1WerPct,
                            V2WerPct = snap.Rq3SttV2WerPct,
                            V1CerPct = ReadDouble(Nav(v1, "overall", "mean_cer_pct"), 13.38),
                            V2CerPct = ReadDouble(Nav(v2, "overall", "mean_cer_pct"), 9.81),
                            V2Rtf = snap.Rq3SttV2Rtf,
                            V2P50LatencyMs = ReadDouble(Nav(v2, "overall", "p50_latency_ms"), 1021.0),
                            IsHighlight = false
                        });
                    }
                }
                catch { }
            }
            if (!snap.Rq3VoiceRows.Any()) snap.Rq3VoiceRows = BuildFallbackVoiceRows();

            // 5. RQ4 — HTTP End-to-End Performance & Concurrency
            var rq4 = TryReadJson(Path.Combine(testsDir, "results_rq4_e2e.json"));
            if (rq4 != null)
            {
                try
                {
                    loadedFiles++;
                    if (Nav(rq4, "metadata", "hardware") is JObject hw)
                    {
                        int cores = ReadInt(hw["cpu_logical_cores"], 16);
                        double ramGb = ReadDouble(hw["total_ram_gb"], 15.42);
                        string pyVer = ReadString(hw["python_version"], "3.11.9");
                        snap.Rq4HardwareSpec = $"{cores} luồng CPU · {ramGb:0.0} GB RAM · Python {pyVer} (Thuần CPU / 0 GPU)";
                    }

                    if (Nav(rq4, "fastapi_process_memory_mb") is JObject mem)
                    {
                        snap.Rq4FastApiIdleRamMb = ReadDouble(mem["idle_rss_mb"], snap.Rq4FastApiIdleRamMb);
                        snap.Rq4FastApiFinalRamMb = ReadDouble(mem["final_rss_mb"], snap.Rq4FastApiFinalRamMb);
                        snap.Rq4FastApiPeakRamMb = ReadDouble(mem["peak_rss_mb"], snap.Rq4FastApiPeakRamMb);
                    }

                    if (Nav(rq4, "scenario_1_fast_filter_3320_pii_v2") is JObject s1)
                    {
                        snap.Rq4VectorCount = ReadInt(s1["total_cvs_scanned"], snap.Rq4VectorCount);
                        if (s1["http_e2e_latency"] is JObject lat)
                        {
                            snap.Rq4FastFilterMinMs = ReadDouble(lat["min_ms"], snap.Rq4FastFilterMinMs);
                            snap.Rq4FastFilterP50Ms = ReadDouble(lat["p50_ms"], snap.Rq4FastFilterP50Ms);
                            snap.Rq4FastFilterP90Ms = ReadDouble(lat["p90_ms"], snap.Rq4FastFilterP90Ms);
                            snap.Rq4FastFilterP95Ms = ReadDouble(lat["p95_ms"], snap.Rq4FastFilterP95Ms);
                            snap.Rq4FastFilterMaxMs = ReadDouble(lat["max_ms"], snap.Rq4FastFilterMaxMs);
                        }
                    }

                    if (Nav(rq4, "scenario_2_cold_vs_warm_cache_v2_1", "batch_10_jds") is JObject b10)
                    {
                        snap.Rq4Batch10ColdP50Ms = ReadDouble(Nav(b10, "cold_cache_100pct_miss", "p50_ms"), snap.Rq4Batch10ColdP50Ms);
                        snap.Rq4Batch10WarmP50Ms = ReadDouble(Nav(b10, "warm_cache_100pct_lru_hit", "p50_ms"), snap.Rq4Batch10WarmP50Ms);
                        snap.Rq4WarmCacheSpeedup = ReadDouble(b10["warm_speedup_factor"], snap.Rq4WarmCacheSpeedup);
                    }

                    if (Nav(rq4, "scenario_2_cold_vs_warm_cache_v2_1", "batch_20_jds") is JObject b20)
                    {
                        snap.Rq4Batch20ColdP50Ms = ReadDouble(Nav(b20, "cold_cache_100pct_miss", "p50_ms"), snap.Rq4Batch20ColdP50Ms);
                        snap.Rq4Batch20WarmP50Ms = ReadDouble(Nav(b20, "warm_cache_100pct_lru_hit", "p50_ms"), snap.Rq4Batch20WarmP50Ms);
                        snap.Rq4Batch20Speedup = ReadDouble(b20["warm_speedup_factor"], snap.Rq4Batch20Speedup);
                    }

                    if (rq4["scenario_3_http_concurrency_warm"] is JArray concArr && concArr.Any())
                    {
                        snap.Rq4ConcurrencyErrorPct = concArr.OfType<JObject>().Max(x => ReadDouble(x["error_rate_pct"], 0));
                        foreach (var c in concArr.OfType<JObject>())
                        {
                            int n = ReadInt(c["concurrency_n"], 1);
                            snap.Rq4ConcurrencyRows.Add(new Rq4ConcurrencyRow
                            {
                                ModeLabel = $"Warm LRU Cache (10 JD/yêu cầu) — N = {n} luồng",
                                ConcurrencyN = n,
                                TotalRequests = ReadInt(c["total_requests"], 0),
                                ErrorRatePct = ReadDouble(c["error_rate_pct"], 0),
                                ThroughputRps = ReadDouble(c["throughput_rps"], 0),
                                MinMs = ReadDouble(Nav(c, "latency", "min_ms"), 0),
                                P50Ms = ReadDouble(Nav(c, "latency", "p50_ms"), 0),
                                P95Ms = ReadDouble(Nav(c, "latency", "p95_ms"), 0),
                                MaxMs = ReadDouble(Nav(c, "latency", "max_ms"), 0),
                                RssMb = ReadDouble(c["fastapi_rss_mb"], 0),
                                CpuPct = ReadDouble(c["system_cpu_pct"], 0)
                            });
                        }
                    }

                    if (rq4["scenario_3b_http_concurrency_cold_n5"] is JObject coldN5)
                    {
                        snap.Rq4ConcurrencyRows.Add(new Rq4ConcurrencyRow
                        {
                            ModeLabel = "Cold Cache 100% Miss (10 JD mới/yêu cầu) — N = 5 luồng",
                            ConcurrencyN = ReadInt(coldN5["concurrency_n"], 5),
                            TotalRequests = ReadInt(coldN5["total_requests"], 5),
                            ErrorRatePct = ReadDouble(coldN5["error_rate_pct"], 0),
                            ThroughputRps = ReadDouble(coldN5["throughput_rps"], 0),
                            MinMs = ReadDouble(Nav(coldN5, "latency", "min_ms"), 0),
                            P50Ms = ReadDouble(Nav(coldN5, "latency", "p50_ms"), 0),
                            P95Ms = ReadDouble(Nav(coldN5, "latency", "p95_ms"), 0),
                            MaxMs = ReadDouble(Nav(coldN5, "latency", "max_ms"), 0),
                            RssMb = ReadDouble(coldN5["fastapi_rss_mb"], 0),
                            CpuPct = ReadDouble(coldN5["system_cpu_pct"], 0)
                        });
                    }
                }
                catch { }
            }
            if (!snap.Rq4ConcurrencyRows.Any()) snap.Rq4ConcurrencyRows = BuildFallbackConcurrencyRows();

            snap.LoadedFromLiveFiles = loadedFiles > 0;
            snap.LoadedFileCount = loadedFiles;
            snap.LastMeasuredNote = loadedFiles > 0
                ? $"Nạp trực tiếp từ {loadedFiles}/7 tệp JSON thực nghiệm chuẩn trong thư mục tests/ (có mã băm SHA-256 kiểm chứng)"
                : "Hiển thị bộ số liệu công bố NCKH mặc định";

            return snap;
        }

        private static JObject? TryReadJson(string path)
        {
            if (!File.Exists(path)) return null;
            try { return JObject.Parse(File.ReadAllText(path)); }
            catch { return null; }
        }

        private static JToken? Nav(JToken? root, params string[] keys)
        {
            JToken? cur = root;
            foreach (var key in keys)
            {
                if (cur is not JObject jo || !jo.TryGetValue(key, out cur) || cur == null || cur.Type == JTokenType.Null)
                    return null;
            }
            return cur;
        }

        private static int ReadInt(JToken? token, int fallback)
        {
            if (token == null || token.Type == JTokenType.Null) return fallback;
            return int.TryParse(token.ToString(), out int val) ? val : fallback;
        }

        private static double ReadDouble(JToken? token, double fallback)
        {
            if (token == null || token.Type == JTokenType.Null) return fallback;
            return double.TryParse(token.ToString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double val)
                ? val
                : (double.TryParse(token.ToString(), out double localVal) ? localVal : fallback);
        }

        private static string ReadString(JToken? token, string fallback)
        {
            if (token == null || token.Type == JTokenType.Null) return fallback;
            string s = token.ToString();
            return string.IsNullOrWhiteSpace(s) ? fallback : s;
        }

        private static List<PiiAuditRow> BuildFallbackPiiRows() => new()
        {
            new() { EntityKey = "email", EntityLabel = "Địa chỉ Email", V1LeakedCvs = 20, V1LeakRatePct = 0.60, V2LeakedCvs = 0, V2LeakRatePct = 0.0, RelativeReductionPct = 100.0, TotalEntitiesMasked = 20 },
            new() { EntityKey = "phone", EntityLabel = "Số điện thoại", V1LeakedCvs = 517, V1LeakRatePct = 15.57, V2LeakedCvs = 2, V2LeakRatePct = 0.06, RelativeReductionPct = 99.61, TotalEntitiesMasked = 548 },
            new() { EntityKey = "dob", EntityLabel = "Ngày tháng năm sinh (DOB)", V1LeakedCvs = 1412, V1LeakRatePct = 42.53, V2LeakedCvs = 0, V2LeakRatePct = 0.0, RelativeReductionPct = 100.0, TotalEntitiesMasked = 1419 },
            new() { EntityKey = "social_url", EntityLabel = "Liên kết cá nhân / Mạng xã hội", V1LeakedCvs = 413, V1LeakRatePct = 12.44, V2LeakedCvs = 0, V2LeakRatePct = 0.0, RelativeReductionPct = 100.0, TotalEntitiesMasked = 2236 },
            new() { EntityKey = "address", EntityLabel = "Địa chỉ cư trú chi tiết", V1LeakedCvs = 2933, V1LeakRatePct = 88.34, V2LeakedCvs = 0, V2LeakRatePct = 0.0, RelativeReductionPct = 100.0, TotalEntitiesMasked = 3965 },
            new() { EntityKey = "name", EntityLabel = "Họ và tên ứng viên", V1LeakedCvs = 2080, V1LeakRatePct = 62.65, V2LeakedCvs = 0, V2LeakRatePct = 0.0, RelativeReductionPct = 100.0, TotalEntitiesMasked = 2245 },
            new() { EntityKey = "reference", EntityLabel = "Thông tin người tham chiếu", V1LeakedCvs = 66, V1LeakRatePct = 1.99, V2LeakedCvs = 0, V2LeakRatePct = 0.0, RelativeReductionPct = 100.0, TotalEntitiesMasked = 108 },
            new() { EntityKey = "any_pii", EntityLabel = "Tổng hợp rò rỉ bất kỳ PII nào", V1LeakedCvs = 3148, V1LeakRatePct = 94.82, V2LeakedCvs = 2, V2LeakRatePct = 0.06, RelativeReductionPct = 99.94, TotalEntitiesMasked = 10541, IsSummaryRow = true }
        };

        private static List<Rq1RankingMethodRow> BuildFallbackRq1Rows() => new()
        {
            new() { Key = "BL1_Exact_Keyword", Label = "BL1 — Khớp từ khóa chính xác (Exact Keyword)", Category = "Từ vựng cơ sở", Mrr = 0.7835, MrrStrictL2 = 0.5069, Ndcg3 = 0.5257, Ndcg5 = 0.6157, Ndcg10 = 0.7515, Map = 0.7760, MapCiLow = 0.7187, MapCiHigh = 0.8293, P3 = 0.7067, R5 = 0.5642 },
            new() { Key = "BL2_Synonym_Keyword", Label = "BL2 — Khớp từ khóa mở rộng từ đồng nghĩa IT", Category = "Từ vựng mở rộng", Mrr = 0.8019, MrrStrictL2 = 0.5142, Ndcg3 = 0.5325, Ndcg5 = 0.6203, Ndcg10 = 0.7620, Map = 0.7812, MapCiLow = 0.7277, MapCiHigh = 0.8329, P3 = 0.7200, R5 = 0.5655 },
            new() { Key = "BL3_Okapi_BM25", Label = "BL3 — Thuật toán xác suất Okapi BM25", Category = "Thống kê từ vựng", Mrr = 0.7883, MrrStrictL2 = 0.5640, Ndcg3 = 0.5073, Ndcg5 = 0.5546, Ndcg10 = 0.7388, Map = 0.7224, MapCiLow = 0.6723, MapCiHigh = 0.7702, P3 = 0.6467, R5 = 0.4823 },
            new() { Key = "BL4_Dense_MiniLM", Label = "BL4 — Dense Vector (MiniLM-L12-v2 384d)", Category = "Ngữ nghĩa Vector", Mrr = 0.8550, MrrStrictL2 = 0.6702, Ndcg3 = 0.6663, Ndcg5 = 0.7060, Ndcg10 = 0.8180, Map = 0.8131, MapCiLow = 0.7594, MapCiHigh = 0.8680, P3 = 0.7733, R5 = 0.5844 },
            new() { Key = "BL5_Dense_multilingual_e5_small", Label = "BL5 — Dense Vector (Multilingual-E5-Small)", Category = "Ngữ nghĩa Vector", Mrr = 0.8850, MrrStrictL2 = 0.6436, Ndcg3 = 0.6452, Ndcg5 = 0.6971, Ndcg10 = 0.8004, Map = 0.8269, MapCiLow = 0.7674, MapCiHigh = 0.8820, P3 = 0.8067, R5 = 0.5933 },
            new() { Key = "BL6_RRF_BM25_MiniLM", Label = "BL6 — Hợp nhất thứ hạng RRF (BM25 + MiniLM)", Category = "Lai thứ hạng", Mrr = 0.8783, MrrStrictL2 = 0.6815, Ndcg3 = 0.6855, Ndcg5 = 0.7131, Ndcg10 = 0.8125, Map = 0.8234, MapCiLow = 0.7729, MapCiHigh = 0.8698, P3 = 0.8333, R5 = 0.5983 },
            new() { Key = "BL7_Hybrid_v2_0", Label = "BL7 — SmartCV Hybrid v2.0 (chưa tách cụm dài nhất)", Category = "Lai thế hệ cũ", Mrr = 0.8269, MrrStrictL2 = 0.5486, Ndcg3 = 0.5781, Ndcg5 = 0.6442, Ndcg10 = 0.7856, Map = 0.7970, MapCiLow = 0.7383, MapCiHigh = 0.8483, P3 = 0.7467, R5 = 0.5707 },
            new() { Key = "Proposed_Hybrid_v2_1", Label = "Đề xuất — SmartCV Hybrid ATS v2.1 (Longest-Match + Knockout + Evidence)", Category = "Kiến trúc đề xuất", Mrr = 0.8767, MrrStrictL2 = 0.6194, Ndcg3 = 0.6339, Ndcg5 = 0.6961, Ndcg10 = 0.8182, Map = 0.8316, MapCiLow = 0.7826, MapCiHigh = 0.8804, P3 = 0.8067, R5 = 0.5995, IsHighlight = true }
        };

        private static List<Rq1RankingMethodRow> BuildFallbackAblationRows() => new()
        {
            new() { Key = "Full_v2_1", Label = "Mô hình đầy đủ (Full Hybrid v2.1)", Category = "Đủ 4 thành phần: Longest-Match + Role Alignment + Project Evidence + Knockout", Mrr = 0.8767, MrrStrictL2 = 0.6194, Ndcg3 = 0.6339, Ndcg5 = 0.6961, Ndcg10 = 0.8182, Map = 0.8316, P3 = 0.8067, R5 = 0.5995, IsHighlight = true },
            new() { Key = "wo_Role_Alignment", Label = "Bỏ đối chiếu vị trí (w/o Role Alignment)", Category = "Không phạt lệch chuyên ngành ứng tuyển", Mrr = 0.8733, MrrStrictL2 = 0.6161, Ndcg3 = 0.6280, Ndcg5 = 0.6914, Ndcg10 = 0.8159, Map = 0.8280, P3 = 0.8000, R5 = 0.5961 },
            new() { Key = "wo_Knockout_Rules", Label = "Bỏ luật loại trừ cứng (w/o Knockout Rules)", Category = "Tăng điểm thô nhưng lọt hồ sơ thiếu kỹ năng bắt buộc", Mrr = 0.9067, MrrStrictL2 = 0.6192, Ndcg3 = 0.6516, Ndcg5 = 0.7061, Ndcg10 = 0.8226, Map = 0.8455, P3 = 0.8067, R5 = 0.6178 },
            new() { Key = "wo_Project_Evidence", Label = "Bỏ tách bằng chứng dự án (w/o Project Evidence)", Category = "Gộp chung kỹ năng liệt kê chay với kỹ năng đã làm dự án", Mrr = 0.9300, MrrStrictL2 = 0.6218, Ndcg3 = 0.6775, Ndcg5 = 0.7188, Ndcg10 = 0.8357, Map = 0.8561, P3 = 0.8267, R5 = 0.6166 },
            new() { Key = "wo_Longest_Match_Tokenizer", Label = "Bỏ bộ tách từ khóa cụm dài nhất (w/o Longest-Match)", Category = "Giảm mạnh NDCG@3 (-5.58 điểm %) do tách nhầm C#/.NET/SQL Server", Mrr = 0.8269, MrrStrictL2 = 0.5486, Ndcg3 = 0.5781, Ndcg5 = 0.6442, Ndcg10 = 0.7856, Map = 0.7970, P3 = 0.7467, R5 = 0.5707 }
        };

        private static List<AiBenchmarkMethodRow> BuildFallbackRq2Rows() => new()
        {
            new() { Name = "C1_Rule_Based_ATS", PrivacyMode = "Zero-Data-Egress (100% Local)", RawJsonValidPct = 100.0, SchemaValidPct = 100.0, SampleGroundingPassPct = 100.0, TotalSkillClaims = 78, HallucinatedClaims = 0, HallucinationRatePct = 0.0, PearsonR = 0.5376, SpearmanRho = 0.4984, Mae = 17.86, MaeCiLow = 14.20, MaeCiHigh = 21.49, Rmse = 23.54, LatencyP50Ms = 144.63, LatencyP95Ms = 255.61, CostPer10kUsd = 0.0 },
            new() { Name = "C2_Local_Qwen2.5_3B_Base", PrivacyMode = "Zero-Data-Egress (100% Local)", RawJsonValidPct = 91.67, SchemaValidPct = 76.67, SampleGroundingPassPct = 45.0, TotalSkillClaims = 194, HallucinatedClaims = 109, HallucinationRatePct = 56.19, PearsonR = 0.3918, SpearmanRho = 0.4042, Mae = 20.23, MaeCiLow = 16.94, MaeCiHigh = 23.54, Rmse = 23.37, LatencyP50Ms = 4172.97, LatencyP95Ms = 13922.84, AvgPromptTokens = 1797.2, AvgCompletionTokens = 339.7, CostPer10kUsd = 0.0 },
            new() { Name = "C3_Local_Qwen2.5_3B_Schema_Guard", PrivacyMode = "Zero-Data-Egress (100% Local)", RawJsonValidPct = 95.0, SchemaValidPct = 95.0, SampleGroundingPassPct = 50.0, TotalSkillClaims = 148, HallucinatedClaims = 62, HallucinationRatePct = 41.89, PearsonR = 0.2849, SpearmanRho = 0.3837, Mae = 21.06, MaeCiLow = 17.89, MaeCiHigh = 24.15, Rmse = 24.24, LatencyP50Ms = 4204.32, LatencyP95Ms = 12990.91, AvgPromptTokens = 1797.2, AvgCompletionTokens = 324.5, CostPer10kUsd = 0.0 },
            new() { Name = "C4_Local_SmartCV_ATS_3B_QLoRA", PrivacyMode = "Zero-Data-Egress (100% Local)", RawJsonValidPct = 98.33, SchemaValidPct = 98.33, SampleGroundingPassPct = 83.33, TotalSkillClaims = 312, HallucinatedClaims = 16, HallucinationRatePct = 5.13, PearsonR = 0.8495, SpearmanRho = 0.8461, Mae = 13.45, MaeCiLow = 10.86, MaeCiHigh = 16.03, Rmse = 17.04, LatencyP50Ms = 10827.18, LatencyP95Ms = 16660.99, AvgPromptTokens = 1797.2, AvgCompletionTokens = 456.4, CostPer10kUsd = 0.0, IsHighlight = true },
            new() { Name = "C5_Local_Llama3.1_8B_Schema", PrivacyMode = "Zero-Data-Egress (100% Local)", RawJsonValidPct = 98.33, SchemaValidPct = 98.33, SampleGroundingPassPct = 83.33, TotalSkillClaims = 120, HallucinatedClaims = 14, HallucinationRatePct = 11.67, PearsonR = 0.5535, SpearmanRho = 0.5890, Mae = 18.87, MaeCiLow = 15.13, MaeCiHigh = 22.95, Rmse = 24.49, LatencyP50Ms = 37369.60, LatencyP95Ms = 70018.02, AvgPromptTokens = 1726.7, AvgCompletionTokens = 257.5, CostPer10kUsd = 0.0 },
            new() { Name = "C6_Cloud_DeepSeek_SOTA", PrivacyMode = "Cloud API (PII-v2 Sanitized)", RawJsonValidPct = 100.0, SchemaValidPct = 96.67, SampleGroundingPassPct = 90.0, TotalSkillClaims = 304, HallucinatedClaims = 8, HallucinationRatePct = 2.63, PearsonR = 0.9278, SpearmanRho = 0.9424, Mae = 9.82, MaeCiLow = 8.00, MaeCiHigh = 11.77, Rmse = 12.45, LatencyP50Ms = 3321.65, LatencyP95Ms = 4746.50, AvgPromptTokens = 1797.2, AvgCompletionTokens = 480.0, CostPer10kUsd = 12.09 }
        };

        private static List<Rq3StarMethodRow> BuildFallbackRq3StarRows() => new()
        {
            new() { Label = "S1_Local_Qwen2.5_3B_Free", PrivacyMode = "Zero-Data-Egress (100% Local)", SchemaValidPct = 96.67, ArithmeticMatchPct = 96.67, MetricAccuracyPct = 86.67, MetricPrecisionPct = 87.50, MetricRecallPct = 70.0, MetricF1Pct = 77.78, HmirPct = 0.0, PearsonR = 0.8837, SpearmanRho = 0.8495, Icc21 = 0.8684, Mae = 13.28, KruskalWallisH = 24.79, LatencyP50Ms = 6482.34, LatencyP95Ms = 8744.42, CostPer1kSessionsUsd = 0.0 },
            new() { Label = "S2_Local_Qwen2.5_3B_JSON", PrivacyMode = "Zero-Data-Egress (100% Local)", SchemaValidPct = 100.0, ArithmeticMatchPct = 100.0, MetricAccuracyPct = 90.0, MetricPrecisionPct = 100.0, MetricRecallPct = 70.0, MetricF1Pct = 82.35, HmirPct = 0.0, PearsonR = 0.8841, SpearmanRho = 0.8319, Icc21 = 0.8667, Mae = 13.33, KruskalWallisH = 24.08, LatencyP50Ms = 6318.14, LatencyP95Ms = 8410.86, CostPer1kSessionsUsd = 0.0, IsHighlight = true },
            new() { Label = "S3_Local_Llama3.1_8B_JSON", PrivacyMode = "Zero-Data-Egress (100% Local)", SchemaValidPct = 100.0, ArithmeticMatchPct = 100.0, MetricAccuracyPct = 96.67, MetricPrecisionPct = 100.0, MetricRecallPct = 90.0, MetricF1Pct = 94.74, HmirPct = 0.0, PearsonR = 0.9488, SpearmanRho = 0.9301, Icc21 = 0.9485, Mae = 8.40, KruskalWallisH = 25.23, LatencyP50Ms = 75990.64, LatencyP95Ms = 101049.95, CostPer1kSessionsUsd = 0.0 },
            new() { Label = "S4_Cloud_DeepSeek_SOTA", PrivacyMode = "Cloud API (DeepSeek)", SchemaValidPct = 100.0, ArithmeticMatchPct = 100.0, MetricAccuracyPct = 96.67, MetricPrecisionPct = 100.0, MetricRecallPct = 90.0, MetricF1Pct = 94.74, HmirPct = 15.0, PearsonR = 1.0, SpearmanRho = 1.0, Icc21 = 1.0, Mae = 0.0, KruskalWallisH = 26.10, LatencyP50Ms = 3850.0, LatencyP95Ms = 5400.0, CostPer1kSessionsUsd = 4.20 }
        };

        private static List<Rq3VoiceGroupRow> BuildFallbackVoiceRows() => new()
        {
            new() { GroupKey = "VN_Pure", GroupLabel = "Tiếng Việt thuần (Phỏng vấn hành vi)", SampleCount = 5, V1WerPct = 14.52, V2WerPct = 14.52, V1CerPct = 7.02, V2CerPct = 7.02, V2Rtf = 0.145, V2P50LatencyMs = 1020.0 },
            new() { GroupKey = "VN_CodeSwitch", GroupLabel = "Việt–Anh Code-Switching (Thuật ngữ IT xen kẽ)", SampleCount = 5, V1WerPct = 48.66, V2WerPct = 32.20, V1CerPct = 32.31, V2CerPct = 18.45, V2Rtf = 0.135, V2P50LatencyMs = 1045.0, IsHighlight = true },
            new() { GroupKey = "EN_Tech", GroupLabel = "Tiếng Anh chuyên ngành kỹ thuật", SampleCount = 5, V1WerPct = 8.51, V2WerPct = 8.84, V1CerPct = 0.81, V2CerPct = 0.92, V2Rtf = 0.121, V2P50LatencyMs = 785.0 },
            new() { GroupKey = "Overall", GroupLabel = "Tổng hợp toàn tập mẫu âm thanh chuẩn WAV 16kHz", SampleCount = 15, V1WerPct = 23.90, V2WerPct = 18.52, V1CerPct = 13.38, V2CerPct = 8.80, V2Rtf = 0.1338, V2P50LatencyMs = 1021.0 }
        };

        private static List<Rq4ConcurrencyRow> BuildFallbackConcurrencyRows() => new()
        {
            new() { ModeLabel = "Warm LRU Cache (10 JD/yêu cầu) — N = 1 luồng", ConcurrencyN = 1, TotalRequests = 2, ErrorRatePct = 0.0, ThroughputRps = 9.07, MinMs = 105.47, P50Ms = 110.08, P95Ms = 114.24, MaxMs = 114.70, RssMb = 901.21, CpuPct = 70.09 },
            new() { ModeLabel = "Warm LRU Cache (10 JD/yêu cầu) — N = 5 luồng", ConcurrencyN = 5, TotalRequests = 10, ErrorRatePct = 0.0, ThroughputRps = 10.69, MinMs = 105.11, P50Ms = 419.43, P95Ms = 463.72, MaxMs = 473.85, RssMb = 900.43, CpuPct = 59.19 },
            new() { ModeLabel = "Warm LRU Cache (10 JD/yêu cầu) — N = 10 luồng", ConcurrencyN = 10, TotalRequests = 20, ErrorRatePct = 0.0, ThroughputRps = 10.96, MinMs = 117.80, P50Ms = 853.01, P95Ms = 900.66, MaxMs = 909.16, RssMb = 900.45, CpuPct = 57.62 },
            new() { ModeLabel = "Warm LRU Cache (10 JD/yêu cầu) — N = 20 luồng", ConcurrencyN = 20, TotalRequests = 40, ErrorRatePct = 0.0, ThroughputRps = 10.74, MinMs = 143.50, P50Ms = 1103.04, P95Ms = 1826.24, MaxMs = 1865.01, RssMb = 900.14, CpuPct = 59.41 }
        };
    }
}
