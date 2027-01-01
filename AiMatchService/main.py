from fastapi import FastAPI, UploadFile, File, Response, HTTPException, Request
from fastapi.responses import JSONResponse
from starlette.concurrency import run_in_threadpool
from pydantic import BaseModel
from typing import List, Optional, Dict, Any
from fastembed import TextEmbedding
import uvicorn
import numpy as np
import json
import os
os.environ["KMP_DUPLICATE_LIB_OK"] = "TRUE"
import time
import re
import io
import hmac
import hashlib
import threading
import asyncio
import socket
from collections import OrderedDict
from pathlib import Path
import edge_tts
from pii_extractor import (
    extract_text_adaptive,
    extract_text_and_audit_pdf,
    sanitize_cv_prompt_injection_text,
    anonymize_text,
)
from code_evidence_engine import analyze_code_evidence
from ats_scorer import score_ats_candidate
from candidate_job_matcher import (
    CandidateJobMatchRequest,
    CandidateJobMatchResponse,
    JobIndexSyncRequest,
    JobRankRequest,
    extract_keywords_from_text,
    job_vector_index,
    match_candidate_with_jobs
)

app = FastAPI()
SERVICE_STARTED_AT = time.time()
_METRICS_LOCK = threading.Lock()
_TOTAL_REQUESTS = 0
_INFLIGHT_REQUESTS = 0

# =========================================================================
# AI-01: BẢO VỆ CỔNG FASTAPI NỘI BỘ (X-Internal-Api-Key) & CHỐNG OOM UPLOAD
# =========================================================================
SMARTCV_ENV = os.getenv("SMARTCV_ENV", "development").strip().lower()
DEFAULT_DEV_INTERNAL_KEY = "smartcv-dev-internal-key-2026"
INTERNAL_API_KEY = os.getenv("SMARTCV_INTERNAL_API_KEY", "").strip()
if not INTERNAL_API_KEY and SMARTCV_ENV != "production":
    INTERNAL_API_KEY = DEFAULT_DEV_INTERNAL_KEY

MAX_PDF_UPLOAD_BYTES = int(os.getenv("SMARTCV_MAX_PDF_BYTES", str(5 * 1024 * 1024)))      # 5 MB
MAX_AUDIO_UPLOAD_BYTES = int(os.getenv("SMARTCV_MAX_AUDIO_BYTES", str(10 * 1024 * 1024))) # 10 MB
UPLOAD_CHUNK_SIZE = 64 * 1024  # Đọc luồng từng khối 64KB tránh nạp file quá lớn vào RAM


@app.middleware("http")
async def verify_internal_api_key(request: Request, call_next):
    """Chỉ cho phép request nội bộ từ ASP.NET Core gọi các endpoint /api/* khi có đúng X-Internal-Api-Key."""
    global _TOTAL_REQUESTS, _INFLIGHT_REQUESTS
    is_mon_probe = request.url.path in ("/health", "/metrics")
    if not is_mon_probe:
        with _METRICS_LOCK:
            _TOTAL_REQUESTS += 1
            _INFLIGHT_REQUESTS += 1
    try:
        if request.url.path.startswith("/api/"):
            if SMARTCV_ENV == "production" and not INTERNAL_API_KEY:
                print("❌ [AI-01 SECURITY] Thiếu biến môi trường SMARTCV_INTERNAL_API_KEY ở môi trường Production!")
                return JSONResponse(
                    status_code=503,
                    content={"success": False, "detail": "Internal API key is not configured on production."}
                )
            provided_key = (request.headers.get("X-Internal-Api-Key") or "").strip()
            if not provided_key or not hmac.compare_digest(provided_key, INTERNAL_API_KEY):
                return JSONResponse(
                    status_code=401,
                    content={"success": False, "detail": "Unauthorized internal API key."}
                )
        return await call_next(request)
    finally:
        if not is_mon_probe:
            with _METRICS_LOCK:
                _INFLIGHT_REQUESTS = max(0, _INFLIGHT_REQUESTS - 1)


async def read_upload_limited(upload_file: UploadFile, max_bytes: int, label: str) -> bytes:
    """Đọc tệp tải lên theo từng chunk 64KB và chặn sớm bằng HTTP 413 khi vượt giới hạn dung lượng."""
    chunks: List[bytes] = []
    total = 0
    while True:
        chunk = await upload_file.read(UPLOAD_CHUNK_SIZE)
        if not chunk:
            break
        total += len(chunk)
        if total > max_bytes:
            max_mb = round(max_bytes / (1024 * 1024), 1)
            raise HTTPException(
                status_code=413,
                detail=f"Dung lượng tệp {label} vượt quá giới hạn cho phép ({max_mb}MB)."
            )
        chunks.append(chunk)
    return b"".join(chunks)


@app.get("/health")
async def health_check():
    """Endpoint kiểm tra sức khỏe siêu nhẹ cho ASP.NET Core PythonAiHealthCheck."""
    return {
        "status": "ok",
        "service": "SmartCV AI Match",
        "env": SMARTCV_ENV,
        "embedding_backend": "fastembed-onnx",
        "embedding_model": "sentence-transformers/paraphrase-multilingual-MiniLM-L12-v2",
        "jd_index_count": job_vector_index.count(),
        "onnx_config": model.get_runtime_config()
    }


def _read_process_ram_mb() -> float:
    """Đọc RSS hiện tại của tiến trình Python (Linux /proc, Windows GetProcessMemoryInfo, fallback resource)."""
    try:
        with open("/proc/self/status", "r", encoding="utf-8") as f:
            for line in f:
                if line.startswith("VmRSS:"):
                    kb = float(line.split()[1])
                    return round(kb / 1024.0, 1)
    except Exception:
        pass
    try:
        if os.name == "nt":
            import ctypes
            from ctypes import wintypes

            class PROCESS_MEMORY_COUNTERS(ctypes.Structure):
                _fields_ = [
                    ("cb", wintypes.DWORD),
                    ("PageFaultCount", wintypes.DWORD),
                    ("PeakWorkingSetSize", ctypes.c_size_t),
                    ("WorkingSetSize", ctypes.c_size_t),
                    ("QuotaPeakPagedPoolUsage", ctypes.c_size_t),
                    ("QuotaPagedPoolUsage", ctypes.c_size_t),
                    ("QuotaPeakNonPagedPoolUsage", ctypes.c_size_t),
                    ("QuotaNonPagedPoolUsage", ctypes.c_size_t),
                    ("PagefileUsage", ctypes.c_size_t),
                    ("PeakPagefileUsage", ctypes.c_size_t),
                ]

            pmc = PROCESS_MEMORY_COUNTERS()
            pmc.cb = ctypes.sizeof(PROCESS_MEMORY_COUNTERS)
            handle = ctypes.windll.kernel32.GetCurrentProcess()
            if ctypes.windll.psapi.GetProcessMemoryInfo(handle, ctypes.byref(pmc), pmc.cb):
                return round(pmc.WorkingSetSize / (1024.0 * 1024.0), 1)
    except Exception:
        pass
    try:
        import resource
        rss_kb = resource.getrusage(resource.RUSAGE_SELF).ru_maxrss
        return round(rss_kb / 1024.0, 1)
    except Exception:
        return 0.0


@app.get("/metrics")
async def service_metrics():
    """Trả thông số tài nguyên thực tế (RAM, CPU, số luồng, hàng đợi, JD index) cho tab Giám sát Admin."""
    uptime_s = max(0, int(time.time() - SERVICE_STARTED_AT))
    try:
        t = os.times()
        cpu_s = round(float(t.user + t.system), 2)
    except Exception:
        cpu_s = 0.0
    with _METRICS_LOCK:
        total_req = _TOTAL_REQUESTS
        inflight = _INFLIGHT_REQUESTS
    return {
        "status": "ok",
        "ram_mb": _read_process_ram_mb(),
        "cpu_seconds": cpu_s,
        "threads": threading.active_count(),
        "uptime_seconds": uptime_s,
        "total_requests": total_req,
        "inflight_requests": inflight,
        "jd_index_count": job_vector_index.count(),
        "embedding_model": model.model_name,
    }


