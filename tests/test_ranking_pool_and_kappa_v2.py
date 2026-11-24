"""
SMARTCV NCKH TUẦN 2 (Giai đoạn B2) — Kiểm thử tự động Pool 600 cặp (`SmartCV-Rank-v2.0`)
và Công cụ Tính Quadratic Weighted Kappa (`compute_ranking_kappa_v2.py`).
"""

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

from tests.compute_ranking_kappa_v2 import (
    build_frozen_dataset,
    collect_disagreements,
    compute_agreement_metrics,
    export_disagreements_csv,
    load_annotations,
)

MANIFEST_PATH = REPO_ROOT / "tests" / "ranking_pool_v2_manifest.json"
BLIND_A_JSON = REPO_ROOT / "Data" / "nckh" / "annotation_v2" / "pool_600_blind_annotator_A.json"
BLIND_B_JSON = REPO_ROOT / "Data" / "nckh" / "annotation_v2" / "pool_600_blind_annotator_B.json"
BLIND_A_CSV = REPO_ROOT / "Data" / "nckh" / "annotation_v2" / "pool_600_blind_annotator_A.csv"
BLIND_B_CSV = REPO_ROOT / "Data" / "nckh" / "annotation_v2" / "pool_600_blind_annotator_B.csv"
PROV_JSON = REPO_ROOT / "Data" / "nckh" / "annotation_v2" / "pool_600_provenance_hidden.json"


