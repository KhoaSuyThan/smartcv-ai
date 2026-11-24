"""
SMARTCV NCKH TUẦN 2 (Giai đoạn B2) — Xây dựng Tập Dữ Liệu Xếp Hạng `SmartCV-Rank-v2.0` (50 CV × 12 JD = 600 cặp).
Chạy 100% cục bộ (0 gọi Cloud API), tái lập hoàn toàn với `seed = 2026`.

Quy trình khoa học:
  1. Nạp 3.320 CV sạch từ `Data/nckh/Clean_CVs_PII_v2.json`, khử trùng lặp tuyệt đối theo `cv_id`
     (giữ bản giàu nội dung nhất cho mỗi sinh viên để chống rò rỉ dữ liệu giữa bản EN/VI).
  2. Rút phân tầng 50 CV độc lập thuộc 10 nhóm nghề IT (cân bằng ngôn ngữ EN/VI).
  3. Nạp toàn bộ 325 JD V4 đã duyệt (`Data/normalized/jd_normalized_approved_v4.json`).
  4. Chạy Multi-Retriever Hard-Negative Pooling với 3 bộ truy xuất độc lập:
     - Retriever 1: Okapi BM25 (k1=1.5, b=0.75) thuần Python/NumPy
     - Retriever 2: Dense Bi-Encoder (`paraphrase-multilingual-MiniLM-L12-v2`)
     - Retriever 3: Word/Bigram TF-IDF Cosine + Tech-Skill Jaccard (hoặc model Dense thứ 2 qua --second-dense)
  5. Chọn đúng 12 JD / CV (5 Top RRF Positive + 5 Hard Negatives + 2 Easy Cross-Domain Negatives),
     trộn ngẫu nhiên thứ tự (Blind Shuffle) và xuất hồ sơ chấm mù JSON + CSV (UTF-8-BOM mở chuẩn trên Excel)
     cho 2 người chấm độc lập (Annotator A & B), tách riêng tệp provenance ẩn để chống thiên lệch.
"""

import argparse
import csv
import hashlib
import json
import math
import os
import random
import re
import sys
from collections import Counter
from datetime import datetime, timezone
from pathlib import Path
from typing import Dict, List, Tuple

os.environ["KMP_DUPLICATE_LIB_OK"] = "TRUE"

import numpy as np  # pyrefly: ignore[missing-import]
from sentence_transformers import SentenceTransformer  # pyrefly: ignore[missing-import]

REPO_ROOT = Path(__file__).resolve().parent.parent
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))

from AiMatchService.candidate_job_matcher import extract_keywords_from_text

INPUT_CVS_V2 = REPO_ROOT / "Data" / "nckh" / "Clean_CVs_PII_v2.json"
INPUT_JDS_V4 = REPO_ROOT / "Data" / "normalized" / "jd_normalized_approved_v4.json"
OUT_DIR = REPO_ROOT / "Data" / "nckh" / "annotation_v2"
OUT_MANIFEST = REPO_ROOT / "tests" / "ranking_pool_v2_manifest.json"

DEFAULT_SEED = 2026
TARGET_CVS = 50
JDS_PER_CV = 12
PRIMARY_DENSE_MODEL = "paraphrase-multilingual-MiniLM-L12-v2"

WORD_TOKEN_RE = re.compile(r"[a-zA-Z0-9àáảãạăằắẳẵặâầấẩẫậèéẻẽẹêềếểễệìíỉĩịòóỏõọôồốổỗộơờớởỡợùúủũụưừứửữựỳýỷỹỵđ#+./-]+")


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest()


def tokenize_text(text: str) -> List[str]:
    """Tách token song ngữ Việt-Anh giữ lại thuật ngữ IT như c#, .net, node.js, ci/cd."""
    if not text:
        return []
    tokens = []
    for raw in WORD_TOKEN_RE.findall(text.lower()):
        tok = raw.strip(".,/-")
        if len(tok) >= 2 or tok in {"c", "r"}:
            tokens.append(tok)
    return tokens