def _env_bool(name: str, default: bool) -> bool:
    """Đọc cờ boolean từ biến môi trường một cách an toàn."""
    raw = os.getenv(name)
    if raw is None or not raw.strip():
        return default
    return raw.strip().lower() in {"1", "true", "yes", "on"}


def _env_int(name: str, default: int, min_value: int = 1) -> int:
    """Đọc số nguyên dương từ biến môi trường, tự fallback về mặc định nếu sai định dạng."""
    raw = os.getenv(name)
    if raw is None or not raw.strip():
        return max(min_value, default)
    try:
        return max(min_value, int(raw.strip()))
    except ValueError:
        return max(min_value, default)


def resolve_onnx_runtime_config(env_name: Optional[str] = None) -> Dict[str, Any]:
    """
    Xác định cấu hình ONNX Runtime theo môi trường:
    - Production (VPS/AWS t3.small): siết threads=1, tắt CPU memory arena, max_batch_size=8, tuần tự hóa inference.
    - Development (local): giữ tốc độ cao (threads<=4, max_batch_size=32), vẫn cho phép ghi đè qua biến môi trường.
    """
    active_env = (env_name if env_name is not None else SMARTCV_ENV).strip().lower()
    is_prod = active_env == "production"
    default_threads = 1 if is_prod else max(1, min(4, os.cpu_count() or 2))

    return {
        "threads": _env_int("SMARTCV_ONNX_THREADS", default_threads, min_value=1),
        "enable_cpu_mem_arena": _env_bool("SMARTCV_ONNX_ENABLE_CPU_MEM_ARENA", not is_prod),
        "max_batch_size": _env_int("SMARTCV_ONNX_MAX_BATCH_SIZE", 8 if is_prod else 32, min_value=1),
        "serialize_inference": _env_bool("SMARTCV_ONNX_SERIALIZE_INFERENCE", is_prod),
        "lazy_load": _env_bool("SMARTCV_ONNX_LAZY_LOAD", False),
    }


class OnnxEmbeddingModel:
    """
    Adapter bọc fastembed (ONNX Runtime) tương thích 100% giao diện encode() cũ.
    Trả về vector 384 chiều chuẩn hóa L2, hỗ trợ siết RAM (tắt CPU memory arena,
    giới hạn threads/batch_size và tuần tự hóa inference) khi triển khai trên VPS nhỏ.
    """
    def __init__(self, model_name: str, config: Optional[Dict[str, Any]] = None):
        cfg = config if config is not None else resolve_onnx_runtime_config()
        self.threads: int = int(cfg["threads"])
        self.enable_cpu_mem_arena: bool = bool(cfg["enable_cpu_mem_arena"])
        self.max_batch_size: int = int(cfg["max_batch_size"])
        self.serialize_inference: bool = bool(cfg["serialize_inference"])
        self.lazy_load: bool = bool(cfg["lazy_load"])
        self._inference_lock = threading.Lock()
        self.model_name = model_name
        self._embedder = TextEmbedding(
            model_name=model_name,
            threads=self.threads,
            lazy_load=self.lazy_load,
            enable_cpu_mem_arena=self.enable_cpu_mem_arena,
        )

    def get_runtime_config(self) -> Dict[str, Any]:
        """Trả về thông số runtime ONNX hiện hành phục vụ giám sát tại /health."""
        return {
            "threads": self.threads,
            "enable_cpu_mem_arena": self.enable_cpu_mem_arena,
            "max_batch_size": self.max_batch_size,
            "serialize_inference": self.serialize_inference,
            "lazy_load": self.lazy_load,
        }

    def encode(
        self,
        sentences,
        normalize_embeddings: bool = True,
        convert_to_tensor: bool = False,
        batch_size: Optional[int] = None,
        **kwargs
    ) -> np.ndarray:
        is_single = isinstance(sentences, str)
        texts = [sentences] if is_single else list(sentences)
        if not texts:
            return np.empty((0, 384), dtype=np.float32)

        # Luôn kẹp batch_size theo trần max_batch_size để tránh đỉnh RAM attention lớn
        requested_batch = batch_size if (batch_size is not None and batch_size > 0) else self.max_batch_size
        effective_batch = max(1, min(int(requested_batch), self.max_batch_size))

        if self.serialize_inference:
            # Chạy tuần tự từng lượt inference trên VPS RAM thấp để không nhân đôi buffer trung gian
            with self._inference_lock:
                vectors = np.asarray(
                    list(self._embedder.embed(texts, batch_size=effective_batch)),
                    dtype=np.float32
                )
        else:
            vectors = np.asarray(
                list(self._embedder.embed(texts, batch_size=effective_batch)),
                dtype=np.float32
            )

        if normalize_embeddings and vectors.size > 0:
            norms = np.linalg.norm(vectors, axis=1, keepdims=True)
            norms = np.where(norms > 1e-12, norms, 1.0)
            vectors = vectors / norms

        return vectors[0] if is_single else vectors


def cosine_similarity_batch(jd_vec: np.ndarray, cv_matrix: np.ndarray) -> np.ndarray:
    """Tính Cosine Similarity thuần NumPy (không cần PyTorch) an toàn chia 0."""
    jd = np.asarray(jd_vec, dtype=np.float32)
    jd_norm = float(np.linalg.norm(jd))
    if jd_norm > 1e-12:
        jd = jd / jd_norm

    mat = np.asarray(cv_matrix, dtype=np.float32)
    if mat.ndim == 1:
        mat = mat.reshape(1, -1)
    norms = np.linalg.norm(mat, axis=1, keepdims=True)
    norms = np.where(norms > 1e-12, norms, 1.0)
    mat_norm = mat / norms
    return np.dot(mat_norm, jd)


# Tải model AI Đa Ngôn Ngữ chạy bằng ONNX Runtime (fastembed - không cần PyTorch)
print("Đang khởi động AI Model ONNX (sentence-transformers/paraphrase-multilingual-MiniLM-L12-v2)...")
model = OnnxEmbeddingModel("sentence-transformers/paraphrase-multilingual-MiniLM-L12-v2")
print(f"✅ AI Model ONNX (fastembed) đã khởi động! Cấu hình: {model.get_runtime_config()}")

class CVItem(BaseModel):
    id: int
    text: str

class FilterRequest(BaseModel):
    jd_text: str
    cv_list: List[CVItem]

# --- Endpoint mới: Encode 1 CV thành vector (dùng cho caching) ---
class EmbedRequest(BaseModel):
    text: str

class EmbedResponse(BaseModel):
    vector: List[float]

@app.post("/api/embed-cv", response_model=EmbedResponse)
def embed_cv(req: EmbedRequest):
    """Encode một đoạn text CV thành vector 384 chiều để lưu cache."""
    embedding = model.encode(req.text, convert_to_tensor=False)
    return {"vector": embedding.tolist()}

# --- Endpoint mới: Tính similarity từ vector có sẵn (bỏ qua encode lại) ---
class CachedCV(BaseModel):
    id: int
    vector: List[float]  # Vector đã encode sẵn, đọc từ DB cache

class SimilarityRequest(BaseModel):
    jd_text: str
    cached_cvs: List[CachedCV]

@app.post("/api/similarity-from-vectors")
def similarity_from_vectors(req: SimilarityRequest):
    """Tính cosine similarity giữa JD và các CV đã được vector hóa sẵn.
    Bỏ qua bước encode CV → nhanh hơn đáng kể khi cache tồn tại."""
    if not req.cached_cvs:
        return {"top_cvs": []}

    # Encode JD bằng ONNX (chuẩn hóa L2)
    jd_embedding = model.encode(req.jd_text, normalize_embeddings=True)

    # Tính cosine similarity batch bằng NumPy thuần
    cv_matrix = np.asarray([cv.vector for cv in req.cached_cvs], dtype=np.float32)
    cosine_scores = cosine_similarity_batch(jd_embedding, cv_matrix)

    results = []
    for i, score in enumerate(cosine_scores):
        sim_score = float(score)
        if sim_score >= 0.30:
            results.append({
                "resume_id": req.cached_cvs[i].id,
                "similarity": sim_score
            })

    results.sort(key=lambda x: x["similarity"], reverse=True)
    return {"top_cvs": results[:10]}

