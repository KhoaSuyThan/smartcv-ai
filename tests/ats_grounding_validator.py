"""
SMARTCV NCKH TUẦN 4 (RQ2) — Bộ Kiểm Định Chuẩn JSON Schema (JSONSchemaBench) & Chống Bịa Bằng Chứng
(`ATS Grounding Validator`) + Tính Đồng Thuận Chuyên Gia ATS (Pearson r, Spearman ρ, ICC, MAE).

Chạy 100% cục bộ, không phụ thuộc thư viện bên thứ 3 (tương thích cả môi trường stdlib & AiMatchService/venv).
"""

import json
import math
import re
import sys
import unicodedata
from pathlib import Path
from typing import Any, Dict, List, Optional, Tuple

REPO_ROOT = Path(__file__).resolve().parent.parent
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))

from AiMatchService.candidate_job_matcher import SKILL_SYNONYMS, _contains_tech_term

VALID_RECOMMENDATIONS = ("Strong Fit", "Potential Fit", "Weak Fit")

SUB_SCORE_BOUNDS: Dict[str, Tuple[int, int]] = {
    "hard_skills_40": (0, 40),
    "experience_projects_30": (0, 30),
    "role_seniority_fit_20": (0, 20),
    "presentation_evidence_10": (0, 10),
}

REQUIRED_TOP_KEYS = (
    "match_score",
    "sub_scores",
    "matched_skills",
    "missing_skills",
    "strengths",
    "gaps_and_suggestions",
    "recommendation",
)


def _normalize_text_for_grounding(text: str) -> str:
    """Chuẩn hóa khoảng trắng, dấu ngoặc và ký tự Unicode để đối chiếu trích dẫn chính xác kể cả khi PDF ngắt dòng."""
    if not text:
        return ""
    s = unicodedata.normalize("NFKC", text).lower()
    s = s.replace("\u00a0", " ").replace("–", "-").replace("—", "-").replace("’", "'").replace("“", '"').replace("”", '"')
    # Loại bỏ ký tự đầu dòng bullet phổ biến khỏi cả văn bản và trích dẫn
    s = re.sub(r"[•●▪■►◆◦]", " ", s)
    s = re.sub(r"\s+", " ", s).strip()
    return s


def _tokenize_grounding(text: str) -> List[str]:
    norm = _normalize_text_for_grounding(text)
    return re.findall(r"[a-z0-9àáảãạăằắẳẵặâầấẩẫậèéẻẽẹêềếểễệìíỉĩịòóỏõọôồốổỗộơờớởỡợùúủũụưừứửữựỳýỷỹỵđ#+./-]+", norm)


def _quote_exists_in_cv(quote: str, cv_text: str) -> bool:
    """
    Kiểm tra trích dẫn `evidence_quote` có xuất hiện thực sự trong CV không:
      1. Khớp chính xác chuỗi con sau khi chuẩn hóa khoảng trắng/bullet.
      2. Hoặc khớp trượt cửa sổ (contiguous window token overlap >= 0.85) cho câu trích dài >= 4 từ
         bị sai khác dấu chấm/phẩy nhỏ.
    """
    norm_q = _normalize_text_for_grounding(quote)
    norm_cv = _normalize_text_for_grounding(cv_text)
    if not norm_q or len(norm_q) < 2 or not norm_cv:
        return False

    if norm_q in norm_cv:
        return True

    q_toks = _tokenize_grounding(norm_q)
    cv_toks = _tokenize_grounding(norm_cv)
    if len(q_toks) < 4 or len(cv_toks) < len(q_toks):
        return False

    # Quét cửa sổ trượt tìm độ phủ token liên tiếp cao nhất
    win_len = len(q_toks)
    q_set = set(q_toks)
    best_overlap = 0.0
    for i in range(0, len(cv_toks) - win_len + 1):
        window_set = set(cv_toks[i : i + win_len])
        overlap = len(q_set & window_set) / len(q_set)
        if overlap > best_overlap:
            best_overlap = overlap
            if best_overlap >= 0.85:
                return True
    return False


