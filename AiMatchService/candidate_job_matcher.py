import os
import re
import time
import hashlib
import json
import threading
from pathlib import Path
import logging
import numpy as np
from collections import OrderedDict
from typing import List, Dict, Any, Optional
from pydantic import BaseModel

logger = logging.getLogger("CandidateJobMatcher")


def _read_cache_limit(env_name: str, default_value: int) -> int:
    """Đọc giới hạn kích thước LRU cache từ biến môi trường một cách an toàn."""
    raw = os.getenv(env_name)
    if raw is None or not raw.strip():
        return default_value
    try:
        return max(10, int(raw.strip()))
    except ValueError:
        return default_value


# Bộ nhớ đệm vector an toàn đa luồng cho JD và CV (In-Memory LRU Vector Cache)
# Key JD: {job_id}_{md5_hash_12chars}, Key CV: {resume_id}_{md5_hash_12chars}
MAX_JD_CACHE_SIZE = _read_cache_limit("SMARTCV_JD_CACHE_MAX_SIZE", 2000)
MAX_CV_CACHE_SIZE = _read_cache_limit("SMARTCV_CV_CACHE_MAX_SIZE", 300)
_JD_VECTOR_CACHE: "OrderedDict[str, np.ndarray]" = OrderedDict()
_CV_VECTOR_CACHE: "OrderedDict[str, np.ndarray]" = OrderedDict()
_VECTOR_CACHE_LOCK = threading.Lock()


def get_cached_jd_vector(job_id: str, content: str) -> Optional[np.ndarray]:
    """Lấy vector JD từ RAM Cache (an toàn đa luồng) nếu nội dung chưa thay đổi."""
    key = f"{job_id}_{hashlib.md5(content.encode('utf-8')).hexdigest()[:12]}"
    with _VECTOR_CACHE_LOCK:
        if key in _JD_VECTOR_CACHE:
            _JD_VECTOR_CACHE.move_to_end(key)
            return _JD_VECTOR_CACHE[key]
    return None


def set_cached_jd_vector(job_id: str, content: str, vector: np.ndarray) -> None:
    """Lưu vector JD vào RAM Cache với giới hạn LRU tối đa MAX_JD_CACHE_SIZE bản ghi."""
    key = f"{job_id}_{hashlib.md5(content.encode('utf-8')).hexdigest()[:12]}"
    with _VECTOR_CACHE_LOCK:
        _JD_VECTOR_CACHE[key] = vector
        _JD_VECTOR_CACHE.move_to_end(key)
        while len(_JD_VECTOR_CACHE) > MAX_JD_CACHE_SIZE:
            _JD_VECTOR_CACHE.popitem(last=False)


def get_cached_cv_vector(resume_id: int, content: str) -> Optional[np.ndarray]:
    """Lấy vector CV từ RAM Cache (an toàn đa luồng) nếu nội dung CV chưa thay đổi."""
    key = f"{resume_id}_{hashlib.md5(content.encode('utf-8')).hexdigest()[:12]}"
    with _VECTOR_CACHE_LOCK:
        if key in _CV_VECTOR_CACHE:
            _CV_VECTOR_CACHE.move_to_end(key)
            return _CV_VECTOR_CACHE[key]
    return None


def set_cached_cv_vector(resume_id: int, content: str, vector: np.ndarray) -> None:
    """Lưu vector CV vào RAM Cache với giới hạn LRU tối đa MAX_CV_CACHE_SIZE bản ghi."""
    key = f"{resume_id}_{hashlib.md5(content.encode('utf-8')).hexdigest()[:12]}"
    with _VECTOR_CACHE_LOCK:
        _CV_VECTOR_CACHE[key] = vector
        _CV_VECTOR_CACHE.move_to_end(key)
        while len(_CV_VECTOR_CACHE) > MAX_CV_CACHE_SIZE:
            _CV_VECTOR_CACHE.popitem(last=False)

# Từ điển đồng nghĩa công nghệ và liên kết kỹ thuật chuẩn xác (không gộp chéo công nghệ khác biệt)
SKILL_SYNONYMS = {
    "c#": ["c#", "csharp", "c-sharp"],
    ".net": [".net", "dotnet", ".net core", ".net framework", "asp.net core", "asp.net"],
    "asp.net": ["asp.net", "asp.net core", "aspnet", "aspnet core"],
    "asp.net core": ["asp.net core", "asp.net", "aspnet core", "aspnet"],
    "entity framework": ["entity framework", "entity framework core", "ef core"],
    "vue": ["vue", "vue.js", "vuejs", "vue 3", "vue3", "vue 2", "vue2"],
    "vue.js": ["vue.js", "vue", "vuejs", "vue 3", "vue3", "vue 2", "vue2"],
    "react": ["react", "react.js", "reactjs"],
    "react native": ["react native", "react-native"],
    "angular": ["angular", "angularjs", "angular 2+"],
    "tailwind": ["tailwind", "tailwindcss", "tailwind css"],
    "html": ["html", "html5"],
    "css": ["css", "css3"],
    "sql": ["sql", "sql server", "mysql", "postgresql", "sqlite", "oracle", "rdbms", "cơ sở dữ liệu", "csdl"],
    "sql server": ["sql server", "mssql", "ms sql", "t-sql", "tsql", "csdl quan hệ", "cơ sở dữ liệu quan hệ"],
    "mysql": ["mysql"],
    "postgresql": ["postgresql", "postgres", "pgsql", "psql"],
    "docker": ["docker", "container", "dockerfile", "docker-compose"],
    "kubernetes": ["kubernetes", "k8s", "k8s cluster"],
    "aws": ["aws", "amazon web services", "ec2", "s3", "lambda", "ecs", "eks"],
    "azure": ["azure", "microsoft azure", "azure devops"],
    "gcp": ["gcp", "google cloud", "google cloud platform"],
    "python": ["python", "python3", "python 3", "py"],
    "fastapi": ["fastapi", "fast-api"],
    "django": ["django"],
    "flask": ["flask"],
    "java": ["java", "core java"],
    "spring boot": ["spring boot", "spring", "spring framework"],
    "node.js": ["node.js", "nodejs", "node"],
    "express": ["express", "express.js", "expressjs"],
    "next.js": ["next.js", "nextjs"],
    "nuxt.js": ["nuxt.js", "nuxtjs"],
    "go": ["go", "golang"],
    "git": ["git", "github", "gitlab", "bitbucket"],
    "github": ["github", "github actions"],
    "gitlab": ["gitlab", "gitlab ci"],
    "microservices": ["microservices", "microservice", "hệ thống phân tán", "distributed systems"],
    "rest api": ["rest api", "restful api", "restful apis", "rest apis", "restful", "rest", "web api", "web service"],
    "restful": ["rest api", "restful api", "restful", "rest", "web api", "web service"],
    "api": ["api", "rest api", "restful api", "rest", "restful", "web api", "web service", "graphql", "grpc"],
    "clean architecture": ["clean architecture", "kiến trúc nhiều lớp", "kiến trúc phần mềm nhiều lớp", "onion architecture", "layered architecture", "ddd"],
    "redis": ["redis", "caching", "cache"],
    "selenium": ["selenium", "selenium webdriver", "webdriver", "automation test", "kiểm thử tự động"],
    "cypress": ["cypress", "e2e testing", "automation test"],
    "postman": ["postman", "api testing", "newman"],
    "nlp": ["nlp", "xử lý ngôn ngữ tự nhiên", "natural language processing", "transformer", "bert", "llm"],
    "machine learning": ["machine learning", "ml", "deep learning", "ai", "trí tuệ nhân tạo"]
}