def classify_domain(text: str, keywords: List[str], title_hint: str = "") -> str:
    """Phân loại CV hoặc JD vào 1 trong 10 nhóm nghề IT cốt lõi để rút mẫu phân tầng cân bằng."""
    kw_set = {k.lower() for k in keywords}
    combined = f"{title_hint} {text[:900]}".lower()

    has_dotnet = bool(kw_set & {"c#", ".net", "asp.net", "asp.net core", "entity framework"})
    has_java = bool(kw_set & {"java", "spring boot", "spring", "hibernate"})
    has_other_be = bool(kw_set & {"node.js", "express", "php", "laravel", "django", "fastapi", "flask", "go", "ruby", "rails"})
    has_fe = bool(kw_set & {"react", "vue.js", "angular", "next.js", "nuxt.js", "tailwind"})
    has_mobile = bool(kw_set & {"flutter", "react native", "kotlin", "swift", "xamarin", "maui"}) or bool(
        re.search(r"\b(android|ios|mobile\s+dev|mobile\s+app)\b", combined)
    )
    has_ai_data = bool(kw_set & {"ai", "machine learning", "deep learning", "nlp", "tensorflow", "pytorch"}) or bool(
        re.search(r"\b(data\s+engineer|data\s+analyst|data\s+scien|business\s+intelligence|power\s*bi|etl|spark)\b", combined)
    )
    has_qa = bool(kw_set & {"selenium", "cypress"}) or bool(
        re.search(r"\b(qa|qc|tester|testing|kiểm\s*thử|manual\s+test|automation\s+test)\b", combined)
    )
    has_devops_net = bool(kw_set & {"kubernetes", "terraform", "jenkins", "aws", "azure", "gcp"}) or bool(
        re.search(r"\b(devops|network\s+engineer|system\s+admin|cloud\s+engineer|an\s+toàn\s+thông\s+tin|security|ccna|cisco|firewall|hạ\s*tầng)\b", combined)
    )
    has_ba_support = bool(
        re.search(r"\b(business\s+analyst|it\s+ba|product\s+owner|project\s+manager|it\s+support|helpdesk|triển\s*khai|deployment\s+engineer|erp|sap|odoo)\b", combined)
    )

    # Ưu tiên khớp theo chức danh mục tiêu rõ ràng trước, sau đó theo cụm kỹ năng cốt lõi
    if re.search(r"\b(qa|qc|tester|kiểm\s*thử)\b", title_hint.lower()) or (has_qa and not (has_dotnet or has_java or has_fe)):
        return "qa_tester"
    if re.search(r"\b(data|ai|machine\s+learning|nlp|computer\s+vision)\b", title_hint.lower()) or has_ai_data:
        return "data_ai_ml"
    if re.search(r"\b(mobile|flutter|android|ios|react\s+native)\b", title_hint.lower()) or (has_mobile and not has_dotnet):
        return "mobile"
    if re.search(r"\b(devops|cloud|network|security|sysadmin|system|an\s+toàn)\b", title_hint.lower()) or (has_devops_net and not (has_fe or has_dotnet or has_java)):
        return "devops_cloud_network"
    if re.search(r"\b(business\s+analyst|it\s+ba|helpdesk|it\s+support|deployment|triển\s*khai|sales|erp)\b", title_hint.lower()) or (
        has_ba_support and len(kw_set) <= 3
    ):
        return "ba_pm_support"
    if has_fe and (has_dotnet or has_java or has_other_be):
        return "fullstack_web"
    if has_dotnet:
        return "backend_dotnet"
    if has_java:
        return "backend_java"
    if has_fe:
        return "frontend_web"
    if has_other_be:
        return "backend_node_php_py"
    if has_qa:
        return "qa_tester"
    if has_devops_net:
        return "devops_cloud_network"
    return "ba_pm_support"


def extract_jd_structured(jd: dict) -> dict:
    """Chuẩn hóa 1 bản ghi JD V4 thành văn bản sạch phục vụ truy xuất & chấm mù."""
    title = (jd.get("role_title_normalized") or jd.get("role_title_original") or "IT Position").strip()
    company = (jd.get("company_anonymized") or "[COMPANY]").strip()
    seniority = jd.get("seniority") or jd.get("job_level") or ""
    exp_years = jd.get("experience_min_years")

    def flatten_items(items) -> List[str]:
        out = []
        for it in items or []:
            if isinstance(it, dict):
                txt = (it.get("text") or "").strip()
                if txt:
                    out.append(txt)
            elif isinstance(it, str) and it.strip():
                out.append(it.strip())
        return out

    resp_lines = flatten_items(jd.get("responsibilities"))
    req_lines = flatten_items(jd.get("requirements"))
    raw_skills = jd.get("skills_normalized") or jd.get("skills_original") or jd.get("skills") or []
    if isinstance(raw_skills, list):
        skill_strs = [str(s).strip() for s in raw_skills if s and str(s).strip()]
    else:
        skill_strs = []

    req_text = "\n".join(req_lines)
    resp_text = "\n".join(resp_lines)
    fallback_body = (jd.get("job_description_candidate") or "").strip() if not (req_text or resp_text) else ""

    full_text = f"Vị trí: {title}\n"
    if seniority:
        full_text += f"Cấp bậc: {seniority}\n"
    if exp_years is not None:
        full_text += f"Kinh nghiệm tối thiểu: {exp_years} năm\n"
    if skill_strs:
        full_text += f"Kỹ năng: {', '.join(skill_strs)}\n"
    if req_text:
        full_text += f"Yêu cầu:\n{req_text}\n"
    if resp_text:
        full_text += f"Mô tả công việc:\n{resp_text}\n"
    if fallback_body:
        full_text += f"Nội dung:\n{fallback_body[:1500]}\n"

    kws = extract_keywords_from_text(full_text)
    domain = classify_domain(full_text, kws, title_hint=title)
    return {
        "jd_id": jd.get("jd_id"),
        "company_anonymized": company,
        "title": title,
        "seniority": str(seniority) if seniority else "",
        "experience_min_years": exp_years,
        "skills_listed": skill_strs,
        "requirements_text": req_text,
        "responsibilities_text": resp_text,
        "full_text": full_text.strip(),
        "extracted_keywords": kws,
        "domain": domain,
    }


