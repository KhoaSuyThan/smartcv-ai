"""
SMARTCV-17: Script Thực Nghiệm Đối Chứng Các Phương Pháp Xếp Hạng Việc Làm (Ranking Evaluation Script)
Đối chứng thực nghiệm 4 phương pháp trên cùng tập dữ liệu Listwise:
1. Exact Keyword Matching (Baseline 1: So khớp từ khóa thô)
2. Synonym-Expanded Keyword Matching (Baseline 2: So khớp từ khóa mở rộng từ điển đồng nghĩa)
3. Pure Dense Vector Embedding (Baseline 3: Cosine Similarity MiniLM-L12-v2 thuần túy)
4. Semantic Hybrid Matcher (SmartCV Proposed: Đa thành phần + Heuristic Knockout Rules)

Tính toán các chỉ số Information Retrieval (IR) chuẩn quốc tế:
MRR, NDCG@3, NDCG@5, MAP, Precision@3, Recall@3.
Tích hợp kiểm định thống kê Paired t-test và kiểm tra tính toàn vẹn Dataset SHA-256.
"""

import json
import os
import sys
import math
import time
import re
import hashlib
from collections import Counter
from typing import List, Dict, Any, Tuple

if hasattr(sys.stdout, 'reconfigure'):
    sys.stdout.reconfigure(encoding='utf-8')

# Tránh xung đột runtime OpenMP kép (libiomp5md.dll) trên môi trường Windows Anaconda
os.environ["KMP_DUPLICATE_LIB_OK"] = "TRUE"

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
sys.path.insert(0, os.path.join(REPO_ROOT, "AiMatchService"))

ALLOW_PORTABLE = os.environ.get("FORCE_PORTABLE") == "1" or "--portable" in sys.argv
USE_PORTABLE_ENGINE = False
model = None

try:
    # pyrefly: ignore[missing-import]
    import numpy as np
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
    ENGINE_MODE = "NEURAL_MODEL (paraphrase-multilingual-MiniLM-L12-v2, 384-dim)"
except Exception as e:
    if ALLOW_PORTABLE:
        USE_PORTABLE_ENGINE = True
        import numpy as np
        ENGINE_MODE = "PORTABLE_ENGINE (Zero-Dependency Cosine + Heuristics - Chế độ kích hoạt tường minh)"
        print(f"⚠️ Chú ý: Không nạp được Neural Model ({e}). Đang chạy chế độ PORTABLE do cờ --portable / FORCE_PORTABLE=1 đã được bật.")
    else:
        print("❌ LỖI NGHIÊM TRỌNG: Không thể nạp mô hình SentenceTransformer ('paraphrase-multilingual-MiniLM-L12-v2')!")
        print(f"   Chi tiết lỗi: {e}")
        print("   Để tránh ngầm tạo báo cáo bằng Portable Engine gây sai lệch nghiên cứu, script đã dừng lại.")
        print("   Nếu bạn CHỦ ĐỘNG muốn chạy chế độ Portable Engine không phụ thuộc mô hình, hãy thêm tham số: python tests/evaluate_ranking_metrics.py --portable")
        sys.exit(1)

# Kiểm tra Scipy cho kiểm định thống kê
SCIPY_AVAILABLE = False
try:
    from scipy import stats
    SCIPY_AVAILABLE = True
except Exception:
    SCIPY_AVAILABLE = False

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


def calculate_average_precision(ranked_labels: List[int], total_relevant_in_pool: int, rel_threshold: int = 1) -> float:
    """
    Average Precision (AP): Trung bình độ chính xác tại mỗi vị trí có tài liệu liên quan.
    AP = sum_{k=1}^M (P@k * I(rel_k >= rel_threshold)) / total_relevant_in_pool.
    """
    if total_relevant_in_pool <= 0:
        return 0.0
    cum_hits = 0
    sum_precisions = 0.0
    for k, lbl in enumerate(ranked_labels, start=1):
        if lbl >= rel_threshold:
            cum_hits += 1
            precision_at_k = cum_hits / k
            sum_precisions += precision_at_k
    return sum_precisions / total_relevant_in_pool