# Danh mục dùng chung với chức năng đối chiếu từ khóa trong CV Builder.
TECH_KEYWORDS = json.loads(Path(__file__).with_name("tech_keywords.json").read_text(encoding="utf-8"))

# Ánh xạ cụm biến thể/đa từ -> tên chuẩn duy nhất cho bộ tách Longest-Match N-gram (v2.1)
CANONICAL_SURFACE_ALIASES: Dict[str, str] = {
    "restful apis": "REST API",
    "restful api": "REST API",
    "rest apis": "REST API",
    "rest api": "REST API",
    "web api": "REST API",
    "restful": "REST API",
    "rest": "REST API",
    "entity framework core": "Entity Framework",
    "ef core": "Entity Framework",
    "asp.net core": "ASP.NET Core",
    "aspnet core": "ASP.NET Core",
    "asp.net": "ASP.NET",
    "aspnet": "ASP.NET",
    ".net core": ".NET",
    ".net framework": ".NET",
    "dotnet": ".NET",
    "csharp": "C#",
    "c-sharp": "C#",
    "html5": "HTML",
    "css3": "CSS",
    "reactjs": "React",
    "react.js": "React",
    "react-native": "React Native",
    "vuejs": "Vue.js",
    "vue.js": "Vue.js",
    "vue 3": "Vue.js",
    "vue3": "Vue.js",
    "vue 2": "Vue.js",
    "vue2": "Vue.js",
    "vue": "Vue.js",
    "angularjs": "Angular",
    "nodejs": "Node.js",
    "node.js": "Node.js",
    "nextjs": "Next.js",
    "nuxtjs": "Nuxt.js",
    "expressjs": "Express",
    "express.js": "Express",
    "tailwindcss": "Tailwind",
    "tailwind css": "Tailwind",
    "mssql": "SQL Server",
    "ms sql": "SQL Server",
    "t-sql": "SQL Server",
    "tsql": "SQL Server",
    "postgres": "PostgreSQL",
    "pgsql": "PostgreSQL",
    "k8s": "Kubernetes",
    "golang": "Go",
    "google cloud platform": "GCP",
    "google cloud": "GCP",
    "selenium webdriver": "Selenium",
    "python3": "Python",
    "python 3": "Python",
}

# Các kỹ năng phụ trợ dùng chung xuyên vai trò (không đủ đại diện năng lực cốt lõi khi lệch mảng)
AUXILIARY_GENERIC_SKILLS = {
    "git", "github", "gitlab", "bitbucket", "svn",
    "rest api", "api", "rest", "restful",
    "agile", "scrum", "docker", "linux", "postman", "swagger", "ci/cd",
}

_TERM_PATTERN_CACHE: Dict[str, re.Pattern] = {}


def _compile_tech_term_pattern(term: str) -> re.Pattern:
    """Biên dịch regex có biên từ an toàn cho thuật ngữ IT (hỗ trợ C#, .NET, CI/CD, tránh khớp chuỗi con)."""
    key = term.lower().strip()
    cached = _TERM_PATTERN_CACHE.get(key)
    if cached is not None:
        return cached

    escaped = re.escape(key)
    # Ràng buộc ký tự liền trước: không đứng sau chữ/số/gạch dưới (chặn 'nosql'->'sql', 'digital'->'git', 'copy'->'py')
    prefix = r"(?<![a-z0-9_])"
    # Ràng buộc ký tự liền sau: không đứng trước chữ/số/gạch dưới/#/+ (chặn 'javascript'->'java', 'c#'->'c', 'good'->'go')
    suffix = r"(?![a-z0-9_#+])"
    pattern = re.compile(f"{prefix}{escaped}{suffix}", re.IGNORECASE)
    _TERM_PATTERN_CACHE[key] = pattern
    return pattern


def _contains_tech_term(text: str, term: str) -> bool:
    """Kiểm tra thuật ngữ công nghệ có xuất hiện đúng ranh giới từ trong văn bản hay không."""
    if not text or not term:
        return False
    return bool(_compile_tech_term_pattern(term).search(text))


