using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace DoAnCS.Services
{
    public class AiBenchmarkMethodRow
    {
        public string Name { get; set; } = string.Empty;
        public string PrivacyMode { get; set; } = string.Empty;
        public double SchemaValidPct { get; set; }
        public double HallucinationRatePct { get; set; }
        public double PearsonR { get; set; }
        public double SpearmanRho { get; set; }
        public double Mae { get; set; }
        public double LatencyP50Ms { get; set; }
        public double CostPer10kUsd { get; set; }
        public bool IsHighlight { get; set; }
    }

    public class AiBenchmarkSnapshot
    {
        public bool LoadedFromLiveFiles { get; set; }
        public string LastMeasuredNote { get; set; } = string.Empty;

        // RQ1: Ranking 600 cặp
        public int Rq1TotalPairs { get; set; } = 600;
        public double Rq1ProposedMap { get; set; } = 0.8316;
        public double Rq1ProposedRecall5 { get; set; } = 0.5995;
        public double Rq1ProposedNdcg3 { get; set; } = 0.6339;
        public double Rq1BaselineKeywordMap { get; set; } = 0.7760;
        public double Rq1BaselineKeywordNdcg3 { get; set; } = 0.5257;
        public double Rq1RrfNdcg3 { get; set; } = 0.6855;

        // RQ2: ATS 60 cặp chuẩn vàng (6 cấu hình)
        public int Rq2NumPairs { get; set; } = 60;
        public List<AiBenchmarkMethodRow> Rq2Rows { get; set; } = new();

        // RQ3: STAR Interview & Voice Pipeline
        public int Rq3StarScenarios { get; set; } = 30;
        public double Rq3QwenJsonSchemaPct { get; set; } = 100.0;
        public double Rq3QwenJsonMetricF1Pct { get; set; } = 82.35;
        public double Rq3QwenJsonPearsonR { get; set; } = 0.8841;
        public double Rq3QwenJsonHmirPct { get; set; } = 0.0;
        public double Rq3CloudHmirPct { get; set; } = 15.0;

        public double Rq3TtsMissP50Ms { get; set; } = 6295.95;
        public double Rq3TtsHitP50Ms { get; set; } = 7.60;
        public double Rq3TtsSpeedupFactor { get; set; } = 828.4;
        public double Rq3SttV1WerPct { get; set; } = 23.90;
        public double Rq3SttV2WerPct { get; set; } = 18.52;
        public double Rq3SttV1CodeSwitchWerPct { get; set; } = 48.66;
        public double Rq3SttV2CodeSwitchWerPct { get; set; } = 32.20;
        public double Rq3SttV1TechRecallPct { get; set; } = 43.75;
        public double Rq3SttV2TechRecallPct { get; set; } = 62.50;
        public double Rq3SttV2Rtf { get; set; } = 0.1338;

        // RQ4: HTTP End-to-End Performance
        public int Rq4VectorCount { get; set; } = 3320;
        public double Rq4FastFilterP50Ms { get; set; } = 39.79;
        public double Rq4FastFilterP95Ms { get; set; } = 44.40;
        public double Rq4WarmCacheSpeedup { get; set; } = 5.07;
        public double Rq4ConcurrencyErrorPct { get; set; } = 0.0;
        public double Rq4FastApiPeakRamMb { get; set; } = 1125.38;
    }

    /// <summary>
    /// Đọc và tổng hợp số liệu thực nghiệm RQ1–RQ4 trực tiếp từ các tệp JSON kết quả benchmark
    /// (tests/results_rq*.json) để trình chiếu minh bạch trên trang AI Showcase.
    /// </summary>
    public interface IAiBenchmarkSnapshotService
    {
        AiBenchmarkSnapshot GetSnapshot();
    }

    public class AiBenchmarkSnapshotService : IAiBenchmarkSnapshotService
    {
        private readonly object _lock = new();
        private AiBenchmarkSnapshot? _cached;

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
            string testsDir = Path.Combine(AppRuntimeHelper.ContentRootPath, "tests");
            int loadedFiles = 0;

            // 1. RQ1 — Ranking 8 phương pháp (600 cặp)
            var rq1 = TryReadJson(Path.Combine(testsDir, "results_rq1_ranking_v2.json"));
            if (rq1 != null)
            {
                loadedFiles++;
                snap.Rq1TotalPairs = rq1["metadata"]?["total_pairs"]?.Value<int>() ?? snap.Rq1TotalPairs;
                var ms = rq1["methods_summary"];
                if (ms != null)
                {
                    snap.Rq1ProposedMap = ReadDouble(ms["Proposed_Hybrid_v2_1"]?["MAP"]?["mean"], snap.Rq1ProposedMap);
                    snap.Rq1ProposedRecall5 = ReadDouble(ms["Proposed_Hybrid_v2_1"]?["R@5"]?["mean"], snap.Rq1ProposedRecall5);
                    snap.Rq1ProposedNdcg3 = ReadDouble(ms["Proposed_Hybrid_v2_1"]?["NDCG@3"]?["mean"], snap.Rq1ProposedNdcg3);
                    snap.Rq1BaselineKeywordMap = ReadDouble(ms["BL1_Exact_Keyword"]?["MAP"]?["mean"], snap.Rq1BaselineKeywordMap);
                    snap.Rq1BaselineKeywordNdcg3 = ReadDouble(ms["BL1_Exact_Keyword"]?["NDCG@3"]?["mean"], snap.Rq1BaselineKeywordNdcg3);
                    snap.Rq1RrfNdcg3 = ReadDouble(ms["BL6_RRF_BM25_MiniLM"]?["NDCG@3"]?["mean"], snap.Rq1RrfNdcg3);
                }
            }

            // 2. RQ2 — ATS 6 cấu hình trên 60 cặp chuẩn vàng
            var rq2 = TryReadJson(Path.Combine(testsDir, "results_rq2_ats.json"));
            if (rq2 != null)
            {
                loadedFiles++;
                snap.Rq2NumPairs = rq2["metadata"]?["num_pairs_evaluated"]?.Value<int>() ?? snap.Rq2NumPairs;
                var cs = rq2["configs_summary"] as JObject;
                if (cs != null)
                {
                    var order = new[] { "rule_based", "qwen3b_base", "qwen3b_schema", "qwen3b_qlora", "llama8b_local", "cloud_sota" };
                    foreach (var key in order)
                    {
                        var item = cs[key];
                        if (item == null) continue;
                        snap.Rq2Rows.Add(new AiBenchmarkMethodRow
                        {
                            Name = item["label"]?.ToString() ?? key,
                            PrivacyMode = item["privacy_mode"]?.ToString() ?? "Local",
                            SchemaValidPct = ReadDouble(item["json_schema_compliance"]?["post_guard_schema_valid_pct"], 0),
                            HallucinationRatePct = ReadDouble(item["grounding_and_hallucination"]?["claim_level_hallucination_rate_pct"], 0),
                            PearsonR = ReadDouble(item["human_alignment"]?["pearson_r"], 0),
                            SpearmanRho = ReadDouble(item["human_alignment"]?["spearman_rho"], 0),
                            Mae = ReadDouble(item["human_alignment"]?["mae"], 0),
                            LatencyP50Ms = ReadDouble(item["latency_ms"]?["p50_ms"], 0),
                            CostPer10kUsd = ReadDouble(item["economics"]?["estimated_cost_per_10k_cvs_usd"], 0),
                            IsHighlight = key == "qwen3b_qlora"
                        });
                    }
                }
            }

            if (!snap.Rq2Rows.Any())
            {
                snap.Rq2Rows = BuildFallbackRq2Rows();
            }

            // 3. RQ3 — STAR Interview
            var rq3Star = TryReadJson(Path.Combine(testsDir, "results_rq3_star.json"));
            if (rq3Star != null)
            {
                loadedFiles++;
                snap.Rq3StarScenarios = rq3Star["metadata"]?["num_scenarios"]?.Value<int>() ?? snap.Rq3StarScenarios;
                var s2 = rq3Star["configs_summary"]?["qwen3b_json"];
                var s4 = rq3Star["configs_summary"]?["cloud_sota"];
                if (s2 != null)
                {
                    snap.Rq3QwenJsonSchemaPct = ReadDouble(s2["json_consistency"]?["schema_valid_pct"], snap.Rq3QwenJsonSchemaPct);
                    snap.Rq3QwenJsonMetricF1Pct = ReadDouble(s2["metric_verification"]?["f1_pct"], snap.Rq3QwenJsonMetricF1Pct);
                    snap.Rq3QwenJsonPearsonR = ReadDouble(s2["alignment_vs_cloud_sota"]?["pearson_r"], snap.Rq3QwenJsonPearsonR);
                    snap.Rq3QwenJsonHmirPct = ReadDouble(s2["english_polishing"]?["hallucinated_metric_injection_rate_pct"], snap.Rq3QwenJsonHmirPct);
                }
                if (s4 != null)
                {
                    snap.Rq3CloudHmirPct = ReadDouble(s4["english_polishing"]?["hallucinated_metric_injection_rate_pct"], snap.Rq3CloudHmirPct);
                }
            }

            // 4. RQ3 — Voice Pipeline (Faster-Whisper + Edge-TTS Cache)
            var rq3Voice = TryReadJson(Path.Combine(testsDir, "results_rq3_voice.json"));
            if (rq3Voice != null)
            {
                loadedFiles++;
                var tts = rq3Voice["tts_cache_benchmark"];
                if (tts != null)
                {
                    snap.Rq3TtsMissP50Ms = ReadDouble(tts["p50_cache_miss_ms"], snap.Rq3TtsMissP50Ms);
                    snap.Rq3TtsHitP50Ms = ReadDouble(tts["p50_cache_hit_ms"], snap.Rq3TtsHitP50Ms);
                    snap.Rq3TtsSpeedupFactor = ReadDouble(tts["cache_speedup_factor"], snap.Rq3TtsSpeedupFactor);
                }

                var v1 = rq3Voice["stt_configs"]?["V1_Whisper_Base_Production"];
                var v2 = rq3Voice["stt_configs"]?["V2_Whisper_Base_TechPrompt"];
                if (v1 != null)
                {
                    snap.Rq3SttV1WerPct = ReadDouble(v1["overall"]?["mean_wer_pct"], snap.Rq3SttV1WerPct);
                    snap.Rq3SttV1CodeSwitchWerPct = ReadDouble(v1["by_group"]?["VN_CodeSwitch"]?["mean_wer_pct"], snap.Rq3SttV1CodeSwitchWerPct);
                    snap.Rq3SttV1TechRecallPct = ReadDouble(v1["overall"]?["tech_term_recall_pct"], snap.Rq3SttV1TechRecallPct);
                }
                if (v2 != null)
                {
                    snap.Rq3SttV2WerPct = ReadDouble(v2["overall"]?["mean_wer_pct"], snap.Rq3SttV2WerPct);
                    snap.Rq3SttV2CodeSwitchWerPct = ReadDouble(v2["by_group"]?["VN_CodeSwitch"]?["mean_wer_pct"], snap.Rq3SttV2CodeSwitchWerPct);
                    snap.Rq3SttV2TechRecallPct = ReadDouble(v2["overall"]?["tech_term_recall_pct"], snap.Rq3SttV2TechRecallPct);
                    snap.Rq3SttV2Rtf = ReadDouble(v2["overall"]?["mean_rtf"], snap.Rq3SttV2Rtf);
                }
            }

            // 5. RQ4 — HTTP End-to-End Performance
            var rq4 = TryReadJson(Path.Combine(testsDir, "results_rq4_e2e.json"));
            if (rq4 != null)
            {
                loadedFiles++;
                var s1 = rq4["scenario_1_fast_filter_3320_pii_v2"];
                if (s1 != null)
                {
                    snap.Rq4VectorCount = s1["total_cvs_scanned"]?.Value<int>() ?? snap.Rq4VectorCount;
                    snap.Rq4FastFilterP50Ms = ReadDouble(s1["http_e2e_latency"]?["p50_ms"], snap.Rq4FastFilterP50Ms);
                    snap.Rq4FastFilterP95Ms = ReadDouble(s1["http_e2e_latency"]?["p95_ms"], snap.Rq4FastFilterP95Ms);
                }
                snap.Rq4WarmCacheSpeedup = ReadDouble(rq4["scenario_2_cold_vs_warm_cache_v2_1"]?["batch_10_jds"]?["warm_speedup_factor"], snap.Rq4WarmCacheSpeedup);
                snap.Rq4FastApiPeakRamMb = ReadDouble(rq4["fastapi_process_memory_mb"]?["peak_rss_mb"], snap.Rq4FastApiPeakRamMb);
                if (rq4["scenario_3_http_concurrency_warm"] is JArray concArr && concArr.Any())
                {
                    snap.Rq4ConcurrencyErrorPct = concArr.Max(x => ReadDouble(x["error_rate_pct"], 0));
                }
            }

            snap.LoadedFromLiveFiles = loadedFiles > 0;
            snap.LastMeasuredNote = loadedFiles > 0
                ? $"Nạp trực tiếp từ {loadedFiles}/5 tệp kết quả thực nghiệm JSON trong thư mục tests/"
                : "Hiển thị số liệu công bố NCKH mặc định (không tìm thấy tệp JSON thực nghiệm cục bộ)";

            return snap;
        }

        private static JObject? TryReadJson(string path)
        {
            if (!File.Exists(path)) return null;
            try
            {
                return JObject.Parse(File.ReadAllText(path));
            }
            catch
            {
                return null;
            }
        }

        private static double ReadDouble(JToken? token, double fallback)
        {
            if (token == null) return fallback;
            return double.TryParse(token.ToString(), out double val) ? val : fallback;
        }

        private static List<AiBenchmarkMethodRow> BuildFallbackRq2Rows() => new()
        {
            new() { Name = "C1_Rule_Based_ATS", PrivacyMode = "Zero-Data-Egress (100% Local)", SchemaValidPct = 100.0, HallucinationRatePct = 0.0, PearsonR = 0.5376, SpearmanRho = 0.4984, Mae = 17.86, LatencyP50Ms = 144.63, CostPer10kUsd = 0.0 },
            new() { Name = "C2_Local_Qwen2.5_3B_Base", PrivacyMode = "Zero-Data-Egress (100% Local)", SchemaValidPct = 76.67, HallucinationRatePct = 56.19, PearsonR = 0.3918, SpearmanRho = 0.4042, Mae = 20.23, LatencyP50Ms = 4172.97, CostPer10kUsd = 0.0 },
            new() { Name = "C3_Local_Qwen2.5_3B_Schema_Guard", PrivacyMode = "Zero-Data-Egress (100% Local)", SchemaValidPct = 95.0, HallucinationRatePct = 41.89, PearsonR = 0.2849, SpearmanRho = 0.3837, Mae = 21.06, LatencyP50Ms = 4204.32, CostPer10kUsd = 0.0 },
            new() { Name = "C4_Local_SmartCV_ATS_3B_QLoRA", PrivacyMode = "Zero-Data-Egress (100% Local)", SchemaValidPct = 98.33, HallucinationRatePct = 5.13, PearsonR = 0.8495, SpearmanRho = 0.8461, Mae = 13.45, LatencyP50Ms = 10827.18, CostPer10kUsd = 0.0, IsHighlight = true },
            new() { Name = "C5_Local_Llama3.1_8B_Schema", PrivacyMode = "Zero-Data-Egress (100% Local)", SchemaValidPct = 98.33, HallucinationRatePct = 11.67, PearsonR = 0.5535, SpearmanRho = 0.5890, Mae = 18.87, LatencyP50Ms = 37369.6, CostPer10kUsd = 0.0 },
            new() { Name = "C6_Cloud_DeepSeek_SOTA", PrivacyMode = "Cloud API (PII-v2 Sanitized)", SchemaValidPct = 96.67, HallucinationRatePct = 2.63, PearsonR = 0.9278, SpearmanRho = 0.9424, Mae = 9.82, LatencyP50Ms = 3321.65, CostPer10kUsd = 12.09 }
        };
    }
}