def calculate_precision_at_k(ranked_labels: List[int], k: int, rel_threshold: int = 1) -> float:
    """
    Precision@K: Tỷ lệ JD có liên quan (label >= rel_threshold) trong top K kết quả đầu tiên.
    """
    if not ranked_labels or k <= 0:
        return 0.0
    effective_k = min(k, len(ranked_labels))
    hits = sum(1 for lbl in ranked_labels[:effective_k] if lbl >= rel_threshold)
    return hits / effective_k


def calculate_recall_at_k(ranked_labels: List[int], total_relevant_in_pool: int, k: int, rel_threshold: int = 1) -> float:
    """
    Recall@K: Tỷ lệ JD có liên quan trong top K chia cho tổng số JD liên quan trong toàn bộ Candidate Set.
    """
    if total_relevant_in_pool <= 0 or k <= 0:
        return 0.0
    effective_k = min(k, len(ranked_labels))
    hits = sum(1 for lbl in ranked_labels[:effective_k] if lbl >= rel_threshold)
    return min(1.0, hits / total_relevant_in_pool)


# ==============================================================================
# 2. THUẬT TOÁN ĐỐI CHỨNG (4 MATCHING ALGORITHMS)
# ==============================================================================

def run_exact_keyword_matcher(cv: Dict[str, Any], candidate_jds: List[Dict[str, Any]]) -> List[Dict[str, Any]]:
    """
    Phương pháp 1: Exact Keyword Matching (Baseline 1).
    So khớp từ khóa kỹ thuật thô, KHÔNG mở rộng qua từ điển đồng nghĩa (SKILL_SYNONYMS).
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
                if len(kw) <= 2:
                    if re.search(rf"\b{re.escape(kw_lower)}\b", cv_text):
                        matched_count += 1
                elif kw_lower in cv_text:
                    matched_count += 1
            score = round((matched_count / len(jd_keywords)) * 100, 2)

        results.append({
            "job_id": jd["job_id"],
            "score": score,
            "ground_truth_label": jd["ground_truth_label"]
        })

    results.sort(key=lambda x: (-x["score"], x["job_id"]))
    return results


def run_synonym_keyword_matcher(cv: Dict[str, Any], candidate_jds: List[Dict[str, Any]]) -> List[Dict[str, Any]]:
    """
    Phương pháp 2: Synonym-Expanded Keyword Matching (Baseline 2).
    So khớp từ khóa kết hợp mở rộng từ điển đồng nghĩa chuyên ngành (SKILL_SYNONYMS).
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

    results.sort(key=lambda x: (-x["score"], x["job_id"]))
    return results


def run_pure_dense_embedding_matcher(cv: Dict[str, Any], candidate_jds: List[Dict[str, Any]]) -> List[Dict[str, Any]]:
    """
    Phương pháp 3: Pure Dense Vector Embedding (Baseline 3).
    Chỉ dùng độ tương đồng Cosine Similarity giữa Vector nhúng của CV và JD bằng MiniLM-L12-v2 (384 chiều).
    KHÔNG áp dụng Evidence Scoring, KHÔNG áp dụng Title Weight và KHÔNG áp dụng Knockout Rules.
    """
    global model, USE_PORTABLE_ENGINE
    cv_clean_text = f"Vị trí: {cv.get('title', '')}\nKỹ năng: {', '.join(cv.get('skills', []))}\nKinh nghiệm: {cv.get('experience', '')}"
    results = []

    if not USE_PORTABLE_ENGINE and model is not None:
        cv_vector = model.encode(cv_clean_text, normalize_embeddings=True)
        jd_texts = [f"{jd.get('title', '')}\nYêu cầu: {jd.get('requirements', '')}\nMô tả: {jd.get('description', '')}" for jd in candidate_jds]
        jd_vectors = model.encode(jd_texts, batch_size=len(jd_texts), normalize_embeddings=True)

        for idx, jd in enumerate(candidate_jds):
            raw_cosine = float(np.dot(cv_vector, jd_vectors[idx]))
            sim = max(0.0, min(1.0, raw_cosine))
            score = round(sim * 100, 2)
            results.append({
                "job_id": jd["job_id"],
                "score": score,
                "ground_truth_label": jd["ground_truth_label"]
            })
    else:
        # Portable mode: Cosine TF-IDF xấp xỉ
        def portable_cosine(t1: str, t2: str) -> float:
            w1 = re.findall(r'\w+', t1.lower())
            w2 = re.findall(r'\w+', t2.lower())
            if not w1 or not w2:
                return 0.0
            c1, c2 = Counter(w1), Counter(w2)
            comm = set(c1.keys()) & set(c2.keys())
            dot = sum(c1[w] * c2[w] for w in comm)
            norm1 = math.sqrt(sum(v*v for v in c1.values()))
            norm2 = math.sqrt(sum(v*v for v in c2.values()))
            if norm1 == 0 or norm2 == 0:
                return 0.0
            return min(1.0, (dot / (norm1 * norm2)) * 1.8)

        for jd in candidate_jds:
            job_text = f"{jd.get('title', '')}\nYêu cầu: {jd.get('requirements', '')}\nMô tả: {jd.get('description', '')}"
            sim = portable_cosine(cv_clean_text, job_text)
            score = round(sim * 100, 2)
            results.append({
                "job_id": jd["job_id"],
                "score": score,
                "ground_truth_label": jd["ground_truth_label"]
            })

    results.sort(key=lambda x: (-x["score"], x["job_id"]))
    return results


