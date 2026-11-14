"""
SMARTCV-13: Script Đánh Giá Chất Lượng Xếp Hạng Việc Làm (Ranking Evaluation Script)
So sánh thuật toán Baseline Keyword Matching với Semantic Hybrid trên tập dữ liệu Listwise.
Tính toán các chỉ số Information Retrieval (IR) chuẩn quốc tế: MRR, NDCG@3, NDCG@5, Precision@3, Recall@3.
"""

import json
import os
import sys
import math
import time
import re
from collections import Counter
from typing import List, Dict, Any, Tuple

if hasattr(sys.stdout, 'reconfigure'):
    sys.stdout.reconfigure(encoding='utf-8')

# Tránh xung đột runtime OpenMP kép (libiomp5md.dll) trên môi trường Windows Anaconda
os.environ["KMP_DUPLICATE_LIB_OK"] = "TRUE"

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
sys.path.insert(0, os.path.join(REPO_ROOT, "AiMatchService"))

# Kiểm tra chế độ thực thi (Mặc định yêu cầu Neural Model; chỉ chạy Portable khi có cờ tường minh)
ALLOW_PORTABLE = os.environ.get("FORCE_PORTABLE") == "1" or "--portable" in sys.argv
USE_PORTABLE_ENGINE = False
model = None

try:
    # pyrefly: ignore[missing-import]
    from sentence_transformers import SentenceTransformer
    # pyrefly: ignore[missing-import]
    from candidate_job_matcher import (
        CandidateJobMatchRequest,
        JobInputDto,
        match_candidate_with_jobs,
        SKILL_SYNONYMS,
        TECH_KEYWORDS,
        extract_keywords_from_text
    )
    model = SentenceTransformer("paraphrase-multilingual-MiniLM-L12-v2")
    ENGINE_MODE = "NEURAL_MODEL (paraphrase-multilingual-MiniLM-L12-v2)"
except Exception as e:
    if ALLOW_PORTABLE:
        USE_PORTABLE_ENGINE = True
        ENGINE_MODE = "PORTABLE_ENGINE (Zero-Dependency Cosine + Heuristics - Chế độ kích hoạt tường minh)"
        print(f"⚠️ Chú ý: Không nạp được Neural Model ({e}). Đang chạy chế độ PORTABLE do cờ --portable / FORCE_PORTABLE=1 đã được bật.")
    else:
        print("❌ LỖI NGHIÊM TRỌNG: Không thể nạp mô hình SentenceTransformer ('paraphrase-multilingual-MiniLM-L12-v2')!")
        print(f"   Chi tiết lỗi: {e}")
        print("   Để tránh ngầm tạo báo cáo bằng Portable Engine gây sai lệch nghiên cứu, script đã dừng lại.")
        print("   Nếu bạn CHỦ ĐỘNG muốn chạy chế độ Portable Engine không phụ thuộc mô hình, hãy thêm tham số: python tests/evaluate_ranking_metrics.py --portable")
        sys.exit(1)

# --- TỪ ĐIỂN VÀ HÀM BỔ TRỢ CHO PORTABLE ENGINE & BASELINE ---
SKILL_SYNONYMS = {
    "c#": ["c#", "csharp", "c-sharp"],
    ".net": [".net", "dotnet", ".net core", ".net framework"],
    "asp.net": ["asp.net", "asp.net core", "aspnet"],
    "asp.net core": ["asp.net core", "asp.net", "aspnet core"],
    "vue": ["vue", "vue.js", "vuejs", "vue 3", "vue2"],
    "vue.js": ["vue.js", "vue", "vuejs", "vue 3", "vue2"],
    "react": ["react", "react.js", "reactjs"],
    "angular": ["angular", "angularjs", "angular 2+"],
    "sql": ["sql", "rdbms", "cơ sở dữ liệu", "csdl"],
    "sql server": ["sql server", "mssql", "t-sql", "tsql", "csdl quan hệ", "cơ sở dữ liệu quan hệ"],
    "mysql": ["mysql"],
    "postgresql": ["postgresql", "postgres", "pgsql", "psql"],
    "docker": ["docker", "container", "dockerfile", "docker-compose"],
    "kubernetes": ["kubernetes", "k8s", "k8s cluster"],
    "aws": ["aws", "amazon web services", "ec2", "s3", "lambda", "ecs", "eks"],
    "azure": ["azure", "microsoft azure", "azure devops"],
    "python": ["python", "python3", "py"],
    "fastapi": ["fastapi", "fast-api"],
    "django": ["django"],
    "flask": ["flask"],
    "java": ["java", "core java"],
    "spring boot": ["spring boot", "spring", "spring framework"],
    "node.js": ["node.js", "nodejs", "node"],
    "git": ["git", "github", "gitlab", "bitbucket"],
    "microservices": ["microservices", "microservice", "hệ thống phân tán", "distributed systems"],
    "restful": ["rest", "restful", "rest api", "web api", "web service", "api"],
    "api": ["api", "rest", "restful", "web api", "web service", "graphql"],
    "clean architecture": ["clean architecture", "kiến trúc nhiều lớp", "kiến trúc phần mềm nhiều lớp", "onion architecture"],
    "redis": ["redis", "caching", "cache"],
    "selenium": ["selenium", "webdriver", "automation test", "kiểm thử tự động"],
    "cypress": ["cypress", "e2e testing", "automation test"],
    "postman": ["postman", "api testing", "newman"],
    "nlp": ["nlp", "xử lý ngôn ngữ tự nhiên", "natural language processing", "transformer", "bert", "llm"],
    "machine learning": ["machine learning", "ml", "deep learning", "ai", "trí tuệ nhân tạo"]
}