def _skill_exists_in_cv(skill: str, cv_text: str) -> bool:
    """Kiểm tra tên kỹ năng (hoặc đồng nghĩa chuẩn) có thực sự hiện diện trong CV hay không."""
    if not skill or not cv_text:
        return False
    sk_clean = skill.strip()
    if _contains_tech_term(cv_text, sk_clean):
        return True
    syns = SKILL_SYNONYMS.get(sk_clean.lower(), [])
    if any(_contains_tech_term(cv_text, s) for s in syns):
        return True
    # Trường hợp kỹ năng đa từ ngoài từ điển chuẩn (vd: 'ASP.NET Identity', 'JWT Authentication')
    norm_sk = _normalize_text_for_grounding(sk_clean)
    norm_cv = _normalize_text_for_grounding(cv_text)
    if len(norm_sk) >= 3 and norm_sk in norm_cv:
        return True
    return False


def parse_json_payload(raw_output: Any, allow_fence_strip: bool = True) -> Tuple[Optional[dict], bool, bool, List[str]]:
    """
    Phân tích chuỗi/dict JSON đầu ra từ LLM.
    Trả về: (parsed_dict, strict_raw_json_valid, parsed_valid, errors).
    """
    if isinstance(raw_output, dict):
        return raw_output, True, True, []
    if not isinstance(raw_output, str) or not raw_output.strip():
        return None, False, False, ["Đầu ra rỗng hoặc không phải chuỗi/JSON."]

    raw_str = raw_output.strip()
    try:
        obj = json.loads(raw_str)
        if isinstance(obj, dict):
            return obj, True, True, []
        return None, False, False, ["JSON gốc phải là object {...}, không phải mảng/giá trị đơn."]
    except json.JSONDecodeError as e:
        if not allow_fence_strip:
            return None, False, False, [f"Lỗi cú pháp JSON nghiêm ngặt: {e}"]

    # Thử gỡ khối ```json ... ``` nếu mô hình bọc Markdown fence
    stripped = re.sub(r"^```(?:json)?\s*|\s*```$", "", raw_str, flags=re.IGNORECASE | re.DOTALL).strip()
    try:
        obj = json.loads(stripped)
        if isinstance(obj, dict):
            return obj, False, True, []
        return None, False, False, ["JSON sau khi gỡ fence không phải object {...}."]
    except json.JSONDecodeError as e:
        return None, False, False, [f"Không phân tích được JSON: {e}"]


def validate_ats_json_schema(payload: Any, allow_fence_strip: bool = True) -> dict:
    """Kiểm định chặt chẽ ATS JSON Output theo chuẩn JSONSchemaBench + kiểm tra tổng 4 tiêu chí Rubric."""
    obj, strict_raw_valid, parsed_valid, errors = parse_json_payload(payload, allow_fence_strip=allow_fence_strip)
    if not parsed_valid or obj is None:
        return {
            "strict_raw_json_valid": False,
            "schema_valid": False,
            "errors": errors,
            "parsed_payload": None,
        }

    schema_errors: List[str] = []
    for key in REQUIRED_TOP_KEYS:
        if key not in obj:
            schema_errors.append(f"Thiếu khóa bắt buộc: '{key}'")

    # Kiểm tra match_score (0..100)
    ms = obj.get("match_score")
    if isinstance(ms, bool) or not isinstance(ms, (int, float)) or not (0 <= ms <= 100):
        schema_errors.append(f"match_score không hợp lệ ({ms}); phải nằm trong [0, 100].")

    # Kiểm tra sub_scores & tổng khớp match_score
    sub = obj.get("sub_scores")
    sub_sum = 0.0
    sub_ok = True
    if not isinstance(sub, dict):
        schema_errors.append("sub_scores phải là object gồm 4 tiêu chí Rubric.")
        sub_ok = False
    else:
        for sk, (lo, hi) in SUB_SCORE_BOUNDS.items():
            val = sub.get(sk)
            if isinstance(val, bool) or not isinstance(val, (int, float)) or not (lo <= val <= hi):
                schema_errors.append(f"sub_scores.{sk} không hợp lệ ({val}); miền cho phép [{lo}, {hi}].")
                sub_ok = False
            else:
                sub_sum += float(val)

    if sub_ok and isinstance(ms, (int, float)) and not isinstance(ms, bool):
        if abs(sub_sum - float(ms)) > 2.0:
            schema_errors.append(f"Tổng 4 sub_scores ({sub_sum}) lệch quá 2 điểm so với match_score ({ms}).")

    # Kiểm tra matched_skills (list of {skill, evidence_quote})
    matched = obj.get("matched_skills")
    if not isinstance(matched, list):
        schema_errors.append("matched_skills phải là danh sách (list).")
    else:
        for idx, item in enumerate(matched):
            if not isinstance(item, dict):
                schema_errors.append(f"matched_skills[{idx}] phải là object {{skill, evidence_quote}}.")
                continue
            sk_name = item.get("skill")
            ev_quote = item.get("evidence_quote")
            if not isinstance(sk_name, str) or not sk_name.strip():
                schema_errors.append(f"matched_skills[{idx}].skill rỗng hoặc sai kiểu.")
            if not isinstance(ev_quote, str) or len(ev_quote.strip()) < 3:
                schema_errors.append(f"matched_skills[{idx}].evidence_quote quá ngắn hoặc thiếu.")

    # Kiểm tra các danh sách chuỗi
    for list_key in ("missing_skills", "strengths", "gaps_and_suggestions"):
        val = obj.get(list_key)
        if not isinstance(val, list) or not all(isinstance(x, str) and x.strip() for x in val):
            schema_errors.append(f"{list_key} phải là danh sách chuỗi khác rỗng.")

    # Kiểm tra recommendation
    rec = obj.get("recommendation")
    if rec not in VALID_RECOMMENDATIONS:
        schema_errors.append(f"recommendation '{rec}' không thuộc {VALID_RECOMMENDATIONS}.")

    return {
        "strict_raw_json_valid": strict_raw_valid,
        "schema_valid": len(schema_errors) == 0,
        "errors": schema_errors,
        "parsed_payload": obj,
    }


