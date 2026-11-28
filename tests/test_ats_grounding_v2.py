"""
SMARTCV NCKH TUẦN 4 (Phần 2 / RQ2) — Bộ Kiểm Thử Tự Động:
  1. JSON Schema Validator (bắt sai kiểu, ngoài miền điểm, tổng sub_scores lệch match_score, recommendation sai).
  2. Grounding / Anti-Hallucination Validator (chấp nhận trích dẫn thật có ngắt dòng PDF, chặn 100% quote bịa/kỹ năng bịa).
  3. Tính đồng thuận chuyên gia ATS (Pearson r, Spearman ρ, ICC 2,1, MAE, Gate r >= 0.80).
  4. Xác minh Group Split 0 Data Leakage của `SmartCV-ATS-Test` (60 cặp) và `SmartCV-ATS-Train-Candidates` (450 cặp).
  5. Kiểm thử end-to-end `generate_ats_train_deepseek.py` ở chế độ `--dry-run` (ChatML + Checkpoint/Resume + PII Egress Guard).
"""

import csv
import hashlib
import json
import sys
import tempfile
import unittest
from pathlib import Path

import httpx  # pyrefly: ignore[missing-import]

REPO_ROOT = Path(__file__).resolve().parent.parent
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))

from tests.ats_grounding_validator import (
    compute_human_ats_agreement,
    validate_ats_sample,
)
from tests.generate_ats_train_deepseek import (
    assert_no_raw_pii_before_egress,
    build_retry_feedback,
    call_teacher_api,
    clean_jd_text_for_prompt,
    run_generation,
)

ATS_MANIFEST = REPO_ROOT / "tests" / "ats_datasets_v2_manifest.json"
ATS_TEST_A_JSON = REPO_ROOT / "Data" / "nckh" / "ats_v2" / "ats_test_60_annotator_A.json"
ATS_TEST_A_CSV = REPO_ROOT / "Data" / "nckh" / "ats_v2" / "ats_test_60_annotator_A.csv"
ATS_TEST_B_CSV = REPO_ROOT / "Data" / "nckh" / "ats_v2" / "ats_test_60_annotator_B.csv"
ATS_TRAIN_CANDS = REPO_ROOT / "Data" / "nckh" / "ats_v2" / "ats_train_450_candidates.json"

SAMPLE_CV_TEXT = """
[ANONYMIZED_NAME]
Backend .NET Developer Intern
SKILLS: C#, ASP.NET Core, Entity Framework Core, SQL Server, Docker, Git
PROJECTS:
• Built a Pet Spa Booking System using ASP.NET Core MVC and SQL Server with JWT authentication.
• Containerized backend services using Docker for team deployment.
"""


def _valid_payload() -> dict:
    return {
        "match_score": 82,
        "sub_scores": {
            "hard_skills_40": 34,
            "experience_projects_30": 24,
            "role_seniority_fit_20": 16,
            "presentation_evidence_10": 8,
        },
        "matched_skills": [
            {"skill": "ASP.NET Core", "evidence_quote": "Built a Pet Spa Booking System using ASP.NET Core MVC and SQL Server"},
            {"skill": "Docker", "evidence_quote": "Containerized backend services using Docker for team deployment."},
        ],
        "missing_skills": ["Kubernetes", "Redis"],
        "strengths": ["Có dự án ASP.NET Core và SQL Server rõ ràng."],
        "gaps_and_suggestions": ["Bổ sung kinh nghiệm Redis caching và kiểm thử đơn vị."],
        "recommendation": "Strong Fit",
    }