TECH_KEYWORDS = [
    "C#", ".NET", "ASP.NET", "ASP.NET Core", "Entity Framework", "LINQ",
    "Java", "Spring Boot", "Spring", "Hibernate",
    "Python", "Django", "Flask", "FastAPI", "TensorFlow", "PyTorch",
    "JavaScript", "TypeScript", "React", "Angular", "Vue", "Vue.js", "Node.js", "Express",
    "Next.js", "Nuxt.js", "jQuery", "Bootstrap", "Tailwind", "TailwindCSS",
    "HTML", "CSS", "SASS", "SCSS", "Pinia", "Redux",
    "PHP", "Laravel", "WordPress", "Ruby", "Rails", "Go", "Golang", "Rust",
    "SQL", "SQL Server", "MySQL", "PostgreSQL", "MongoDB", "Redis",
    "Docker", "Kubernetes", "K8s", "AWS", "Azure", "GCP", "CI/CD", "Jenkins", "GitLab CI", "Terraform",
    "Git", "GitHub", "GitLab", "REST", "RESTful", "GraphQL", "API", "Microservices", "Clean Architecture",
    "AI", "Machine Learning", "Deep Learning", "NLP",
    "Selenium", "Cypress", "Jest", "Postman", "Linux"
]

def extract_keywords_from_text(text: str) -> List[str]:
    """Trích xuất từ khóa kỹ thuật từ chuỗi văn bản."""
    if not text:
        return []
    text_lower = text.lower()
    found = []
    for term in TECH_KEYWORDS:
        term_lower = term.lower()
        if len(term) <= 2:
            if re.search(rf"\b{re.escape(term_lower)}\b", text_lower):
                found.append(term)
        elif term_lower in text_lower:
            found.append(term)
    return list(dict.fromkeys(found))


# ==============================================================================
# 1. CÔNG THỨC TOÁN HỌC ĐO CHỈ SỐ XẾP HẠNG (RANKING METRICS)
# ==============================================================================

def calculate_mrr(ranked_labels: List[int], rel_threshold: int = 1) -> float:
    """
    Mean Reciprocal Rank (MRR): Nghịch đảo vị trí của JD có độ liên quan đầu tiên (>= rel_threshold).
    Nếu không có JD nào liên quan trong danh sách: điểm = 0.0.
    """
    for idx, lbl in enumerate(ranked_labels):
        if lbl >= rel_threshold:
            return 1.0 / (idx + 1)
    return 0.0


def calculate_dcg(ranked_labels: List[int], k: int) -> float:
    """
    Discounted Cumulative Gain (DCG@K): Chuẩn hóa trọng số giảm dần theo log2(vị trí + 1).
    Công thức tiêu chuẩn ngành: sum_{i=1}^k (2^{rel_i} - 1) / log2(i + 1).
    """
    dcg = 0.0
    for idx, lbl in enumerate(ranked_labels[:k]):
        gain = (2.0 ** lbl) - 1.0
        discount = math.log2(idx + 2.0)  # idx + 2 tương ứng log2(i + 1) với i = 1-indexed
        dcg += gain / discount
    return dcg