def extract_cv_structured(cv: dict) -> dict:
    """Chuẩn hóa 1 bản ghi CV sạch v2 thành cấu trúc thống nhất."""
    text = (cv.get("raw_clean_text") or "").strip()
    sections = cv.get("sections") or {}
    # Lấy dòng tiêu đề ngắn gợi ý vai trò (bỏ qua placeholder ẩn danh)
    first_lines = [
        ln.strip()
        for ln in text.splitlines()[:8]
        if ln.strip() and not ln.strip().startswith("[") and len(ln.strip()) <= 70
    ]
    title_hint = " | ".join(first_lines[:2])
    kws = extract_keywords_from_text(text)
    domain = classify_domain(text, kws, title_hint=title_hint)

    exp_list = sections.get("experience") or []
    exp_text = "\n".join(x.strip() for x in exp_list if isinstance(x, str) and x.strip())
    skills_list = sections.get("skills") or []
    skills_text = "\n".join(x.strip() for x in skills_list if isinstance(x, str) and x.strip())

    return {
        "cv_id": str(cv.get("cv_id")),
        "filename": cv.get("filename", ""),
        "language": cv.get("language", "unknown"),
        "word_count_v2": int((cv.get("stats") or {}).get("word_count_v2") or len(text.split())),
        "title_hint": title_hint,
        "skills_section": skills_text,
        "experience_section": exp_text,
        "raw_clean_text": text,
        "extracted_keywords": kws,
        "domain": domain,
    }


def deduplicate_and_sample_50_cvs(raw_cvs: List[dict], seed: int) -> Tuple[List[dict], Dict[str, int]]:
    """
    Khử trùng tuyệt đối theo `cv_id` (chọn bản có word_count_v2 lớn nhất),
    lọc chất lượng và rút phân tầng 50 CV trên 10 nhóm nghề IT.
    """
    best_by_cv_id: Dict[str, dict] = {}
    for cv in raw_cvs:
        cid = str(cv.get("cv_id") or "").strip()
        if not cid:
            continue
        wc = int((cv.get("stats") or {}).get("word_count_v2") or 0)
        prev = best_by_cv_id.get(cid)
        if prev is None or wc > int((prev.get("stats") or {}).get("word_count_v2") or 0):
            best_by_cv_id[cid] = cv

    # Lọc CV đủ nội dung thực chất (>= 100 từ và >= 2 từ khóa kỹ thuật)
    eligible = []
    for cid in sorted(best_by_cv_id.keys()):
        st = extract_cv_structured(best_by_cv_id[cid])
        if st["word_count_v2"] >= 100 and len(st["extracted_keywords"]) >= 2 and st["language"] in {"en", "vi", "mixed"}:
            eligible.append(st)

    rng = random.Random(seed)
    by_domain: Dict[str, List[dict]] = {}
    for cv in eligible:
        by_domain.setdefault(cv["domain"], []).append(cv)

    domain_order = [
        "backend_dotnet",
        "backend_java",
        "backend_node_php_py",
        "frontend_web",
        "fullstack_web",
        "mobile",
        "data_ai_ml",
        "qa_tester",
        "devops_cloud_network",
        "ba_pm_support",
    ]

    selected: List[dict] = []
    selected_ids = set()

    def pick_balanced_from_pool(pool: List[dict], quota: int) -> List[dict]:
        """Ưu tiên cân bằng tỷ lệ tiếng Anh & tiếng Việt trong mỗi nhóm nghề."""
        en_pool = [c for c in pool if c["language"] == "en" and c["cv_id"] not in selected_ids]
        vi_pool = [c for c in pool if c["language"] != "en" and c["cv_id"] not in selected_ids]
        rng.shuffle(en_pool)
        rng.shuffle(vi_pool)

        picked = []
        want_en = quota // 2
        want_vi = quota - want_en
        picked.extend(en_pool[:want_en])
        picked.extend(vi_pool[:want_vi])
        # Bù nếu một ngôn ngữ thiếu
        rem = quota - len(picked)
        if rem > 0:
            leftovers = en_pool[want_en:] + vi_pool[want_vi:]
            picked.extend(leftovers[:rem])
        return picked

    # Vòng 1: Mỗi nhóm nghề cố gắng lấy 5 CV (10 nhóm x 5 = 50 CV)
    base_quota = TARGET_CVS // len(domain_order)
    for dom in domain_order:
        pool = by_domain.get(dom, [])
        picked = pick_balanced_from_pool(pool, min(base_quota, len(pool)))
        for c in picked:
            selected.append(c)
            selected_ids.add(c["cv_id"])

    # Vòng 2: Nếu nhóm ít hồ sơ không đủ 5, phân bổ vòng tròn từ các nhóm còn dư
    while len(selected) < TARGET_CVS:
        added_any = False
        for dom in domain_order:
            if len(selected) >= TARGET_CVS:
                break
            rem_pool = [c for c in by_domain.get(dom, []) if c["cv_id"] not in selected_ids]
            if rem_pool:
                picked = pick_balanced_from_pool(rem_pool, 1)
                if picked:
                    selected.append(picked[0])
                    selected_ids.add(picked[0]["cv_id"])
                    added_any = True
        if not added_any:
            break

    # Đánh mã truy vấn cố định Q-01 .. Q-50
    for idx, cv in enumerate(selected, start=1):
        cv["query_id"] = f"Q-{idx:02d}"

    stats = {
        "total_raw_records": len(raw_cvs),
        "unique_cv_ids_in_corpus": len(best_by_cv_id),
        "eligible_unique_cvs": len(eligible),
    }
    return selected, stats