def validate_ats_grounding(payload: dict, cv_text: str) -> dict:
    """
    Kiểm định Grounding (chống bịa đặt kỹ năng & trích dẫn giả) trên `matched_skills`.
    Mỗi kỹ năng khớp phải chứng minh được cả `skill` lẫn `evidence_quote` đều tồn tại trong CV gốc.
    """
    matched = payload.get("matched_skills") if isinstance(payload, dict) else None
    if not isinstance(matched, list):
        return {
            "total_claims": 0,
            "grounded_claims": 0,
            "hallucinated_claims": 0,
            "hallucination_rate_pct": 0.0,
            "grounding_passed": False,
            "ungrounded_details": [{"reason": "matched_skills không hợp lệ"}],
        }

    total_claims = len(matched)
    grounded = 0
    ungrounded_details: List[dict] = []

    for idx, item in enumerate(matched):
        if not isinstance(item, dict):
            ungrounded_details.append({"index": idx, "reason": "Phần tử không phải dict"})
            continue
        skill = str(item.get("skill") or "").strip()
        quote = str(item.get("evidence_quote") or "").strip()

        q_ok = _quote_exists_in_cv(quote, cv_text)
        s_ok = _skill_exists_in_cv(skill, cv_text) or _skill_exists_in_cv(skill, quote)

        if q_ok and s_ok:
            grounded += 1
        else:
            ungrounded_details.append({
                "index": idx,
                "skill": skill,
                "evidence_quote": quote[:160],
                "quote_found_in_cv": q_ok,
                "skill_found_in_cv": s_ok,
            })

    hallucinated = total_claims - grounded
    hall_rate = round((hallucinated / total_claims) * 100.0, 2) if total_claims > 0 else 0.0
    return {
        "total_claims": total_claims,
        "grounded_claims": grounded,
        "hallucinated_claims": hallucinated,
        "hallucination_rate_pct": hall_rate,
        "grounding_passed": hallucinated == 0,
        "ungrounded_details": ungrounded_details,
    }