# --- Endpoint gốc: Vẫn giữ để tương thích (encode + similarity cùng lúc) ---
@app.post("/api/filter-top-cvs")
async def filter_top_cvs(req: FilterRequest):
    if not req.cv_list:
        return {"top_cvs": []}

    jd_embedding = model.encode(req.jd_text, normalize_embeddings=True)
    cv_texts = [cv.text for cv in req.cv_list]
    cv_embeddings = model.encode(cv_texts, normalize_embeddings=True)
    cosine_scores = cosine_similarity_batch(jd_embedding, cv_embeddings)

    results = []
    for i, score in enumerate(cosine_scores):
        sim_score = float(score)
        if sim_score >= 0.30:
            results.append({
                "resume_id": req.cv_list[i].id,
                "similarity": sim_score
            })

    results.sort(key=lambda x: x["similarity"], reverse=True)
    return {"top_cvs": results[:10]}

# --- Endpoint: Khử PII từ văn bản thô ---
class AnonymizeTextRequest(BaseModel):
    text: str

class AnonymizeTextResponse(BaseModel):
    clean_text: str
    language: str
    word_count: int

@app.post("/api/pii/anonymize-text", response_model=AnonymizeTextResponse)
def api_anonymize_text(req: AnonymizeTextRequest):
    """Ẩn danh thông tin định danh cá nhân (PII) từ chuỗi văn bản."""
    return anonymize_text(req.text)

GIT_PROFILE_OR_REPO_RE = re.compile(
    r"(?<![A-Za-z0-9@._-])(?:https?://)?(?:www\.)?(github\.com|gitlab\.com)/([A-Za-z0-9](?:[A-Za-z0-9-]{0,37}[A-Za-z0-9])?)(?:/([A-Za-z0-9_.-]+))?",
    re.IGNORECASE,
)
GIT_RESERVED_PATHS = {
    "features", "explore", "topics", "collections", "events", "sponsors", "pricing",
    "login", "join", "settings", "notifications", "pulls", "issues", "marketplace", "orgs", "about", "users", "groups",
}


def extract_github_urls_from_pdf(raw_text: str, pdf_bytes: bytes) -> List[str]:
    """Trích xuất liên kết GitHub & GitLab từ cả text Unicode (trước khi ẩn danh PII) và hyperlink nhúng page.get_links()."""
    sources = [raw_text or ""]
    try:
        try:
            import pymupdf as fitz
        except ImportError:
            import fitz
        with fitz.open(stream=pdf_bytes, filetype="pdf") as doc:
            for page in doc:
                for lnk in page.get_links() or []:
                    uri = lnk.get("uri")
                    if uri:
                        sources.append(str(uri))
    except Exception:
        pass

    repo_links: List[str] = []
    profile_links: List[str] = []
    seen = set()
    for text in sources:
        for m in GIT_PROFILE_OR_REPO_RE.finditer(text):
            host = (m.group(1) or "github.com").strip().lower()
            owner = (m.group(2) or "").strip()
            repo = (m.group(3) or "").strip().rstrip(".,;)]")
            if repo.lower().endswith(".git"):
                repo = repo[:-4]
            if not owner or owner.lower() in GIT_RESERVED_PATHS:
                continue
            url = f"https://{host}/{owner}/{repo}" if repo else f"https://{host}/{owner}"
            key = url.lower()
            if key in seen:
                continue
            seen.add(key)
            if repo:
                repo_links.append(url)
            else:
                profile_links.append(url)
    return repo_links + profile_links


# --- Endpoint: Nhận file PDF, bóc tách 2 cột adaptive, che PII & sinh vector embedding ---
@app.post("/api/pii/extract-and-anonymize-pdf")
async def extract_and_anonymize_pdf(
    file: UploadFile = File(...),
    include_vector: bool = True
):
    """
    Bóc tách text từ file PDF (hỗ trợ layout 1 cột và 2 cột thích ứng),
    trích xuất sẵn liên kết GitHub/GitLab trước khi che giấu thông tin định danh cá nhân (PII),
    phân loại ngôn ngữ, và sinh vector embedding 384 chiều phục vụ tìm kiếm SmartMatch.
    """
    try:
        pdf_bytes = await read_upload_limited(file, MAX_PDF_UPLOAD_BYTES, "PDF")

        def _process_pdf_pii():
            audit = extract_text_and_audit_pdf(pdf_bytes)
            raw_text = str(audit.get("raw_text") or "")
            github_urls = extract_github_urls_from_pdf(raw_text, pdf_bytes)
            clean_result = anonymize_text(raw_text)
            vector = None
            if include_vector and clean_result["clean_text"]:
                embedding = model.encode(clean_result["clean_text"], convert_to_tensor=False)
                vector = embedding.tolist()
            cv_integrity = {
                "status": audit.get("integrity_status", "clean"),
                "stripped_count": int(audit.get("stripped_count") or 0),
                "stripped_char_count": int(audit.get("stripped_char_count") or 0),
                "findings": audit.get("findings") or [],
            }
            return clean_result, vector, github_urls, cv_integrity

        # PERF-02: Chạy xử lý PDF & embedding nặng CPU trên threadpool tránh block event loop
        clean_result, vector, github_urls, cv_integrity = await run_in_threadpool(_process_pdf_pii)

        return {
            "success": True,
            "filename": file.filename,
            "clean_text": clean_result["clean_text"],
            "github_urls": github_urls,
            "language": clean_result["language"],
            "word_count": clean_result["word_count"],
            "vector": vector,
            "cv_integrity": cv_integrity,
        }
    except HTTPException:
        raise
    except Exception as e:
        return {
            "success": False,
            "error": str(e),
            "clean_text": "",
            "github_urls": [],
            "language": "unknown",
            "word_count": 0,
            "vector": None,
            "cv_integrity": {"status": "clean", "stripped_count": 0, "stripped_char_count": 0, "findings": []},
        }

# --- Endpoint: Nhận file PDF, bóc tách text nguyên bản (KHÔNG che PII) phục vụ Import vào CV Builder ---
@app.post("/api/cv/extract-raw-text")
async def extract_raw_text(
    file: UploadFile = File(...)
):
    """
    Bóc tách text nguyên bản từ file PDF (hỗ trợ layout 1 cột và 2 cột thích ứng),
    giữ nguyên thông tin liên hệ (Email, Phone, Links) của người dùng để nạp vào CV Builder
    đồng thời kiểm định tính toàn vẹn CV (tước chữ ẩn & Prompt Injection).
    """
    try:
        pdf_bytes = await read_upload_limited(file, MAX_PDF_UPLOAD_BYTES, "PDF")
        audit = await run_in_threadpool(extract_text_and_audit_pdf, pdf_bytes)
        raw_text = str(audit.get("raw_text") or "")

        # Chuẩn hóa khoảng trắng dư thừa
        normalized_text = re.sub(r'[ \t]+', ' ', raw_text)
        normalized_text = re.sub(r'\n{3,}', '\n\n', normalized_text).strip()

        words = normalized_text.split()
        word_count = len(words)

        # Phát hiện PDF scan hoặc không có lớp text (dưới 20 từ)
        is_scanned_or_empty = word_count < 20

        return {
            "success": True,
            "filename": file.filename,
            "raw_text": normalized_text,
            "word_count": word_count,
            "is_scanned_or_empty": is_scanned_or_empty,
            "cv_integrity": {
                "status": audit.get("integrity_status", "clean"),
                "stripped_count": int(audit.get("stripped_count") or 0),
                "stripped_char_count": int(audit.get("stripped_char_count") or 0),
                "findings": audit.get("findings") or [],
            },
            "message": "Cảnh báo: Tệp PDF có quá ít văn bản nhận diện được (< 20 từ), có thể là ảnh scan chưa qua OCR. Vui lòng tải lên tệp PDF xuất trực tiếp từ Word, Canva hoặc LinkedIn." if is_scanned_or_empty else "Thành công"
        }
    except HTTPException:
        raise
    except Exception as e:
        return {
            "success": False,
            "error": str(e),
            "raw_text": "",
            "word_count": 0,
            "is_scanned_or_empty": True,
            "message": f"Lỗi đọc file PDF: {str(e)}"
        }