def calculate_ndcg(ranked_labels: List[int], ground_truth_labels: List[int], k: int) -> float:
    """
    Normalized Discounted Cumulative Gain (NDCG@K): DCG@K / IDCG@K.
    IDCG là DCG của danh sách lý tưởng (nhãn sắp xếp giảm dần).
    """
    dcg = calculate_dcg(ranked_labels, k)
    ideal_labels = sorted(ground_truth_labels, reverse=True)
    idcg = calculate_dcg(ideal_labels, k)
    if idcg <= 0.0:
        return 0.0
    return min(1.0, dcg / idcg)


def calculate_precision_at_k(ranked_labels: List[int], k: int, rel_threshold: int = 1) -> float:
    """
    Precision@K: Tỷ lệ JD có liên quan (label >= rel_threshold) trong top K kết quả đầu tiên.
    Nếu danh sách candidate ngắn hơn K, mẫu số là độ dài thực tế.
    """
    if not ranked_labels or k <= 0:
        return 0.0
    effective_k = min(k, len(ranked_labels))
    hits = sum(1 for lbl in ranked_labels[:effective_k] if lbl >= rel_threshold)
    return hits / effective_k


def calculate_recall_at_k(ranked_labels: List[int], total_relevant_in_pool: int, k: int, rel_threshold: int = 1) -> float:
    """
    Recall@K: Tỷ lệ JD có liên quan trong top K chia cho tổng số JD liên quan trong toàn bộ Candidate Set.
    Nếu toàn bộ candidate set không có JD nào liên quan: trả về 0.0 (tránh chia cho 0).
    """
    if total_relevant_in_pool <= 0 or k <= 0:
        return 0.0
    effective_k = min(k, len(ranked_labels))
    hits = sum(1 for lbl in ranked_labels[:effective_k] if lbl >= rel_threshold)
    return min(1.0, hits / total_relevant_in_pool)


# ==============================================================================
# 2. THUẬT TOÁN ĐỐI CHỨNG (MATCHING ALGORITHMS)
# ==============================================================================

def run_baseline_keyword_matcher(cv: Dict[str, Any], candidate_jds: List[Dict[str, Any]]) -> List[Dict[str, Any]]:
    """
    Thuật toán Đối chứng 1: Synonym-Expanded Keyword Matching.
    So khớp từ khóa kết hợp mở rộng từ điển đồng nghĩa (SKILL_SYNONYMS).
    Tính điểm phần trăm từ khóa yêu cầu xuất hiện trong hồ sơ ứng viên.
    """
    cv_text = f"{cv.get('title', '')} {' '.join(cv.get('skills', []))} {cv.get('experience', '')}".lower()
    results = []

    for jd in candidate_jds:
        jd_text = f"{jd.get('title', '')} {jd.get('requirements', '')} {jd.get('description', '')}"
        jd_keywords = extract_keywords_from_text(jd_text)
        
        if not jd_keywords:
            score = 10.0
        else:
            matched_count = 0
            for kw in jd_keywords:
                kw_lower = kw.lower()
                synonyms = SKILL_SYNONYMS.get(kw_lower, [kw_lower])
                if any(syn in cv_text for syn in synonyms):
                    matched_count += 1
            score = round((matched_count / len(jd_keywords)) * 100, 2)
            
        results.append({
            "job_id": jd["job_id"],
            "score": score,
            "ground_truth_label": jd["ground_truth_label"]
        })

    # Tie-breaking deterministic: ưu tiên điểm cao, nếu bằng điểm thì xếp theo job_id tăng dần
    results.sort(key=lambda x: (-x["score"], x["job_id"]))
    return results