def _build_longest_match_catalog() -> List[tuple]:
    """Tạo danh mục (surface_lower, canonical_name, compiled_pattern) sắp xếp giảm dần theo độ dài."""
    surface_to_canonical: Dict[str, str] = {}
    for kw in TECH_KEYWORDS:
        kw_low = kw.lower().strip()
        surface_to_canonical[kw_low] = CANONICAL_SURFACE_ALIASES.get(kw_low, kw)
    for surface, canonical in CANONICAL_SURFACE_ALIASES.items():
        surface_to_canonical[surface.lower().strip()] = canonical

    # Sắp xếp dài trước -> ngắn sau để cụm dài (ASP.NET Core, RESTful API, JavaScript, SQL Server, NoSQL) chiếm vùng trước
    ordered = sorted(surface_to_canonical.items(), key=lambda item: (-len(item[0]), item[0]))
    return [(surf, canon, _compile_tech_term_pattern(surf)) for surf, canon in ordered]


_LONGEST_MATCH_CATALOG = _build_longest_match_catalog()

MAX_CV_TEXT_LENGTH = 3000
MAX_JD_TEXT_LENGTH = 2000
MAX_BATCH_SIZE = 20

class JobInputDto(BaseModel):
    job_id: str
    title: str
    requirements: Optional[str] = ""
    description: Optional[str] = ""
    location: Optional[str] = ""

class CandidateJobMatchRequest(BaseModel):
    resume_id: int
    cv_title: Optional[str] = ""
    cv_text: str
    cv_skills: List[str] = []
    cv_experience: Optional[str] = ""
    jobs: List[JobInputDto]

class JobMatchResultDto(BaseModel):
    job_id: str
    match_score: int
    match_level: str  # "Phù hợp cao" | "Phù hợp một phần" | "Liên quan thấp" | "Chưa đủ dữ liệu"
    semantic_similarity: float
    evidence_score: float
    matched_evidence: List[str]
    missing_evidence: List[str]
    proven_in_projects: List[str]
    explanation: str

class CandidateJobMatchResponse(BaseModel):
    success: bool
    algorithm_version: str = "v2.1-semantic-hybrid"
    model_name: str = "paraphrase-multilingual-MiniLM-L12-v2"
    resume_id: int
    received_jobs_count: int
    processed_jobs_count: int
    is_truncated: bool
    latency_ms: float
    has_sufficient_data: bool
    results: List[JobMatchResultDto]


def extract_keywords_from_text(text: str) -> List[str]:
    """
    Trích xuất từ khóa kỹ thuật chuẩn theo thuật toán Longest-Match N-gram + Span Masking (v2.1).
    Khắc phục triệt để lỗi tách đôi cụm ('REST API' -> 'REST'+'API', 'ASP.NET Core' -> 3 token)
    và lỗi khớp chuỗi con ('JavaScript' -> 'Java', 'NoSQL' -> 'SQL', 'digital' -> 'Git').
    """
    if not text:
        return []

    occupied = [False] * len(text)
    matched_entries: List[tuple] = []  # (first_pos, canonical_name)
    seen_canonical = set()

    for _surface, canonical, pattern in _LONGEST_MATCH_CATALOG:
        for match in pattern.finditer(text):
            start, end = match.span()
            if any(occupied[start:end]):
                continue
            # Chiếm vùng ký tự của cụm dài nhất để từ con không khớp chồng lặp
            for idx in range(start, end):
                occupied[idx] = True
            if canonical not in seen_canonical:
                seen_canonical.add(canonical)
                matched_entries.append((start, canonical))

    # Nếu đã có giao thức API cụ thể (REST API / GraphQL / gRPC), bỏ token 'API' tổng quát để tránh đếm nhân đôi
    if "API" in seen_canonical and any(k in seen_canonical for k in ("REST API", "GraphQL", "gRPC")):
        matched_entries = [(pos, name) for pos, name in matched_entries if name != "API"]

    matched_entries.sort(key=lambda item: item[0])
    return [name for _pos, name in matched_entries]