# =========================================================================
# KIẾN TRÚC HYBRID 2 VÒNG: FAST RETRIEVAL + DEEP ATS SCORING
# =========================================================================

DATA_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "Data"))
DATA_NCKH_DIR = os.path.join(DATA_DIR, "nckh")

# Đường dẫn bộ dữ liệu sạch PII v2 (ưu tiên sử dụng cho cả Web & NCKH)
NPY_V2_PATH = os.path.join(DATA_NCKH_DIR, "CV_Vector_Cache_384d_v2.npy")
IDX_V2_PATH = os.path.join(DATA_NCKH_DIR, "CV_Vector_Index_v2.json")
CVS_V2_PATH = os.path.join(DATA_NCKH_DIR, "Clean_CVs_PII_v2.json")

# Đường dẫn bộ dữ liệu v1 dự phòng (khi máy khác chưa dựng thư mục Data/nckh/)
NPY_V1_PATH = os.path.join(DATA_DIR, "CV_Vector_Cache_384d.npy")
IDX_V1_PATH = os.path.join(DATA_DIR, "CV_Vector_Index.json")
CVS_V1_PATH = os.path.join(DATA_DIR, "Clean_Anonymized_CVs.json")


def resolve_vector_asset_paths():
    """Ưu tiên nạp đồng bộ bộ PII v2 (npy + index + json); tự fallback về v1 nếu chưa có Data/nckh/."""
    if os.path.exists(NPY_V2_PATH) and os.path.exists(IDX_V2_PATH) and os.path.exists(CVS_V2_PATH):
        return NPY_V2_PATH, IDX_V2_PATH, CVS_V2_PATH, "pii_v2"
    return NPY_V1_PATH, IDX_V1_PATH, CVS_V1_PATH, "pii_v1_fallback"


NPY_PATH, IDX_PATH, CVS_PATH, ACTIVE_DATASET_VERSION = resolve_vector_asset_paths()

cached_matrix = None
cached_index = None
cached_cv_texts = None
_vector_assets_lock = threading.Lock()


def load_vector_assets(load_texts: bool = False):
    """Tải trước Vector Cache vào RAM (ưu tiên PII v2) an toàn đa luồng với threading.Lock (PERF-02)."""
    global NPY_PATH, IDX_PATH, CVS_PATH, ACTIVE_DATASET_VERSION
    global cached_matrix, cached_index, cached_cv_texts

    need_matrix = cached_matrix is None
    need_texts = load_texts and cached_cv_texts is None
    if not need_matrix and not need_texts:
        return

    with _vector_assets_lock:
        if cached_matrix is None and cached_cv_texts is None:
            NPY_PATH, IDX_PATH, CVS_PATH, ACTIVE_DATASET_VERSION = resolve_vector_asset_paths()

        if cached_matrix is None and os.path.exists(NPY_PATH) and os.path.exists(IDX_PATH):
            try:
                # Dùng mmap_mode='r' để đọc trực tiếp từ đĩa, tránh copy thêm ma trận vào RAM heap
                matrix_loaded = np.load(NPY_PATH, mmap_mode="r")
                with open(IDX_PATH, "r", encoding="utf-8") as f:
                    index_loaded = json.load(f)
                cached_index = index_loaded
                cached_matrix = matrix_loaded
                print(f"✅ Đã nạp Vector Cache [{ACTIVE_DATASET_VERSION}]: {cached_matrix.shape} ({len(cached_index)} CVs)")
            except Exception as e:
                print(f"⚠️ Lỗi nạp Vector Cache [{ACTIVE_DATASET_VERSION}]: {e}")

        if load_texts and cached_cv_texts is None and os.path.exists(CVS_PATH):
            try:
                with open(CVS_PATH, "r", encoding="utf-8") as f:
                    cvs = json.load(f)
                cached_cv_texts = [c.get("raw_clean_text", "") for c in cvs]
                print(f"✅ Đã nạp bộ văn bản sạch [{ACTIVE_DATASET_VERSION}] ({len(cached_cv_texts)} CVs) cho Vòng 2")
            except Exception as e:
                print(f"⚠️ Lỗi nạp văn bản CV [{ACTIVE_DATASET_VERSION}]: {e}")


# Tự động nạp vector matrix lúc startup (cực nhanh, không nghẽn)
load_vector_assets(load_texts=False)


class FastFilterRequest(BaseModel):
    jd_text: str
    top_k: int = 25


@app.post("/api/match/fast-filter")
def fast_filter(req: FastFilterRequest):
    """
    VÒNG 1: Phễu lọc Cosine Similarity siêu tốc trên Vector Cache 3.320 CV (< 0.05 giây).
    """
    load_vector_assets()
    if cached_matrix is None or cached_index is None:
        return {"success": False, "message": "Vector cache chưa sẵn sàng trên đĩa."}

    t0 = time.time()
    # Mã hóa JD thành vector chuẩn hóa L2
    jd_vector = model.encode(req.jd_text, normalize_embeddings=True)

    # Cosine Similarity với vector đã chuẩn hóa = Tích vô hướng Dot Product
    scores = np.dot(cached_matrix, jd_vector)

    # Trích xuất Top-K chỉ số có điểm số cao nhất
    top_k_indices = np.argsort(scores)[::-1][:req.top_k]

    results = []
    for row_idx in top_k_indices:
        meta = cached_index[row_idx]
        results.append({
            "matrix_row": int(row_idx),
            "id": meta["id"],
            "filename": meta["filename"],
            "language": meta["language"],
            "similarity_score": round(float(scores[row_idx]), 4)
        })

    latency_ms = round((time.time() - t0) * 1000, 2)
    return {
        "success": True,
        "dataset_version": ACTIVE_DATASET_VERSION,
        "round": 1,
        "latency_ms": latency_ms,
        "total_scanned": len(cached_matrix),
        "top_candidates": results
    }


class HybridMatchRequest(BaseModel):
    jd_text: str
    hard_skills: Optional[List[str]] = []
    experience_years_required: Optional[float] = 2.0
    level: Optional[str] = "Middle"
    title: Optional[str] = "Software Engineer"
    filter_top_k: Optional[int] = 25
    final_top_k: Optional[int] = 10


