"""
SMARTCV NCKH & WEB — Đồng bộ Vector Cache (3.320 x 384) từ tập sạch PII Sanitizer v2.
Chạy 100% cục bộ bằng đúng model `paraphrase-multilingual-MiniLM-L12-v2` của AiMatchService/main.py.

Đầu vào:
  - Data/nckh/Clean_CVs_PII_v2.json (3.320 CV đã ẩn danh PII v2)

Đầu ra:
  - Data/nckh/CV_Vector_Cache_384d_v2.npy (ma trận float32 chuẩn hóa L2, gitignored)
  - Data/nckh/CV_Vector_Index_v2.json (chỉ mục tương thích main.py & SmartMatchController, gitignored)
  - tests/vector_cache_v2_manifest.json (bản kê kiểm định shape, L2-norm, SHA-256)
"""

import hashlib
import json
import os
import sys
import time
from datetime import datetime, timezone
from pathlib import Path

os.environ["KMP_DUPLICATE_LIB_OK"] = "TRUE"

import numpy as np  # pyrefly: ignore[missing-import]
from sentence_transformers import SentenceTransformer  # pyrefly: ignore[missing-import]

REPO_ROOT = Path(__file__).resolve().parent.parent
NCKH_DIR = REPO_ROOT / "Data" / "nckh"
INPUT_CVS_V2 = NCKH_DIR / "Clean_CVs_PII_v2.json"
OUTPUT_NPY_V2 = NCKH_DIR / "CV_Vector_Cache_384d_v2.npy"
OUTPUT_IDX_V2 = NCKH_DIR / "CV_Vector_Index_v2.json"
OUTPUT_MANIFEST = REPO_ROOT / "tests" / "vector_cache_v2_manifest.json"
MODEL_NAME = "paraphrase-multilingual-MiniLM-L12-v2"


def sha256_file(path: Path) -> str:
    """Tính mã băm SHA-256 theo từng khối để kiểm định toàn vẹn tệp lớn."""
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest()


def main():
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")

    if not INPUT_CVS_V2.exists():
        raise FileNotFoundError(
            f"Không tìm thấy {INPUT_CVS_V2}. Vui lòng chạy `python tests/run_pii_sanitizer_v2_audit.py` trước."
        )

    cvs = json.loads(INPUT_CVS_V2.read_text(encoding="utf-8"))
    total_cvs = len(cvs)
    print(f"[1/4] Đã nạp {total_cvs} CV sạch từ {INPUT_CVS_V2.name}")

    texts = [(cv.get("raw_clean_text") or "").strip() for cv in cvs]

    # Nạp đúng model Multilingual MiniLM 384 chiều mà FastAPI sử dụng cho truy vấn JD
    print(f"[2/4] Đang nạp model {MODEL_NAME}...")
    t0 = time.time()
    model = SentenceTransformer(MODEL_NAME)

    print(f"[3/4] Đang mã hóa {total_cvs} CV thành vector 384 chiều chuẩn hóa L2...")
    t_enc = time.time()
    embeddings = model.encode(
        texts,
        batch_size=64,
        show_progress_bar=False,
        normalize_embeddings=True,
        convert_to_numpy=True,
    )
    matrix = np.asarray(embeddings, dtype=np.float32)
    encode_seconds = round(time.time() - t_enc, 2)

    # Kiểm định chặt chẽ hình dạng, kiểu dữ liệu, NaN/Inf và chuẩn đơn vị L2
    if matrix.ndim != 2 or matrix.shape[0] != total_cvs or matrix.shape[1] != 384:
        raise ValueError(f"Kích thước ma trận không hợp lệ: {matrix.shape} (kỳ vọng ({total_cvs}, 384))")
    has_nan_or_inf = bool(np.isnan(matrix).any() or np.isinf(matrix).any())
    if has_nan_or_inf:
        raise ValueError("Phát hiện giá trị NaN hoặc Inf trong ma trận Vector Cache v2!")

    norms = np.linalg.norm(matrix, axis=1)
    l2_norm_min = round(float(norms.min()), 6)
    l2_norm_max = round(float(norms.max()), 6)

    # Xuất ma trận .npy và bảng chỉ mục tương thích hoàn toàn với main.py & SmartMatchController.cs
    NCKH_DIR.mkdir(parents=True, exist_ok=True)
    np.save(OUTPUT_NPY_V2, matrix)

    index_entries = []
    non_zero_wc = 0
    for idx, cv in enumerate(cvs):
        wc = int((cv.get("stats") or {}).get("word_count_v2") or len(texts[idx].split()))
        if wc > 0:
            non_zero_wc += 1
        index_entries.append({
            "matrix_row": idx,
            "id": idx,
            "cv_id": cv.get("cv_id"),
            "filename": cv.get("filename", ""),
            "language": cv.get("language", "unknown"),
            "word_count": wc,
            "pii_sanitizer_version": cv.get("pii_sanitizer_version", "v2.0"),
        })

    OUTPUT_IDX_V2.write_text(
        json.dumps(index_entries, indent=2, ensure_ascii=False),
        encoding="utf-8",
    )

    # Kiểm thử khói (Smoke Test) bằng 1 JD Backend .NET chuẩn để xác minh tích vô hướng hoạt động đúng
    sample_jd = "Backend .NET Developer with C#, ASP.NET Core, Entity Framework Core, SQL Server, REST API and Docker."
    jd_vec = np.asarray(model.encode(sample_jd, normalize_embeddings=True), dtype=np.float32)
    scores = np.dot(matrix, jd_vec)
    top3_rows = np.argsort(scores)[::-1][:3]
    sanity_top3 = [
        {
            "matrix_row": int(r),
            "cv_id": index_entries[int(r)]["cv_id"],
            "language": index_entries[int(r)]["language"],
            "similarity_score": round(float(scores[int(r)]), 4),
        }
        for r in top3_rows
    ]

    manifest = {
        "title": "SmartCV PII v2 Vector Cache Manifest (Web & NCKH)",
        "timestamp": datetime.now(timezone.utc).isoformat(),
        "model_name": MODEL_NAME,
        "source_dataset": "Data/nckh/Clean_CVs_PII_v2.json",
        "source_dataset_sha256": sha256_file(INPUT_CVS_V2),
        "vector_cache_file": "Data/nckh/CV_Vector_Cache_384d_v2.npy",
        "vector_cache_sha256": sha256_file(OUTPUT_NPY_V2),
        "vector_index_file": "Data/nckh/CV_Vector_Index_v2.json",
        "vector_index_sha256": sha256_file(OUTPUT_IDX_V2),
        "total_cvs": total_cvs,
        "shape": list(matrix.shape),
        "dtype": str(matrix.dtype),
        "l2_norm_min": l2_norm_min,
        "l2_norm_max": l2_norm_max,
        "has_nan_or_inf": has_nan_or_inf,
        "non_zero_word_count_cvs": non_zero_wc,
        "encode_seconds": encode_seconds,
        "total_seconds": round(time.time() - t0, 2),
        "sanity_query": sample_jd,
        "sanity_query_top3": sanity_top3,
    }
    OUTPUT_MANIFEST.write_text(json.dumps(manifest, indent=2, ensure_ascii=False), encoding="utf-8")

    print(f"[4/4] Hoàn tất! Shape={matrix.shape}, dtype={matrix.dtype}, L2=[{l2_norm_min}, {l2_norm_max}], encode={encode_seconds}s")
    print("Vector Cache v2 SHA-256:", manifest["vector_cache_sha256"])
    print("Sanity Top-3:", sanity_top3)


if __name__ == "__main__":
    main()