def compute_bm25_scores(queries_tokens: List[List[str]], docs_tokens: List[List[str]], k1: float = 1.5, b: float = 0.75) -> np.ndarray:
    """Tính ma trận điểm Okapi BM25 chuẩn (num_queries x num_docs) thuần Python/NumPy."""
    n_docs = len(docs_tokens)
    doc_lens = np.array([max(len(d), 1) for d in docs_tokens], dtype=np.float64)
    avgdl = float(doc_lens.mean())

    df = Counter()
    doc_tfs = []
    for d in docs_tokens:
        tf = Counter(d)
        doc_tfs.append(tf)
        for term in tf:
            df[term] += 1

    idf = {term: math.log((n_docs - freq + 0.5) / (freq + 0.5) + 1.0) for term, freq in df.items()}
    scores = np.zeros((len(queries_tokens), n_docs), dtype=np.float64)

    for qi, q_toks in enumerate(queries_tokens):
        unique_q = set(q_toks)
        for di, tf in enumerate(doc_tfs):
            dl = doc_lens[di]
            denom_base = k1 * (1.0 - b + b * (dl / avgdl))
            s = 0.0
            for term in unique_q:
                f = tf.get(term, 0)
                if f > 0:
                    s += idf[term] * ((f * (k1 + 1.0)) / (f + denom_base))
            scores[qi, di] = s
    return scores


def compute_tfidf_ngram_plus_skill_scores(
    cv_items: List[dict],
    jd_items: List[dict],
) -> np.ndarray:
    """
    Retriever thứ 3 độc lập (Word Unigram+Bigram TF-IDF Cosine kết hợp Tech-Skill Jaccard).
    Không phụ thuộc mạng, cung cấp góc nhìn cụm từ & tập kỹ năng bổ trợ cho BM25 và Dense MiniLM.
    """
    def make_ngrams(text: str) -> Counter:
        toks = tokenize_text(text)
        c = Counter(toks)
        for i in range(len(toks) - 1):
            c[f"{toks[i]}_{toks[i+1]}"] += 1
        return c

    cv_bags = [make_ngrams(c["raw_clean_text"][:3000]) for c in cv_items]
    jd_bags = [make_ngrams(j["full_text"][:2000]) for j in jd_items]
    all_bags = cv_bags + jd_bags
    n_all = len(all_bags)

    df = Counter()
    for b in all_bags:
        for term in b:
            df[term] += 1

    idf = {t: math.log((n_all + 1.0) / (freq + 1.0)) + 1.0 for t, freq in df.items()}

    def to_weighted(bag: Counter) -> Tuple[Dict[str, float], float]:
        vec = {t: (1.0 + math.log(cnt)) * idf[t] for t, cnt in bag.items()}
        norm = math.sqrt(sum(v * v for v in vec.values())) or 1.0
        return vec, norm

    cv_vecs = [to_weighted(b) for b in cv_bags]
    jd_vecs = [to_weighted(b) for b in jd_bags]

    scores = np.zeros((len(cv_items), len(jd_items)), dtype=np.float64)
    for qi, (qvec, qnorm) in enumerate(cv_vecs):
        q_kws = {k.lower() for k in cv_items[qi]["extracted_keywords"]}
        for di, (dvec, dnorm) in enumerate(jd_vecs):
            dot = sum(v * dvec[t] for t, v in qvec.items() if t in dvec)
            tfidf_cos = dot / (qnorm * dnorm)
            d_kws = {k.lower() for k in jd_items[di]["extracted_keywords"]}
            union = q_kws | d_kws
            jacc = (len(q_kws & d_kws) / len(union)) if union else 0.0
            scores[qi, di] = 0.65 * tfidf_cos + 0.35 * jacc
    return scores