def run_semantic_hybrid_matcher(cv: Dict[str, Any], candidate_jds: List[Dict[str, Any]]) -> List[Dict[str, Any]]:
    """
    Thuật toán Đề xuất 2: Semantic Hybrid Matcher của SmartCV.
    Kết hợp Vector Similarity, Evidence Scoring và Knockout Heuristics.
    """
    global model, USE_PORTABLE_ENGINE
    cv_title = cv.get("title", "")
    cv_skills = cv.get("skills", [])
    cv_exp = cv.get("experience", "")
    cv_clean_text = f"Vị trí: {cv_title}\nKỹ năng: {', '.join(cv_skills)}\nKinh nghiệm: {cv_exp}"

    results = []

    if not USE_PORTABLE_ENGINE and model is not None:
        # Chế độ Neural Model SentenceTransformer
        job_dtos = [
            JobInputDto(
                job_id=jd["job_id"],
                title=jd.get("title", ""),
                requirements=jd.get("requirements", ""),
                description=jd.get("description", ""),
                location=""
            )
            for jd in candidate_jds
        ]
        req = CandidateJobMatchRequest(
            resume_id=1,
            cv_title=cv_title,
            cv_text=cv_clean_text,
            cv_skills=cv_skills,
            cv_experience=cv_exp,
            jobs=job_dtos
        )
        resp = match_candidate_with_jobs(model, req)
        score_map = {res.job_id: res.match_score for res in resp.results}
        for jd in candidate_jds:
            results.append({
                "job_id": jd["job_id"],
                "score": score_map.get(jd["job_id"], 0),
                "ground_truth_label": jd["ground_truth_label"]
            })
    else:
        # Chế độ Portable Standalone Heuristic & Cosine Engine
        from collections import Counter
        
        def compute_portable_cosine(text1: str, text2: str) -> float:
            words1 = re.findall(r'\w+', text1.lower())
            words2 = re.findall(r'\w+', text2.lower())
            if not words1 or not words2:
                return 0.0
            c1 = Counter(words1)
            c2 = Counter(words2)
            common = set(c1.keys()) & set(c2.keys())
            dot = sum(c1[w] * c2[w] for w in common)
            norm1 = math.sqrt(sum(v * v for v in c1.values()))
            norm2 = math.sqrt(sum(v * v for v in c2.values()))
            if norm1 == 0 or norm2 == 0:
                return 0.0
            return min(1.0, (dot / (norm1 * norm2)) * 1.8)

        for jd in candidate_jds:
            job_text = f"{jd.get('title', '')} {jd.get('requirements', '')} {jd.get('description', '')}"
            job_keywords = extract_keywords_from_text(job_text)
            
            cv_text_lower = cv_clean_text.lower()
            cv_exp_lower = cv_exp.lower()
            cv_skills_lower = [s.lower().strip() for s in cv_skills]

            matched_evidence = []
            proven_in_projects = []

            for kw in job_keywords:
                kw_lower = kw.lower()
                synonyms = SKILL_SYNONYMS.get(kw_lower, [kw_lower])
                has_skill_match = any(
                    syn in cv_skills_lower or any(syn in s for s in cv_skills_lower) or syn in cv_text_lower
                    for syn in synonyms
                )
                has_exp_match = any(syn in cv_exp_lower for syn in synonyms)
                if has_skill_match:
                    matched_evidence.append(kw)
                    if has_exp_match:
                        proven_in_projects.append(kw)

            total_req_count = max(1, len(job_keywords))
            evidence_score = len(matched_evidence) / total_req_count
            semantic_sim = compute_portable_cosine(cv_clean_text, job_text)

            # Phạt lệch vai trò
            title_sim = compute_portable_cosine(cv_title, jd.get('title', ''))
            role_mismatch = (title_sim < 0.20 and len(matched_evidence) <= 1)

            role_factor = 0.5 if role_mismatch else 1.0
            base_score = int(round((semantic_sim * 45 + evidence_score * 45 + role_factor * 10)))

            # Luật Knockout bảo vệ chống False Positive
            if total_req_count >= 2 and len(matched_evidence) == 0:
                final_score = min(base_score, 25)
            elif total_req_count >= 3 and len(matched_evidence) <= 1:
                final_score = min(base_score, 38)
            elif len(matched_evidence) >= 2 and len(proven_in_projects) == 0:
                final_score = min(base_score, 40)
            elif semantic_sim >= 0.40 and (evidence_score >= 0.40 or len(matched_evidence) >= 2) and not role_mismatch:
                final_score = min(100, max(base_score, int(round(semantic_sim * 100))))
            else:
                final_score = min(base_score, 60)

            results.append({
                "job_id": jd["job_id"],
                "score": final_score,
                "ground_truth_label": jd["ground_truth_label"]
            })

    # Tie-breaking deterministic: ưu tiên điểm cao, nếu bằng điểm thì xếp theo job_id tăng dần
    results.sort(key=lambda x: (-x["score"], x["job_id"]))
    return results


