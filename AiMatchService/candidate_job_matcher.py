import re
import time
import hashlib
import logging
import numpy as np
from collections import OrderedDict
from typing import List, Dict, Any, Optional
from pydantic import BaseModel

logger = logging.getLogger("CandidateJobMatcher")

# Bộ nhớ đệm vector cho Job Description (In-Memory LRU Vector Cache)
# Key: {job_id}_{md5_hash_12chars}, Value: np.ndarray (vector 384 chiều)
MAX_JD_CACHE_SIZE = 2000
_JD_VECTOR_CACHE: "OrderedDict[str, np.ndarray]" = OrderedDict()


def get_cached_jd_vector(job_id: str, content: str) -> Optional[np.ndarray]:
    """Lấy vector JD từ RAM Cache nếu nội dung chưa từng thay đổi."""
    key = f"{job_id}_{hashlib.md5(content.encode('utf-8')).hexdigest()[:12]}"
    if key in _JD_VECTOR_CACHE:
        _JD_VECTOR_CACHE.move_to_end(key)
        return _JD_VECTOR_CACHE[key]
    return None


def set_cached_jd_vector(job_id: str, content: str, vector: np.ndarray) -> None:
    """Lưu vector JD vào RAM Cache với giới hạn LRU tối đa 2000 bản ghi."""
    key = f"{job_id}_{hashlib.md5(content.encode('utf-8')).hexdigest()[:12]}"
    _JD_VECTOR_CACHE[key] = vector
    _JD_VECTOR_CACHE.move_to_end(key)
    if len(_JD_VECTOR_CACHE) > MAX_JD_CACHE_SIZE:
        _JD_VECTOR_CACHE.popitem(last=False)

# Từ điển đồng nghĩa công nghệ và liên kết kỹ thuật chuẩn xác (không gộp chéo công nghệ khác biệt)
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
    "clean architecture": ["clean architecture", "kiến trúc nhiều lớp", "kiến trúc phần mềm nhiều lớp", "onion architecture", "layered architecture", "ddd"],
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
    "Next.js", "Nuxt.js", "jQuery", "Bootstrap", "Tailwind",
    "HTML", "CSS", "SASS", "SCSS",
    "PHP", "Laravel", "WordPress",
    "Ruby", "Rails", "Go", "Golang", "Rust", "Kotlin", "Swift",
    "Flutter", "React Native", "Xamarin", "MAUI",
    "SQL", "SQL Server", "MySQL", "PostgreSQL", "MongoDB", "Redis", "Firebase",
    "Oracle", "SQLite", "NoSQL", "Elasticsearch",
    "Docker", "Kubernetes", "K8s", "AWS", "Azure", "GCP", "Google Cloud",
    "CI/CD", "Jenkins", "GitHub Actions", "GitLab CI", "Terraform",
    "Git", "GitHub", "GitLab", "Bitbucket", "SVN",
    "REST", "RESTful", "GraphQL", "gRPC", "WebSocket", "API",
    "Microservices", "Clean Architecture",
    "Agile", "Scrum", "Linux",
    "AI", "Machine Learning", "Deep Learning", "NLP",
    "Selenium", "Cypress", "Jest", "Postman", "Swagger"
]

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
    algorithm_version: str = "v2.0-semantic-hybrid"
    model_name: str = "paraphrase-multilingual-MiniLM-L12-v2"
    resume_id: int
    received_jobs_count: int
    processed_jobs_count: int
    is_truncated: bool
    latency_ms: float
    has_sufficient_data: bool
    results: List[JobMatchResultDto]