@app.post("/api/match/hybrid-match")
def hybrid_match(req: HybridMatchRequest):
    """
    ĐỘNG CƠ HYBRID TOÀN DIỆN:
    - Vòng 1: Quét 3.320 CV bằng Vector Cache -> Lấy Top 25 ứng viên tiềm năng nhất (< 0.05s).
    - Vòng 2: Chấm điểm ATS chuyên sâu (chống nhồi từ khóa, Knockout rule, số năm KN, học vấn).
    - Tái xếp hạng (Re-rank) và trả về Top 10 ứng viên chính xác nhất.
    """
    load_vector_assets(load_texts=True)
    if cached_matrix is None or cached_index is None or cached_cv_texts is None:
        return {"success": False, "message": "Dữ liệu Vector Cache hoặc tệp CV sạch chưa sẵn sàng."}

    t0 = time.time()

    # --- BƯỚC 1: VÒNG 1 FAST FILTER ---
    jd_vector = model.encode(req.jd_text, normalize_embeddings=True)
    scores = np.dot(cached_matrix, jd_vector)
    top_indices = np.argsort(scores)[::-1][:req.filter_top_k]
    v1_latency_ms = round((time.time() - t0) * 1000, 2)

    # --- BƯỚC 2: VÒNG 2 DEEP ATS SCORING ---
    t_v2 = time.time()
    jd_dict = {
        "title": req.title,
        "hard_skills": req.hard_skills or [],
        "experience_years_required": req.experience_years_required or 2.0,
        "level": req.level or "Middle"
    }

    v2_candidates = []
    for row_idx in top_indices:
        meta = cached_index[row_idx]
        cv_text = cached_cv_texts[row_idx]
        semantic_sim = float(scores[row_idx])

        # Chạy thuật toán chấm điểm ATS thế hệ mới với 5 cơ chế thông minh
        ats_eval = score_ats_candidate(cv_text, jd_dict, semantic_sim)

        v2_candidates.append({
            "matrix_row": int(row_idx),
            "id": meta["id"],
            "filename": meta["filename"],
            "language": meta["language"],
            "semantic_score": round(semantic_sim, 4),
            "ats_score": ats_eval["match_score"],
            "matched_skills": ats_eval["matched_skills"],
            "missing_skills": ats_eval["missing_skills"],
            "proven_skills": ats_eval["proven_skills"],
            "unverified_skills": ats_eval["unverified_skills"],
            "knockout_passed": ats_eval["knockout_passed"],
            "experience_eval": ats_eval["experience_eval"],
            "seniority_fit": ats_eval["seniority_fit"],
            "strengths": ats_eval["strengths"],
            "suggestions": ats_eval["suggestions"],
            "summary": ats_eval["summary"],
            "recommendation": ats_eval["recommendation"]
        })

    # Tái xếp hạng (Re-ranking) theo ats_score giảm dần
    v2_candidates.sort(key=lambda x: (x["knockout_passed"], x["ats_score"]), reverse=True)
    final_top = v2_candidates[:req.final_top_k]

    v2_latency_ms = round((time.time() - t_v2) * 1000, 2)
    total_latency_ms = round((time.time() - t0) * 1000, 2)

    return {
        "success": True,
        "dataset_version": ACTIVE_DATASET_VERSION,
        "total_scanned": len(cached_matrix),
        "v1_passed_count": len(top_indices),
        "final_count": len(final_top),
        "latency": {
            "v1_vector_cache_ms": v1_latency_ms,
            "v2_ats_scoring_ms": v2_latency_ms,
            "total_latency_ms": total_latency_ms
        },
        "top_candidates": final_top
    }


class LiveCandidateItem(BaseModel):
    id: int
    raw_text: str
    embedding: Optional[List[float]] = None


class LiveHybridMatchRequest(BaseModel):
    jd_text: str
    hard_skills: Optional[List[str]] = []
    experience_years_required: Optional[float] = 2.0
    level: Optional[str] = "Middle"
    title: Optional[str] = "Software Engineer"
    filter_top_k: Optional[int] = 25
    final_top_k: Optional[int] = 10
    candidates: List[LiveCandidateItem] = []


@app.post("/api/match/hybrid-match-live")
def hybrid_match_live(req: LiveHybridMatchRequest):
    """
    BIZ-01: Động cơ Hybrid 2 vòng cho tập CV người dùng thật từ SQL Server (Resumes + CVEmbeddings).
    - Tự động mã hóa on-demand các CV chưa có vector hoặc sai chiều, trả kèm generated_embeddings để .NET lưu cache.
    - Vòng 1: Cosine Similarity trên ma trận vector chuẩn hóa L2.
    - Vòng 2: Chấm điểm ATS chuyên sâu (score_ats_candidate) & tái xếp hạng.
    """
    if not req.candidates:
        return {
            "success": True,
            "dataset_version": "live_db",
            "total_scanned": 0,
            "v1_passed_count": 0,
            "final_count": 0,
            "latency": {
                "v1_vector_cache_ms": 0.0,
                "v2_ats_scoring_ms": 0.0,
                "total_latency_ms": 0.0
            },
            "top_candidates": [],
            "generated_embeddings": []
        }

    t0 = time.time()

    # Mã hóa JD thành vector chuẩn hóa L2
    jd_vector = model.encode(req.jd_text, normalize_embeddings=True)
    expected_dim = int(jd_vector.shape[0])

    # Xác định các CV chưa có embedding hợp lệ để mã hóa theo lô (batch encode)
    vectors: List[Optional[np.ndarray]] = [None] * len(req.candidates)
    missing_indices: List[int] = []
    missing_texts: List[str] = []

    for idx, cand in enumerate(req.candidates):
        emb = cand.embedding
        if emb and len(emb) == expected_dim:
            vec = np.asarray(emb, dtype=np.float32)
            norm = float(np.linalg.norm(vec))
            if norm > 0:
                vectors[idx] = vec / norm
                continue
        missing_indices.append(idx)
        missing_texts.append((cand.raw_text or "").strip()[:6000])

    generated_embeddings = []
    if missing_indices:
        encoded_batch = model.encode(missing_texts, normalize_embeddings=True)
        for batch_pos, cand_idx in enumerate(missing_indices):
            vec = np.asarray(encoded_batch[batch_pos], dtype=np.float32)
            vectors[cand_idx] = vec
            generated_embeddings.append({
                "id": req.candidates[cand_idx].id,
                "vector": [round(float(x), 6) for x in vec.tolist()]
            })

    # --- BƯỚC 1: VÒNG 1 FAST FILTER ---
    candidate_matrix = np.vstack([v for v in vectors if v is not None])
    scores = np.dot(candidate_matrix, jd_vector)
    k1 = min(max(1, req.filter_top_k or 25), len(req.candidates))
    top_indices = np.argsort(scores)[::-1][:k1]
    v1_latency_ms = round((time.time() - t0) * 1000, 2)

    # --- BƯỚC 2: VÒNG 2 DEEP ATS SCORING ---
    t_v2 = time.time()
    jd_dict = {
        "title": req.title,
        "hard_skills": req.hard_skills or [],
        "experience_years_required": req.experience_years_required or 2.0,
        "level": req.level or "Middle"
    }

    v2_candidates = []
    for row_idx in top_indices:
        cand = req.candidates[int(row_idx)]
        semantic_sim = float(scores[row_idx])
        ats_eval = score_ats_candidate(cand.raw_text or "", jd_dict, semantic_sim)

        v2_candidates.append({
            "matrix_row": int(row_idx),
            "id": cand.id,
            "filename": "",
            "language": "live",
            "semantic_score": round(semantic_sim, 4),
            "ats_score": ats_eval["match_score"],
            "matched_skills": ats_eval["matched_skills"],
            "missing_skills": ats_eval["missing_skills"],
            "proven_skills": ats_eval["proven_skills"],
            "unverified_skills": ats_eval["unverified_skills"],
            "knockout_passed": ats_eval["knockout_passed"],
            "experience_eval": ats_eval["experience_eval"],
            "seniority_fit": ats_eval["seniority_fit"],
            "strengths": ats_eval["strengths"],
            "suggestions": ats_eval["suggestions"],
            "summary": ats_eval["summary"],
            "recommendation": ats_eval["recommendation"]
        })

    v2_candidates.sort(key=lambda x: (x["knockout_passed"], x["ats_score"]), reverse=True)
    k2 = min(max(1, req.final_top_k or 10), len(v2_candidates))
    final_top = v2_candidates[:k2]

    v2_latency_ms = round((time.time() - t_v2) * 1000, 2)
    total_latency_ms = round((time.time() - t0) * 1000, 2)

    return {
        "success": True,
        "dataset_version": "live_db",
        "total_scanned": len(req.candidates),
        "v1_passed_count": len(top_indices),
        "final_count": len(final_top),
        "latency": {
            "v1_vector_cache_ms": v1_latency_ms,
            "v2_ats_scoring_ms": v2_latency_ms,
            "total_latency_ms": total_latency_ms
        },
        "top_candidates": final_top,
        "generated_embeddings": generated_embeddings
    }