def match_single_job(
    cv_vector: np.ndarray,
    jd_vector: np.ndarray,
    cv_title: str,
    cv_skills: List[str],
    cv_text: str,
    cv_exp: str,
    job: JobInputDto
) -> JobMatchResultDto:
    """So khớp chi tiết 1 cặp CV - Job theo tiếp cận Semantic + Evidence Scorer với Knockout Rules tổng quát."""
    
    # 1. TÍNH COSINE SIMILARITY (SEMANTIC RELEVANCE)
    raw_cosine = float(np.dot(cv_vector, jd_vector))
    semantic_sim = max(0.0, min(1.0, raw_cosine))

    # 2. PHÂN TÍCH EVIDENCE COVERAGE
    job_keywords = extract_keywords_from_text(f"{job.title} {job.requirements} {job.description}")

    cv_text_str = cv_text or ""
    cv_exp_str = cv_exp or ""
    cv_skills_list = [s.strip() for s in (cv_skills or []) if s and s.strip()]
    cv_skills_joined = " , ".join(cv_skills_list)

    matched_evidence = []
    missing_evidence = []
    proven_in_projects = []

    for kw in job_keywords:
        kw_lower = kw.lower()
        synonyms = SKILL_SYNONYMS.get(kw_lower, [kw_lower])

        # Đối soát có kiểm tra biên từ để tránh lỗi substring ('py' trong 'copy', 'ai' trong 'email', 'ml' trong 'html')
        has_skill_match = any(
            _contains_tech_term(cv_skills_joined, syn) or _contains_tech_term(cv_text_str, syn)
            for syn in synonyms
        )

        # Kiểm tra xem có bằng chứng thực chiến trong phần kinh nghiệm/dự án không
        has_exp_match = any(_contains_tech_term(cv_exp_str, syn) for syn in synonyms)

        if has_skill_match:
            matched_evidence.append(kw)
            if has_exp_match:
                proven_in_projects.append(kw)
        else:
            missing_evidence.append(kw)

    total_req_count = len(job_keywords)
    evidence_score = (len(matched_evidence) / total_req_count) if total_req_count > 0 else 0.0

    # 3. PHÂN TÍCH ROLE ALIGNMENT (dùng biên từ an toàn để 'ui' không khớp nhầm 'build'/'suite')
    job_title_str = job.title or ""
    cv_title_str = cv_title or ""

    frontend_signals = ["frontend", "front-end", "vue", "vue.js", "react", "angular"]
    backend_signals = ["backend", "back-end", ".net", "asp.net", "c#", "java", "golang", "spring", "spring boot", "python"]
    job_frontend_signals = ["frontend", "front-end", "vue", "vue.js", "react", "angular", "ui", "ui/ux"]
    job_backend_signals = ["backend", "back-end", ".net", "asp.net", "c#", "java", "golang", "spring"]

    is_cv_frontend = any(_contains_tech_term(cv_title_str, x) or _contains_tech_term(cv_skills_joined, x) for x in frontend_signals)
    is_cv_backend = any(_contains_tech_term(cv_title_str, x) or _contains_tech_term(cv_skills_joined, x) for x in backend_signals)
    is_job_backend = any(_contains_tech_term(job_title_str, x) for x in job_backend_signals)
    is_job_frontend = any(_contains_tech_term(job_title_str, x) for x in job_frontend_signals)

    role_mismatch = False
    if is_job_backend and is_cv_frontend and not is_cv_backend:
        role_mismatch = True
    elif is_job_frontend and is_cv_backend and not is_cv_frontend:
        role_mismatch = True

    all_matched_are_auxiliary = (
        len(matched_evidence) > 0
        and all(m.lower() in AUXILIARY_GENERIC_SKILLS for m in matched_evidence)
    )

    # 4. TÍNH ĐIỂM TỔNG HỢP & ÁP DỤNG QUY TẮC CHẶN CỨNG (KNOCKOUT RULES)
    # === TRƯỜNG HỢP ĐẶC BIỆT: JD KHÔNG CÓ TỪ KHÓA KỸ THUẬT RÕ RÀNG ===
    if total_req_count == 0:
        final_score = min(35, int(round(semantic_sim * 45)))
        match_level = "Liên quan thấp"
        explanation = "Bản mô tả công việc chưa nêu rõ yêu cầu kỹ thuật cụ thể; điểm số chỉ phản ánh độ tương đồng văn bản tổng thể, không đại diện cho độ phù hợp năng lực chuyên môn."
        return JobMatchResultDto(
            job_id=job.job_id,
            match_score=final_score,
            match_level=match_level,
            semantic_similarity=round(semantic_sim, 4),
            evidence_score=0.0,
            matched_evidence=[],
            missing_evidence=[],
            proven_in_projects=[],
            explanation=explanation
        )

    role_factor = 0.5 if role_mismatch else 1.0
    base_score = int(round((semantic_sim * 45 + evidence_score * 45 + role_factor * 10)))

    # === QUY TẮC 0: LỆCH NGÀNH HOÀN TOÀN ===
    if total_req_count >= 2 and len(matched_evidence) == 0:
        final_score = min(base_score, 25)
        match_level = "Liên quan thấp"
        explanation = f"CV không có bất kỳ kỹ năng nào phù hợp với yêu cầu tuyển dụng của vị trí {job.title}."

    # === QUY TẮC 0B: LỆCH MẢNG CHUYÊN MÔN VÀ CHỈ KHỚP KỸ NĂNG PHỤ TRỢ (Chuẩn NCKH RQ1 -> 0-32%: Liên quan thấp) ===
    elif role_mismatch and all_matched_are_auxiliary:
        final_score = min(base_score, 32)
        match_level = "Liên quan thấp"
        explanation = f"Lệch mảng chuyên môn với vị trí {job.title} và chỉ trùng kỹ năng phụ trợ ({', '.join(matched_evidence[:3])})."

    # === QUY TẮC 1: CHỈ KHỚP <= 1 KỸ NĂNG TRÊN JD NHIỀU YÊU CẦU (0-39%: Liên quan thấp) ===
    elif total_req_count >= 3 and len(matched_evidence) <= 1:
        final_score = min(base_score, 35)
        match_level = "Liên quan thấp"
        one_skill_name = matched_evidence[0] if matched_evidence else "N/A"
        explanation = f"Hồ sơ chỉ có 1 bằng chứng kỹ năng ({one_skill_name}) trên tổng số {total_req_count} yêu cầu cốt lõi của vị trí {job.title}."

    # === QUY TẮC 1A: LỆCH MẢNG NHẸ TRONG IT NHƯNG CÓ KỸ NĂNG CHUYÊN MÔN CHỒNG LẤP -> 40-55% (Phù hợp một phần) ===
    elif role_mismatch:
        final_score = min(55, max(40, base_score))
        match_level = "Phù hợp một phần"
        explanation = f"Cùng ngành CNTT nhưng hơi lệch mảng với vị trí {job.title}. Đã khớp {len(matched_evidence)}/{total_req_count} kỹ năng; còn thiếu: {', '.join(missing_evidence[:3])}."

    # === QUY TẮC 2: CÓ LIỆT KÊ KỸ NĂNG NHƯNG CHƯA CÓ BẰNG CHỨNG DỰ ÁN -> 40-50% (Phù hợp một phần) ===
    elif len(matched_evidence) >= 2 and len(proven_in_projects) == 0:
        final_score = min(50, max(40, base_score))
        match_level = "Phù hợp một phần"
        explanation = f"CV có liệt kê kỹ năng ({', '.join(matched_evidence[:4])}) nhưng chưa thấy mô tả trong phần kinh nghiệm hoặc dự án thực tế."

    # === QUY TẮC 3: PHÙ HỢP CAO (70-100%, YÊU CẦU ĐỒNG THỜI SEMANTIC + EVIDENCE + THỰC CHIẾN) ===
    elif (
        semantic_sim >= 0.45 
        and (evidence_score >= 0.50 or len(matched_evidence) >= 3)
        and len(proven_in_projects) >= 1 
        and not role_mismatch
    ):
        final_score = min(100, max(base_score, int(round(semantic_sim * 100))))
        # Nếu vẫn còn thiếu từ 2 kỹ năng cốt lõi trở lên, cap ở mức 85 (không được cho 90-100)
        if len(missing_evidence) >= 2 and final_score > 85:
            final_score = 85
        
        if final_score >= 70:
            match_level = "Phù hợp cao"
            explanation = f"Độ tương thích ngữ nghĩa tốt ({round(semantic_sim, 2)}). Tìm thấy {len(matched_evidence)} kỹ năng phù hợp ({len(proven_in_projects)} kỹ năng có trong ngữ cảnh dự án/kinh nghiệm)."
        else:
            final_score = max(40, final_score)
            match_level = "Phù hợp một phần"
            explanation = f"Có nền tảng liên quan ({round(semantic_sim, 2)}), nhưng còn thiếu một số yêu cầu: {', '.join(missing_evidence[:3])}."

    # === QUY TẮC 4: PHÙ HỢP MỘT PHẦN (40-69%) ===
    elif (semantic_sim >= 0.28 or len(matched_evidence) >= 2):
        final_score = min(66, max(40, base_score))
        match_level = "Phù hợp một phần"
        explanation = f"Đáp ứng một phần yêu cầu ({len(matched_evidence)}/{total_req_count} kỹ năng). Còn thiếu: {', '.join(missing_evidence[:3])}."

    # === QUY TẮC 5: LIÊN QUAN THẤP ===
    else:
        final_score = min(base_score, 35)
        match_level = "Liên quan thấp"
        explanation = "Hệ thống chưa tìm thấy nhiều điểm tương đồng về chuyên môn hoặc kỹ năng cốt lõi giữa CV và tin tuyển dụng."

    return JobMatchResultDto(
        job_id=job.job_id,
        match_score=final_score,
        match_level=match_level,
        semantic_similarity=round(semantic_sim, 4),
        evidence_score=round(evidence_score, 4),
        matched_evidence=matched_evidence,
        missing_evidence=missing_evidence,
        proven_in_projects=proven_in_projects,
        explanation=explanation
    )


