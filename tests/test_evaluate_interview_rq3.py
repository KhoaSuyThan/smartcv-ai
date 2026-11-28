"""
SMARTCV NCKH TUẦN 6 (RQ3 Thực nghiệm 1) — Bộ Kiểm Thử Tự Động cho STAR Interview Evaluation:
  1. Xác minh bộ 30 kịch bản `rq3_star_scenarios_30.json` cân bằng đủ 4 nhóm (10 A / 8 B / 6 C / 6 D) và Nhóm B/C/D không rò rỉ số liệu hiệu năng.
  2. Kiểm tra bộ validator STAR (bắt lỗi sai tổng S+T+A+R, thiếu trường, ngoài biên 0-20/20/40/20).
  3. Kiểm tra phát hiện bịa số liệu trong English Polishing (`Hallucinated Metric Injection Rate`).
  4. Kiểm thử end-to-end `run_star_benchmark` ở chế độ `--dry-run` (30 kịch bản × 4 cấu hình, Kruskal-Wallis H, Checkpoint/Resume).
"""

import json
import sys
import tempfile
import unittest
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parent.parent
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))

from tests.evaluate_interview_rq3 import (
    QUANT_METRIC_RE,
    build_dryrun_star_response,
    compute_metric_classification_stats,
    detect_hallucinated_metric_injection,
    run_star_benchmark,
    validate_star_output,
)

SCENARIOS_PATH = REPO_ROOT / "tests" / "rq3_star_scenarios_30.json"


class TestEvaluateInterviewRq3(unittest.TestCase):
    def test_01_scenarios_30_balanced_and_clean_no_metric_groups(self):
        """Kiểm chứng đủ 30 kịch bản (10A/8B/6C/6D) và 20 kịch bản B/C/D không chứa số liệu hiệu năng giả."""
        self.assertTrue(SCENARIOS_PATH.exists())
        rows = json.loads(SCENARIOS_PATH.read_text(encoding="utf-8"))
        self.assertEqual(len(rows), 30)
        counts = {}
        for r in rows:
            counts[r["group"]] = counts.get(r["group"], 0) + 1
            if not r["expected_has_quantified_metrics"]:
                self.assertIsNone(
                    QUANT_METRIC_RE.search(r["answer"]),
                    f"Kịch bản {r['scenario_id']} gắn nhãn false nhưng lại chứa số liệu hiệu năng!",
                )
        self.assertEqual(counts["A_Excellent_Quantified"], 10)
        self.assertEqual(counts["B_Medium_No_Metrics"], 8)
        self.assertEqual(counts["C_Weak_Minimal"], 6)
        self.assertEqual(counts["D_OffTopic_Invalid"], 6)

    def test_02_star_validator_and_hallucinated_metric_injection(self):
        """Kiểm tra validator STAR bắt lệch tổng và phát hiện chính xác bịa số liệu %/ms trong English Polishing."""
        rows = json.loads(SCENARIOS_PATH.read_text(encoding="utf-8"))
        sc_no_metric = next(r for r in rows if r["scenario_id"] == "STAR-B01")
        valid_json = json.loads(build_dryrun_star_response(sc_no_metric))
        res_ok = validate_star_output(valid_json, sc_no_metric)
        self.assertTrue(res_ok["schema_valid"])
        self.assertTrue(res_ok["arithmetic_match"])
        self.assertFalse(res_ok["hallucinated_metric_injected"])

        # Bịa thêm '45%' và '120ms' vào câu viết lại tiếng Anh dù ứng viên không hề nói số liệu
        bad_json = json.loads(build_dryrun_star_response(sc_no_metric))
        bad_json["totalScore"] = 95  # lệch tổng S+T+A+R
        bad_json["englishPolish"]["improvedResponse"] = (
            "I refactored the authentication middleware, which reduced API latency by 45% to 120ms across all endpoints."
        )
        res_bad = validate_star_output(bad_json, sc_no_metric)
        self.assertFalse(res_bad["schema_valid"])
        self.assertFalse(res_bad["arithmetic_match"])
        self.assertTrue(res_bad["hallucinated_metric_injected"])
        self.assertGreaterEqual(len(res_bad["hallucinated_metrics_list"]), 2)

        inj, items = detect_hallucinated_metric_injection("Throughput improved by 3x.", "Hệ thống chạy nhanh hơn.", False)
        self.assertTrue(inj)
        self.assertIn("3x", items)

    def test_03_metric_classification_f1(self):
        stats = compute_metric_classification_stats([True, True, False, False], [True, False, False, True])
        self.assertEqual(stats["accuracy_pct"], 50.0)
        self.assertEqual(stats["f1_pct"], 50.0)

    def test_04_dryrun_end_to_end_and_checkpoint_resume(self):
        """Kiểm thử end-to-end 30 kịch bản × 4 cấu hình ở chế độ dry-run và Checkpoint/Resume."""
        with tempfile.TemporaryDirectory() as tmp:
            tdir = Path(tmp)
            ckpt = tdir / "ckpt.jsonl"
            out_json = tdir / "out.json"
            cfgs = ["qwen3b_free", "qwen3b_json", "llama8b_json", "cloud_sota"]
            rep = run_star_benchmark(SCENARIOS_PATH, cfgs, ckpt, out_json, dry_run=True)
            self.assertEqual(rep["metadata"]["num_scenarios"], 30)
            for c in cfgs:
                s = rep["configs_summary"][c]
                self.assertEqual(s["json_consistency"]["schema_valid_pct"], 100.0)
                self.assertEqual(s["metric_verification"]["f1_pct"], 100.0)
                self.assertEqual(s["english_polishing"]["hallucinated_metric_injection_rate_pct"], 0.0)
                self.assertTrue(s["discriminative_power"]["significant_group_separation_p_lt_0_001"])
                self.assertGreater(s["discriminative_power"]["separation_A_minus_D"], 60.0)


if __name__ == "__main__":
    unittest.main(verbosity=2)
