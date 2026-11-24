"""
SMARTCV NCKH TUẦN 2 (Giai đoạn B1) — Unit Tests kiểm chứng CandidateJobMatcher v2.1:
  1. Longest-Match N-gram Span Masking (hết lỗi tách đôi REST API, ASP.NET Core, SQL Server, React Native, Spring Boot).
  2. Boundary-Aware Tokenization chống khớp chuỗi con (JavaScript != Java, NoSQL != SQL, digital != Git, email != AI, copy != py, html != ml).
  3. Kế thừa ngữ nghĩa hợp lệ (ASP.NET Core thỏa mãn .NET, SQL Server thỏa mãn SQL, nhưng NoSQL không thỏa mãn SQL).
  4. Luật phạt chéo vai trò cho kỹ năng phụ trợ (Q-01: JD-NET-04 Frontend không vượt JD-NET-02 .NET Architect).
  5. Chống lỗi nhận diện vai trò 'ui' trong từ thường ('Build Engineer', 'Suite').
"""

import json
import sys
import unittest
from pathlib import Path

import numpy as np  # pyrefly: ignore[missing-import]

REPO_ROOT = Path(__file__).resolve().parent.parent
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))

from AiMatchService.candidate_job_matcher import (
    CandidateJobMatchResponse,
    JobInputDto,
    _contains_tech_term,
    extract_keywords_from_text,
    match_single_job,
)


def _unit_vec(seed: float) -> np.ndarray:
    """Tạo vector đơn vị 384 chiều xác định để kiểm thử logic chấm điểm độc lập với GPU/model."""
    rng = np.random.default_rng(int(seed * 1000))
    v = rng.normal(size=384).astype(np.float32)
    return v / np.linalg.norm(v)


def _correlated_vec(base: np.ndarray, target_cos: float) -> np.ndarray:
    """Sinh vector đơn vị có tích vô hướng gần chính xác bằng target_cos so với base."""
    ortho = _unit_vec(99.0)
    ortho = ortho - np.dot(ortho, base) * base
    ortho = ortho / np.linalg.norm(ortho)
    vec = target_cos * base + np.sqrt(max(0.0, 1.0 - target_cos ** 2)) * ortho
    return (vec / np.linalg.norm(vec)).astype(np.float32)


