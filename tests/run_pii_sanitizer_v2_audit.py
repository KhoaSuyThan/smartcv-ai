"""
SMARTCV NCKH — TUẦN 1: Script Kiểm Toán PII Sanitizer (v1 vs v2) trên 3.320 CV & Mẫu 100 CV (seed=42)
Chạy 100% cục bộ (không gọi Cloud API).

Đầu vào:
  - Data/Clean_Anonymized_CVs.json (3.320 CV đã qua v1)
  - AiMatchService/tech_keywords.json (danh mục từ khóa kỹ thuật cần bảo toàn 100%)

Đầu ra:
  - Data/nckh/Clean_CVs_PII_v2.json (3.320 CV sạch PII v2 + SHA-256)
  - tests/pii_audit_results_v2.json (số liệu kiểm toán v1 vs v2 trên toàn bộ 3.320 CV và 100 CV mẫu phân tầng)
"""

import hashlib
import json
import random
import re
import sys
from datetime import datetime, timezone
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parent.parent
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))

# Import từ gói AiMatchService tính từ thư mục gốc để Pylance/Pyright và runtime cùng phân giải sạch
from AiMatchService.pii_extractor import (
    anonymize_text,
    _is_probable_vietnamese_name_line,
    EDUCATION_OR_AWARD_GUARD,
    TECH_LINE_GUARD,
    ADDRESS_CONTENT_PATTERN,
    ADDRESS_APARTMENT_PATTERN,
    DOB_NUMERIC_PATTERN,
    DOB_ISO_PATTERN,
    DOB_TEXT_EN_PATTERN,
    EMAIL_PATTERN,
    PHONE_PATTERN,
    BROKEN_SOCIAL_URL_PATTERN,
    TITLE_PREFIX_NAME_PATTERN,
)

INPUT_PATH = REPO_ROOT / "Data" / "Clean_Anonymized_CVs.json"
TECH_KW_PATH = REPO_ROOT / "AiMatchService" / "tech_keywords.json"
OUTPUT_DATASET_PATH = REPO_ROOT / "Data" / "nckh" / "Clean_CVs_PII_v2.json"
OUTPUT_HUMAN_SAMPLE_PATH = REPO_ROOT / "Data" / "nckh" / "pii_audit_sample_100_for_human_review.json"
OUTPUT_AUDIT_PATH = REPO_ROOT / "tests" / "pii_audit_results_v2.json"


def detect_residual_pii(text: str) -> dict:
    """Bộ kiểm tra độc lập phát hiện PII tồn dư trên văn bản CV."""
    lines = [l.strip() for l in (text or "").splitlines() if l.strip()]

    has_email = bool(EMAIL_PATTERN.search(text))
    has_phone = False
    for m in PHONE_PATTERN.finditer(text):
        val = m.group(0)
        if "/" in val:
            continue
        digits = re.sub(r"\D", "", val)
        if 9 <= len(digits) <= 11 and not re.fullmatch(r"20\d{2}\s*[-–]\s*20\d{2}", val.strip()):
            has_phone = True
            break

    has_dob = bool(
        DOB_NUMERIC_PATTERN.search(text)
        or DOB_ISO_PATTERN.search(text)
        or DOB_TEXT_EN_PATTERN.search(text)
    )

    has_social_url = False
    for m in BROKEN_SOCIAL_URL_PATTERN.finditer(text):
        v = m.group(0)
        if "/" in v or "." in v:
            has_social_url = True
            break

    has_address = False
    has_name = False
    has_ref = False
    for line in lines:
        is_edu = bool(EDUCATION_OR_AWARD_GUARD.search(line))
        is_tech = bool(TECH_LINE_GUARD.search(line))
        if not is_edu and not is_tech and len(line) <= 110 and (ADDRESS_CONTENT_PATTERN.search(line) or ADDRESS_APARTMENT_PATTERN.search(line)):
            if not re.search(r"(?i)\b(?:project|dự\s*án|website|system|api|developed|built|xây\s*dựng|phát\s*triển|thiết\s*kế|học\s*đường|bạo\s*lực)\b", line):
                has_address = True
        if not is_edu and _is_probable_vietnamese_name_line(line):
            has_name = True
        if TITLE_PREFIX_NAME_PATTERN.search(line):
            has_ref = True

    any_pii = any([has_email, has_phone, has_dob, has_social_url, has_address, has_name, has_ref])
    return {
        "email": has_email,
        "phone": has_phone,
        "dob": has_dob,
        "social_url": has_social_url,
        "address": has_address,
        "name": has_name,
        "reference": has_ref,
        "any_pii": any_pii,
    }