def run_semantic_hybrid_matcher(cv: Dict[str, Any], candidate_jds: List[Dict[str, Any]]) -> List[Dict[str, Any]]:
    """
    Phương pháp 4: Semantic Hybrid Matcher của SmartCV (Proposed Method).
    Kết hợp Dense Vector Similarity (45%) + Skill Evidence trong dự án (45%) + Title/Seniority (10%) + Knockout Heuristics.
    """
    global model, USE_PORTABLE_ENGINE
    cv_title = cv.get("title", "")
    cv_skills = cv.get("skills", [])
    cv_exp = cv.get("experience", "")
    cv_clean_text = f"Vị trí: {cv_title}\nKỹ năng: {', '.join(cv_skills)}\nKinh nghiệm: {cv_exp}"

    results = []

    if not USE_PORTABLE_ENGINE and model is not None:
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

            title_sim = compute_portable_cosine(cv_title, jd.get('title', ''))
            role_mismatch = (title_sim < 0.20 and len(matched_evidence) <= 1)

            role_factor = 0.5 if role_mismatch else 1.0
            base_score = int(round((semantic_sim * 45 + evidence_score * 45 + role_factor * 10)))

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

    results.sort(key=lambda x: (-x["score"], x["job_id"]))
    return results


# ==============================================================================
# 3. TỰ KIỂM TRA ĐỘC LẬP CÁC CÔNG THỨC TOÁN (SANITY CHECK)
# ==============================================================================

def run_metric_sanity_checks():
    """Kiểm tra toán học trên các ví dụ nhỏ biết trước kết quả trước khi chạy thực nghiệm."""
    # Test case 1: Hoàn hảo
    assert calculate_mrr([2, 1, 0]) == 1.0
    assert abs(calculate_ndcg([2, 1, 0], [2, 1, 0], k=3) - 1.0) < 1e-5
    assert abs(calculate_average_precision([2, 1, 0], total_relevant_in_pool=2) - 1.0) < 1e-5

    # Test case 2: Đảo ngược
    assert calculate_mrr([0, 1, 2]) == 0.5
    assert calculate_ndcg([0, 1, 2], [2, 1, 0], k=3) < 0.8
    # Với [0, 2, 1] và total_relevant=2: P@1=0, P@2=1/2=0.5, P@3=2/3=0.6667 -> AP=(0.5+0.6667)/2 = 0.5833
    ap_val = calculate_average_precision([0, 2, 1], total_relevant_in_pool=2)
    assert abs(ap_val - (0.5 + 2/3)/2) < 1e-4

    # Test case 3: Rỗng / Không liên quan
    assert calculate_mrr([0, 0, 0]) == 0.0
    assert calculate_ndcg([0, 0, 0], [0, 0, 0], k=3) == 0.0
    assert calculate_average_precision([0, 0, 0], total_relevant_in_pool=2) == 0.0
    assert calculate_precision_at_k([0, 0, 0], k=3) == 0.0
    assert calculate_recall_at_k([0, 0, 0], total_relevant_in_pool=2, k=3) == 0.0


# ==============================================================================
# 4. LUỒNG THỰC THI CHÍNH (MAIN PIPELINE)
# ==============================================================================

