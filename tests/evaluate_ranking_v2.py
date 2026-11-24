"""
SMARTCV NCKH TUẦN 3 (RQ1) — Bộ Benchmark Toàn Diện 8 Phương Pháp Xếp Hạng, Ablation Study 5 Cấu Hình
và Kiểm Định Thống Kê (Paired t-test, Wilcoxon Signed-Rank, Bootstrap 95% CI).

Hỗ trợ cả:
  - Tập pilot 36 cặp: `tests/ranking_evaluation_dataset.json` (chạy kiểm chứng pipeline)
  - Tập chính thức 600 cặp: `Data/nckh/ranking_dataset_v2_600.json` (50 CV × 12 JD V4 sau khi chốt κ_w >= 0.75)

8 Phương pháp đối chứng trên cùng danh sách ứng viên C_Q:
  1. BL1_Exact_Keyword      : Khớp từ khóa thô (không đồng nghĩa, không ngữ nghĩa)
  2. BL2_Synonym_Keyword    : Mở rộng từ điển đồng nghĩa (không ngữ nghĩa)
  3. BL3_Okapi_BM25         : Okapi BM25 (k1=1.5, b=0.75) chuẩn Information Retrieval
  4. BL4_Dense_MiniLM       : Pure Cosine `paraphrase-multilingual-MiniLM-L12-v2` (384d)
  5. BL5_Dense_Stronger     : Dense đa ngữ mạnh hơn (`intfloat/multilingual-e5-small` hoặc `BAAI/bge-m3`,
                              hỗ trợ `--second-dense none` dùng TF-IDF Bigram khi offline)
  6. BL6_RRF_BM25_MiniLM    : Reciprocal Rank Fusion (k=60) hợp nhất BM25 + MiniLM
  7. BL7_Hybrid_v2_0        : SmartCV Hybrid v2.0 (bản trước nâng cấp Longest-Match & Quy tắc 1A)
  8. Proposed_Hybrid_v2_1   : SmartCV Hybrid v2.1 (Longest-Match N-gram + Boundary-Aware + Quy tắc 1A)

5 Cấu hình Ablation Study (tắt từng thành phần của v2.1):
  - Full_v2_1
  - wo_Knockout_Rules
  - wo_Project_Evidence
  - wo_Role_Alignment
  - wo_Longest_Match_Tokenizer
"""

import argparse
import hashlib
import json
import math
import os
import re
import sys
import time
from collections import Counter
from datetime import datetime, timezone
from pathlib import Path
from typing import Dict, List, Optional, Tuple

os.environ["KMP_DUPLICATE_LIB_OK"] = "TRUE"

import numpy as np  # pyrefly: ignore[missing-import]
from scipy import stats as scipy_stats  # pyrefly: ignore[missing-import]
from sentence_transformers import SentenceTransformer  # pyrefly: ignore[missing-import]

REPO_ROOT = Path(__file__).resolve().parent.parent
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))

from AiMatchService.candidate_job_matcher import (
    AUXILIARY_GENERIC_SKILLS,
    JobInputDto,
    SKILL_SYNONYMS,
    TECH_KEYWORDS,
    _contains_tech_term,
    extract_keywords_from_text,
    match_single_job,
)

DEFAULT_PILOT_DATASET = REPO_ROOT / "tests" / "ranking_evaluation_dataset.json"
DEFAULT_V2_DATASET = REPO_ROOT / "Data" / "nckh" / "ranking_dataset_v2_600.json"
PRIMARY_DENSE_MODEL = "paraphrase-multilingual-MiniLM-L12-v2"
DEFAULT_SECOND_DENSE = "intfloat/multilingual-e5-small"
WORD_TOKEN_RE = re.compile(r"[a-zA-Z0-9àáảãạăằắẳẵặâầấẩẫậèéẻẽẹêềếểễệìíỉĩịòóỏõọôồốổỗộơờớởỡợùúủũụưừứửữựỳýỷỹỵđ#+./-]+")