class TestMatcherV21(unittest.TestCase):
    def test_01_longest_match_no_rest_api_or_compound_splitting(self):
        """Khẳng định 'REST API', 'RESTful API', 'ASP.NET Core', 'SQL Server', 'React Native' không bị tách đôi."""
        kws_rest = extract_keywords_from_text("Xây dựng giao diện tương tác với các REST API và RESTful API backend.")
        self.assertEqual(kws_rest, ["REST API"])

        kws_net = extract_keywords_from_text("Lập trình C#, ASP.NET Core, Entity Framework Core, SQL Server và RESTful API.")
        self.assertEqual(kws_net, ["C#", "ASP.NET Core", "Entity Framework", "SQL Server", "REST API"])
        self.assertNotIn(".NET", kws_net)
        self.assertNotIn("ASP.NET", kws_net)
        self.assertNotIn("SQL", kws_net)
        self.assertNotIn("REST", kws_net)
        self.assertNotIn("API", kws_net)

        kws_other = extract_keywords_from_text("React Native, Spring Boot, GitHub Actions, Kubernetes (K8s), Vue.js (Vue 3)")
        self.assertEqual(kws_other, ["React Native", "Spring Boot", "GitHub Actions", "Kubernetes", "Vue.js"])
        self.assertNotIn("React", kws_other)
        self.assertNotIn("Spring", kws_other)
        self.assertNotIn("Git", kws_other)
        self.assertNotIn("GitHub", kws_other)
        self.assertNotIn("K8s", kws_other)
        self.assertNotIn("Vue", kws_other)

    def test_02_boundary_aware_blocks_substring_false_positives(self):
        """Chặn triệt để khớp nhầm chuỗi con giữa từ thông thường và tên công nghệ."""
        kws_fe = extract_keywords_from_text("Thành thạo HTML5, CSS3, JavaScript, TypeScript, TailwindCSS, NoSQL.")
        self.assertEqual(kws_fe, ["HTML", "CSS", "JavaScript", "TypeScript", "Tailwind", "NoSQL"])
        self.assertNotIn("Java", kws_fe)
        self.assertNotIn("SQL", kws_fe)

        prose = "Digital transformation, rapid capital growth, interesting forest restore, email detail main, copy happy html xml good google."
        self.assertEqual(extract_keywords_from_text(prose), ["HTML"])

        # Kiểm tra trực tiếp hàm _contains_tech_term dùng trong đối soát SKILL_SYNONYMS
        self.assertFalse(_contains_tech_term("copy happy typography", "py"))
        self.assertFalse(_contains_tech_term("send email with detail and main file", "ai"))
        self.assertFalse(_contains_tech_term("write html and xml templates", "ml"))
        self.assertFalse(_contains_tech_term("google good governance", "go"))
        self.assertFalse(_contains_tech_term("Build Engineer Test Suite", "ui"))
        self.assertTrue(_contains_tech_term("Develop backend with Python & AI/ML and Go", "ai"))
        self.assertTrue(_contains_tech_term("Develop backend with Python & AI/ML and Go", "ml"))
        self.assertTrue(_contains_tech_term("Develop backend with Python & AI/ML and Go", "go"))

    def test_03_valid_semantic_hierarchy_and_version_tag(self):
        """CV có ASP.NET Core và SQL Server phải thỏa mãn JD yêu cầu .NET và SQL; nhưng NoSQL không thỏa mãn SQL."""
        base = _unit_vec(1.0)
        jd_vec = _correlated_vec(base, 0.72)

        jd = JobInputDto(job_id="J1", title="Backend .NET", requirements="Yêu cầu .NET và SQL", description="")
        res_ok = match_single_job(
            cv_vector=base, jd_vector=jd_vec, cv_title="Backend .NET Developer",
            cv_skills=["ASP.NET Core", "SQL Server"],
            cv_text="Phát triển web bằng ASP.NET Core và SQL Server.",
            cv_exp="Xây dựng hệ thống ASP.NET Core, SQL Server.", job=jd
        )
        self.assertEqual(set(res_ok.matched_evidence), {".NET", "SQL"})
        self.assertEqual(set(res_ok.proven_in_projects), {".NET", "SQL"})

        res_nosql = match_single_job(
            cv_vector=base, jd_vector=jd_vec, cv_title="Backend Node",
            cv_skills=["NoSQL", "MongoDB"],
            cv_text="Sử dụng NoSQL MongoDB.",
            cv_exp="Làm việc với NoSQL.", job=JobInputDto(job_id="J2", title="Data SQL", requirements="SQL, PostgreSQL", description="")
        )
        self.assertNotIn("SQL", res_nosql.matched_evidence)
        self.assertEqual(CandidateJobMatchResponse.model_fields["algorithm_version"].default, "v2.1-semantic-hybrid")

    def test_04_q01_cross_role_auxiliary_cap_fixes_jd_net_04(self):
        """Ca lỗi kinh điển Q-01: JD-NET-04 (Frontend L0) chỉ khớp REST API/Git phải bị chặn <= 32, thấp hơn JD-NET-02 (.NET L1)."""
        dataset = json.loads((REPO_ROOT / "tests" / "ranking_evaluation_dataset.json").read_text(encoding="utf-8"))
        q01 = next(q for q in dataset["queries"] if q["query_id"] == "Q-01")
        cv = q01["cv"]
        jd02 = next(c for c in q01["candidates"] if c["job_id"] == "JD-NET-02")
        jd04 = next(c for c in q01["candidates"] if c["job_id"] == "JD-NET-04")

        cv_vec = _unit_vec(42.0)
        # Giả lập cosine thực tế cao cho cả hai JD để kiểm chứng luật lọc bằng chứng + chéo vai trò
        res02 = match_single_job(
            cv_vector=cv_vec, jd_vector=_correlated_vec(cv_vec, 0.58),
            cv_title=cv["title"], cv_skills=cv["skills"],
            cv_text=f"{cv['title']} {' '.join(cv['skills'])} {cv['experience']}",
            cv_exp=cv["experience"],
            job=JobInputDto(job_id=jd02["job_id"], title=jd02["title"], requirements=jd02["requirements"], description=jd02["description"])
        )
        res04 = match_single_job(
            cv_vector=cv_vec, jd_vector=_correlated_vec(cv_vec, 0.62),
            cv_title=cv["title"], cv_skills=cv["skills"],
            cv_text=f"{cv['title']} {' '.join(cv['skills'])} {cv['experience']}",
            cv_exp=cv["experience"],
            job=JobInputDto(job_id=jd04["job_id"], title=jd04["title"], requirements=jd04["requirements"], description=jd04["description"])
        )

        self.assertEqual(res04.matched_evidence, ["REST API"])
        self.assertNotIn("Java", res04.missing_evidence)
        self.assertLessEqual(res04.match_score, 32)
        self.assertEqual(res04.match_level, "Liên quan thấp")
        self.assertLess(res04.match_score, res02.match_score, "JD-NET-04 (L0) không được vượt điểm JD-NET-02 (L1)")

    def test_05_cross_role_auxiliary_cap_even_with_multiple_generic_skills(self):
        """Ngay cả khi lệch mảng trùng cả REST API + Git + Docker + Agile, vẫn bị chặn <= 32."""
        cv_vec = _unit_vec(7.0)
        jd_fe = JobInputDto(
            job_id="FE-AUX",
            title="Senior Frontend React Developer",
            requirements="React, TypeScript, HTML5, CSS3, REST API, Git, Agile, Docker",
            description="Xây dựng giao diện SPA chuyên nghiệp."
        )
        res = match_single_job(
            cv_vector=cv_vec, jd_vector=_correlated_vec(cv_vec, 0.65),
            cv_title="Backend .NET Developer",
            cv_skills=["C#", "ASP.NET Core", "REST API", "Git", "Docker", "Agile"],
            cv_text="Backend .NET Developer với C#, ASP.NET Core, REST API, Git, Docker, Agile.",
            cv_exp="Xây dựng REST API bằng ASP.NET Core, quản lý mã nguồn bằng Git và Docker theo Agile.",
            job=jd_fe
        )
        self.assertEqual(res.match_level, "Liên quan thấp")
        self.assertLessEqual(res.match_score, 32)

    def test_06_build_engineer_not_misclassified_as_frontend_ui(self):
        """Chức danh chứa từ 'Build' hay 'Suite' không bị nhận nhầm là 'UI' Frontend."""
        cv_vec = _unit_vec(11.0)
        jd = JobInputDto(
            job_id="BE-BUILD",
            title="Backend Build & Release Engineer (.NET)",
            requirements="C#, ASP.NET Core, Docker, CI/CD",
            description="Quản trị hệ thống build và test suite backend."
        )
        res = match_single_job(
            cv_vector=cv_vec, jd_vector=_correlated_vec(cv_vec, 0.72),
            cv_title="Backend .NET Developer",
            cv_skills=["C#", "ASP.NET Core", "Docker", "CI/CD"],
            cv_text="Backend .NET Developer thành thạo C#, ASP.NET Core, Docker, CI/CD.",
            cv_exp="Triển khai ASP.NET Core với Docker và CI/CD.",
            job=jd
        )
        self.assertEqual(res.match_level, "Phù hợp cao")
        self.assertGreaterEqual(res.match_score, 68)


if __name__ == "__main__":
    unittest.main(verbosity=2)