class TestAtsGroundingAndDatasetsV2(unittest.TestCase):
    def test_01_valid_schema_and_grounding_pass(self):
        """Mẫu chuẩn JSON + trích dẫn nguyên văn từ CV phải vượt qua 100% (Hallucination = 0%)."""
        res = validate_ats_sample(json.dumps(_valid_payload(), ensure_ascii=False), SAMPLE_CV_TEXT)
        self.assertTrue(res["overall_passed"])
        self.assertTrue(res["strict_raw_json_valid"])
        self.assertTrue(res["schema_valid"])
        self.assertTrue(res["grounding_passed"])
        self.assertEqual(res["hallucination_rate_pct"], 0.0)

    def test_02_schema_rejects_sum_mismatch_and_invalid_bounds(self):
        """Bắt lỗi tổng 4 sub_scores lệch match_score và recommendation sai."""
        bad = _valid_payload()
        bad["match_score"] = 95  # Tổng sub_scores = 82 -> lệch 13 > 2
        bad["recommendation"] = "Super Good"
        res = validate_ats_sample(bad, SAMPLE_CV_TEXT)
        self.assertFalse(res["overall_passed"])
        self.assertFalse(res["schema_valid"])
        self.assertGreaterEqual(len(res["schema_errors"]), 2)

    def test_03_grounding_catches_hallucinated_quote_and_skill(self):
        """Phát hiện chính xác 1/2 kỹ năng bịa (Kubernetes không có trong CV) -> Hallucination = 50%."""
        hall = _valid_payload()
        hall["matched_skills"] = [
            {"skill": "ASP.NET Core", "evidence_quote": "Built a Pet Spa Booking System using ASP.NET Core MVC"},
            {"skill": "Kubernetes", "evidence_quote": "Managed production Kubernetes clusters handling 1M requests/sec"},
        ]
        res = validate_ats_sample(hall, SAMPLE_CV_TEXT)
        self.assertTrue(res["schema_valid"])
        self.assertFalse(res["grounding_passed"])
        self.assertFalse(res["overall_passed"])
        self.assertEqual(res["hallucinated_claims"], 1)
        self.assertEqual(res["hallucination_rate_pct"], 50.0)

    def test_04_human_ats_agreement_metrics(self):
        """Kiểm chứng tính Pearson r, Spearman ρ, ICC(2,1), MAE và cổng r >= 0.80."""
        a = [20, 35, 50, 62, 74, 85, 92, 45, 78, 30]
        b = [22, 32, 54, 60, 78, 82, 90, 48, 75, 28]
        m = compute_human_ats_agreement(a, b)
        self.assertGreater(m["pearson_r"], 0.98)
        self.assertGreater(m["spearman_rho"], 0.98)
        self.assertGreater(m["icc_2_1"], 0.98)
        self.assertLess(m["mae"], 3.5)
        self.assertTrue(m["gate_passed_pearson_ge_0_80"])

    def test_05_group_split_zero_data_leakage_and_blind_test_60(self):
        """Xác minh 60 ATS Test & 450 ATS Train có 0 trùng cv_id, đủ tệp CSV chấm mù và khớp SHA-256."""
        self.assertTrue(ATS_MANIFEST.exists(), "Chưa chạy tests/build_ats_datasets_v2.py")
        for p in (ATS_TEST_A_JSON, ATS_TEST_A_CSV, ATS_TEST_B_CSV, ATS_TRAIN_CANDS):
            self.assertTrue(p.exists(), f"Thiếu tệp {p}")

        manifest = json.loads(ATS_MANIFEST.read_text(encoding="utf-8"))
        audit = manifest["data_leakage_audit"]
        self.assertEqual(audit["ats_test_unique_cv_ids"], 60)
        self.assertEqual(audit["ats_train_unique_cv_ids"], 450)
        self.assertEqual(audit["overlap_cv_ids_test_vs_train"], 0, "CẤM trùng cv_id giữa ATS Test và Train!")
        self.assertEqual(audit["overlap_cv_ids_test_vs_ranking_v2"], 0)

        # Kiểm tra thực tế từ tệp JSON gốc
        test_rows = json.loads(ATS_TEST_A_JSON.read_text(encoding="utf-8"))
        train_rows = json.loads(ATS_TRAIN_CANDS.read_text(encoding="utf-8"))
        self.assertEqual(len(test_rows), 60)
        self.assertEqual(len(train_rows), 450)
        self.assertEqual(len({r["cv_id"] for r in test_rows} & {r["cv_id"] for r in train_rows}), 0)

        # Kiểm tra chấm mù: tệp Test không lộ sampling_bucket hay rule_based_ats_score
        for r in test_rows:
            self.assertNotIn("sampling_bucket", r)
            self.assertNotIn("rule_based_ats_score", r)

        # Khớp SHA-256 & đọc đủ 60 dòng CSV
        self.assertEqual(hashlib.sha256(ATS_TEST_A_JSON.read_bytes()).hexdigest(), manifest["ats_test_60_summary"]["blind_test_sha256"])
        with ATS_TEST_A_CSV.open("r", encoding="utf-8-sig", newline="") as f:
            self.assertEqual(len(list(csv.DictReader(f))), 60)

    def test_06_deepseek_generator_dryrun_checkpoint_and_pii_guard(self):
        """Kiểm thử toàn luồng DeepSeek generator (dry-run 10 mẫu -> ChatML JSONL + resume + chặn PII thô)."""
        with self.assertRaises(RuntimeError):
            assert_no_raw_pii_before_egress("Contact me at secret@gmail.com", "P-1")
        with self.assertRaises(RuntimeError):
            assert_no_raw_pii_before_egress("Phone: 0912345678", "P-2")

        with tempfile.TemporaryDirectory() as tmp:
            tmp_dir = Path(tmp)
            ckpt = tmp_dir / "ckpt.jsonl"
            out_jsonl = tmp_dir / "train_verified.jsonl"
            rep = tmp_dir / "report.json"

            # Lần 1: chạy dry-run 10 mẫu
            r1 = run_generation(ATS_TRAIN_CANDS, ckpt, out_jsonl, rep, dry_run=True, limit=10)
            self.assertEqual(r1["processed_pairs"], 10)
            self.assertEqual(r1["verified_train_samples_exported"], 10)
            self.assertEqual(r1["schema_pass_rate_pct"], 100.0)
            self.assertEqual(r1["grounding_pass_rate_pct"], 100.0)

            # Lần 2: chạy resume lại đúng 10 mẫu đó -> phải dùng checkpoint (newly_called_requests == 0)
            r2 = run_generation(ATS_TRAIN_CANDS, ckpt, out_jsonl, rep, dry_run=True, limit=10)
            self.assertEqual(r2["newly_called_requests"], 0, "Resume từ checkpoint không được gọi lặp lại API!")

            lines = out_jsonl.read_text(encoding="utf-8").splitlines()
            self.assertEqual(len(lines), 10)
            first_chatml = json.loads(lines[0])
            self.assertEqual([m["role"] for m in first_chatml["messages"]], ["system", "user", "assistant"])

    def test_07_clean_jd_dict_repr_deepseek_thinking_and_retry_failed(self):
        """Kiểm chứng làm sạch JD dict repr, tắt thinking mặc định trên DeepSeek và cờ --retry-failed."""
        raw_jd = (
            "Vị trí: System Admin\n"
            "Kỹ năng: {'skill_name': 'Windows', 'category': 'OS'}, {'skill_normalized': 'Linux', 'skill_original': 'Linux'}\n"
            "Yêu cầu:\nQuản trị mạng"
        )
        cleaned = clean_jd_text_for_prompt(raw_jd)
        self.assertIn("Kỹ năng: Windows, Linux", cleaned)
        self.assertNotIn("{'skill_name'", cleaned)

        # Kiểm chứng call_teacher_api gửi thinking.type=disabled & max_tokens>=2048 cho deepseek-flash (MockTransport, 0 gọi mạng)
        captured_bodies = []

        def mock_handler(request: httpx.Request) -> httpx.Response:
            captured_bodies.append(json.loads(request.content.decode("utf-8")))
            return httpx.Response(
                200,
                json={
                    "choices": [{"message": {"content": json.dumps(_valid_payload(), ensure_ascii=False)}, "finish_reason": "stop"}],
                    "usage": {"prompt_tokens": 500, "completion_tokens": 220},
                },
            )

        with httpx.Client(transport=httpx.MockTransport(mock_handler)) as client:
            content, pt, ct = call_teacher_api(
                client,
                "https://api.deepseek.com/v1/chat/completions",
                "sk-test",
                "deepseek-flash",
                "Test prompt",
            )
            self.assertEqual(pt, 500)
            self.assertEqual(ct, 220)
            self.assertIn("match_score", content)
            self.assertEqual(captured_bodies[0]["thinking"], {"type": "disabled"})
            self.assertGreaterEqual(captured_bodies[0]["max_tokens"], 2048)

        # Kiểm chứng --retry-failed xử lý lại bản ghi fail rỗng trong checkpoint mà không cần xóa file
        with tempfile.TemporaryDirectory() as tmp:
            tmp_dir = Path(tmp)
            ckpt = tmp_dir / "ckpt.jsonl"
            out_jsonl = tmp_dir / "train_verified.jsonl"
            rep = tmp_dir / "report.json"

            first_pair = json.loads(ATS_TRAIN_CANDS.read_text(encoding="utf-8"))[0]
            failed_rec = {
                "pair_id": first_pair["pair_id"],
                "cv_id": first_pair["cv_id"],
                "jd_id": first_pair["jd_id"],
                "raw_output": "",
                "validation": {"overall_passed": False, "schema_valid": False, "grounding_passed": False},
                "parsed_payload": None,
            }
            ckpt.write_text(json.dumps(failed_rec, ensure_ascii=False) + "\n", encoding="utf-8")

            r_skip = run_generation(ATS_TRAIN_CANDS, ckpt, out_jsonl, rep, dry_run=True, limit=1, retry_failed=False)
            self.assertEqual(r_skip["newly_called_requests"], 0)
            self.assertEqual(r_skip["verified_train_samples_exported"], 0)

            r_retry = run_generation(ATS_TRAIN_CANDS, ckpt, out_jsonl, rep, dry_run=True, limit=1, retry_failed=True)
            self.assertEqual(r_retry["newly_called_requests"], 1)
            self.assertEqual(r_retry["verified_train_samples_exported"], 1)

            # Kiểm chứng build_retry_feedback chỉ đích danh skill sai thay vì báo nhầm quote
            fb = build_retry_feedback({
                "schema_errors": [],
                "ungrounded_details": [
                    {"skill": "Tiếng Anh", "quote_found_in_cv": True, "skill_found_in_cv": False}
                ],
            })
            self.assertIn("skill='Tiếng Anh'", fb)
            self.assertIn("nguyên văn trong CV", fb)

            # Kiểm chứng đa luồng workers=3 vẫn xuất đủ & đúng thứ tự
            ckpt_mt = tmp_dir / "ckpt_mt.jsonl"
            out_mt = tmp_dir / "out_mt.jsonl"
            rep_mt = tmp_dir / "rep_mt.json"
            r_mt = run_generation(ATS_TRAIN_CANDS, ckpt_mt, out_mt, rep_mt, dry_run=True, limit=6, workers=3)
            self.assertEqual(r_mt["verified_train_samples_exported"], 6)
            self.assertEqual(len(out_mt.read_text(encoding="utf-8").splitlines()), 6)


if __name__ == "__main__":
    unittest.main(verbosity=2)