def ranks_from_scores(score_row: np.ndarray) -> np.ndarray:
    """Chuyển mảng điểm thành thứ hạng 1-based (1 = cao nhất)."""
    order = np.argsort(-score_row, kind="mergesort")
    ranks = np.empty(len(score_row), dtype=np.int32)
    ranks[order] = np.arange(1, len(score_row) + 1)
    return ranks


def build_pool_12_jds_for_cv(
    cv: dict,
    jd_items: List[dict],
    bm25_row: np.ndarray,
    dense_row: np.ndarray,
    third_row: np.ndarray,
    rng: random.Random,
) -> List[dict]:
    """
    Chọn đúng 12 JD đa dạng độ khó cho 1 CV:
      - 5 Top Positive Candidates (Top RRF hợp nhất 3 retriever)
      - 5 Hard Negatives (chênh lệch hạng lớn giữa Lexical vs Dense hoặc lân cận RRF hạng 6..35)
      - 2 Easy Cross-Domain Negatives (hạng RRF > 120 và khác nhóm nghề)
    """
    n_jds = len(jd_items)
    r_bm25 = ranks_from_scores(bm25_row)
    r_dense = ranks_from_scores(dense_row)
    r_third = ranks_from_scores(third_row)

    # Reciprocal Rank Fusion (k = 60)
    rrf_scores = (1.0 / (60.0 + r_bm25)) + (1.0 / (60.0 + r_dense)) + (1.0 / (60.0 + r_third))
    r_rrf = ranks_from_scores(rrf_scores)
    rrf_order = np.argsort(-rrf_scores, kind="mergesort").tolist()

    chosen: List[Tuple[int, str]] = []
    chosen_set = set()

    # 1. Lấy 5 Top Positive theo RRF
    for idx in rrf_order:
        if len(chosen) >= 5:
            break
        chosen.append((idx, "top_positive_rrf"))
        chosen_set.add(idx)

    # 2. Lấy 5 Hard Negatives: ưu tiên 3 ca đối nghịch (cao ở BM25 hoặc Dense nhưng thấp ở cái kia) + 2 ca cận biên RRF
    disagreement_pool = []
    for idx in range(n_jds):
        if idx in chosen_set:
            continue
        best_single = min(int(r_bm25[idx]), int(r_dense[idx]), int(r_third[idx]))
        worst_single = max(int(r_bm25[idx]), int(r_dense[idx]), int(r_third[idx]))
        gap = worst_single - best_single
        if best_single <= 30 and gap >= 25:
            disagreement_pool.append((gap, -best_single, idx))
    disagreement_pool.sort(reverse=True)

    for _gap, _neg_best, idx in disagreement_pool[:3]:
        if len(chosen) >= 8:
            break
        chosen.append((idx, "hard_negative_disagreement"))
        chosen_set.add(idx)

    # Bổ sung cho đủ 10 (5 positive + 5 hard negative) từ vùng cận biên RRF (hạng 6..45)
    for idx in rrf_order:
        if len(chosen) >= 10:
            break
        if idx not in chosen_set and 6 <= int(r_rrf[idx]) <= 60:
            chosen.append((idx, "hard_negative_near_rank"))
            chosen_set.add(idx)

    # 3. Lấy 2 Easy Cross-Domain Negatives (khác nhóm nghề và hạng RRF > 120)
    easy_pool = [
        idx
        for idx in range(n_jds)
        if idx not in chosen_set and int(r_rrf[idx]) > 120 and jd_items[idx]["domain"] != cv["domain"]
    ]
    if len(easy_pool) < 2:
        easy_pool = [idx for idx in range(n_jds) if idx not in chosen_set and int(r_rrf[idx]) > 80]
    rng.shuffle(easy_pool)
    for idx in easy_pool[:2]:
        chosen.append((idx, "easy_cross_domain_negative"))
        chosen_set.add(idx)

    # Phòng ngừa: nếu vẫn thiếu < 12 thì bù từ phần còn lại
    for idx in rrf_order:
        if len(chosen) >= JDS_PER_CV:
            break
        if idx not in chosen_set:
            chosen.append((idx, "fallback_fill"))
            chosen_set.add(idx)

    # Trộn mù thứ tự 12 JD trong cùng truy vấn để người chấm không suy đoán được thứ hạng
    rng.shuffle(chosen)

    records = []
    for pos, (jd_idx, stratum) in enumerate(chosen, start=1):
        jd = jd_items[jd_idx]
        records.append({
            "record_id": f"{cv['query_id']}:{jd['jd_id']}",
            "blind_order": pos,
            "query_id": cv["query_id"],
            "cv_id": cv["cv_id"],
            "cv_domain": cv["domain"],
            "cv_language": cv["language"],
            "jd_id": jd["jd_id"],
            "jd_title": jd["title"],
            "jd_domain": jd["domain"],
            "jd_company_anonymized": jd["company_anonymized"],
            "pool_stratum": stratum,
            "retriever_signals": {
                "bm25_score": round(float(bm25_row[jd_idx]), 4),
                "bm25_rank": int(r_bm25[jd_idx]),
                "minilm_score": round(float(dense_row[jd_idx]), 4),
                "minilm_rank": int(r_dense[jd_idx]),
                "third_retriever_score": round(float(third_row[jd_idx]), 4),
                "third_retriever_rank": int(r_third[jd_idx]),
                "rrf_score": round(float(rrf_scores[jd_idx]), 6),
                "rrf_rank": int(r_rrf[jd_idx]),
            },
            "jd_obj": jd,
        })
    return records


