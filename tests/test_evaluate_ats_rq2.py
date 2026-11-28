"""
SMARTCV NCKH TUẦN 5 (RQ2) — Bộ Kiểm Thử Tự Động cho toàn bộ cụm QLoRA & Benchmark 6 Cấu Hình ATS:
  1. Kiểm tra Notebook Colab `notebooks/train_qwen25_ats_qlora.ipynb` (JSON nbformat v4, ast.parse 0 lỗi cú pháp, đủ hyperparameters).
  2. Kiểm tra `Modelfile.smartcv-ats-3b` và đồng bộ `deepseek-flash` trong `generate_ats_train_deepseek.py`.
  3. Kiểm tra `freeze_ats_test_gold_v2.py` (chặn khóa khi r < 0.80, xuất ca lệch > 15 điểm, khóa thành công + khớp SHA-256 khi r >= 0.80).
  4. Kiểm tra toán học tổng hợp 5 chỉ số + kiểm định thống kê MAE trong `evaluate_ats_rq2.py`.
  5. Xác minh kết quả Live Smoke Test thực tế trên Ollama cục bộ (`tests/results_rq2_ats_smoke.json`).
"""

import ast
import csv
import hashlib
import json
import sys
import tempfile
import unittest
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parent.parent
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))

from tests.evaluate_ats_rq2 import (
    ALL_CONFIG_SPECS,
    apply_post_guardrails,
    compute_mae_significance,
    summarize_config_records,
)
from tests.freeze_ats_test_gold_v2 import (
    compare_ats_annotators,
    export_ats_disagreements_csv,
    freeze_ats_gold_dataset,
    load_adjudicated_scores,
    load_ats_human_grades,
)
from tests.generate_ats_train_deepseek import DEFAULT_BASE_URL, DEFAULT_MODEL

NOTEBOOK_PATH = REPO_ROOT / "notebooks" / "train_qwen25_ats_qlora.ipynb"
MODELFILE_PATH = REPO_ROOT / "Modelfile.smartcv-ats-3b"
SMOKE_JSON_PATH = REPO_ROOT / "tests" / "results_rq2_ats_smoke.json"
BLIND_60_JSON = REPO_ROOT / "Data" / "nckh" / "ats_v2" / "ats_test_60_annotator_A.json"