def extract_keywords_from_text(text: str) -> List[str]:
    """Trích xuất từ khóa kỹ thuật chuẩn từ chuỗi văn bản."""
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
    return found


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

    cv_text_lower = cv_text.lower()
    cv_exp_lower = (cv_exp or "").lower()
    cv_skills_lower = [s.lower().strip() for s in cv_skills]

    matched_evidence = []
    missing_evidence = []
    proven_in_projects = []

    for kw in job_keywords:
        kw_lower = kw.lower()
        synonyms = SKILL_SYNONYMS.get(kw_lower, [kw_lower])

        # Kiểm tra xem có bằng chứng trong CV không (kỹ năng hoặc text tổng thể)
        has_skill_match = any(
            syn in cv_skills_lower or any(syn in s for s in cv_skills_lower) or syn in cv_text_lower
            for syn in synonyms
        )

        # Kiểm tra xem có bằng chứng thực chiến trong phần kinh nghiệm/dự án không
        has_exp_match = any(syn in cv_exp_lower for syn in synonyms)

        if has_skill_match:
            matched_evidence.append(kw)
            if has_exp_match:
                proven_in_projects.append(kw)
        else:
            missing_evidence.append(kw)

    total_req_count = len(job_keywords)
    evidence_score = (len(matched_evidence) / total_req_count) if total_req_count > 0 else 0.0

    # 3. PHÂN TÍCH ROLE ALIGNMENT
    job_title_lower = job.title.lower()
    cv_title_lower = (cv_title or "").lower()

    is_cv_frontend = any(x in cv_title_lower or x in cv_skills_lower for x in ["frontend", "vue", "react", "angular"])
    is_cv_backend = any(x in cv_title_lower or x in cv_skills_lower for x in ["backend", ".net", "c#", "java", "golang", "spring", "python"])
    is_job_backend = any(x in job_title_lower for x in ["backend", ".net", "c#", "java", "golang"])
    is_job_frontend = any(x in job_title_lower for x in ["frontend", "vue", "react", "ui"])

    role_mismatch = False
    if is_job_backend and is_cv_frontend and not is_cv_backend:
        role_mismatch = True
    elif is_job_frontend and is_cv_backend and not is_cv_frontend:
        role_mismatch = True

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

    # === QUY TẮC 1: BẪY 1 TỪ KHÓA TỔNG QUÁT (GENERAL 1-EVIDENCE CAP) ===
    # Nếu JD yêu cầu từ 3 kỹ năng trở lên mà CV chỉ có duy nhất <= 1 bằng chứng,
    # BẤT KỂ cùng nhóm hay lệch nhóm, BẤT KỂ cosine cao thế nào: CHẶN TRẦN TỐI ĐA 38 ĐIỂM!
    elif total_req_count >= 3 and len(matched_evidence) <= 1:
        final_score = min(base_score, 38)
        match_level = "Liên quan thấp"
        one_skill_name = matched_evidence[0] if matched_evidence else "N/A"
        explanation = f"Hồ sơ chỉ có 1 bằng chứng kỹ năng ({one_skill_name}) trên tổng số {total_req_count} yêu cầu cốt lõi của vị trí {job.title}."

    # === QUY TẮC 2: CHỈ LIỆT KÊ TỪ KHÓA MÀ 0 DỰ ÁN THỰC CHIẾN (SPAM CAP) ===
    elif len(matched_evidence) >= 2 and len(proven_in_projects) == 0:
        final_score = min(base_score, 40)
        match_level = "Liên quan thấp"
        explanation = f"CV có liệt kê kỹ năng ({', '.join(matched_evidence[:4])}) nhưng chưa thấy xuất hiện trong phần mô tả kinh nghiệm hoặc dự án thực tế."

    # === QUY TẮC 3: PHÙ HỢP CAO (YÊU CẦU ĐỒNG THỜI SEMANTIC + EVIDENCE + THỰC CHIẾN) ===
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
        
        if final_score >= 68:
            match_level = "Phù hợp cao"
            explanation = f"Độ tương thích ngữ nghĩa tốt ({round(semantic_sim, 2)}). Tìm thấy {len(matched_evidence)} kỹ năng phù hợp ({len(proven_in_projects)} kỹ năng có trong ngữ cảnh dự án/kinh nghiệm)."
        else:
            match_level = "Phù hợp một phần"
            explanation = f"Có nền tảng liên quan ({round(semantic_sim, 2)}), nhưng còn thiếu một số yêu cầu: {', '.join(missing_evidence[:3])}."

    # === QUY TẮC 4: PHÙ HỢP MỘT PHẦN ===
    elif (semantic_sim >= 0.28 or len(matched_evidence) >= 2):
        final_score = min(62, max(38, base_score))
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

    # 2. Encode Vector cho CV (luôn cập nhật theo hồ sơ ứng viên)
    cv_vector = model.encode(cv_clean_text, normalize_embeddings=True)

    # 3. Chỉ encode mạng nơ-ron cho các tin tuyển dụng chưa có trong cache
    if jd_texts_to_encode:
        encoded_vecs = model.encode(jd_texts_to_encode, batch_size=len(jd_texts_to_encode), normalize_embeddings=True)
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