def _sha256(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


class TestRankingPoolAndKappaV2(unittest.TestCase):
    def test_01_pool_600_structure_uniqueness_and_blindness(self):
        """Xác minh đủ 50 CV độc lập × 12 JD V4 = 600 cặp, 0 trùng lặp, khớp SHA-256 và không lộ điểm chấm mù."""
        self.assertTrue(MANIFEST_PATH.exists(), "Thiếu tests/ranking_pool_v2_manifest.json")
        for p in (BLIND_A_JSON, BLIND_B_JSON, BLIND_A_CSV, BLIND_B_CSV, PROV_JSON):
            self.assertTrue(p.exists(), f"Thiếu tệp đầu ra {p}")

        manifest = json.loads(MANIFEST_PATH.read_text(encoding="utf-8"))
        summary = manifest["pool_summary"]
        self.assertEqual(summary["num_queries_cvs"], 50)
        self.assertEqual(summary["unique_cv_ids_selected"], 50, "Phải có đủ 50 cv_id độc lập (không trùng bản EN/VI)")
        self.assertEqual(summary["jds_per_query"], 12)
        self.assertEqual(summary["total_pairs"], 600)
        self.assertEqual(summary["unique_record_ids"], 600)
        self.assertGreaterEqual(len(summary["cv_domain_distribution"]), 8, "Phải phủ tối thiểu 8 nhóm nghề IT")

        # Kiểm tra toàn vẹn SHA-256
        self.assertEqual(_sha256(BLIND_A_JSON), manifest["blind_outputs_gitignored"]["blind_pool_sha256"])
        self.assertEqual(_sha256(BLIND_B_JSON), manifest["blind_outputs_gitignored"]["blind_pool_sha256"])
        self.assertEqual(_sha256(PROV_JSON), manifest["blind_outputs_gitignored"]["provenance_sha256"])

        # Kiểm tra nguyên tắc chấm mù tuyệt đối (Blind Evaluation): cấm chứa trường điểm/thứ hạng/tầng
        blind_rows = json.loads(BLIND_A_JSON.read_text(encoding="utf-8"))
        self.assertEqual(len(blind_rows), 600)
        forbidden_keys = {"pool_stratum", "retriever_signals", "bm25_score", "minilm_score", "rrf_rank", "rrf_score"}
        for row in blind_rows:
            self.assertTrue(forbidden_keys.isdisjoint(row.keys()), f"Lộ thông tin chấm mù ở {row['record_id']}")
            self.assertIsNone(row["relevance_label"])

        # Kiểm tra mỗi query có đúng 12 JD khác nhau
        by_q = {}
        for row in blind_rows:
            by_q.setdefault(row["query_id"], set()).add(row["jd_id"])
        self.assertEqual(len(by_q), 50)
        for qid, jids in by_q.items():
            self.assertEqual(len(jids), 12, f"{qid} không có đủ 12 JD khác nhau")

        # Kiểm tra CSV đọc sạch đủ 600 dòng
        with BLIND_A_CSV.open("r", encoding="utf-8-sig", newline="") as f:
            csv_rows = list(csv.DictReader(f))
        self.assertEqual(len(csv_rows), 600)

    def test_02_kappa_math_perfect_and_weighted_property(self):
        """Kiểm chứng toán học Quadratic Weighted Kappa (κ_w): đồng thuận hoàn hảo = 1.0 và lệch liền kề > lệch cực biên."""
        perfect = compute_agreement_metrics([0, 1, 2, 0, 1, 2], [0, 1, 2, 0, 1, 2])
        self.assertEqual(perfect["quadratic_weighted_kappa"], 1.0)
        self.assertEqual(perfect["cohen_kappa"], 1.0)
        self.assertEqual(perfect["raw_agreement_pct"], 100.0)
        self.assertTrue(perfect["gate_passed_qwk_ge_0_75"])

        # Lệch liền kề (1 vs 2) phải bị phạt nhẹ hơn nhiều so với lệch cực biên (0 vs 2) trong QWK
        base_a = [0] * 20 + [1] * 20 + [2] * 20
        adj_b = [0] * 20 + [1] * 16 + [2] * 4 + [2] * 20        # 4 ca lệch 1 vs 2
        ext_b = [0] * 16 + [2] * 4 + [1] * 20 + [2] * 20        # 4 ca lệch 0 vs 2
        m_adj = compute_agreement_metrics(base_a, adj_b)
        m_ext = compute_agreement_metrics(base_a, ext_b)
        self.assertEqual(m_adj["raw_agreement_pct"], m_ext["raw_agreement_pct"])
        self.assertGreater(m_adj["quadratic_weighted_kappa"], m_ext["quadratic_weighted_kappa"])
        self.assertEqual(m_adj["extreme_disagreement_0_vs_2_count"], 0)
        self.assertEqual(m_ext["extreme_disagreement_0_vs_2_count"], 4)

    def test_03_end_to_end_adjudication_and_freeze_gate(self):
        """Kiểm thử toàn luồng CSV -> tính κ_w -> xuất ca lệch -> phân xử -> khóa dataset (kèm chặn khi κ_w < 0.75)."""
        blind_rows = json.loads(BLIND_A_JSON.read_text(encoding="utf-8"))[:24]  # 2 queries x 12 JDs = 24 cặp giả lập

        with tempfile.TemporaryDirectory() as tmp:
            tmp_dir = Path(tmp)
            mini_pool = tmp_dir / "mini_pool.json"
            mini_pool.write_text(json.dumps(blind_rows, ensure_ascii=False), encoding="utf-8")

            csv_a = tmp_dir / "a.csv"
            csv_b = tmp_dir / "b.csv"
            csv_b_low = tmp_dir / "b_low.csv"

            def write_ann(p: Path, labels: list):
                with p.open("w", encoding="utf-8-sig", newline="") as f:
                    w = csv.DictWriter(f, fieldnames=["record_id", "relevance_label", "annotator_notes"])
                    w.writeheader()
                    for row, lbl in zip(blind_rows, labels):
                        w.writerow({"record_id": row["record_id"], "relevance_label": lbl, "annotator_notes": "note"})

            labels_a = [0, 1, 2] * 8
            labels_b_good = list(labels_a)
            labels_b_good[1] = 2  # 1 ca lệch liền kề 1 vs 2 -> κ_w rất cao (~0.97)
            labels_b_bad = [2, 0, 0] * 8  # Lệch nặng -> κ_w < 0.75

            write_ann(csv_a, labels_a)
            write_ann(csv_b, labels_b_good)
            write_ann(csv_b_low, labels_b_bad)

            ann_a = load_annotations(csv_a)
            ann_b_good = load_annotations(csv_b)
            ann_b_bad = load_annotations(csv_b_low)

            # Kiểm tra chặn Gate khi κ_w < 0.75
            _, la_bad, lb_bad, _ = collect_disagreements(ann_a, ann_b_bad)
            m_bad = compute_agreement_metrics(la_bad, lb_bad)
            self.assertFalse(m_bad["gate_passed_qwk_ge_0_75"])
            with self.assertRaises(ValueError):
                build_frozen_dataset(
                    mini_pool, ann_a, ann_b_bad, m_bad, None,
                    tmp_dir / "bad_out.json", tmp_dir / "bad_audit.json"
                )

            # Kiểm tra luồng chuẩn khi κ_w >= 0.75 + phân xử 1 ca lệch
            _, la_ok, lb_ok, dis = collect_disagreements(ann_a, ann_b_good)
            m_ok = compute_agreement_metrics(la_ok, lb_ok)
            self.assertTrue(m_ok["gate_passed_qwk_ge_0_75"])
            self.assertEqual(len(dis), 1)

            dis_csv = tmp_dir / "dis.csv"
            export_disagreements_csv(dis_csv, dis)
            # Người phân xử chốt nhãn 2 cho ca lệch duy nhất
            dis[0]["final_consensus_label"] = 2
            dis[0]["adjudication_reason"] = "Khớp đủ kỹ năng cốt lõi"
            adj_json = tmp_dir / "adj.json"
            adj_json.write_text(json.dumps(dis, ensure_ascii=False), encoding="utf-8")
            adj_map = load_annotations(adj_json, label_col="final_consensus_label")

            out_ds = tmp_dir / "frozen.json"
            out_audit = tmp_dir / "audit.json"
            audit = build_frozen_dataset(mini_pool, ann_a, ann_b_good, m_ok, adj_map, out_ds, out_audit)

            self.assertTrue(out_ds.exists() and out_audit.exists())
            self.assertEqual(audit["frozen_dataset_sha256"], _sha256(out_ds))
            frozen = json.loads(out_ds.read_text(encoding="utf-8"))
            self.assertEqual(frozen["dataset_metadata"]["num_queries"], 2)
            self.assertEqual(frozen["dataset_metadata"]["total_pairs"], 24)
            self.assertEqual(frozen["dataset_metadata"]["inter_annotator_agreement"]["adjudicated_pairs_count"], 1)


if __name__ == "__main__":
    unittest.main(verbosity=2)