class TestEvaluateAtsRq2(unittest.TestCase):
    def test_01_qlora_notebook_valid_json_and_python_ast(self):
        """Notebook QLoRA phải hợp lệ nbformat v4, mọi code cell parse sạch bằng ast.parse và đủ tham số NF4 r=16/alpha=32."""
        self.assertTrue(NOTEBOOK_PATH.exists(), "Thiếu notebooks/train_qwen25_ats_qlora.ipynb")
        nb = json.loads(NOTEBOOK_PATH.read_text(encoding="utf-8"))
        self.assertEqual(nb.get("nbformat"), 4)
        code_cells = [c for c in nb["cells"] if c["cell_type"] == "code"]
        self.assertGreaterEqual(len(code_cells), 6)

        all_code = []
        for idx, cell in enumerate(code_cells, start=1):
            src = "".join(cell["source"])
            ast.parse(src, filename=f"cell_{idx}.py")
            all_code.append(src)

        merged = "\n".join(all_code)
        for token in (
            "Qwen2.5-3B-Instruct-bnb-4bit",
            "'r': 16",
            "'lora_alpha': 32",
            "train_on_responses_only",
            "qlora_training_metrics.json",
            "save_pretrained_gguf",
            "q4_k_m",
            "val_cv_ids & train_cv_ids",
        ):
            self.assertIn(token, merged, f"Notebook QLoRA thiếu thành phần bắt buộc: {token}")

    def test_02_modelfile_and_deepseek_default_model_synced(self):
        """Modelfile đủ cấu hình Ollama và generate_ats_train_deepseek.py đồng bộ deepseek-flash + endpoint v1."""
        self.assertTrue(MODELFILE_PATH.exists(), "Thiếu Modelfile.smartcv-ats-3b")
        mf = MODELFILE_PATH.read_text(encoding="utf-8")
        for token in ("FROM ", "smartcv-ats-3b-q4_k_m.gguf", "PARAMETER temperature", "PARAMETER num_ctx 4096", "SYSTEM "):
            self.assertIn(token, mf)
        self.assertEqual(DEFAULT_MODEL, "deepseek-flash")
        self.assertIn("/v1/chat/completions", DEFAULT_BASE_URL)

    def test_03_freeze_ats_test_gold_gate_and_sha256(self):
        """Kiểm chứng toàn luồng khóa chuẩn vàng 60 cặp ATS: chặn khi r < 0.80, khóa chuẩn SHA-256 khi r >= 0.80."""
        mini_rows = json.loads(BLIND_60_JSON.read_text(encoding="utf-8"))[:10]
        with tempfile.TemporaryDirectory() as tmp:
            tdir = Path(tmp)
            mini_json = tdir / "mini.json"
            mini_json.write_text(json.dumps(mini_rows, ensure_ascii=False), encoding="utf-8")

            def write_grades(p: Path, scores: list):
                with p.open("w", encoding="utf-8-sig", newline="") as f:
                    w = csv.DictWriter(
                        f,
                        fieldnames=[
                            "pair_id", "hard_skills_40", "experience_projects_30",
                            "role_seniority_fit_20", "presentation_evidence_10",
                            "total_match_score_100", "matched_skills_csv", "missing_skills_csv",
                            "recommendation", "annotator_notes",
                        ],
                    )
                    w.writeheader()
                    for row, sc in zip(mini_rows, scores):
                        hs = int(round(sc * 0.4))
                        ex = int(round(sc * 0.3))
                        rs = int(round(sc * 0.2))
                        pr = sc - hs - ex - rs
                        w.writerow({
                            "pair_id": row["pair_id"], "hard_skills_40": hs, "experience_projects_30": ex,
                            "role_seniority_fit_20": rs, "presentation_evidence_10": pr,
                            "total_match_score_100": sc, "matched_skills_csv": "SQL, Git",
                            "missing_skills_csv": "Docker", "recommendation": "Potential Fit", "annotator_notes": "",
                        })

            scores_a = [20, 30, 45, 55, 65, 75, 85, 90, 40, 60]
            scores_b_bad = [90, 80, 20, 10, 75, 30, 15, 25, 85, 20]  # r âm -> phải bị chặn
            scores_b_good = [22, 28, 48, 52, 68, 72, 82, 88, 60, 58]  # cặp thứ 9 chênh 20 > 15 điểm, r vẫn > 0.90

            pa, pb_bad, pb_good = tdir / "a.csv", tdir / "b_bad.csv", tdir / "b_good.csv"
            write_grades(pa, scores_a)
            write_grades(pb_bad, scores_b_bad)
            write_grades(pb_good, scores_b_good)

            ga = load_ats_human_grades(pa)
            gb_bad = load_ats_human_grades(pb_bad)
            agr_bad, _ = compare_ats_annotators(ga, gb_bad)
            self.assertFalse(agr_bad["gate_passed_pearson_ge_0_80"])
            with self.assertRaises(ValueError):
                freeze_ats_gold_dataset(mini_json, ga, gb_bad, agr_bad, None, tdir / "bad.json", tdir / "bad_aud.json")

            gb_good = load_ats_human_grades(pb_good)
            agr_ok, diffs = compare_ats_annotators(ga, gb_good)
            self.assertTrue(agr_ok["gate_passed_pearson_ge_0_80"])
            self.assertEqual(len(diffs), 1)

            dis_csv = tdir / "diffs.csv"
            diffs[0]["final_consensus_score"] = 50
            diffs[0]["adjudication_reason"] = "Thống nhất trung bình 50"
            export_ats_disagreements_csv(dis_csv, diffs)
            adj = load_adjudicated_scores(dis_csv)

            out_gold, out_aud = tdir / "gold.json", tdir / "audit.json"
            aud = freeze_ats_gold_dataset(mini_json, ga, gb_good, agr_ok, adj, out_gold, out_aud)
            self.assertEqual(aud["frozen_gold_sha256"], hashlib.sha256(out_gold.read_bytes()).hexdigest())

    def test_04_rq2_metrics_summary_and_mae_significance(self):
        """Kiểm chứng tổng hợp 5 chỉ số & kiểm định thống kê MAE trên dữ liệu giả lập có chuẩn vàng."""
        gold_map = {f"P-{i}": float(20 + i * 10) for i in range(8)}
        recs_good = [
            {
                "pair_id": f"P-{i}", "latency_ms": 1200.0, "prompt_tokens": 900, "completion_tokens": 250,
                "validation": {"strict_raw_json_valid": True, "schema_valid": True, "grounding_passed": True, "total_claims": 2, "hallucinated_claims": 0},
                "parsed_payload": {"match_score": 20 + i * 10 + 1},
            }
            for i in range(8)
        ]
        recs_noisy = [
            {
                "pair_id": f"P-{i}", "latency_ms": 1400.0, "prompt_tokens": 900, "completion_tokens": 250,
                "validation": {"strict_raw_json_valid": False, "schema_valid": True, "grounding_passed": False, "total_claims": 2, "hallucinated_claims": 1},
                "parsed_payload": {"match_score": 20 + i * 10 + 12},
            }
            for i in range(8)
        ]
        s_good = summarize_config_records("qwen3b_qlora", recs_good, gold_map)
        s_noisy = summarize_config_records("qwen3b_base", recs_noisy, gold_map)
        self.assertEqual(s_good["grounding_and_hallucination"]["claim_level_hallucination_rate_pct"], 0.0)
        self.assertEqual(s_noisy["grounding_and_hallucination"]["claim_level_hallucination_rate_pct"], 50.0)
        self.assertEqual(s_good["human_alignment"]["mae"], 1.0)
        self.assertEqual(s_noisy["human_alignment"]["mae"], 12.0)

        sig = compute_mae_significance(s_good["_abs_errors_by_pair"], s_noisy["_abs_errors_by_pair"])
        self.assertIsNotNone(sig)
        self.assertTrue(sig["significant_p_lt_0_05"])
        self.assertLess(sig["mae_delta_ref_minus_other"], -10.0)

    def test_05_live_ollama_smoke_benchmark_verified(self):
        """Xác minh kết quả Live Smoke Test thực tế trên Ollama cục bộ (C1 Rule-based, C2 Qwen Base, C3 Qwen+Schema)."""
        self.assertTrue(SMOKE_JSON_PATH.exists(), "Chưa chạy live smoke test evaluate_ats_rq2.py")
        data = json.loads(SMOKE_JSON_PATH.read_text(encoding="utf-8"))
        self.assertEqual(data["metadata"]["num_pairs_evaluated"], 3)
        for cfg in ("rule_based", "qwen3b_base", "qwen3b_schema"):
            self.assertIn(cfg, data["configs_summary"])
            self.assertEqual(data["configs_summary"][cfg]["total_pairs_evaluated"], 3)
        # C1 rule-based và C3 qwen3b_schema (constrained decoding) phải đạt Schema valid cao
        self.assertEqual(data["configs_summary"]["rule_based"]["json_schema_compliance"]["schema_valid_pct"], 100.0)
        self.assertGreaterEqual(data["configs_summary"]["qwen3b_schema"]["json_schema_compliance"]["strict_raw_json_valid_pct"], 66.0)

    def test_06_post_guardrails_and_schema_modes(self):
        """Xác minh cấu hình schema_mode của C4/C5 và Post-Guardrails đồng bộ tổng sub_scores -> match_score."""
        self.assertEqual(ALL_CONFIG_SPECS["qwen3b_base"]["schema_mode"], "none")
        self.assertEqual(ALL_CONFIG_SPECS["qwen3b_schema"]["schema_mode"], "gbnf_schema")
        self.assertEqual(ALL_CONFIG_SPECS["qwen3b_qlora"]["schema_mode"], "json_object")
        self.assertEqual(ALL_CONFIG_SPECS["llama8b_local"]["schema_mode"], "json_object")
        self.assertGreaterEqual(ALL_CONFIG_SPECS["llama8b_local"]["timeout_sec"], 240.0)

        # Giả lập ca lệch tổng sub_scores (36 vs match_score 48) như đã gặp ở Smoke Test C4
        mismatched = {
            "sub_scores": {"hard_skills_40": 16, "experience_projects_30": 8, "role_seniority_fit_20": 7, "presentation_evidence_10": 5},
            "match_score": 48,
            "matched_skills": [{"skill": "SQL", "evidence_quote": "SQL Server"}],
            "missing_skills": ["Docker"],
            "strengths": ["Có nền tảng SQL."],
            "gaps_and_suggestions": ["Bổ sung Docker."],
            "recommendation": "Potential Fit",
        }
        fixed = apply_post_guardrails(mismatched)
        self.assertIsNotNone(fixed)
        self.assertEqual(fixed["match_score"], 36)
        self.assertEqual(fixed["recommendation"], "Weak Fit")

        # Kiểm tra summarize_config_records tách riêng raw schema_valid_pct (0%) và post_guard_schema_valid_pct (100%)
        recs = [{
            "pair_id": "P-1", "latency_ms": 1000.0, "prompt_tokens": 500, "completion_tokens": 200,
            "validation": {
                "strict_raw_json_valid": True, "schema_valid": False,
                "grounding_passed": True, "total_claims": 1, "hallucinated_claims": 0,
            },
            "parsed_payload": mismatched,
        }]
        s = summarize_config_records("qwen3b_qlora", recs, {})
        self.assertEqual(s["json_schema_compliance"]["schema_valid_pct"], 0.0)
        self.assertEqual(s["json_schema_compliance"]["post_guard_schema_valid_pct"], 100.0)


if __name__ == "__main__":
    unittest.main(verbosity=2)