def match_candidate_with_jobs(model, req: CandidateJobMatchRequest) -> CandidateJobMatchResponse:
    """Hàm xử lý batch matching cho 1 ứng viên với danh sách tin tuyển dụng."""
    t0 = time.time()
    received_count = len(req.jobs) if req.jobs else 0

    if not req.jobs:
        return CandidateJobMatchResponse(
            success=True,
            resume_id=req.resume_id,
            received_jobs_count=0,
            processed_jobs_count=0,
            is_truncated=False,
            latency_ms=0.0,
            has_sufficient_data=True,
            results=[]
        )

    # Giới hạn batch tối đa 20 job để đảm bảo latency SLA
    is_truncated = received_count > MAX_BATCH_SIZE
    jobs_to_process = req.jobs[:MAX_BATCH_SIZE]

    # Cắt độ dài CV text để bảo đảm an toàn bộ nhớ
    cv_clean_text = (req.cv_text or "").strip()
    if len(cv_clean_text) > MAX_CV_TEXT_LENGTH:
        cv_clean_text = cv_clean_text[:MAX_CV_TEXT_LENGTH]

    # Giới hạn số lượng và độ dài từng skill trong cv_skills
    sanitized_skills = [s[:50].strip() for s in (req.cv_skills or [])[:50] if s and s.strip()]

    has_sufficient_data = bool(cv_clean_text and (len(cv_clean_text) >= 50 or sanitized_skills))

    if not has_sufficient_data:
        results = [
            JobMatchResultDto(
                job_id=j.job_id,
                match_score=0,
                match_level="Chưa đủ dữ liệu",
                semantic_similarity=0.0,
                evidence_score=0.0,
                matched_evidence=[],
                missing_evidence=extract_keywords_from_text(f"{j.title} {j.requirements}"),
                proven_in_projects=[],
                explanation="CV chưa có đủ thông tin về kỹ năng hoặc mô tả dự án để phân tích đối soát."
            )
            for j in jobs_to_process
        ]
        latency_ms = round((time.time() - t0) * 1000, 2)
        logger.info(f"[CandidateJobMatcher] Resume #{req.resume_id}: Insufficient data ({latency_ms}ms)")
        return CandidateJobMatchResponse(
            success=True,
            resume_id=req.resume_id,
            received_jobs_count=received_count,
            processed_jobs_count=len(results),
            is_truncated=is_truncated,
            latency_ms=latency_ms,
            has_sufficient_data=False,
            results=results
        )

    # 1. Chuẩn bị danh sách JD text và kiểm tra In-Memory Vector Cache
    jd_vectors = [None] * len(jobs_to_process)
    jd_texts_to_encode = []
    jd_meta_to_encode = []  # List of tuples: (original_index, job_id, text_content)

    for i, j in enumerate(jobs_to_process):
        combined = f"Vị trí: {j.title}\nYêu cầu: {j.requirements}\nMô tả: {j.description}"
        if len(combined) > MAX_JD_TEXT_LENGTH:
            combined = combined[:MAX_JD_TEXT_LENGTH]

        cached_vec = get_cached_jd_vector(j.job_id, combined)
        if cached_vec is not None:
            jd_vectors[i] = cached_vec
        else:
            jd_texts_to_encode.append(combined)
            jd_meta_to_encode.append((i, j.job_id, combined))

    # 2. Lấy hoặc Encode Vector cho CV (có LRU Cache theo resume_id + hash nội dung để tránh encode lặp lại)
    cv_vector = get_cached_cv_vector(req.resume_id, cv_clean_text)
    if cv_vector is None:
        cv_vector = model.encode(cv_clean_text, normalize_embeddings=True)
        set_cached_cv_vector(req.resume_id, cv_clean_text, cv_vector)

    # 3. Chỉ encode mạng nơ-ron cho các tin tuyển dụng chưa có trong cache
    # Không ép batch_size=len(...) để tôn trọng trần SMARTCV_ONNX_MAX_BATCH_SIZE chống tăng vọt RAM
    if jd_texts_to_encode:
        encoded_vecs = model.encode(jd_texts_to_encode, normalize_embeddings=True)
        for k, (orig_idx, j_id, text_content) in enumerate(jd_meta_to_encode):
            vec = encoded_vecs[k]
            jd_vectors[orig_idx] = vec
            set_cached_jd_vector(j_id, text_content, vec)

    results = []
    for i, job in enumerate(jobs_to_process):
        res = match_single_job(
            cv_vector=cv_vector,
            jd_vector=jd_vectors[i],
            cv_title=req.cv_title or "",
            cv_skills=sanitized_skills,
            cv_text=cv_clean_text,
            cv_exp=req.cv_experience or "",
            job=job
        )
        results.append(res)

    latency_ms = round((time.time() - t0) * 1000, 2)
    logger.info(f"[CandidateJobMatcher] Resume #{req.resume_id}: Processed {len(results)}/{received_count} jobs in {latency_ms}ms (Truncated: {is_truncated})")

    return CandidateJobMatchResponse(
        success=True,
        resume_id=req.resume_id,
        received_jobs_count=received_count,
        processed_jobs_count=len(results),
        is_truncated=is_truncated,
        latency_ms=latency_ms,
        has_sufficient_data=True,
        results=results
    )