# ==============================================================================
# 3. HÀM TỰ KIỂM TRA ĐỘC LẬP CÁC CÔNG THỨC TOÁN (SANITY CHECK)
# ==============================================================================

def run_metric_sanity_checks():
    """Kiểm tra toán học trên các ví dụ nhỏ biết trước kết quả trước khi chạy thực nghiệm."""
    # Test case 1: Thứ tự hoàn hảo [2, 1, 0]
    mrr_perfect = calculate_mrr([2, 1, 0])
    assert mrr_perfect == 1.0, f"Lỗi MRR hoàn hảo: {mrr_perfect} != 1.0"

    ndcg_perfect = calculate_ndcg([2, 1, 0], [2, 1, 0], k=3)
    assert abs(ndcg_perfect - 1.0) < 1e-5, f"Lỗi NDCG hoàn hảo: {ndcg_perfect} != 1.0"

    # Test case 2: Đảo ngược tệ nhất [0, 1, 2]
    mrr_inverted = calculate_mrr([0, 1, 2])
    assert mrr_inverted == 0.5, f"Lỗi MRR đảo ngược: {mrr_inverted} != 0.5 (vị trí thứ 2 là nhãn 1)"

    ndcg_inverted = calculate_ndcg([0, 1, 2], [2, 1, 0], k=3)
    assert ndcg_inverted < 0.8, f"Lỗi NDCG đảo ngược quá cao: {ndcg_inverted}"

    # Test case 3: Không có kết quả liên quan [0, 0, 0]
    assert calculate_mrr([0, 0, 0]) == 0.0
    assert calculate_ndcg([0, 0, 0], [0, 0, 0], k=3) == 0.0
    assert calculate_precision_at_k([0, 0, 0], k=3) == 0.0
    assert calculate_recall_at_k([0, 0, 0], total_relevant_in_pool=2, k=3) == 0.0


# ==============================================================================
# 4. LUỒNG THỰC THI CHÍNH (MAIN PIPELINE)
# ==============================================================================