def sha256_file(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def tokenize_text(text: str) -> List[str]:
    if not text:
        return []
    tokens = []
    for raw in WORD_TOKEN_RE.findall(text.lower()):
        tok = raw.strip(".,/-")
        if len(tok) >= 2 or tok in {"c", "r"}:
            tokens.append(tok)
    return tokens


def extract_keywords_v20_legacy(text: str) -> List[str]:
    """Tái hiện chính xác bộ trích xuất substring cũ (v2.0) để làm đối chứng công bằng BL7 & Ablation."""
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


def load_ranking_dataset(dataset_path: Path) -> Tuple[dict, List[dict]]:
    """Nạp thống nhất cả định dạng Pilot 36 cặp lẫn định dạng SmartCV-Rank-v2.0 (600 cặp)."""
    raw = json.loads(dataset_path.read_text(encoding="utf-8"))
    meta = raw.get("dataset_metadata") or {}
    normalized_queries: List[dict] = []

    for q in raw.get("queries", []):
        cv_raw = q.get("cv") or {}
        cv_title = (cv_raw.get("title") or cv_raw.get("title_hint") or "").strip()
        cv_skills = cv_raw.get("skills") or cv_raw.get("skills_extracted") or []
        cv_exp = (cv_raw.get("experience") or cv_raw.get("experience_section") or "").strip()
        cv_text = (cv_raw.get("raw_clean_text") or "").strip()
        if not cv_text:
            cv_text = f"{cv_title}\nSkills: {', '.join(cv_skills)}\nExperience: {cv_exp}".strip()

        candidates = []
        for cand in q.get("candidates", []):
            title = (cand.get("title") or "").strip()
            reqs = (cand.get("requirements") or "").strip()
            desc = (cand.get("description") or "").strip()
            full_text = (cand.get("full_text") or f"Vị trí: {title}\nYêu cầu: {reqs}\nMô tả: {desc}").strip()
            candidates.append({
                "job_id": str(cand.get("job_id")),
                "title": title,
                "requirements": reqs,
                "description": desc,
                "full_text": full_text,
                "label": int(cand.get("ground_truth_label")),
            })

        normalized_queries.append({
            "query_id": str(q.get("query_id")),
            "cv_id": str(cv_raw.get("cv_id") or cv_raw.get("candidate_id") or q.get("query_id")),
            "cv_title": cv_title,
            "cv_skills": list(cv_skills),
            "cv_exp": cv_exp,
            "cv_text": cv_text,
            "candidates": candidates,
        })

    return meta, normalized_queries


# ==============================================================================
# CÁC HÀM CHẤM ĐIỂM ĐỐI CHỨNG (BL1..BL7, v2.1 & ABLATION)
# ==============================================================================

def score_bl1_exact_keyword(cv_text: str, jd: dict) -> float:
    jd_kws = extract_keywords_v20_legacy(f"{jd['title']} {jd['requirements']} {jd['description']}")
    if not jd_kws:
        return 0.0
    cv_low = cv_text.lower()
    matched = sum(1 for kw in jd_kws if kw.lower() in cv_low)
    return matched / len(jd_kws)


def score_bl2_synonym_keyword(cv_text: str, cv_skills: List[str], jd: dict) -> float:
    jd_kws = extract_keywords_v20_legacy(f"{jd['title']} {jd['requirements']} {jd['description']}")
    if not jd_kws:
        return 0.0
    cv_low = cv_text.lower()
    skills_low = [s.lower() for s in cv_skills]
    matched = 0
    for kw in jd_kws:
        syns = SKILL_SYNONYMS.get(kw.lower(), [kw.lower()])
        if any(s in cv_low or any(s in sk for sk in skills_low) for s in syns):
            matched += 1
    return matched / len(jd_kws)


def build_bm25_corpus_idf(queries: List[dict]) -> Tuple[Dict[str, float], float]:
    """Tính IDF toàn cục trên mọi JD duy nhất có mặt trong tập đánh giá để BM25 ổn định."""
    unique_jds: Dict[str, List[str]] = {}
    for q in queries:
        for c in q["candidates"]:
            if c["job_id"] not in unique_jds:
                unique_jds[c["job_id"]] = tokenize_text(c["full_text"][:2000])

    n_docs = max(len(unique_jds), 1)
    df = Counter()
    total_len = 0
    for toks in unique_jds.values():
        total_len += max(len(toks), 1)
        for t in set(toks):
            df[t] += 1
    avgdl = total_len / n_docs
    idf = {t: math.log((n_docs - freq + 0.5) / (freq + 0.5) + 1.0) for t, freq in df.items()}
    return idf, avgdl


def score_bm25_pair(cv_tokens: List[str], jd_tokens: List[str], idf: Dict[str, float], avgdl: float, k1: float = 1.5, b: float = 0.75) -> float:
    tf = Counter(jd_tokens)
    dl = max(len(jd_tokens), 1)
    denom_base = k1 * (1.0 - b + b * (dl / avgdl))
    score = 0.0
    for term in set(cv_tokens):
        f = tf.get(term, 0)
        if f > 0:
            score += idf.get(term, 0.5) * ((f * (k1 + 1.0)) / (f + denom_base))
    return score


def score_tfidf_bigram_cosine(cv_text: str, jd_text: str, idf: Dict[str, float]) -> float:
    def bag(txt: str) -> Counter:
        toks = tokenize_text(txt)
        c = Counter(toks)
        for i in range(len(toks) - 1):
            c[f"{toks[i]}_{toks[i+1]}"] += 1
        return c

    bq = bag(cv_text[:3000])
    bd = bag(jd_text[:2000])
    vq = {t: (1.0 + math.log(cnt)) * idf.get(t, 1.0) for t, cnt in bq.items()}
    vd = {t: (1.0 + math.log(cnt)) * idf.get(t, 1.0) for t, cnt in bd.items()}
    nq = math.sqrt(sum(v * v for v in vq.values())) or 1.0
    nd = math.sqrt(sum(v * v for v in vd.values())) or 1.0
    dot = sum(v * vd[t] for t, v in vq.items() if t in vd)
    return dot / (nq * nd)


def score_hybrid_configurable(
    cv_vector: np.ndarray,
    jd_vector: np.ndarray,
    cv_title: str,
    cv_skills: List[str],
    cv_text: str,
    cv_exp: str,
    jd: dict,
    *,
    use_longest_match: bool = True,
    use_project_evidence: bool = True,
    use_role_alignment: bool = True,
    use_knockout_rules: bool = True,
    use_auxiliary_cross_role_cap: bool = True,
) -> float:
    """
    Hàm Hybrid có tham số bật/tắt từng thành phần để chạy chính xác cả:
      - BL7_Hybrid_v2_0 (use_longest_match=False, use_auxiliary_cross_role_cap=False)
      - 4 cấu hình Ablation Study của v2.1
    """
    semantic_sim = max(0.0, min(1.0, float(np.dot(cv_vector, jd_vector))))
    jd_combined = f"{jd['title']} {jd['requirements']} {jd['description']}"

    if use_longest_match:
        job_keywords = extract_keywords_from_text(jd_combined)
    else:
        job_keywords = extract_keywords_v20_legacy(jd_combined)

    cv_text_str = cv_text or ""
    cv_exp_str = cv_exp or ""
    cv_skills_joined = " , ".join(s.strip() for s in cv_skills if s and s.strip())
    cv_text_low = cv_text_str.lower()
    cv_exp_low = cv_exp_str.lower()
    cv_skills_low = [s.lower().strip() for s in cv_skills]

    matched_evidence = []
    missing_evidence = []
    proven_in_projects = []

    for kw in job_keywords:
        syns = SKILL_SYNONYMS.get(kw.lower(), [kw.lower()])
        if use_longest_match:
            has_skill = any(_contains_tech_term(cv_skills_joined, s) or _contains_tech_term(cv_text_str, s) for s in syns)
            has_exp = any(_contains_tech_term(cv_exp_str, s) for s in syns)
        else:
            has_skill = any(s in cv_skills_low or any(s in sk for sk in cv_skills_low) or s in cv_text_low for s in syns)
            has_exp = any(s in cv_exp_low for s in syns)

        if has_skill:
            matched_evidence.append(kw)
            if has_exp or not use_project_evidence:
                proven_in_projects.append(kw)
        else:
            missing_evidence.append(kw)

    total_req_count = len(job_keywords)
    evidence_score = (len(matched_evidence) / total_req_count) if total_req_count > 0 else 0.0

    role_mismatch = False
    if use_role_alignment:
        if use_longest_match:
            is_cv_fe = any(_contains_tech_term(cv_title, x) or _contains_tech_term(cv_skills_joined, x) for x in ["frontend", "front-end", "vue", "vue.js", "react", "angular"])
            is_cv_be = any(_contains_tech_term(cv_title, x) or _contains_tech_term(cv_skills_joined, x) for x in ["backend", "back-end", ".net", "asp.net", "c#", "java", "golang", "spring", "spring boot", "python"])
            is_job_be = any(_contains_tech_term(jd["title"], x) for x in ["backend", "back-end", ".net", "asp.net", "c#", "java", "golang", "spring"])
            is_job_fe = any(_contains_tech_term(jd["title"], x) for x in ["frontend", "front-end", "vue", "vue.js", "react", "angular", "ui", "ui/ux"])
        else:
            jt_low = jd["title"].lower()
            ct_low = cv_title.lower()
            is_cv_fe = any(x in ct_low or x in cv_skills_low for x in ["frontend", "vue", "react", "angular"])
            is_cv_be = any(x in ct_low or x in cv_skills_low for x in ["backend", ".net", "c#", "java", "golang", "spring", "python"])
            is_job_be = any(x in jt_low for x in ["backend", ".net", "c#", "java", "golang"])
            is_job_fe = any(x in jt_low for x in ["frontend", "vue", "react", "ui"])
        if (is_job_be and is_cv_fe and not is_cv_be) or (is_job_fe and is_cv_be and not is_cv_fe):
            role_mismatch = True

    if total_req_count == 0:
        return float(min(35, int(round(semantic_sim * 45)))) if use_knockout_rules else float(round(semantic_sim * 45, 4))

    role_factor = 0.5 if role_mismatch else 1.0
    base_score = int(round(semantic_sim * 45 + evidence_score * 45 + role_factor * 10))

    if not use_knockout_rules:
        return float(base_score)

    all_aux = len(matched_evidence) > 0 and all(m.lower() in AUXILIARY_GENERIC_SKILLS for m in matched_evidence)

    if total_req_count >= 2 and len(matched_evidence) == 0:
        final_score = min(base_score, 25)
    elif use_auxiliary_cross_role_cap and role_mismatch and all_aux:
        final_score = min(base_score, 32)
    elif total_req_count >= 3 and len(matched_evidence) <= 1:
        final_score = min(base_score, 38)
    elif use_project_evidence and len(matched_evidence) >= 2 and len(proven_in_projects) == 0:
        final_score = min(base_score, 40)
    elif (
        semantic_sim >= 0.45
        and (evidence_score >= 0.50 or len(matched_evidence) >= 3)
        and (len(proven_in_projects) >= 1 or not use_project_evidence)
        and not role_mismatch
    ):
        final_score = min(100, max(base_score, int(round(semantic_sim * 100))))
        if len(missing_evidence) >= 2 and final_score > 85:
            final_score = 85
    elif semantic_sim >= 0.28 or len(matched_evidence) >= 2:
        final_score = min(62, max(38, base_score))
    else:
        final_score = min(base_score, 35)

    return float(final_score)


# ==============================================================================
# CHỈ SỐ INFORMATION RETRIEVAL & KIỂM ĐỊNH THỐNG KÊ
# ==============================================================================

def dcg_at_k(relevances: List[int], k: int) -> float:
    total = 0.0
    for i, rel in enumerate(relevances[:k], start=1):
        total += ((2 ** rel) - 1.0) / math.log2(i + 1.0)
    return total


def ndcg_at_k(ranked_labels: List[int], k: int) -> float:
    ideal = sorted(ranked_labels, reverse=True)
    idcg = dcg_at_k(ideal, k)
    if idcg == 0.0:
        return 0.0
    return dcg_at_k(ranked_labels, k) / idcg


def mrr_score(ranked_labels: List[int], min_rel: int = 1) -> float:
    for i, rel in enumerate(ranked_labels, start=1):
        if rel >= min_rel:
            return 1.0 / i
    return 0.0


def average_precision(ranked_labels: List[int], min_rel: int = 1) -> float:
    hits = 0
    prec_sum = 0.0
    total_rel = sum(1 for r in ranked_labels if r >= min_rel)
    if total_rel == 0:
        return 0.0
    for i, rel in enumerate(ranked_labels, start=1):
        if rel >= min_rel:
            hits += 1
            prec_sum += hits / i
    return prec_sum / total_rel


def precision_at_k(ranked_labels: List[int], k: int, min_rel: int = 1) -> float:
    top = ranked_labels[:k]
    if not top:
        return 0.0
    return sum(1 for r in top if r >= min_rel) / len(top)


def recall_at_k(ranked_labels: List[int], k: int, min_rel: int = 1) -> float:
    total_rel = sum(1 for r in ranked_labels if r >= min_rel)
    if total_rel == 0:
        return 0.0
    return sum(1 for r in ranked_labels[:k] if r >= min_rel) / total_rel


def compute_query_metrics(scored_candidates: List[Tuple[str, float, int]]) -> dict:
    """Sắp xếp giảm dần theo điểm (phá hòa xác định bằng job_id tăng dần) rồi tính toàn bộ chỉ số IR."""
    ordered = sorted(scored_candidates, key=lambda x: (-x[1], x[0]))
    labels = [x[2] for x in ordered]
    return {
        "MRR": mrr_score(labels, min_rel=1),
        "MRR_strict_L2": mrr_score(labels, min_rel=2),
        "NDCG@3": ndcg_at_k(labels, 3),
        "NDCG@5": ndcg_at_k(labels, 5),
        "NDCG@10": ndcg_at_k(labels, 10),
        "MAP": average_precision(labels, min_rel=1),
        "P@3": precision_at_k(labels, 3, min_rel=1),
        "R@5": recall_at_k(labels, 5, min_rel=1),
        "top3_ranking": [{"job_id": jid, "score": round(sc, 4), "label": lbl} for jid, sc, lbl in ordered[:3]],
    }


def bootstrap_ci_95(values: List[float], n_resamples: int = 1000, seed: int = 2026) -> Tuple[float, float]:
    """Tính khoảng tin cậy Bootstrap 95% (percentile method) với seed cố định."""
    arr = np.asarray(values, dtype=np.float64)
    if len(arr) == 0:
        return 0.0, 0.0
    if len(arr) == 1:
        return round(float(arr[0]), 4), round(float(arr[0]), 4)
    rng = np.random.default_rng(seed)
    idx = rng.integers(0, len(arr), size=(n_resamples, len(arr)))
    means = arr[idx].mean(axis=1)
    lo, hi = np.percentile(means, [2.5, 97.5])
    return round(float(lo), 4), round(float(hi), 4)


def run_paired_significance(proposed_vals: List[float], baseline_vals: List[float], seed: int = 2026) -> dict:
    """Chạy Paired t-test, Wilcoxon Signed-Rank Test và Bootstrap 95% CI cho hiệu số (Proposed - Baseline)."""
    a = np.asarray(proposed_vals, dtype=np.float64)
    b = np.asarray(baseline_vals, dtype=np.float64)
    diff = a - b
    mean_delta = float(diff.mean())
    delta_ci = bootstrap_ci_95(diff.tolist(), n_resamples=1000, seed=seed)

    if np.allclose(diff, 0.0):
        return {
            "mean_delta": 0.0,
            "delta_95_ci": [0.0, 0.0],
            "paired_t_stat": 0.0,
            "paired_t_p_value": 1.0,
            "wilcoxon_stat": 0.0,
            "wilcoxon_p_value": 1.0,
            "significant_p_lt_0_05": False,
        }

    t_res = scipy_stats.ttest_rel(a, b)
    t_stat = 0.0 if math.isnan(float(t_res.statistic)) else round(float(t_res.statistic), 4)
    t_p = 1.0 if math.isnan(float(t_res.pvalue)) else round(float(t_res.pvalue), 6)

    non_zero = diff[np.abs(diff) > 1e-12]
    if len(non_zero) == 0:
        w_stat, w_p = 0.0, 1.0
    else:
        try:
            w_res = scipy_stats.wilcoxon(non_zero, zero_method="wilcox", alternative="two-sided")
            w_stat = round(float(w_res.statistic), 4)
            w_p = round(float(w_res.pvalue), 6)
        except ValueError:
            w_stat, w_p = 0.0, 1.0

    return {
        "mean_delta": round(mean_delta, 4),
        "delta_95_ci": list(delta_ci),
        "paired_t_stat": t_stat,
        "paired_t_p_value": t_p,
        "wilcoxon_stat": w_stat,
        "wilcoxon_p_value": w_p,
        "significant_p_lt_0_05": bool(t_p < 0.05 or w_p < 0.05),
    }


def aggregate_method_metrics(per_query_metrics: List[dict], seed: int = 2026) -> dict:
    metric_keys = ["MRR", "MRR_strict_L2", "NDCG@3", "NDCG@5", "NDCG@10", "MAP", "P@3", "R@5"]
    summary = {}
    for mk in metric_keys:
        vals = [m[mk] for m in per_query_metrics]
        ci_lo, ci_hi = bootstrap_ci_95(vals, n_resamples=1000, seed=seed)
        summary[mk] = {
            "mean": round(float(np.mean(vals)), 4),
            "std": round(float(np.std(vals, ddof=1)) if len(vals) > 1 else 0.0, 4),
            "ci_95": [ci_lo, ci_hi],
        }
    return summary


def evaluate_dataset(
    dataset_path: Path,
    second_dense_name: str,
    seed: int = 2026,
) -> Tuple[dict, dict]:
    """Chạy đầy đủ 8 phương pháp + 5 cấu hình Ablation + kiểm định thống kê trên tập dữ liệu chỉ định."""
    meta, queries = load_ranking_dataset(dataset_path)
    total_pairs = sum(len(q["candidates"]) for q in queries)
    print(f"[1/4] Nạp {len(queries)} queries ({total_pairs} cặp) từ {dataset_path.name}")

    # Nạp model MiniLM-L12-v2 chính của SmartCV
    print(f"[2/4] Nạp Dense Model 1: {PRIMARY_DENSE_MODEL}...")
    minilm = SentenceTransformer(PRIMARY_DENSE_MODEL)

    # Nạp model Dense thứ 2 (E5 / BGE-M3) hoặc fallback TF-IDF Bigram
    second_model = None
    bl5_label = "BL5_TFIDF_Bigram_Fallback"
    if second_dense_name and second_dense_name.lower() != "none":
        print(f"[2.5/4] Nạp Dense Model 2: {second_dense_name}...")
        second_model = SentenceTransformer(second_dense_name)
        short_tag = second_dense_name.split("/")[-1].replace("-", "_")
        bl5_label = f"BL5_Dense_{short_tag}"

    # Tiền tính BM25 IDF & TF-IDF Bigram IDF
    bm25_idf, bm25_avgdl = build_bm25_corpus_idf(queries)
    bigram_idf: Dict[str, float] = {}
    if second_model is None:
        all_docs = [q["cv_text"] for q in queries] + [c["full_text"] for q in queries for c in q["candidates"]]
        df_bi = Counter()
        for doc in all_docs:
            toks = tokenize_text(doc)
            terms = set(toks) | {f"{toks[i]}_{toks[i+1]}" for i in range(len(toks) - 1)}
            for t in terms:
                df_bi[t] += 1
        n_all = max(len(all_docs), 1)
        bigram_idf = {t: math.log((n_all + 1.0) / (freq + 1.0)) + 1.0 for t, freq in df_bi.items()}

    # Mã hóa vector 1 lần cho mọi CV và mọi JD duy nhất (công bằng tuyệt đối về embedding)
    unique_jd_texts: Dict[str, str] = {}
    for q in queries:
        for c in q["candidates"]:
            unique_jd_texts[c["job_id"]] = c["full_text"][:2000]
    jd_ids_ordered = list(unique_jd_texts.keys())

    cv_texts_list = [q["cv_text"][:3000] for q in queries]
    jd_texts_list = [unique_jd_texts[jid] for jid in jd_ids_ordered]

    t_enc1 = time.perf_counter()
    cv_vecs_1 = np.asarray(minilm.encode(cv_texts_list, normalize_embeddings=True, batch_size=32, show_progress_bar=False), dtype=np.float32)
    jd_vecs_1 = np.asarray(minilm.encode(jd_texts_list, normalize_embeddings=True, batch_size=32, show_progress_bar=False), dtype=np.float32)
    minilm_enc_ms = round((time.perf_counter() - t_enc1) * 1000.0, 2)
    jd_vec1_map = {jid: jd_vecs_1[i] for i, jid in enumerate(jd_ids_ordered)}

    cv_vecs_2 = None
    jd_vec2_map: Dict[str, np.ndarray] = {}
    second_enc_ms = 0.0
    if second_model is not None:
        is_e5 = "e5" in second_dense_name.lower()
        cv_in_2 = [f"query: {t}" for t in cv_texts_list] if is_e5 else cv_texts_list
        jd_in_2 = [f"passage: {t}" for t in jd_texts_list] if is_e5 else jd_texts_list
        t_enc2 = time.perf_counter()
        cv_vecs_2 = np.asarray(second_model.encode(cv_in_2, normalize_embeddings=True, batch_size=16, show_progress_bar=False), dtype=np.float32)
        jd_vecs_2 = np.asarray(second_model.encode(jd_in_2, normalize_embeddings=True, batch_size=16, show_progress_bar=False), dtype=np.float32)
        second_enc_ms = round((time.perf_counter() - t_enc2) * 1000.0, 2)
        jd_vec2_map = {jid: jd_vecs_2[i] for i, jid in enumerate(jd_ids_ordered)}

    print(f"[3/4] Chạy đối chứng 8 phương pháp & 5 cấu hình Ablation trên {len(queries)} queries...")
    method_names = [
        "BL1_Exact_Keyword",
        "BL2_Synonym_Keyword",
        "BL3_Okapi_BM25",
        "BL4_Dense_MiniLM",
        bl5_label,
        "BL6_RRF_BM25_MiniLM",
        "BL7_Hybrid_v2_0",
        "Proposed_Hybrid_v2_1",
    ]
    ablation_names = [
        "Full_v2_1",
        "wo_Knockout_Rules",
        "wo_Project_Evidence",
        "wo_Role_Alignment",
        "wo_Longest_Match_Tokenizer",
    ]

    method_per_query: Dict[str, List[dict]] = {m: [] for m in method_names}
    ablation_per_query: Dict[str, List[dict]] = {a: [] for a in ablation_names}

    for qi, q in enumerate(queries):
        cv_toks = tokenize_text(q["cv_text"][:3000])
        cv_vec1 = cv_vecs_1[qi]
        cv_vec2 = cv_vecs_2[qi] if cv_vecs_2 is not None else None

        scores_by_method: Dict[str, List[Tuple[str, float, int]]] = {m: [] for m in method_names}
        scores_by_ablation: Dict[str, List[Tuple[str, float, int]]] = {a: [] for a in ablation_names}

        bm25_raw = []
        minilm_raw = []

        for cand in q["candidates"]:
            jid = cand["job_id"]
            lbl = cand["label"]
            jd_vec1 = jd_vec1_map[jid]

            s1 = score_bl1_exact_keyword(q["cv_text"], cand)
            s2 = score_bl2_synonym_keyword(q["cv_text"], q["cv_skills"], cand)
            s3 = score_bm25_pair(cv_toks, tokenize_text(cand["full_text"][:2000]), bm25_idf, bm25_avgdl)
            s4 = float(np.dot(cv_vec1, jd_vec1))
            if second_model is not None and cv_vec2 is not None:
                s5 = float(np.dot(cv_vec2, jd_vec2_map[jid]))
            else:
                s5 = score_tfidf_bigram_cosine(q["cv_text"], cand["full_text"], bigram_idf)

            bm25_raw.append((jid, s3, lbl))
            minilm_raw.append((jid, s4, lbl))

            s7 = score_hybrid_configurable(
                cv_vec1, jd_vec1, q["cv_title"], q["cv_skills"], q["cv_text"], q["cv_exp"], cand,
                use_longest_match=False, use_project_evidence=True, use_role_alignment=True,
                use_knockout_rules=True, use_auxiliary_cross_role_cap=False,
            )
            dto_res = match_single_job(
                cv_vector=cv_vec1, jd_vector=jd_vec1,
                cv_title=q["cv_title"], cv_skills=q["cv_skills"],
                cv_text=q["cv_text"], cv_exp=q["cv_exp"],
                job=JobInputDto(job_id=jid, title=cand["title"], requirements=cand["requirements"], description=cand["description"]),
            )
            s8 = float(dto_res.match_score)

            scores_by_method["BL1_Exact_Keyword"].append((jid, s1, lbl))
            scores_by_method["BL2_Synonym_Keyword"].append((jid, s2, lbl))
            scores_by_method["BL3_Okapi_BM25"].append((jid, s3, lbl))
            scores_by_method["BL4_Dense_MiniLM"].append((jid, s4, lbl))
            scores_by_method[bl5_label].append((jid, s5, lbl))
            scores_by_method["BL7_Hybrid_v2_0"].append((jid, s7, lbl))
            scores_by_method["Proposed_Hybrid_v2_1"].append((jid, s8, lbl))

            # 5 cấu hình Ablation Study
            scores_by_ablation["Full_v2_1"].append((jid, s8, lbl))
            scores_by_ablation["wo_Knockout_Rules"].append((
                jid,
                score_hybrid_configurable(
                    cv_vec1, jd_vec1, q["cv_title"], q["cv_skills"], q["cv_text"], q["cv_exp"], cand,
                    use_longest_match=True, use_project_evidence=True, use_role_alignment=True,
                    use_knockout_rules=False, use_auxiliary_cross_role_cap=False,
                ),
                lbl,
            ))
            scores_by_ablation["wo_Project_Evidence"].append((
                jid,
                score_hybrid_configurable(
                    cv_vec1, jd_vec1, q["cv_title"], q["cv_skills"], q["cv_text"], q["cv_exp"], cand,
                    use_longest_match=True, use_project_evidence=False, use_role_alignment=True,
                    use_knockout_rules=True, use_auxiliary_cross_role_cap=True,
                ),
                lbl,
            ))
            scores_by_ablation["wo_Role_Alignment"].append((
                jid,
                score_hybrid_configurable(
                    cv_vec1, jd_vec1, q["cv_title"], q["cv_skills"], q["cv_text"], q["cv_exp"], cand,
                    use_longest_match=True, use_project_evidence=True, use_role_alignment=False,
                    use_knockout_rules=True, use_auxiliary_cross_role_cap=False,
                ),
                lbl,
            ))
            scores_by_ablation["wo_Longest_Match_Tokenizer"].append((
                jid,
                score_hybrid_configurable(
                    cv_vec1, jd_vec1, q["cv_title"], q["cv_skills"], q["cv_text"], q["cv_exp"], cand,
                    use_longest_match=False, use_project_evidence=True, use_role_alignment=True,
                    use_knockout_rules=True, use_auxiliary_cross_role_cap=True,
                ),
                lbl,
            ))

        # BL6: Reciprocal Rank Fusion (BM25 + MiniLM, k=60)
        bm25_ranks = {jid: r for r, (jid, _, _) in enumerate(sorted(bm25_raw, key=lambda x: (-x[1], x[0])), start=1)}
        minilm_ranks = {jid: r for r, (jid, _, _) in enumerate(sorted(minilm_raw, key=lambda x: (-x[1], x[0])), start=1)}
        for cand in q["candidates"]:
            jid = cand["job_id"]
            rrf_s = (1.0 / (60.0 + bm25_ranks[jid])) + (1.0 / (60.0 + minilm_ranks[jid]))
            scores_by_method["BL6_RRF_BM25_MiniLM"].append((jid, rrf_s, cand["label"]))

        for m in method_names:
            qm = compute_query_metrics(scores_by_method[m])
            qm["query_id"] = q["query_id"]
            method_per_query[m].append(qm)
        for a in ablation_names:
            qa = compute_query_metrics(scores_by_ablation[a])
            qa["query_id"] = q["query_id"]
            ablation_per_query[a].append(qa)

    # Tổng hợp chỉ số & Kiểm định thống kê (Proposed v2.1 vs 7 Baselines)
    methods_summary = {m: aggregate_method_metrics(method_per_query[m], seed=seed) for m in method_names}
    ablation_summary = {a: aggregate_method_metrics(ablation_per_query[a], seed=seed) for a in ablation_names}

    sig_metrics = ["NDCG@3", "NDCG@5", "MRR", "MAP"]
    significance_vs_proposed = {}
    for m in method_names:
        if m == "Proposed_Hybrid_v2_1":
            continue
        significance_vs_proposed[m] = {
            mk: run_paired_significance(
                [q[mk] for q in method_per_query["Proposed_Hybrid_v2_1"]],
                [q[mk] for q in method_per_query[m]],
                seed=seed,
            )
            for mk in sig_metrics
        }

    ablation_significance = {}
    for a in ablation_names:
        if a == "Full_v2_1":
            continue
        ablation_significance[a] = {
            mk: run_paired_significance(
                [q[mk] for q in ablation_per_query["Full_v2_1"]],
                [q[mk] for q in ablation_per_query[a]],
                seed=seed,
            )
            for mk in sig_metrics
        }

    ranking_report = {
        "metadata": {
            "title": "SmartCV NCKH RQ1 — 8-Method Ranking Evaluation & Statistical Significance Report",
            "timestamp": datetime.now(timezone.utc).isoformat(),
            "dataset_file": str(dataset_path.relative_to(REPO_ROOT)).replace("\\", "/"),
            "dataset_sha256": sha256_file(dataset_path),
            "dataset_name": meta.get("dataset_name", dataset_path.name),
            "num_queries": len(queries),
            "total_pairs": total_pairs,
            "primary_dense_model": PRIMARY_DENSE_MODEL,
            "second_dense_model": second_dense_name if second_model is not None else "NONE (TF-IDF Bigram Fallback)",
            "minilm_encode_total_ms": minilm_enc_ms,
            "second_dense_encode_total_ms": second_enc_ms,
            "bootstrap_resamples": 1000,
            "seed": seed,
        },
        "methods_summary": methods_summary,
        "significance_proposed_v2_1_vs_baselines": significance_vs_proposed,
        "per_query_details": method_per_query,
    }

    ablation_report = {
        "metadata": {
            "title": "SmartCV NCKH RQ1 — Ablation Study (5 Configurations of Hybrid Matcher v2.1)",
            "timestamp": datetime.now(timezone.utc).isoformat(),
            "dataset_file": str(dataset_path.relative_to(REPO_ROOT)).replace("\\", "/"),
            "dataset_sha256": sha256_file(dataset_path),
            "num_queries": len(queries),
            "total_pairs": total_pairs,
            "seed": seed,
        },
        "ablation_summary": ablation_summary,
        "significance_full_v2_1_vs_ablated": ablation_significance,
    }
    return ranking_report, ablation_report


def print_summary_table(title: str, summary: dict) -> None:
    print(f"\n=== {title} ===")
    print(f"{'Phương pháp':<34} | {'NDCG@3':>8} | {'NDCG@5':>8} | {'MRR':>8} | {'MAP':>8} | {'P@3':>8} | {'R@5':>8}")
    print("-" * 96)
    for name, m in summary.items():
        print(
            f"{name:<34} | {m['NDCG@3']['mean']:>8.4f} | {m['NDCG@5']['mean']:>8.4f} | "
            f"{m['MRR']['mean']:>8.4f} | {m['MAP']['mean']:>8.4f} | {m['P@3']['mean']:>8.4f} | {m['R@5']['mean']:>8.4f}"
        )


def main():
    parser = argparse.ArgumentParser(description="Benchmark 8 phương pháp xếp hạng & Ablation Study (NCKH Tuần 3)")
    parser.add_argument("--dataset", type=Path, default=None, help="Đường dẫn tập dataset JSON (mặc định tự chọn v2 600 nếu đã có, không thì pilot 36)")
    parser.add_argument("--second-dense", type=str, default=DEFAULT_SECOND_DENSE, help="Model Dense thứ 2 (vd: intfloat/multilingual-e5-small, BAAI/bge-m3, hoặc 'none')")
    parser.add_argument("--out-ranking", type=Path, default=None, help="File JSON đầu ra kết quả 8 phương pháp")
    parser.add_argument("--out-ablation", type=Path, default=None, help="File JSON đầu ra Ablation Study")
    parser.add_argument("--seed", type=int, default=2026, help="Seed cố định cho Bootstrap 95% CI")
    args = parser.parse_args()

    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")

    if args.dataset is None:
        if DEFAULT_V2_DATASET.exists():
            dataset_path = DEFAULT_V2_DATASET
            out_ranking = args.out_ranking or (REPO_ROOT / "tests" / "results_rq1_ranking_v2.json")
            out_ablation = args.out_ablation or (REPO_ROOT / "tests" / "results_rq1_ablation.json")
        else:
            dataset_path = DEFAULT_PILOT_DATASET
            out_ranking = args.out_ranking or (REPO_ROOT / "tests" / "results_rq1_pilot_dryrun.json")
            out_ablation = args.out_ablation or (REPO_ROOT / "tests" / "results_rq1_pilot_ablation_dryrun.json")
    else:
        dataset_path = args.dataset if args.dataset.is_absolute() else (REPO_ROOT / args.dataset)
        is_pilot = "ranking_evaluation_dataset" in dataset_path.name
        out_ranking = args.out_ranking or (REPO_ROOT / "tests" / ("results_rq1_pilot_dryrun.json" if is_pilot else "results_rq1_ranking_v2.json"))
        out_ablation = args.out_ablation or (REPO_ROOT / "tests" / ("results_rq1_pilot_ablation_dryrun.json" if is_pilot else "results_rq1_ablation.json"))

    ranking_report, ablation_report = evaluate_dataset(dataset_path, second_dense_name=args.second_dense, seed=args.seed)

    out_ranking.write_text(json.dumps(ranking_report, indent=2, ensure_ascii=False), encoding="utf-8", newline="\n")
    out_ablation.write_text(json.dumps(ablation_report, indent=2, ensure_ascii=False), encoding="utf-8", newline="\n")

    print_summary_table("KẾT QUẢ 8 PHƯƠNG PHÁP", ranking_report["methods_summary"])
    print_summary_table("KẾT QUẢ ABLATION STUDY (5 CẤU HÌNH)", ablation_report["ablation_summary"])
    print(f"\n[4/4] Đã lưu kết quả tại:\n  - {out_ranking}\n  - {out_ablation}")


if __name__ == "__main__":
    main()