def write_blind_csv(path: Path, blind_rows: List[dict]) -> None:
    """Xuất CSV định dạng UTF-8-BOM mở không lỗi phông tiếng Việt trên Excel/Google Sheets."""
    fieldnames = [
        "record_id",
        "query_id",
        "blind_order",
        "cv_id",
        "cv_language",
        "cv_title_hint",
        "cv_skills_extracted",
        "cv_excerpt",
        "jd_id",
        "jd_title",
        "jd_company_anonymized",
        "jd_seniority",
        "jd_exp_min_years",
        "jd_skills_extracted",
        "jd_excerpt",
        "relevance_label",
        "annotator_notes",
    ]
    with path.open("w", encoding="utf-8-sig", newline="") as f:
        writer = csv.DictWriter(f, fieldnames=fieldnames)
        writer.writeheader()
        for r in blind_rows:
            writer.writerow({
                "record_id": r["record_id"],
                "query_id": r["query_id"],
                "blind_order": r["blind_order"],
                "cv_id": r["cv_id"],
                "cv_language": r["cv_language"],
                "cv_title_hint": r["cv_title_hint"],
                "cv_skills_extracted": ", ".join(r["cv_skills_extracted"]),
                "cv_excerpt": r["cv_text"][:1400],
                "jd_id": r["jd_id"],
                "jd_title": r["jd_title"],
                "jd_company_anonymized": r["jd_company_anonymized"],
                "jd_seniority": r["jd_seniority"],
                "jd_exp_min_years": "" if r["jd_exp_min_years"] is None else r["jd_exp_min_years"],
                "jd_skills_extracted": ", ".join(r["jd_skills_extracted"]),
                "jd_excerpt": r["jd_text"][:1400],
                "relevance_label": "",
                "annotator_notes": "",
            })