# =========================================================================
# ENDPOINT MỚI: SO KHỚP CV ỨNG VIÊN VỚI DANH SÁCH TIN TUYỂN DỤNG (CANDIDATE -> JOBS)
# =========================================================================
@app.post("/api/match/candidate-jobs", response_model=CandidateJobMatchResponse)
def api_match_candidate_jobs(req: CandidateJobMatchRequest):
    """
    So khớp ngữ nghĩa (Semantic Relevance) và độ phủ bằng chứng (Evidence Coverage)
    giữa 1 hồ sơ CV ứng viên với danh sách tin tuyển dụng trên trang /Home/Jobs.
    """
    return match_candidate_with_jobs(model, req)


@app.post("/api/jobs/index-sync")
def api_sync_jobs_index(req: JobIndexSyncRequest):
    """Đồng bộ lô tin tuyển dụng (tối đa 50 tin/lô) vào chỉ mục vector bền vững trên đĩa."""
    jobs_batch = (req.jobs or [])[:50]
    return job_vector_index.sync_jobs(model, jobs_batch)


@app.post("/api/match/rank-job-ids")
def api_rank_job_ids(req: JobRankRequest):
    """Xếp hạng toàn bộ danh sách JobID theo đúng điểm Hybrid (Cosine + Evidence + Knockout Rules) trong < 20ms."""
    return job_vector_index.rank_job_ids(
        model,
        req.resume_id,
        req.cv_text,
        req.candidate_job_ids,
        cv_title=req.cv_title,
        cv_skills=req.cv_skills,
        cv_experience=req.cv_experience,
    )


# =========================================================================
# ENDPOINT MỚI: CHẤM ĐIỂM ATS & KEYWORD GAP ĐƠN LẺ CHO CANVAS STUDIO (0 TOKEN)
# =========================================================================
class AtsEvaluateRequest(BaseModel):
    cv_text: str
    jd_title: str = "Software Engineer"
    jd_text: str
    hard_skills: Optional[List[str]] = None
    required_skills: Optional[List[str]] = None
    preferred_skills: Optional[List[str]] = None
    min_experience_years: float = 0.0
    level: str = "Fresher"


@app.post("/api/ats/evaluate")
def api_ats_evaluate(req: AtsEvaluateRequest):
    """
    Chấm điểm nhanh 1 cặp CV - JD cho Canvas Studio (Semantic ONNX + Proven/Unverified/Keyword Gap).
    Tự động lọc câu lệnh Prompt Injection trong văn bản CV trước khi chấm điểm (0 token LLM).
    """
    t0 = time.time()
    cv_text_raw = (req.cv_text or "").strip()
    cv_text, cv_inj_findings = sanitize_cv_prompt_injection_text(cv_text_raw)
    jd_text = (req.jd_text or "").strip()
    if len(cv_text) < 20:
        raise HTTPException(status_code=400, detail="Nội dung CV quá ngắn để phân tích ATS.")
    if len(jd_text) < 15:
        raise HTTPException(status_code=400, detail="Nội dung JD quá ngắn để so khớp.")

    # Mã hóa vector chuẩn hóa L2 cho CV và JD để tính độ tương đồng ngữ nghĩa
    vecs = model.encode([cv_text[:7000], jd_text[:7000]], normalize_embeddings=True)
    semantic_sim = float(np.clip(np.dot(vecs[0], vecs[1]), 0.0, 1.0))

    # Ưu tiên danh sách kỹ năng truyền vào (hỗ trợ cả hard_skills và required_skills); nếu trống tự trích bằng Longest-Match N-gram
    raw_skills = list(req.hard_skills or []) + list(req.required_skills or [])
    hard_skills = list(dict.fromkeys(s.strip() for s in raw_skills if s and s.strip()))
    preferred_skills = [s.strip() for s in (req.preferred_skills or []) if s and s.strip()]
    if not hard_skills:
        hard_skills = extract_keywords_from_text(f"{req.jd_title}\n{jd_text}")[:14]
    if not hard_skills and preferred_skills:
        hard_skills = preferred_skills[:6]

    title_lower = (req.jd_title or "").lower()
    effective_level = req.level or ("Intern" if ("intern" in title_lower or "thực tập" in title_lower) else "Fresher")
    jd_dict = {
        "title": req.jd_title or "IT Position",
        "hard_skills": hard_skills,
        "experience_years_required": max(0.0, float(req.min_experience_years or 0.0)),
        "level": effective_level,
    }

    ats_eval = score_ats_candidate(cv_text, jd_dict, semantic_sim)
    latency_ms = round((time.time() - t0) * 1000, 1)

    return {
        "success": True,
        "latency_ms": latency_ms,
        "ats_score": round(float(ats_eval["match_score"]), 1),
        "semantic_score": round(semantic_sim * 100.0, 1),
        "matched_skills": ats_eval["matched_skills"],
        "missing_skills": ats_eval["missing_skills"],
        "proven_skills": ats_eval["proven_skills"],
        "unverified_skills": ats_eval["unverified_skills"],
        "knockout_passed": bool(ats_eval["knockout_passed"]),
        "experience_eval": ats_eval["experience_eval"],
        "seniority_fit": ats_eval["seniority_fit"],
        "strengths": ats_eval["strengths"],
        "suggestions": ats_eval["suggestions"],
        "summary": ats_eval["summary"],
        "recommendation": ats_eval["recommendation"],
        "evaluated_skills_count": len(hard_skills),
        "cv_integrity": {
            "status": "sanitized_threat" if cv_inj_findings else "clean",
            "stripped_count": len(cv_inj_findings),
            "findings": cv_inj_findings,
        },
    }


# =========================================================================
# ENDPOINT PHÂN TÍCH BẰNG CHỨNG MÃ NGUỒN GIT (AST + HYBRID BM25/ONNX + MUTATOR)
# =========================================================================
class GitCodeFileInput(BaseModel):
    repo: str
    commit_sha: str = ""
    path: str
    content: str


class GitCodeEvidenceRequest(BaseModel):
    files: List[GitCodeFileInput]
    required_skills: List[str] = []
    optional_skills: List[str] = []


@app.post("/api/git/analyze-code-evidence")
def api_git_analyze_code_evidence(req: GitCodeEvidenceRequest):
    """
    Phân tách AST/hàm đa ngôn ngữ giữ số dòng thật (Lstart-Lend), truy xuất bằng chứng 3 mức
    bằng Role-aware Hybrid BM25 + ONNX MiniLM, sinh câu hỏi Live Code đột biến,
    tính Cross-Repo Stylometry và quét rò rỉ Secret / Indirect Prompt Injection.
    """
    raw_files = [
        {
            "repo": f.repo,
            "commit_sha": f.commit_sha,
            "path": f.path,
            "content": (f.content or "")[:45000],
        }
        for f in (req.files or [])[:16]
        if f.path and f.content
    ]
    return analyze_code_evidence(
        files=raw_files,
        required_skills=req.required_skills or [],
        optional_skills=req.optional_skills or [],
        embed_model=model,
        mode="hybrid",
    )

# =========================================================================
# ENDPOINT MỚI: SPEECH-TO-TEXT (NHẬN DẠNG GIỌNG NÓI TIẾNG VIỆT QUA FASTER-WHISPER)
# =========================================================================
# Từ khóa định hướng nhận diện giọng nói pha thuật ngữ IT Việt-Anh (V2 từ thực nghiệm RQ3:
# giảm 16.46 điểm % WER trên nhóm Code-switching với 0 chi phí RAM/độ trễ)
TECH_INITIAL_PROMPT = (
    "ASP.NET Core, Entity Framework, C#, SQL Server, PostgreSQL, MongoDB, Redis, Docker, Kubernetes, "
    "Kafka, ReactJS, Next.js, TypeScript, Vue, Node.js, Java, Spring Boot, Python, FastAPI, "
    "GitHub Actions, CI/CD, JWT, RESTful API, Microservices, Ollama, QLoRA, AWS."
)