def validate_ats_sample(raw_output: Any, cv_text: str, allow_fence_strip: bool = True) -> dict:
    """Kiểm định tổng hợp 1 mẫu ATS: JSON Schema + Evidence Grounding (luôn đo Grounding nếu parse được dict)."""
    schema_res = validate_ats_json_schema(raw_output, allow_fence_strip=allow_fence_strip)
    parsed = schema_res["parsed_payload"]
    if parsed is None:
        return {
            "overall_passed": False,
            "strict_raw_json_valid": schema_res["strict_raw_json_valid"],
            "schema_valid": False,
            "grounding_passed": False,
            "total_claims": 0,
            "grounded_claims": 0,
            "hallucinated_claims": 0,
            "hallucination_rate_pct": 100.0,
            "schema_errors": schema_res["errors"],
            "ungrounded_details": [],
            "parsed_payload": None,
        }

    ground_res = validate_ats_grounding(parsed, cv_text)
    schema_ok = bool(schema_res["schema_valid"])
    return {
        "overall_passed": bool(schema_ok and ground_res["grounding_passed"]),
        "strict_raw_json_valid": schema_res["strict_raw_json_valid"],
        "schema_valid": schema_ok,
        "grounding_passed": ground_res["grounding_passed"],
        "total_claims": ground_res["total_claims"],
        "grounded_claims": ground_res["grounded_claims"],
        "hallucinated_claims": ground_res["hallucinated_claims"],
        "hallucination_rate_pct": ground_res["hallucination_rate_pct"],
        "schema_errors": schema_res["errors"],
        "ungrounded_details": ground_res["ungrounded_details"],
        "parsed_payload": parsed,
    }


def _average_ranks(values: List[float]) -> List[float]:
    indexed = sorted(enumerate(values), key=lambda x: x[1])
    ranks = [0.0] * len(values)
    i = 0
    while i < len(indexed):
        j = i
        while j + 1 < len(indexed) and indexed[j + 1][1] == indexed[i][1]:
            j += 1
        avg_r = (i + j) / 2.0 + 1.0
        for k in range(i, j + 1):
            ranks[indexed[k][0]] = avg_r
        i = j + 1
    return ranks


def _pearson_r(xs: List[float], ys: List[float]) -> float:
    n = len(xs)
    mx = sum(xs) / n
    my = sum(ys) / n
    num = sum((x - mx) * (y - my) for x, y in zip(xs, ys))
    dx = math.sqrt(sum((x - mx) ** 2 for x in xs))
    dy = math.sqrt(sum((y - my) ** 2 for y in ys))
    if dx == 0.0 or dy == 0.0:
        return 0.0
    return num / (dx * dy)


def compute_human_ats_agreement(scores_a: List[float], scores_b: List[float]) -> dict:
    """
    Tính tương quan chuyên gia giữa 2 người chấm điểm ATS (0–100) trên tập `SmartCV-ATS-Test` (60 cặp):
      - Pearson r (Gate Tuần 4: r >= 0.80)
      - Spearman ρ
      - ICC(2,1) (Intraclass Correlation Coefficient - Two-way random, absolute agreement)
      - MAE (Mean Absolute Error)
    """
    if len(scores_a) != len(scores_b) or len(scores_a) < 2:
        raise ValueError("Hai danh sách điểm ATS phải có cùng độ dài >= 2.")

    n = len(scores_a)
    a = [float(x) for x in scores_a]
    b = [float(y) for y in scores_b]

    r_val = _pearson_r(a, b)
    rho_val = _pearson_r(_average_ranks(a), _average_ranks(b))
    mae_val = sum(abs(x - y) for x, y in zip(a, b)) / n

    # ICC(2,1) cho k=2 người chấm (Shrout & Fleiss, 1979)
    grand_mean = (sum(a) + sum(b)) / (2.0 * n)
    row_means = [(x + y) / 2.0 for x, y in zip(a, b)]
    col_means = [sum(a) / n, sum(b) / n]

    ssr = 2.0 * sum((rm - grand_mean) ** 2 for rm in row_means)
    ssc = n * sum((cm - grand_mean) ** 2 for cm in col_means)
    sst = sum((x - grand_mean) ** 2 for x in a) + sum((y - grand_mean) ** 2 for y in b)
    sse = max(0.0, sst - ssr - ssc)

    msr = ssr / (n - 1)
    msc = ssc / 1.0
    mse = sse / (n - 1) if n > 1 else 0.0
    denom = msr + mse + (2.0 * (msc - mse) / n)
    icc_2_1 = (msr - mse) / denom if denom != 0.0 else 1.0

    return {
        "n_pairs": n,
        "pearson_r": round(r_val, 4),
        "spearman_rho": round(rho_val, 4),
        "icc_2_1": round(icc_2_1, 4),
        "mae": round(mae_val, 2),
        "gate_passed_pearson_ge_0_80": r_val >= 0.80,
    }