def extract_tech_set(text: str, tech_keywords: list) -> set:
    lower = (text or "").lower()
    found = set()
    for kw in tech_keywords:
        kl = kw.lower()
        if len(kw) <= 2:
            if re.search(rf"\b{re.escape(kl)}\b", lower):
                found.add(kw)
        elif kl in lower:
            found.add(kw)
    return found


def sanitize_sections(sections: dict) -> dict:
    out = {}
    for k, v in (sections or {}).items():
        if isinstance(v, str):
            out[k] = anonymize_text(v)["clean_text"]
        elif isinstance(v, list):
            out[k] = [anonymize_text(item)["clean_text"] if isinstance(item, str) else item for item in v]
        else:
            out[k] = v
    return out


def main():
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")

    raw_cvs = json.loads(INPUT_PATH.read_text(encoding="utf-8"))
    tech_keywords = json.loads(TECH_KW_PATH.read_text(encoding="utf-8"))
    total_cvs = len(raw_cvs)

    # Rút mẫu 100 CV phân tầng theo ngôn ngữ với seed cố định 42
    rng = random.Random(42)
    by_lang = {}
    for idx, item in enumerate(raw_cvs):
        by_lang.setdefault(item.get("language", "unknown"), []).append(idx)

    sample_indices = set()
    targets = {"en": 50, "vi": 40, "mixed": 6, "unknown": 4}
    for lang, count in targets.items():
        pool = by_lang.get(lang, [])
        picked = rng.sample(pool, min(count, len(pool)))
        sample_indices.update(picked)

    categories = ["email", "phone", "dob", "social_url", "address", "name", "reference", "any_pii"]
    full_v1 = {c: 0 for c in categories}
    full_v2 = {c: 0 for c in categories}
    sample_v1 = {c: 0 for c in categories}
    sample_v2 = {c: 0 for c in categories}
    total_masks_applied = {k: 0 for k in ["email", "phone", "id_card", "link", "dob", "address", "reference", "name"]}

    tech_lost_sample = 0
    tech_total_sample = 0
    tech_lost_full = 0
    tech_total_full = 0
    lost_kw_breakdown_full = {}
    residual_v2_cases = []
    human_review_sample = []
    cleaned_dataset = []

    for idx, cv in enumerate(raw_cvs):
        raw_text = cv.get("raw_clean_text", "") or ""
        v1_flags = detect_residual_pii(raw_text)
        res = anonymize_text(raw_text)
        v2_text = res["clean_text"]
        v2_flags = detect_residual_pii(v2_text)

        for c in categories:
            if v1_flags[c]:
                full_v1[c] += 1
            if v2_flags[c]:
                full_v2[c] += 1
            if idx in sample_indices:
                if v1_flags[c]:
                    sample_v1[c] += 1
                if v2_flags[c]:
                    sample_v2[c] += 1

        if v2_flags["any_pii"]:
            residual_v2_cases.append({
                "index": idx,
                "cv_id": cv.get("cv_id"),
                "flags": {k: v for k, v in v2_flags.items() if v and k != "any_pii"},
            })

        for k, val in res["pii_counts"].items():
            total_masks_applied[k] += val

        # Kiểm tra bảo toàn Tech Keywords trên TOÀN BỘ 3.320 CV và trên riêng mẫu 100 CV
        kw_before = extract_tech_set(raw_text, tech_keywords)
        kw_after = extract_tech_set(v2_text, tech_keywords)
        lost_set = kw_before - kw_after

        tech_total_full += len(kw_before)
        tech_lost_full += len(lost_set)
        for kw in lost_set:
            lost_kw_breakdown_full[kw] = lost_kw_breakdown_full.get(kw, 0) + 1

        if idx in sample_indices:
            tech_total_sample += len(kw_before)
            tech_lost_sample += len(lost_set)
            human_review_sample.append({
                "sample_index": idx,
                "cv_id": cv.get("cv_id"),
                "language": cv.get("language"),
                "v1_flags": v1_flags,
                "v2_flags": v2_flags,
                "pii_masks_v2": res["pii_counts"],
                "lost_tech_keywords": sorted(lost_set),
                "v2_clean_text": v2_text,
                "human_audit_status": "PENDING",
                "human_found_residual_pii": [],
                "human_notes": "",
            })

        cleaned_cv = {
            "cv_id": cv.get("cv_id"),
            "filename": cv.get("filename"),
            "language": res["language"],
            "pii_sanitizer_version": "v2.0",
            "stats": {
                **(cv.get("stats") or {}),
                "word_count_v2": res["word_count"],
                "char_count_v2": len(v2_text),
                "pii_masks_v2": res["pii_counts"],
            },
            "sections": sanitize_sections(cv.get("sections") or {}),
            "raw_clean_text": v2_text,
        }
        cleaned_dataset.append(cleaned_cv)

    OUTPUT_DATASET_PATH.parent.mkdir(parents=True, exist_ok=True)
    serialized = json.dumps(cleaned_dataset, ensure_ascii=False)
    OUTPUT_DATASET_PATH.write_text(serialized, encoding="utf-8")
    dataset_sha256 = hashlib.sha256(serialized.encode("utf-8")).hexdigest()

    # Xuất bộ 100 CV mẫu (đã qua v2) có trường chấm tay phục vụ Human Spot-Check của nhóm
    OUTPUT_HUMAN_SAMPLE_PATH.write_text(
        json.dumps(human_review_sample, indent=2, ensure_ascii=False),
        encoding="utf-8",
    )

    def build_rate_table(v1_dict, v2_dict, denom):
        out = {}
        for c in categories:
            r1 = round((v1_dict[c] / denom) * 100, 2)
            r2 = round((v2_dict[c] / denom) * 100, 2)
            reduction = round(((v1_dict[c] - v2_dict[c]) / v1_dict[c]) * 100, 2) if v1_dict[c] > 0 else 100.0
            out[c] = {
                "v1_leaked_cvs": v1_dict[c],
                "v1_leak_rate_pct": r1,
                "v2_leaked_cvs": v2_dict[c],
                "v2_leak_rate_pct": r2,
                "relative_reduction_pct": reduction,
            }
        return out

    top_lost_full = dict(sorted(lost_kw_breakdown_full.items(), key=lambda x: -x[1])[:10])

    audit_report = {
        "metadata": {
            "title": "SmartCV NCKH Week 1 — PII Sanitizer v1 vs v2 Privacy Audit Report",
            "timestamp": datetime.now(timezone.utc).isoformat(),
            "input_dataset": "Data/Clean_Anonymized_CVs.json",
            "output_dataset": "Data/nckh/Clean_CVs_PII_v2.json",
            "human_review_sample_file": "Data/nckh/pii_audit_sample_100_for_human_review.json",
            "output_dataset_sha256": dataset_sha256,
            "total_cvs": total_cvs,
            "stratified_sample_size": len(sample_indices),
            "sample_seed": 42,
            "sample_distribution": targets,
            "sanitizer_version": "v2.0",
        },
        "full_corpus_3320_audit": build_rate_table(full_v1, full_v2, total_cvs),
        "stratified_100_sample_audit": build_rate_table(sample_v1, sample_v2, len(sample_indices)),
        "residual_v2_cases_full_corpus": residual_v2_cases,
        "total_pii_entities_masked_v2": total_masks_applied,
        "tech_keyword_preservation_full_3320": {
            "total_tech_keywords_before": tech_total_full,
            "tech_keywords_lost_after_v2": tech_lost_full,
            "preservation_rate_pct": round(((tech_total_full - tech_lost_full) / max(tech_total_full, 1)) * 100, 3),
            "top_diff_keywords": top_lost_full,
        },
        "tech_keyword_preservation_100_sample": {
            "total_tech_keywords_before": tech_total_sample,
            "tech_keywords_lost_after_v2": tech_lost_sample,
            "preservation_rate_pct": round(((tech_total_sample - tech_lost_sample) / max(tech_total_sample, 1)) * 100, 3),
        },
    }

    OUTPUT_AUDIT_PATH.write_text(json.dumps(audit_report, indent=2, ensure_ascii=False), encoding="utf-8")
    print(f"Done! Output SHA-256: {dataset_sha256}")
    print("Full 3320 Tech Keyword Preservation:", audit_report["tech_keyword_preservation_full_3320"])
    print("100-CV Sample Tech Keyword Preservation:", audit_report["tech_keyword_preservation_100_sample"])
    print("Residual v2 cases (full 3320):", residual_v2_cases)


if __name__ == "__main__":
    main()