def main():
    parser = argparse.ArgumentParser(description="Dựng tập 600 cặp SmartCV-Rank-v2.0 (50 CV x 12 JD V4)")
    parser.add_argument("--seed", type=int, default=DEFAULT_SEED, help="Seed cố định tái lập (mặc định 2026)")
    parser.add_argument("--second-dense", type=str, default="", help="Tên model Dense thứ 2 (tùy chọn, vd: intfloat/multilingual-e5-small)")
    args = parser.parse_args()

    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")

    raw_cvs = json.loads(INPUT_CVS_V2.read_text(encoding="utf-8"))
    raw_jds = json.loads(INPUT_JDS_V4.read_text(encoding="utf-8"))

    # 1. Rút phân tầng 50 CV độc lập theo cv_id
    selected_cvs, cv_corpus_stats = deduplicate_and_sample_50_cvs(raw_cvs, seed=args.seed)
    assert len(selected_cvs) == TARGET_CVS, f"Cần đủ {TARGET_CVS} CV, chỉ rút được {len(selected_cvs)}"

    # 2. Chuẩn hóa 325 JD V4
    jd_items = [extract_jd_structured(j) for j in raw_jds]
    print(f"[1/4] Đã rút {len(selected_cvs)} CV độc lập (từ {cv_corpus_stats['unique_cv_ids_in_corpus']} cv_id duy nhất) & nạp {len(jd_items)} JD V4.")

    # 3. Chạy 3 bộ truy xuất độc lập trên ma trận 50 x 325
    print("[2/4] Tính điểm Retriever 1 (Okapi BM25)...")
    q_tokens = [tokenize_text(c["raw_clean_text"][:3000]) for c in selected_cvs]
    d_tokens = [tokenize_text(j["full_text"][:2000]) for j in jd_items]
    bm25_matrix = compute_bm25_scores(q_tokens, d_tokens)

    print(f"[3/4] Tính điểm Retriever 2 (Dense {PRIMARY_DENSE_MODEL})...")
    model_1 = SentenceTransformer(PRIMARY_DENSE_MODEL)
    cv_vecs = np.asarray(
        model_1.encode([c["raw_clean_text"][:3000] for c in selected_cvs], normalize_embeddings=True, batch_size=32, show_progress_bar=False),
        dtype=np.float32,
    )
    jd_vecs = np.asarray(
        model_1.encode([j["full_text"][:2000] for j in jd_items], normalize_embeddings=True, batch_size=32, show_progress_bar=False),
        dtype=np.float32,
    )
    minilm_matrix = np.dot(cv_vecs, jd_vecs.T)

    if args.second_dense:
        third_name = f"Dense:{args.second_dense}"
        print(f"[3.5/4] Tính điểm Retriever 3 ({third_name})...")
        model_2 = SentenceTransformer(args.second_dense)
        cv_v2 = np.asarray(model_2.encode([c["raw_clean_text"][:3000] for c in selected_cvs], normalize_embeddings=True, batch_size=16, show_progress_bar=False), dtype=np.float32)
        jd_v2 = np.asarray(model_2.encode([j["full_text"][:2000] for j in jd_items], normalize_embeddings=True, batch_size=16, show_progress_bar=False), dtype=np.float32)
        third_matrix = np.dot(cv_v2, jd_v2.T)
    else:
        third_name = "TFIDF_WordBigram_0.65+SkillJaccard_0.35"
        print(f"[3.5/4] Tính điểm Retriever 3 ({third_name})...")
        third_matrix = compute_tfidf_ngram_plus_skill_scores(selected_cvs, jd_items)

    # 4. Pooling 12 JD / CV + Blind Shuffle
    rng = random.Random(args.seed + 101)
    blind_rows: List[dict] = []
    provenance_rows: List[dict] = []
    stratum_counts = Counter()
    unique_jds_used = set()

    for qi, cv in enumerate(selected_cvs):
        pool_recs = build_pool_12_jds_for_cv(
            cv=cv,
            jd_items=jd_items,
            bm25_row=bm25_matrix[qi],
            dense_row=minilm_matrix[qi],
            third_row=third_matrix[qi],
            rng=rng,
        )
        for rec in pool_recs:
            jd = rec["jd_obj"]
            stratum_counts[rec["pool_stratum"]] += 1
            unique_jds_used.add(jd["jd_id"])

            # Bản chấm mù: TUYỆT ĐỐI KHÔNG chứa điểm, thứ hạng hay tên tầng pool_stratum
            blind_rows.append({
                "record_id": rec["record_id"],
                "query_id": cv["query_id"],
                "blind_order": rec["blind_order"],
                "cv_id": cv["cv_id"],
                "cv_language": cv["language"],
                "cv_title_hint": cv["title_hint"],
                "cv_skills_extracted": cv["extracted_keywords"],
                "cv_experience_section": cv["experience_section"],
                "cv_text": cv["raw_clean_text"],
                "jd_id": jd["jd_id"],
                "jd_title": jd["title"],
                "jd_company_anonymized": jd["company_anonymized"],
                "jd_seniority": jd["seniority"],
                "jd_exp_min_years": jd["experience_min_years"],
                "jd_skills_extracted": jd["extracted_keywords"],
                "jd_requirements": jd["requirements_text"],
                "jd_responsibilities": jd["responsibilities_text"],
                "jd_text": jd["full_text"],
                "relevance_label": None,
                "annotator_notes": "",
            })

            # Bản provenance ẩn dùng cho phân tích hậu kiểm Tuần 3
            provenance_rows.append({
                "record_id": rec["record_id"],
                "query_id": rec["query_id"],
                "blind_order": rec["blind_order"],
                "cv_id": rec["cv_id"],
                "cv_domain": rec["cv_domain"],
                "cv_language": rec["cv_language"],
                "jd_id": rec["jd_id"],
                "jd_title": rec["jd_title"],
                "jd_domain": rec["jd_domain"],
                "pool_stratum": rec["pool_stratum"],
                "retriever_signals": rec["retriever_signals"],
            })

    # Xuất tệp vào Data/nckh/annotation_v2/ (gitignored)
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    blind_a_json = OUT_DIR / "pool_600_blind_annotator_A.json"
    blind_b_json = OUT_DIR / "pool_600_blind_annotator_B.json"
    blind_a_csv = OUT_DIR / "pool_600_blind_annotator_A.csv"
    blind_b_csv = OUT_DIR / "pool_600_blind_annotator_B.csv"
    prov_json = OUT_DIR / "pool_600_provenance_hidden.json"

    blind_payload = json.dumps(blind_rows, indent=2, ensure_ascii=False)
    blind_a_json.write_text(blind_payload, encoding="utf-8")
    blind_b_json.write_text(blind_payload, encoding="utf-8")
    write_blind_csv(blind_a_csv, blind_rows)
    write_blind_csv(blind_b_csv, blind_rows)
    prov_json.write_text(json.dumps(provenance_rows, indent=2, ensure_ascii=False), encoding="utf-8")

    cv_domain_dist = dict(sorted(Counter(c["domain"] for c in selected_cvs).items()))
    cv_lang_dist = dict(sorted(Counter(c["language"] for c in selected_cvs).items()))
    jd_domain_dist = dict(sorted(Counter(j["domain"] for j in jd_items).items()))

    manifest = {
        "title": "SmartCV-Rank-v2.0 Multi-Retriever Hard-Negative Pool Manifest (50 CV x 12 JD = 600 Pairs)",
        "timestamp": datetime.now(timezone.utc).isoformat(),
        "seed": args.seed,
        "source_cvs_file": "Data/nckh/Clean_CVs_PII_v2.json",
        "source_cvs_sha256": sha256_file(INPUT_CVS_V2),
        "source_jds_file": "Data/normalized/jd_normalized_approved_v4.json",
        "source_jds_sha256": sha256_file(INPUT_JDS_V4),
        "retrievers": [
            "Okapi_BM25(k1=1.5,b=0.75)",
            f"Dense:{PRIMARY_DENSE_MODEL}",
            third_name,
        ],
        "cv_corpus_stats": cv_corpus_stats,
        "pool_summary": {
            "num_queries_cvs": len(selected_cvs),
            "unique_cv_ids_selected": len({c["cv_id"] for c in selected_cvs}),
            "jds_per_query": JDS_PER_CV,
            "total_pairs": len(blind_rows),
            "unique_record_ids": len({r["record_id"] for r in blind_rows}),
            "total_jds_in_catalog": len(jd_items),
            "unique_jds_covered_in_pool": len(unique_jds_used),
            "stratum_distribution": dict(sorted(stratum_counts.items())),
            "cv_domain_distribution": cv_domain_dist,
            "cv_language_distribution": cv_lang_dist,
            "jd_catalog_domain_distribution": jd_domain_dist,
        },
        "blind_outputs_gitignored": {
            "annotator_A_json": "Data/nckh/annotation_v2/pool_600_blind_annotator_A.json",
            "annotator_A_csv": "Data/nckh/annotation_v2/pool_600_blind_annotator_A.csv",
            "annotator_B_json": "Data/nckh/annotation_v2/pool_600_blind_annotator_B.json",
            "annotator_B_csv": "Data/nckh/annotation_v2/pool_600_blind_annotator_B.csv",
            "provenance_hidden_json": "Data/nckh/annotation_v2/pool_600_provenance_hidden.json",
            "blind_pool_sha256": sha256_file(blind_a_json),
            "provenance_sha256": sha256_file(prov_json),
        },
        "annotation_protocol": {
            "scale": {"0": "Irrelevant", "1": "Partially Relevant", "2": "Highly Relevant"},
            "gate_metric": "Quadratic Weighted Kappa (kappa_w >= 0.75)",
            "kappa_script": "tests/compute_ranking_kappa_v2.py",
        },
    }
    OUT_MANIFEST.write_text(json.dumps(manifest, indent=2, ensure_ascii=False), encoding="utf-8")

    print(f"[4/4] Hoàn tất sinh {len(blind_rows)} cặp chấm mù ({len(selected_cvs)} CV × {JDS_PER_CV} JD, phủ {len(unique_jds_used)}/{len(jd_items)} JD V4)!")
    print("Phân bố nhóm nghề 50 CV:", cv_domain_dist)
    print("Phân bố ngôn ngữ 50 CV:", cv_lang_dist)
    print("Phân bố độ khó 600 cặp:", dict(sorted(stratum_counts.items())))
    print("Blind Pool SHA-256:", manifest["blind_outputs_gitignored"]["blind_pool_sha256"])


if __name__ == "__main__":
    main()