# =========================================================================
# CHỈ MỤC VECTOR TIN TUYỂN DỤNG BỀN VỮNG (GLOBAL SEMANTIC RANKING < 50ms)
# =========================================================================

JD_INDEX_CACHE_DIR = Path(__file__).resolve().parent / "cache"
JD_INDEX_NPZ_PATH = JD_INDEX_CACHE_DIR / "jd_vector_index.npz"
JD_INDEX_META_PATH = JD_INDEX_CACHE_DIR / "jd_vector_meta.json"


class JobIndexSyncRequest(BaseModel):
    jobs: List[JobInputDto]


class JobRankRequest(BaseModel):
    resume_id: int
    cv_title: str = ""
    cv_text: str = ""
    cv_skills: List[str] = []
    cv_experience: str = ""
    candidate_job_ids: List[str] = []


def _compute_hybrid_score_fast(
    raw_cosine: float,
    job_title: str,
    job_keywords: List[str],
    cv_matched_kw_set: set,
    cv_exp_kw_set: set,
    is_cv_frontend: bool,
    is_cv_backend: bool,
) -> int:
    """
    Tính chính xác 100% điểm MatchScore (0-100) giống hệt match_single_job
    nhưng chạy O(K) bằng set-lookup trên từ khóa đã bóc sẵn (tốc độ < 5ms cho 336+ JD).
    """
    semantic_sim = max(0.0, min(1.0, float(raw_cosine)))
    total_req_count = len(job_keywords)

    if total_req_count == 0:
        return min(35, int(round(semantic_sim * 45)))

    matched_count = 0
    proven_count = 0
    all_matched_are_auxiliary = True

    for kw in job_keywords:
        kw_lower = kw.lower()
        if kw_lower in cv_matched_kw_set:
            matched_count += 1
            if kw_lower in cv_exp_kw_set:
                proven_count += 1
            if kw_lower not in AUXILIARY_GENERIC_SKILLS:
                all_matched_are_auxiliary = False

    if matched_count == 0:
        all_matched_are_auxiliary = False

    missing_count = total_req_count - matched_count
    evidence_score = matched_count / total_req_count

    job_frontend_signals = ("frontend", "front-end", "vue", "vue.js", "react", "angular", "ui", "ui/ux")
    job_backend_signals = ("backend", "back-end", ".net", "asp.net", "c#", "java", "golang", "spring")
    is_job_backend = any(_contains_tech_term(job_title, x) for x in job_backend_signals)
    is_job_frontend = any(_contains_tech_term(job_title, x) for x in job_frontend_signals)

    role_mismatch = False
    if is_job_backend and is_cv_frontend and not is_cv_backend:
        role_mismatch = True
    elif is_job_frontend and is_cv_backend and not is_cv_frontend:
        role_mismatch = True

    role_factor = 0.5 if role_mismatch else 1.0
    base_score = int(round((semantic_sim * 45 + evidence_score * 45 + role_factor * 10)))

    if total_req_count >= 2 and matched_count == 0:
        return min(base_score, 25)
    # Chuẩn NCKH RQ1: lệch mảng chuyên môn và chỉ khớp kỹ năng phụ trợ bị chặn <= 32% (đồng nhất 100% Vòng 2)
    if role_mismatch and all_matched_are_auxiliary:
        return min(base_score, 32)
    if total_req_count >= 3 and matched_count <= 1:
        return min(base_score, 35)
    if role_mismatch:
        return min(55, max(40, base_score))
    if matched_count >= 2 and proven_count == 0:
        return min(50, max(40, base_score))
    if (
        semantic_sim >= 0.45
        and (evidence_score >= 0.50 or matched_count >= 3)
        and proven_count >= 1
        and not role_mismatch
    ):
        final_score = min(100, max(base_score, int(round(semantic_sim * 100))))
        if missing_count >= 2 and final_score > 85:
            final_score = 85
        return final_score if final_score >= 70 else max(40, final_score)
    if semantic_sim >= 0.28 or matched_count >= 2:
        return min(66, max(40, base_score))
    return min(base_score, 35)