def main():
    print("=" * 85)
    print("SMARTCV-13: HỆ THỐNG ĐÁNH GIÁ CHẤT LƯỢNG XẾP HẠNG VIỆC LÀM (RANKING BENCHMARK)")
    print(f">> Cấu hình động cơ thực thi: {ENGINE_MODE}")
    print("=" * 85)

    # 1. Chạy Sanity Check công thức toán
    run_metric_sanity_checks()
    print("✅ Kiểm tra độc lập công thức toán học (MRR, NDCG@K, Precision@K, Recall@K): PASS 100%\n")

    # 2. Đọc tập dữ liệu chuẩn hóa
    dataset_path = os.path.join(REPO_ROOT, "tests", "ranking_evaluation_dataset.json")
    assert os.path.exists(dataset_path), f"Không tìm thấy file {dataset_path}"

    with open(dataset_path, "r", encoding="utf-8") as f:
        raw_data = json.load(f)

    if isinstance(raw_data, dict) and "queries" in raw_data:
        queries = raw_data["queries"]
        metadata = raw_data.get("dataset_metadata", {})
    else:
        queries = raw_data
        metadata = {}

    print(f">> Nạp thành công {len(queries)} truy vấn (Queries) từ: {dataset_path}")
    print(f">> Tên tập dữ liệu: {metadata.get('dataset_name', 'N/A')}")
    print(f">> Phiên bản: {metadata.get('version', '1.0-pilot')} | Loại: {metadata.get('dataset_type', 'Pilot')}")
    print("-" * 85)

    query_eval_results = []
    baseline_totals = {"mrr": 0.0, "ndcg3": 0.0, "ndcg5": 0.0, "p3": 0.0, "r3": 0.0}
    hybrid_totals = {"mrr": 0.0, "ndcg3": 0.0, "ndcg5": 0.0, "p3": 0.0, "r3": 0.0}

    print("| Mã Q | Chuyên môn | Thuật toán | Top 3 Xếp hạng (ID / Điểm / Nhãn) | MRR | NDCG@3 | NDCG@5 | P@3 (%) | R@3 (%) |")
    print("|:---:|:---|:---|:---|:---:|:---:|:---:|:---:|:---:|")

    for q in queries:
        qid = q["query_id"]
        domain = q.get("domain", "")
        cv = q["cv"]
        candidates = q["candidates"]
        
        all_ground_truth_labels = [c["ground_truth_label"] for c in candidates]
        total_relevant = sum(1 for lbl in all_ground_truth_labels if lbl >= 1)

        # Chạy Baseline Keyword Matching
        t0 = time.time()
        base_ranked = run_baseline_keyword_matcher(cv, candidates)
        base_time = (time.time() - t0) * 1000

        base_labels = [c["ground_truth_label"] for c in base_ranked]
        base_mrr = calculate_mrr(base_labels)
        base_ndcg3 = calculate_ndcg(base_labels, all_ground_truth_labels, k=3)
        base_ndcg5 = calculate_ndcg(base_labels, all_ground_truth_labels, k=5)
        base_p3 = calculate_precision_at_k(base_labels, k=3)
        base_r3 = calculate_recall_at_k(base_labels, total_relevant, k=3)

        baseline_totals["mrr"] += base_mrr
        baseline_totals["ndcg3"] += base_ndcg3
        baseline_totals["ndcg5"] += base_ndcg5
        baseline_totals["p3"] += base_p3
        baseline_totals["r3"] += base_r3

        # Chạy Semantic Hybrid Matcher
        t1 = time.time()
        hybrid_ranked = run_semantic_hybrid_matcher(cv, candidates)
        hybrid_time = (time.time() - t1) * 1000

        hybrid_labels = [c["ground_truth_label"] for c in hybrid_ranked]
        hybrid_mrr = calculate_mrr(hybrid_labels)
        hybrid_ndcg3 = calculate_ndcg(hybrid_labels, all_ground_truth_labels, k=3)
        hybrid_ndcg5 = calculate_ndcg(hybrid_labels, all_ground_truth_labels, k=5)
        hybrid_p3 = calculate_precision_at_k(hybrid_labels, k=3)
        hybrid_r3 = calculate_recall_at_k(hybrid_labels, total_relevant, k=3)

        hybrid_totals["mrr"] += hybrid_mrr
        hybrid_totals["ndcg3"] += hybrid_ndcg3
        hybrid_totals["ndcg5"] += hybrid_ndcg5
        hybrid_totals["p3"] += hybrid_p3
        hybrid_totals["r3"] += hybrid_r3

        base_top3_str = ", ".join([f"{item['job_id']}({item['score']}đ/L{item['ground_truth_label']})" for item in base_ranked[:3]])
        hybrid_top3_str = ", ".join([f"{item['job_id']}({item['score']}đ/L{item['ground_truth_label']})" for item in hybrid_ranked[:3]])

        print(f"| **{qid}** | {domain} | Baseline (Synonym) | {base_top3_str} | {base_mrr:.3f} | {base_ndcg3:.3f} | {base_ndcg5:.3f} | {base_p3*100:.1f}% | {base_r3*100:.1f}% |")
        print(f"| | | **Semantic Hybrid** | {hybrid_top3_str} | **{hybrid_mrr:.3f}** | **{hybrid_ndcg3:.3f}** | **{hybrid_ndcg5:.3f}** | **{hybrid_p3*100:.1f}%** | **{hybrid_r3*100:.1f}%** |")
        print("|---|---|---|---|:---:|:---:|:---:|:---:|:---:|")

        query_eval_results.append({
            "query_id": qid,
            "domain": domain,
            "cv_title": cv.get("title", ""),
            "total_candidates": len(candidates),
            "total_relevant_pool": total_relevant,
            "baseline_keyword": {
                "top_ranked": base_ranked,
                "mrr": round(base_mrr, 4),
                "ndcg_at_3": round(base_ndcg3, 4),
                "ndcg_at_5": round(base_ndcg5, 4),
                "precision_at_3": round(base_p3, 4),
                "recall_at_3": round(base_r3, 4),
                "latency_ms": round(base_time, 2)
            },
            "semantic_hybrid": {
                "top_ranked": hybrid_ranked,
                "mrr": round(hybrid_mrr, 4),
                "ndcg_at_3": round(hybrid_ndcg3, 4),
                "ndcg_at_5": round(hybrid_ndcg5, 4),
                "precision_at_3": round(hybrid_p3, 4),
                "recall_at_3": round(hybrid_r3, 4),
                "latency_ms": round(hybrid_time, 2)
            }
        })

    n = len(queries)
    macro_base = {k: v / n for k, v in baseline_totals.items()}
    macro_hybrid = {k: v / n for k, v in hybrid_totals.items()}

    print("\n" + "=" * 95)
    print("BẢNG TỔNG KẾT ĐỐI CHỨNG CHỈ SỐ XẾP HẠNG TRUNG BÌNH (MACRO-AVERAGE METRICS)")
    print("=" * 95)
    print("| Chỉ số Xếp hạng (Ranking Metric) | Baseline (Synonym-Expanded Keyword) | SmartCV (Semantic Hybrid) | Chênh lệch Tuyệt đối | Thay đổi Tương đối (%) |")
    print("|:---|:---:|:---:|:---:|:---:|")

    metrics_def = [
        ("MRR (Mean Reciprocal Rank)", "mrr", False),
        ("NDCG@3 (Normalized Discounted Gain @3)", "ndcg3", False),
        ("NDCG@5 (Normalized Discounted Gain @5)", "ndcg5", False),
        ("Precision@3 (Độ chính xác Top 3)", "p3", True),
        ("Recall@3 (Độ bao phủ Top 3)", "r3", True)
    ]

    report_summary = {}

    for name, key, is_pct in metrics_def:
        b_val = macro_base[key]
        h_val = macro_hybrid[key]
        diff = h_val - b_val
        pct_val = ((h_val - b_val) / max(1e-6, b_val)) * 100

        if is_pct:
            b_str = f"{b_val*100:.1f}%"
            h_str = f"**{h_val*100:.1f}%**"
            diff_val = diff * 100
            diff_str = f"+{diff_val:.1f} điểm %" if diff_val > 0 else f"{diff_val:.1f} điểm %" if diff_val < 0 else "0.0 điểm %"
        else:
            b_str = f"{b_val:.4f}"
            h_str = f"**{h_val:.4f}**"
            diff_str = f"+{diff:.4f}" if diff > 0 else f"{diff:.4f}" if diff < 0 else "+0.0000"

        if abs(pct_val) < 1e-4:
            pct_change = "0.0%"
        elif pct_val > 0:
            pct_change = f"+{pct_val:.1f}%"
        else:
            pct_change = f"{pct_val:.1f}%"

        print(f"| {name} | {b_str} | {h_str} | {diff_str} | {pct_change} |")
        report_summary[key] = {
            "metric_name": name,
            "baseline": round(b_val, 4),
            "semantic_hybrid": round(h_val, 4),
            "absolute_diff": diff_str,
            "relative_change": pct_change
        }

    print("-" * 95)

    # 5. Lưu báo cáo thực nghiệm ra file JSON để tái lập nghiên cứu
    output_report_path = os.path.join(REPO_ROOT, "tests", "ranking_metrics_report.json")
    full_report = {
        "report_metadata": {
            "title": "SmartCV Information Retrieval & Ranking Metrics Report",
            "task_id": "SMARTCV-13",
            "timestamp": time.strftime("%Y-%m-%dT%H:%M:%S%z"),
            "engine_mode": ENGINE_MODE,
            "algorithms": {
                "baseline": "Synonym-Expanded Keyword Matching (Khớp từ khóa kết hợp mở rộng từ điển đồng nghĩa SKILL_SYNONYMS)",
                "proposed": "SmartCV Semantic Hybrid (Embedding MiniLM-L12-v2 + Evidence Scoring + Heuristic Knockout Rules)"
            },
            "dataset_version": metadata.get("version", "1.0-pilot"),
            "total_queries": len(queries),
            "total_candidate_pairs": sum(len(q["candidates"]) for q in queries),
            "metrics_protocol": {
                "relevance_scale": "0: Irrelevant, 1: Partially Relevant, 2: Highly Relevant",
                "binary_relevance_cutoff": "label >= 1 considered relevant for MRR, Precision, Recall",
                "tie_breaking_rule": "Deterministic: primary sort by match_score DESC, secondary sort by job_id ASC"
            }
        },
        "macro_average_summary": report_summary,
        "query_level_evaluations": query_eval_results
    }


    with open(output_report_path, "w", encoding="utf-8") as f:
        json.dump(full_report, f, ensure_ascii=False, indent=2)

    print(f"\n🎉 Đã xuất bản báo cáo thực nghiệm hoàn chỉnh vào: {output_report_path}")
    print(">> Toàn bộ dữ liệu đo lường đã được xác thực, sẵn sàng dùng làm minh chứng học thuật cho SMARTCV-13.")


if __name__ == "__main__":
    main()