def main():
    print("=" * 105)
    print("SMARTCV-17: THỰC NGHIỆM ĐỐI CHỨNG CÁC PHƯƠNG PHÁP XẾP HẠNG VIỆC LÀM (RELEVANCE RANKING)")
    print(f">> Động cơ thực thi: {ENGINE_MODE}")
    print("=" * 105)

    # 1. Sanity Check công thức toán
    run_metric_sanity_checks()
    print("✅ Kiểm tra độc lập công thức toán học (MRR, NDCG@K, MAP, Precision@K, Recall@K): PASS 100%\n")

    # 2. Đọc và kiểm tra hash dataset
    dataset_path = os.path.join(REPO_ROOT, "tests", "ranking_evaluation_dataset.json")
    assert os.path.exists(dataset_path), f"Không tìm thấy file {dataset_path}"

    with open(dataset_path, "rb") as f:
        file_bytes = f.read()
        dataset_sha256 = hashlib.sha256(file_bytes).hexdigest()

    raw_data = json.loads(file_bytes.decode("utf-8"))
    if isinstance(raw_data, dict) and "queries" in raw_data:
        queries = raw_data["queries"]
        metadata = raw_data.get("dataset_metadata", {})
    else:
        queries = raw_data
        metadata = {}

    print(f">> Nạp thành công {len(queries)} truy vấn (Queries) từ: {dataset_path}")
    print(f">> Dataset SHA-256: {dataset_sha256}")
    print(f">> Phiên bản: {metadata.get('version', '1.0-pilot')} | Loại: {metadata.get('dataset_type', 'Pilot')}")
    print("-" * 105)

    methods = [
        ("exact_kw", "1. Exact Keyword (Baseline 1)", run_exact_keyword_matcher),
        ("synonym_kw", "2. Synonym Keyword (Baseline 2)", run_synonym_keyword_matcher),
        ("pure_emb", "3. Pure Dense Embedding (Baseline 3)", run_pure_dense_embedding_matcher),
        ("semantic_hybrid", "4. Semantic Hybrid (SmartCV Proposed)", run_semantic_hybrid_matcher),
    ]

    method_totals = {m[0]: {"mrr": 0.0, "ndcg3": 0.0, "ndcg5": 0.0, "map": 0.0, "p3": 0.0, "r3": 0.0} for m in methods}
    query_eval_results = []
    per_query_scores = {m[0]: {"ndcg3": [], "ndcg5": [], "mrr": [], "map": []} for m in methods}

    print("| Mã Q | Lĩnh vực | Phương pháp | Top 3 Xếp hạng (ID / Điểm / Nhãn) | MRR | NDCG@3 | NDCG@5 | MAP | P@3 (%) | R@3 (%) |")
    print("|:---:|:---|:---|:---|:---:|:---:|:---:|:---:|:---:|:---:|")

    for q in queries:
        qid = q["query_id"]
        domain = q.get("domain", "")
        cv = q["cv"]
        candidates = q["candidates"]

        all_gt_labels = [c["ground_truth_label"] for c in candidates]
        total_relevant = sum(1 for lbl in all_gt_labels if lbl >= 1)

        q_res = {
            "query_id": qid,
            "domain": domain,
            "cv_title": cv.get("title", ""),
            "total_candidates": len(candidates),
            "total_relevant_pool": total_relevant,
            "methods": {}
        }

        for m_key, m_name, m_func in methods:
            t0 = time.time()
            ranked = m_func(cv, candidates)
            lat = (time.time() - t0) * 1000

            labels = [c["ground_truth_label"] for c in ranked]
            mrr_val = calculate_mrr(labels)
            ndcg3_val = calculate_ndcg(labels, all_gt_labels, k=3)
            ndcg5_val = calculate_ndcg(labels, all_gt_labels, k=5)
            map_val = calculate_average_precision(labels, total_relevant)
            p3_val = calculate_precision_at_k(labels, k=3)
            r3_val = calculate_recall_at_k(labels, total_relevant, k=3)

            method_totals[m_key]["mrr"] += mrr_val
            method_totals[m_key]["ndcg3"] += ndcg3_val
            method_totals[m_key]["ndcg5"] += ndcg5_val
            method_totals[m_key]["map"] += map_val
            method_totals[m_key]["p3"] += p3_val
            method_totals[m_key]["r3"] += r3_val

            per_query_scores[m_key]["ndcg3"].append(ndcg3_val)
            per_query_scores[m_key]["ndcg5"].append(ndcg5_val)
            per_query_scores[m_key]["mrr"].append(mrr_val)
            per_query_scores[m_key]["map"].append(map_val)

            top3_str = ", ".join([f"{item['job_id']}({item['score']}đ/L{item['ground_truth_label']})" for item in ranked[:3]])

            bold = "**" if m_key == "semantic_hybrid" else ""
            print(f"| {bold}{qid}{bold} | {domain} | {m_name} | {top3_str} | {bold}{mrr_val:.3f}{bold} | {bold}{ndcg3_val:.3f}{bold} | {bold}{ndcg5_val:.3f}{bold} | {bold}{map_val:.3f}{bold} | {bold}{p3_val*100:.1f}%{bold} | {bold}{r3_val*100:.1f}%{bold} |")

            q_res["methods"][m_key] = {
                "method_name": m_name,
                "top_ranked": ranked,
                "mrr": round(mrr_val, 4),
                "ndcg_at_3": round(ndcg3_val, 4),
                "ndcg_at_5": round(ndcg5_val, 4),
                "map": round(map_val, 4),
                "precision_at_3": round(p3_val, 4),
                "recall_at_3": round(r3_val, 4),
                "latency_ms": round(lat, 2)
            }

        print("|---|---|---|---|:---:|:---:|:---:|:---:|:---:|:---:|")
        query_eval_results.append(q_res)

    n = len(queries)
    macro_scores = {m_key: {k: v / n for k, v in method_totals[m_key].items()} for m_key, _, _ in methods}

    print("\n" + "=" * 115)
    print("BẢNG TỔNG KẾT ĐỐI CHỨNG CHỈ SỐ XẾP HẠNG TRUNG BÌNH (MACRO-AVERAGE METRICS)")
    print("=" * 115)
    print("| Chỉ số Xếp hạng | Exact Keyword | Synonym Keyword | Pure Embedding | SmartCV (Semantic Hybrid) | So với Exact KW | So với Synonym KW | So với Pure Emb |")
    print("|:---|:---:|:---:|:---:|:---:|:---:|:---:|:---:|")

    metrics_def = [
        ("MRR (Mean Reciprocal Rank)", "mrr", False),
        ("NDCG@3 (Xếp hạng Top 3)", "ndcg3", False),
        ("NDCG@5 (Xếp hạng Top 5)", "ndcg5", False),
        ("MAP (Mean Average Precision)", "map", False),
        ("Precision@3 (Độ chính xác Top 3)", "p3", True),
        ("Recall@3 (Độ bao phủ Top 3)", "r3", True)
    ]

    report_macro_summary = {}

    for name, key, is_pct in metrics_def:
        exact_v = macro_scores["exact_kw"][key]
        syn_v = macro_scores["synonym_kw"][key]
        emb_v = macro_scores["pure_emb"][key]
        hyb_v = macro_scores["semantic_hybrid"][key]

        diff_exact = hyb_v - exact_v
        diff_syn = hyb_v - syn_v
        diff_emb = hyb_v - emb_v

        def fmt_diff(d, is_p):
            if is_p:
                dv = d * 100
                return f"+{dv:.1f}%" if dv > 0 else f"{dv:.1f}%" if dv < 0 else "0.0%"
            return f"+{d:.4f}" if d > 0 else f"{d:.4f}" if d < 0 else "+0.0000"

        if is_pct:
            e_str, s_str, b_str, h_str = f"{exact_v*100:.1f}%", f"{syn_v*100:.1f}%", f"{emb_v*100:.1f}%", f"**{hyb_v*100:.1f}%**"
        else:
            e_str, s_str, b_str, h_str = f"{exact_v:.4f}", f"{syn_v:.4f}", f"{emb_v:.4f}", f"**{hyb_v:.4f}**"

        d_exact_str = fmt_diff(diff_exact, is_pct)
        d_syn_str = fmt_diff(diff_syn, is_pct)
        d_emb_str = fmt_diff(diff_emb, is_pct)

        print(f"| {name} | {e_str} | {s_str} | {b_str} | {h_str} | {d_exact_str} | {d_syn_str} | {d_emb_str} |")

        report_macro_summary[key] = {
            "metric_name": name,
            "exact_keyword": round(exact_v, 4),
            "synonym_keyword": round(syn_v, 4),
            "pure_embedding": round(emb_v, 4),
            "semantic_hybrid": round(hyb_v, 4),
            "diff_vs_exact": d_exact_str,
            "diff_vs_synonym": d_syn_str,
            "diff_vs_embedding": d_emb_str
        }

    print("-" * 115)

    # 4. Kiểm định thống kê (Paired t-test)
    stats_tests = {}
    if SCIPY_AVAILABLE:
        print("\n>> KẾT QUẢ KIỂM ĐỊNH Ý NGHĨA THỐNG KÊ (PAIRED T-TEST / N=6 QUERIES - MANG TÍNH THĂM DÒ PILOT):")
        for target_metric in ["ndcg3", "ndcg5", "map"]:
            hyb_list = per_query_scores["semantic_hybrid"][target_metric]
            stats_tests[target_metric] = {}
            for base_key in ["exact_kw", "synonym_kw", "pure_emb"]:
                base_list = per_query_scores[base_key][target_metric]
                try:
                    res = stats.ttest_rel(hyb_list, base_list)
                    t_stat = float(res.statistic) if not np.isnan(res.statistic) else 0.0
                    p_val = float(res.pvalue) if not np.isnan(res.pvalue) else 1.0
                except Exception:
                    t_stat, p_val = 0.0, 1.0
                stats_tests[target_metric][base_key] = {
                    "t_statistic": round(t_stat, 4),
                    "p_value": round(p_val, 4)
                }
                print(f"   * {target_metric.upper()} (Hybrid vs {base_key}): t = {t_stat:.4f}, p = {p_val:.4f}")
    else:
        print(">> Chú ý: Scipy không khả dụng, bỏ qua kiểm định thống kê tự động.")

    # 5. Xuất báo cáo thực nghiệm ra file JSON
    output_report_path = os.path.join(REPO_ROOT, "tests", "ranking_metrics_report.json")
    full_report = {
        "report_metadata": {
            "title": "SmartCV Information Retrieval & Relevance Ranking Metrics Report",
            "task_id": "SMARTCV-17",
            "timestamp": time.strftime("%Y-%m-%dT%H:%M:%S%z"),
            "dataset_sha256": dataset_sha256,
            "engine_mode": ENGINE_MODE,
            "methods_evaluated": {
                "exact_kw": "Exact Keyword Matching (So khớp từ khóa kỹ thuật thô, không mở rộng đồng nghĩa)",
                "synonym_kw": "Synonym-Expanded Keyword Matching (Khớp từ khóa kết hợp từ điển đồng nghĩa SKILL_SYNONYMS)",
                "pure_emb": "Pure Dense Embedding (Cosine Similarity MiniLM-L12-v2, 384-dim, không dùng luật nghiệp vụ)",
                "semantic_hybrid": "SmartCV Semantic Hybrid (Embedding MiniLM-L12-v2 45% + Evidence 45% + Level 10% + Knockout Rules)"
            },
            "dataset_version": metadata.get("version", "1.0-pilot"),
            "total_queries": len(queries),
            "total_candidate_pairs": sum(len(q["candidates"]) for q in queries),
            "metrics_protocol": {
                "relevance_scale": "0: Irrelevant, 1: Partially Relevant, 2: Highly Relevant",
                "binary_relevance_cutoff": "label >= 1 considered relevant for MRR, MAP, Precision, Recall",
                "tie_breaking_rule": "Deterministic: primary sort by match_score DESC, secondary sort by job_id ASC"
            },
            "statistical_significance_note": "Với cỡ mẫu pilot N=6 queries, các chỉ số p-value mang tính chất thăm dò phương pháp luận, không khẳng định suy rộng toàn thị trường."
        },
        "macro_average_summary": report_macro_summary,
        "statistical_tests": stats_tests,
        "query_level_evaluations": query_eval_results
    }

    with open(output_report_path, "w", encoding="utf-8") as f:
        json.dump(full_report, f, ensure_ascii=False, indent=2)

    print(f"\n🎉 Đã xuất bản báo cáo thực nghiệm hoàn chỉnh vào: {output_report_path}")
    print(">> Hoàn tất thực nghiệm khoa học SMARTCV-17.")

if __name__ == "__main__":
    main()