# =========================================================================
# ENDPOINT SPEECH-TO-TEXT (ĐÃ CHUYỂN SANG GROQ WHISPER TẠI ASP.NET CORE)
# =========================================================================
@app.post("/api/speech/transcribe")
async def api_transcribe_audio():
    """
    Faster-Whisper cục bộ đã được gỡ bỏ để tối ưu RAM (~400 MB) khi triển khai VPS.
    Voice STT Tầng 2 hiện do ASP.NET Core gọi trực tiếp Groq Whisper (whisper-large-v3-turbo).
    """
    return JSONResponse(
        status_code=410,
        content={
            "success": False,
            "error": "Faster-Whisper local đã được thay thế bằng Groq Whisper trên ASP.NET Core backend.",
            "transcript": ""
        }
    )

# =========================================================================
# ENDPOINT TEXT-TO-SPEECH 2 TẦNG (EDGE NEURAL IPv4 -> GOOGLE TTS FALLBACK)
# =========================================================================
TTS_ALLOWED_VOICES = {
    "vi-VN-HoaiMyNeural",
    "vi-VN-NamMinhNeural",
    "en-US-JennyNeural",
    "en-US-AriaNeural",
    "en-US-GuyNeural",
}
TTS_ALLOWED_RATES = {"-20%", "-10%", "+0%", "+10%", "+15%", "+20%"}
TTS_MAX_TEXT_LENGTH = 1500

# Cache đĩa (giữ cho /api/speech/synthesize) + Cache LRU RAM 100 mục (cho /api/tts/speak)
TTS_CACHE_DIR = Path(__file__).resolve().parent / "cache" / "tts"
TTS_CACHE_DIR.mkdir(parents=True, exist_ok=True)
TTS_CACHE_MAX_FILES = 500

_TTS_RAM_CACHE: "OrderedDict[str, tuple[bytes, str]]" = OrderedDict()
_TTS_RAM_CACHE_LOCK = threading.Lock()
_TTS_RAM_MAX_ITEMS = 100
_EDGE_COOLDOWN_UNTIL = 0.0
_VI_ACCENT_RE = re.compile(r"[àáảãạăằắẳẵặâầấẩẫậèéẻẽẹêềếểễệìíỉĩịòóỏõọôồốổỗộơờớởỡợùúủũụưừứửữựỳýỷỹỵđ]", re.IGNORECASE)


def cleanup_tts_cache_if_needed():
    """Tự động dọn dẹp các tệp audio cũ nếu vượt quá giới hạn lưu trữ."""
    try:
        files = list(TTS_CACHE_DIR.glob("*.mp3"))
        if len(files) > TTS_CACHE_MAX_FILES:
            files.sort(key=lambda f: f.stat().st_mtime)
            remove_count = max(1, len(files) - int(TTS_CACHE_MAX_FILES * 0.9))
            for f in files[:remove_count]:
                try:
                    f.unlink(missing_ok=True)
                except Exception:
                    pass
    except Exception as ex:
        print(f"⚠️ [TTS Cache Cleanup Warning] Không thể dọn dẹp cache: {ex}")


def _clean_text_for_tts(raw: str) -> str:
    """Làm sạch ký hiệu Markdown/code fence/mã commit (@sha) trước khi đọc để giọng đọc tự nhiên."""
    s = (raw or "").strip()
    s = re.sub(r"```[\s\S]*?```", " ", s)
    s = re.sub(r"\(@[0-9a-f]{5,40}\)", "", s, flags=re.IGNORECASE)
    s = s.replace("`", " ").replace("**", " ").replace("__", " ")
    s = re.sub(r"https?://\S+", " ", s)
    s = re.sub(r"\s+", " ", s).strip()
    return s[:950]


def _split_tts_chunks(text: str, max_len: int = 175) -> List[str]:
    """Tách văn bản thành các đoạn <= max_len theo dấu câu để Google TTS đọc mượt không bị cắt."""
    parts = re.split(r"(?<=[.!?;:\n])\s+", text.strip())
    chunks: List[str] = []
    buf = ""
    for p in parts:
        p = p.strip()
        if not p:
            continue
        if len(p) > max_len:
            words = p.split()
            for w in words:
                if len(buf) + len(w) + 1 <= max_len:
                    buf = f"{buf} {w}".strip()
                else:
                    if buf:
                        chunks.append(buf)
                    buf = w[:max_len]
        elif len(buf) + len(p) + 1 <= max_len:
            buf = f"{buf} {p}".strip()
        else:
            if buf:
                chunks.append(buf)
            buf = p
    if buf:
        chunks.append(buf)
    return chunks


async def _synthesize_edge_tts(clean_text: str, voice: str, rate: str) -> bytes:
    """Tầng 1: Microsoft Edge Neural TTS ép IPv4 (tránh chậm DNS/IPv6 hoặc đứt 1006), timeout 14s."""
    async def _run() -> bytes:
        connector = None
        try:
            import aiohttp
            connector = aiohttp.TCPConnector(family=socket.AF_INET)
            communicate = edge_tts.Communicate(clean_text, voice=voice, rate=rate, connector=connector)
        except Exception:
            communicate = edge_tts.Communicate(clean_text, voice=voice, rate=rate)

        try:
            audio_chunks: List[bytes] = []
            async for chunk in communicate.stream():
                if chunk.get("type") == "audio" and chunk.get("data"):
                    audio_chunks.append(chunk["data"])
            return b"".join(audio_chunks)
        finally:
            if connector is not None:
                await connector.close()

    return await asyncio.wait_for(_run(), timeout=14.0)


async def _synthesize_google_tts(clean_text: str, is_vi: bool) -> bytes:
    """Tầng 2 (Fallback server-side < 0.6s): Google TTS tiếng Việt/Anh chuẩn, cắt đoạn <= 175 ký tự rồi ghép MP3."""
    lang = "vi" if is_vi else "en"
    chunks = _split_tts_chunks(clean_text, max_len=175)
    out = bytearray()
    headers = {"User-Agent": "Mozilla/5.0 (Windows NT 10.0; Win64; x64)"}

    try:
        import httpx
        async with httpx.AsyncClient(timeout=6.0, follow_redirects=True) as client:
            for seg in chunks:
                resp = await client.get(
                    "https://translate.google.com/translate_tts",
                    params={"ie": "UTF-8", "client": "tw-ob", "tl": lang, "q": seg},
                    headers=headers,
                )
                if resp.status_code == 200 and resp.content and len(resp.content) > 200:
                    out.extend(resp.content)
        return bytes(out)
    except ImportError:
        import urllib.parse
        import urllib.request

        def _fetch_sync() -> bytes:
            buf = bytearray()
            for seg in chunks:
                qs = urllib.parse.urlencode({"ie": "UTF-8", "client": "tw-ob", "tl": lang, "q": seg})
                req = urllib.request.Request(
                    f"https://translate.google.com/translate_tts?{qs}",
                    headers=headers,
                )
                with urllib.request.urlopen(req, timeout=6.0) as r:
                    data = r.read()
                    if data and len(data) > 200:
                        buf.extend(data)
            return bytes(buf)

        return await run_in_threadpool(_fetch_sync)


async def _synthesize_two_tier_tts(clean_text: str, voice: str, rate: str, is_vi: bool) -> tuple[bytes, str]:
    """Chạy Neural TTS 2 tầng: Edge Neural IPv4 (circuit breaker 60s khi lỗi) -> fallback Google TTS server-side."""
    global _EDGE_COOLDOWN_UNTIL
    audio_bytes = b""
    engine_used = "edge-neural"
    now_ts = time.time()

    if now_ts >= _EDGE_COOLDOWN_UNTIL:
        try:
            audio_bytes = await _synthesize_edge_tts(clean_text, voice, rate)
        except asyncio.TimeoutError:
            print(f"[TTS] Edge Neural timeout (>14s) cho {voice}, fallback Google TTS...")
        except Exception as ex:
            _EDGE_COOLDOWN_UNTIL = time.time() + 60.0
            print(f"[TTS] Edge Neural lỗi ({type(ex).__name__}), tạm fallback Google TTS 60s...")

    if not audio_bytes:
        engine_used = "google-fallback"
        audio_bytes = await _synthesize_google_tts(clean_text, is_vi=is_vi)

    return audio_bytes, engine_used