class JobVectorIndexStore:
    """
    Lưu chỉ mục vector 384 chiều + từ khóa kỹ năng đã bóc sẵn cho toàn bộ tin tuyển dụng trên RAM + đĩa (.npz/.json).
    - Tự động nạp lại từ đĩa lúc khởi động (< 20ms cho 336+ tin), không cần sửa Database.
    - Chỉ encode lại các tin mới hoặc thay đổi nội dung (so sánh MD5 12 ký tự).
    - Hỗ trợ xếp hạng Hybrid toàn cục (Cosine + Evidence + Knockout Rules) khớp 100% điểm Vòng 2 trong < 15ms.
    """

    def __init__(self, npz_path: Path = JD_INDEX_NPZ_PATH, meta_path: Path = JD_INDEX_META_PATH):
        self.npz_path = npz_path
        self.meta_path = meta_path
        self._lock = threading.Lock()
        # job_id (str) -> (md5_hash_12chars, vector_384d, title, keywords_list, has_meta_v2)
        self._records: Dict[str, tuple[str, np.ndarray, str, List[str], bool]] = {}
        self._load_from_disk()

    def count(self) -> int:
        with self._lock:
            return len(self._records)

    def _build_jd_text(self, job: JobInputDto) -> str:
        combined = f"Vị trí: {job.title}\nYêu cầu: {job.requirements}\nMô tả: {job.description}"
        if len(combined) > MAX_JD_TEXT_LENGTH:
            combined = combined[:MAX_JD_TEXT_LENGTH]
        return combined

    def _content_hash(self, text: str) -> str:
        return hashlib.md5(text.encode("utf-8")).hexdigest()[:12]

    def _load_from_disk(self) -> None:
        if not self.npz_path.exists() or not self.meta_path.exists():
            return
        try:
            meta = json.loads(self.meta_path.read_text(encoding="utf-8"))
            job_ids = meta.get("job_ids", [])
            hashes = meta.get("hashes", [])
            titles = meta.get("titles")
            keywords_list = meta.get("keywords")
            has_v2 = (
                isinstance(titles, list) and len(titles) == len(job_ids)
                and isinstance(keywords_list, list) and len(keywords_list) == len(job_ids)
            )
            if not job_ids or len(job_ids) != len(hashes):
                return

            with np.load(self.npz_path) as data:
                vectors = np.asarray(data["vectors"], dtype=np.float32)

            if vectors.ndim != 2 or vectors.shape[0] != len(job_ids):
                return

            with self._lock:
                self._records.clear()
                for idx, jid in enumerate(job_ids):
                    vec = vectors[idx]
                    title = str(titles[idx]) if has_v2 else ""
                    kws = list(keywords_list[idx]) if has_v2 else []
                    self._records[str(jid)] = (str(hashes[idx]), vec, title, kws, has_v2)

            # Đồng bộ vào _JD_VECTOR_CACHE để Vòng 2 đạt Cache HIT tức thì
            with _VECTOR_CACHE_LOCK:
                for idx, jid in enumerate(job_ids):
                    key = f"{jid}_{hashes[idx]}"
                    _JD_VECTOR_CACHE[key] = vectors[idx]
                    _JD_VECTOR_CACHE.move_to_end(key)
                    while len(_JD_VECTOR_CACHE) > MAX_JD_CACHE_SIZE:
                        _JD_VECTOR_CACHE.popitem(last=False)

            logger.info(f"[JobVectorIndexStore] Đã nạp {len(job_ids)} vector tin tuyển dụng từ đĩa.")
        except Exception as ex:
            logger.warning(f"[JobVectorIndexStore] Không thể nạp chỉ mục từ đĩa: {ex}")

    def _save_to_disk_unlocked(self) -> None:
        """Ghi atomic (.tmp -> replace) tránh hỏng file khi container tắt đột ngột."""
        try:
            self.npz_path.parent.mkdir(parents=True, exist_ok=True)
            job_ids = list(self._records.keys())
            if not job_ids:
                return
            hashes = [self._records[jid][0] for jid in job_ids]
            vectors = np.vstack([self._records[jid][1] for jid in job_ids]).astype(np.float32)
            titles = [self._records[jid][2] for jid in job_ids]
            keywords = [self._records[jid][3] for jid in job_ids]

            tmp_npz = self.npz_path.with_name(self.npz_path.stem + ".tmp.npz")
            np.savez(tmp_npz, vectors=vectors)
            tmp_npz.replace(self.npz_path)

            tmp_meta = self.meta_path.with_suffix(".tmp")
            tmp_meta.write_text(
                json.dumps({"job_ids": job_ids, "hashes": hashes, "titles": titles, "keywords": keywords}, ensure_ascii=False),
                encoding="utf-8",
            )
            tmp_meta.replace(self.meta_path)
        except Exception as ex:
            logger.warning(f"[JobVectorIndexStore] Lỗi lưu chỉ mục xuống đĩa: {ex}")

    def sync_jobs(self, model, jobs: List[JobInputDto]) -> Dict[str, Any]:
        """Đồng bộ lô tin tuyển dụng vào chỉ mục: chỉ encode các tin mới/đổi nội dung và bổ sung keywords nếu thiếu."""
        t0 = time.time()
        if not jobs:
            return {"success": True, "encoded_count": 0, "skipped_count": 0, "total_indexed": self.count(), "latency_ms": 0.0}

        to_encode_meta: List[tuple[str, str, str, str, List[str]]] = []
        meta_upgraded = False
        skipped_count = 0

        with self._lock:
            for j in jobs:
                jid = str(j.job_id)
                text = self._build_jd_text(j)
                h = self._content_hash(text)
                existing = self._records.get(jid)
                if existing is not None and existing[0] == h:
                    if existing[4]:
                        skipped_count += 1
                        continue
                    # Nâng cấp chỉ mục v1 -> v2 (bổ sung title & keywords mà không cần encode lại ONNX)
                    kws = extract_keywords_from_text(f"{j.title} {j.requirements} {j.description}")
                    self._records[jid] = (existing[0], existing[1], j.title or "", kws, True)
                    meta_upgraded = True
                    skipped_count += 1
                    continue
                kws = extract_keywords_from_text(f"{j.title} {j.requirements} {j.description}")
                to_encode_meta.append((jid, h, text, j.title or "", kws))

            if meta_upgraded and not to_encode_meta:
                self._save_to_disk_unlocked()

        encoded_count = 0
        if to_encode_meta:
            texts = [item[2] for item in to_encode_meta]
            encoded_vecs = model.encode(texts, normalize_embeddings=True)
            if encoded_vecs.ndim == 1:
                encoded_vecs = encoded_vecs.reshape(1, -1)

            with self._lock:
                for idx, (jid, h, text, title, kws) in enumerate(to_encode_meta):
                    vec = np.asarray(encoded_vecs[idx], dtype=np.float32)
                    self._records[jid] = (h, vec, title, kws, True)
                    set_cached_jd_vector(jid, text, vec)
                encoded_count = len(to_encode_meta)
                self._save_to_disk_unlocked()

        latency_ms = round((time.time() - t0) * 1000, 2)
        return {
            "success": True,
            "encoded_count": encoded_count,
            "skipped_count": skipped_count,
            "total_indexed": self.count(),
            "latency_ms": latency_ms,
        }

    def rank_job_ids(
        self,
        model,
        resume_id: int,
        cv_text: str,
        candidate_job_ids: List[str],
        cv_title: str = "",
        cv_skills: Optional[List[str]] = None,
        cv_experience: str = "",
    ) -> Dict[str, Any]:
        """Xếp hạng toàn bộ candidate_job_ids theo đúng điểm Hybrid (Cosine + Evidence + Knockout Rules) trong < 15ms."""
        t0 = time.time()
        clean_cv = (cv_text or "").strip()
        if len(clean_cv) > MAX_CV_TEXT_LENGTH:
            clean_cv = clean_cv[:MAX_CV_TEXT_LENGTH]

        if not candidate_job_ids or len(clean_cv) < 30:
            return {
                "success": False,
                "ranked_job_ids": [],
                "indexed_count": 0,
                "missing_count": len(candidate_job_ids),
                "total_indexed": self.count(),
                "latency_ms": round((time.time() - t0) * 1000, 2),
            }

        cv_vector = get_cached_cv_vector(resume_id, clean_cv)
        if cv_vector is None:
            cv_vector = np.asarray(model.encode(clean_cv, normalize_embeddings=True), dtype=np.float32)
            set_cached_cv_vector(resume_id, clean_cv, cv_vector)

        matched_ids: List[str] = []
        matched_vecs: List[np.ndarray] = []
        matched_titles: List[str] = []
        matched_kws: List[List[str]] = []
        has_all_meta = True
        missing_ids: List[str] = []

        with self._lock:
            for raw_id in candidate_job_ids:
                jid = str(raw_id)
                rec = self._records.get(jid)
                if rec is not None:
                    matched_ids.append(jid)
                    matched_vecs.append(rec[1])
                    matched_titles.append(rec[2])
                    matched_kws.append(rec[3])
                    if not rec[4]:
                        has_all_meta = False
                else:
                    missing_ids.append(jid)

        if not matched_vecs:
            return {
                "success": True,
                "ranked_job_ids": missing_ids,
                "indexed_count": 0,
                "missing_count": len(missing_ids),
                "total_indexed": self.count(),
                "latency_ms": round((time.time() - t0) * 1000, 2),
            }

        matrix = np.vstack(matched_vecs)
        cosines = np.dot(matrix, cv_vector)

        if has_all_meta:
            # Bóc tách tập kỹ năng của CV đúng 1 lần duy nhất cho toàn bộ danh sách JD
            cv_skills_list = [s.strip() for s in (cv_skills or []) if s and s.strip()]
            cv_skills_joined = " , ".join(cv_skills_list)
            cv_exp_str = cv_experience or ""
            cv_title_str = cv_title or ""

            # Thu thập toàn bộ từ khóa duy nhất xuất hiện trong tập JD cần xếp hạng
            unique_jd_kws = {kw.lower() for kws in matched_kws for kw in kws}
            cv_matched_kw_set = set()
            cv_exp_kw_set = set()
            for kw_lower in unique_jd_kws:
                synonyms = SKILL_SYNONYMS.get(kw_lower, [kw_lower])
                if any(_contains_tech_term(cv_skills_joined, syn) or _contains_tech_term(clean_cv, syn) for syn in synonyms):
                    cv_matched_kw_set.add(kw_lower)
                    if cv_exp_str and any(_contains_tech_term(cv_exp_str, syn) for syn in synonyms):
                        cv_exp_kw_set.add(kw_lower)

            frontend_signals = ("frontend", "front-end", "vue", "vue.js", "react", "angular")
            backend_signals = ("backend", "back-end", ".net", "asp.net", "c#", "java", "golang", "spring", "spring boot", "python")
            is_cv_frontend = any(_contains_tech_term(cv_title_str, x) or _contains_tech_term(cv_skills_joined, x) for x in frontend_signals)
            is_cv_backend = any(_contains_tech_term(cv_title_str, x) or _contains_tech_term(cv_skills_joined, x) for x in backend_signals)

            hybrid_scores = [
                _compute_hybrid_score_fast(
                    raw_cosine=float(cosines[idx]),
                    job_title=matched_titles[idx],
                    job_keywords=matched_kws[idx],
                    cv_matched_kw_set=cv_matched_kw_set,
                    cv_exp_kw_set=cv_exp_kw_set,
                    is_cv_frontend=is_cv_frontend,
                    is_cv_backend=is_cv_backend,
                )
                for idx in range(len(matched_ids))
            ]

            # Sắp xếp giảm dần theo (MatchScore Hybrid, Cosine Similarity) -> khớp 100% điểm hiển thị Vòng 2
            order = sorted(
                range(len(matched_ids)),
                key=lambda i: (hybrid_scores[i], float(cosines[i])),
                reverse=True,
            )
        else:
            order = [int(i) for i in np.argsort(cosines)[::-1]]

        ranked_ids = [matched_ids[i] for i in order]
        # Ghép các job chưa kịp index (nếu có) xuống cuối để không mất tin khi phân trang
        if missing_ids:
            ranked_ids.extend(missing_ids)

        return {
            "success": True,
            "ranked_job_ids": ranked_ids,
            "indexed_count": len(matched_ids),
            "missing_count": len(missing_ids),
            "total_indexed": self.count(),
            "latency_ms": round((time.time() - t0) * 1000, 2),
        }


# Instance chỉ mục toàn cục được nạp tự động lúc khởi động AiMatchService
job_vector_index = JobVectorIndexStore()
