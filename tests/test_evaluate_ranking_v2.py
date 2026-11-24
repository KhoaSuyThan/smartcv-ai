"""
SMARTCV NCKH TUẦN 3 (Phần 1) — Kiểm thử đơn vị cho bộ Benchmark 8 Phương Pháp, Ablation Study
và Kiểm Định Thống Kê (`tests/evaluate_ranking_v2.py`).
"""

import json
import sys
import unittest
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parent.parent
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))

from tests.evaluate_ranking_v2 import (
    average_precision,
    bootstrap_ci_95,
    mrr_score,
    ndcg_at_k,
    precision_at_k,
    recall_at_k,
    run_paired_significance,
)

PILOT_RANKING_OUT = REPO_ROOT / "tests" / "results_rq1_pilot_dryrun.json"
PILOT_ABLATION_OUT = REPO_ROOT / "tests" / "results_rq1_pilot_ablation_dryrun.json"


class TestEvaluateRankingV2(unittest.TestCase):
    def test_01_ir_metrics_exact_formulas(self):
        """Kiểm chứng chính xác công thức toán học NDCG@k, MRR, MAP, P@3, R@5 trên ca tay."""
        self.assertAlmostEqual(ndcg_at_k([2, 1, 1, 0, 0, 0], 3), 1.0, places=6)
        self.assertAlmostEqual(ndcg_at_k([0, 0, 0, 2, 1, 1], 3), 0.0, places=6)
        self.assertAlmostEqual(mrr_score([0, 1, 2], min_rel=1), 0.5, places=6)
        self.assertAlmostEqual(mrr_score([0, 1, 2], min_rel=2), 1.0 / 3.0, places=6)
        self.assertAlmostEqual(average_precision([1, 0, 1, 0], min_rel=1), (1.0 + 2.0 / 3.0) / 2.0, places=6)
        self.assertAlmostEqual(precision_at_k([2, 0, 1, 1], 3), 2.0 / 3.0, places=6)
        self.assertAlmostEqual(recall_at_k([2, 0, 1, 1, 0, 1], 5), 3.0 / 4.0, places=6)

    def test_02_statistical_significance_and_bootstrap_ci(self):
        """Kiểm chứng Bootstrap 95% CI xác định theo seed và Paired t-test / Wilcoxon."""
        ci_1 = bootstrap_ci_95([0.7, 0.8, 0.9, 0.85, 0.75, 0.95], n_resamples=1000, seed=2026)
        ci_2 = bootstrap_ci_95([0.7, 0.8, 0.9, 0.85, 0.75, 0.95], n_resamples=1000, seed=2026)
        self.assertEqual(ci_1, ci_2)
        self.assertLessEqual(ci_1[0], 0.825)
        self.assertGreaterEqual(ci_1[1], 0.825)

        # Hai dãy bằng nhau hoàn toàn -> p = 1.0, không lỗi NaN
        same = run_paired_significance([0.8] * 10, [0.8] * 10)
        self.assertEqual(same["paired_t_p_value"], 1.0)
        self.assertEqual(same["wilcoxon_p_value"], 1.0)
        self.assertFalse(same["significant_p_lt_0_05"])

        # Dãy cải thiện rõ rệt trên N=12 -> p < 0.05 ở cả t-test và Wilcoxon
        improved = run_paired_significance(
            [0.95, 0.92, 0.88, 0.90, 0.94, 0.91, 0.89, 0.93, 0.96, 0.87, 0.92, 0.90],
            [0.70, 0.68, 0.65, 0.72, 0.71, 0.66, 0.64, 0.69, 0.73, 0.67, 0.70, 0.68],
        )
        self.assertGreater(improved["mean_delta"], 0.2)
        self.assertLess(improved["paired_t_p_value"], 0.01)
        self.assertLess(improved["wilcoxon_p_value"], 0.01)
        self.assertTrue(improved["significant_p_lt_0_05"])

    def test_03_pilot_dryrun_has_all_8_methods_5_ablations_and_v21_fixes_q01(self):
        """Xác minh đầu ra dry-run trên tập pilot có đủ 8 phương pháp, 5 Ablation và v2.1 khắc phục Q-01."""
        self.assertTrue(PILOT_RANKING_OUT.exists(), "Chưa chạy tests/evaluate_ranking_v2.py trên tập pilot")
        self.assertTrue(PILOT_ABLATION_OUT.exists(), "Thiếu kết quả Ablation dry-run")

        r = json.loads(PILOT_RANKING_OUT.read_text(encoding="utf-8"))
        a = json.loads(PILOT_ABLATION_OUT.read_text(encoding="utf-8"))

        self.assertEqual(len(r["methods_summary"]), 8, "Phải có đủ 8 phương pháp đối chứng")
        self.assertEqual(len(r["significance_proposed_v2_1_vs_baselines"]), 7, "Phải có kiểm định với đủ 7 baseline")
        self.assertEqual(len(a["ablation_summary"]), 5, "Phải có đủ 5 cấu hình Ablation Study")

        # Xác nhận Proposed v2.1 đạt NDCG@3 và MRR >= Hybrid v2.0 trên tập pilot (khắc phục lỗi Q-01 JD-NET-04)
        v20_ndcg3 = r["methods_summary"]["BL7_Hybrid_v2_0"]["NDCG@3"]["mean"]
        v21_ndcg3 = r["methods_summary"]["Proposed_Hybrid_v2_1"]["NDCG@3"]["mean"]
        self.assertGreaterEqual(v21_ndcg3, v20_ndcg3, "Hybrid v2.1 không được kém hơn Hybrid v2.0 trên NDCG@3")

        # Kiểm tra Q-01: Top-3 của v2.1 không còn chứa nhãn 0 (JD-NET-04 đã bị đẩy ra khỏi Top 3)
        q01_v21 = next(q for q in r["per_query_details"]["Proposed_Hybrid_v2_1"] if q["query_id"] == "Q-01")
        q01_top3_ids = [item["job_id"] for item in q01_v21["top3_ranking"]]
        self.assertNotIn("JD-NET-04", q01_top3_ids, "Q-01 của v2.1 không được để JD-NET-04 (L0) lọt vào Top 3!")
        self.assertEqual(q01_v21["NDCG@3"], 1.0, "Q-01 của v2.1 phải đạt NDCG@3 = 1.0 hoàn hảo!")


if __name__ == "__main__":
    unittest.main(verbosity=2)