class TtsSpeakRequest(BaseModel):
    text: str
    gender: str = "female"  # female | male
    rate: str = "+0%"       # -10% | +0% | +15%


@app.post("/api/tts/speak")
async def api_tts_speak(req: TtsSpeakRequest):
    """
    Sinh âm thanh MP3 song ngữ Việt-Anh 2 tầng (Edge Neural IPv4 -> Google TTS fallback server-side),
    tự làm sạch Markdown/commit hash, LRU RAM cache 100 mục, trả header X-TTS-Engine & X-TTS-Voice.
    """
    clean_text = _clean_text_for_tts(req.text)
    if len(clean_text) < 2:
        raise HTTPException(status_code=400, detail="Nội dung cần đọc quá ngắn.")

    is_vi = bool(_VI_ACCENT_RE.search(clean_text))
    is_male = (req.gender or "").strip().lower() == "male"
    if is_vi:
        voice = "vi-VN-NamMinhNeural" if is_male else "vi-VN-HoaiMyNeural"
    else:
        voice = "en-US-GuyNeural" if is_male else "en-US-AriaNeural"

    rate = (req.rate or "+0%").strip()
    if not re.fullmatch(r"[+-]\d{1,2}%", rate):
        rate = "+0%"

    cache_key = hashlib.sha256(f"{voice}|{rate}|{clean_text}".encode("utf-8")).hexdigest()
    with _TTS_RAM_CACHE_LOCK:
        if cache_key in _TTS_RAM_CACHE:
            _TTS_RAM_CACHE.move_to_end(cache_key)
            cached_bytes, cached_engine = _TTS_RAM_CACHE[cache_key]
            return Response(
                content=cached_bytes,
                media_type="audio/mpeg",
                headers={
                    "X-Cache": "HIT",
                    "X-TTS-Engine": cached_engine,
                    "X-TTS-Voice": voice,
                },
            )

    try:
        audio_bytes, engine_used = await _synthesize_two_tier_tts(clean_text, voice, rate, is_vi=is_vi)
    except Exception as ex:
        raise HTTPException(status_code=502, detail=f"Dịch vụ TTS tạm thời không khả dụng: {ex}")

    if not audio_bytes:
        raise HTTPException(status_code=502, detail="Không nhận được dữ liệu âm thanh từ dịch vụ TTS.")

    with _TTS_RAM_CACHE_LOCK:
        _TTS_RAM_CACHE[cache_key] = (audio_bytes, engine_used)
        _TTS_RAM_CACHE.move_to_end(cache_key)
        while len(_TTS_RAM_CACHE) > _TTS_RAM_MAX_ITEMS:
            _TTS_RAM_CACHE.popitem(last=False)

    return Response(
        content=audio_bytes,
        media_type="audio/mpeg",
        headers={
            "X-Cache": "MISS",
            "X-TTS-Engine": engine_used,
            "X-TTS-Voice": voice,
        },
    )


class TtsSynthesizeRequest(BaseModel):
    text: str
    voice: Optional[str] = "vi-VN-HoaiMyNeural"
    rate: Optional[str] = "+0%"


@app.post("/api/speech/synthesize")
async def api_synthesize_speech(req: TtsSynthesizeRequest):
    """
    Endpoint tương thích ngược (/api/speech/synthesize) đã nâng cấp lên cơ chế 2 tầng
    (Edge Neural IPv4 -> Google TTS fallback) kết hợp bộ nhớ đệm đĩa SHA256.
    """
    clean_text = _clean_text_for_tts(req.text or "")
    if not clean_text:
        raise HTTPException(status_code=400, detail="Văn bản cần đọc không được để trống.")

    if len(clean_text) > TTS_MAX_TEXT_LENGTH:
        raise HTTPException(
            status_code=400,
            detail=f"Văn bản vượt quá giới hạn cho phép ({TTS_MAX_TEXT_LENGTH} ký tự)."
        )

    voice = req.voice or "vi-VN-HoaiMyNeural"
    if voice not in TTS_ALLOWED_VOICES:
        raise HTTPException(
            status_code=400,
            detail="Giọng đọc (voice) không nằm trong danh sách được phép hỗ trợ."
        )

    rate = req.rate or "+0%"
    if rate not in TTS_ALLOWED_RATES:
        raise HTTPException(
            status_code=400,
            detail="Tốc độ đọc (rate) không nằm trong danh sách cho phép (-20%, -10%, +0%, +10%, +15%, +20%)."
        )

    norm_text = re.sub(r'\s+', ' ', clean_text).strip()
    cache_raw_key = f"{voice}|{rate}|{norm_text}"
    cache_hash = hashlib.sha256(cache_raw_key.encode("utf-8")).hexdigest()
    cache_file = TTS_CACHE_DIR / f"{cache_hash}.mp3"

    t0 = time.time()

    if cache_file.exists() and cache_file.stat().st_size > 0:
        try:
            audio_bytes = cache_file.read_bytes()
            try:
                cache_file.touch(exist_ok=True)
            except Exception:
                pass

            elapsed = round((time.time() - t0) * 1000, 2)
            print(f"⚡ [TTS Cache HIT] [{voice}] {len(audio_bytes)} bytes trong {elapsed}ms (key: {cache_hash[:8]})")

            return Response(
                content=audio_bytes,
                media_type="audio/mpeg",
                headers={
                    "X-Cache": "HIT",
                    "X-TTS-Engine": "disk-cache",
                    "X-TTS-Voice": voice,
                    "X-Response-Time-Ms": str(elapsed),
                    "X-Audio-Bytes": str(len(audio_bytes))
                }
            )
        except Exception as read_ex:
            print(f"⚠️ [TTS Cache Read Warning] Đọc file cache thất bại, chuyển sang tạo mới: {read_ex}")

    try:
        is_vi = voice.lower().startswith("vi-") or bool(_VI_ACCENT_RE.search(norm_text))
        audio_bytes, engine_used = await _synthesize_two_tier_tts(norm_text, voice, rate, is_vi=is_vi)
        if not audio_bytes:
            raise HTTPException(
                status_code=502,
                detail="Dịch vụ TTS không tạo được luồng âm thanh."
            )

        elapsed = round((time.time() - t0) * 1000, 2)
        print(f"✨ [TTS Cache MISS] [{voice}/{engine_used}] tổng={elapsed}ms, {len(audio_bytes)} bytes (key: {cache_hash[:8]})")

        try:
            temp_cache_file = cache_file.with_suffix(".tmp")
            temp_cache_file.write_bytes(audio_bytes)
            temp_cache_file.replace(cache_file)
            cleanup_tts_cache_if_needed()
        except Exception as write_ex:
            print(f"⚠️ [TTS Cache Write Warning] Không thể ghi file cache: {write_ex}")

        return Response(
            content=audio_bytes,
            media_type="audio/mpeg",
            headers={
                "X-Cache": "MISS",
                "X-TTS-Engine": engine_used,
                "X-TTS-Voice": voice,
                "X-First-Chunk-Ms": str(elapsed),
                "X-Response-Time-Ms": str(elapsed),
                "X-Audio-Bytes": str(len(audio_bytes))
            }
        )

    except HTTPException:
        raise
    except Exception as ex:
        print(f"❌ Lỗi tổng hợp giọng nói TTS 2 tầng: {type(ex).__name__}: {str(ex)}")
        raise HTTPException(
            status_code=502,
            detail="Không thể tạo giọng đọc trực tuyến. Vui lòng đọc câu hỏi trên màn hình."
        )

if __name__ == "__main__":
    ai_host = os.getenv("SMARTCV_AI_HOST", "127.0.0.1")
    ai_port = int(os.getenv("SMARTCV_AI_PORT", "8000"))
    uvicorn.run(app, host=ai_host, port=ai_port)


