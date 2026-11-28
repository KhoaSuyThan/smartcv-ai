"""
SMARTCV NCKH TUẦN 4–5 (RQ2) — Công cụ Kiểm định Đồng thuận 2 Người Chấm trên 60 cặp `SmartCV-ATS-Test`,
Xuất các cặp lệch > 15 điểm để đối soát, và Khóa cứng Chuẩn Vàng `Data/nckh/ats_test_60_gold.json`.

Tiêu chí Cổng nghiệm thu (Gate Tuần 4):
  - Pearson r >= 0.80 giữa 2 người chấm độc lập (kèm báo cáo Spearman ρ, ICC(2,1) và MAE).
"""

import argparse
import csv
import hashlib
import json
import sys
from datetime import datetime, timezone
from pathlib import Path
from typing import Dict, List, Optional, Tuple

REPO_ROOT = Path(__file__).resolve().parent.parent
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))

from tests.ats_grounding_validator import compute_human_ats_agreement

DEFAULT_BLIND_JSON = REPO_ROOT / "Data" / "nckh" / "ats_v2" / "ats_test_60_annotator_A.json"
DEFAULT_OUT_GOLD = REPO_ROOT / "Data" / "nckh" / "ats_test_60_gold.json"
DEFAULT_OUT_AUDIT = REPO_ROOT / "Data" / "nckh" / "ats_test_60_audit_log.json"

DISAGREEMENT_THRESHOLD = 15.0


def _parse_optional_num(val) -> Optional[float]:
    if val is None:
        return None
    s = str(val).strip()
    if s == "":
        return None
    return float(s)


def load_ats_human_grades(path: Path) -> Dict[str, dict]:
    """Đọc bảng chấm ATS Rubric 4 tiêu chí (CSV hoặc JSON) theo khóa `pair_id`."""
    rows_raw: List[dict] = []
    if path.suffix.lower() == ".csv":
        with path.open("r", encoding="utf-8-sig", newline="") as f:
            rows_raw = list(csv.DictReader(f))
    elif path.suffix.lower() == ".json":
        rows_raw = json.loads(path.read_text(encoding="utf-8"))
    else:
        raise ValueError(f"Định dạng không hỗ trợ: {path.suffix}")

    grades: Dict[str, dict] = {}
    for row in rows_raw:
        pid = str(row.get("pair_id") or "").strip()
        if not pid:
            continue
        hs = _parse_optional_num(row.get("hard_skills_40"))
        ex = _parse_optional_num(row.get("experience_projects_30"))
        rs = _parse_optional_num(row.get("role_seniority_fit_20"))
        pr = _parse_optional_num(row.get("presentation_evidence_10"))
        total = _parse_optional_num(row.get("total_match_score_100"))

        if all(x is not None for x in (hs, ex, rs, pr)):
            sub_sum = float(hs + ex + rs + pr)  # type: ignore[operator]
            if total is None:
                total = sub_sum
            elif abs(sub_sum - total) > 2.0:
                raise ValueError(f"{pid} ({path.name}): Tổng 4 tiêu chí ({sub_sum}) lệch quá 2 điểm so với total ({total}).")
        if total is None:
            raise ValueError(f"Thiếu điểm chấm ATS tại {pid} trong {path.name}.")
        if not (0.0 <= total <= 100.0):
            raise ValueError(f"Điểm ATS ngoài miền [0, 100] tại {pid}: {total}")

        matched_csv = str(row.get("matched_skills_csv") or "").strip()
        missing_csv = str(row.get("missing_skills_csv") or "").strip()
        grades[pid] = {
            "pair_id": pid,
            "hard_skills_40": hs,
            "experience_projects_30": ex,
            "role_seniority_fit_20": rs,
            "presentation_evidence_10": pr,
            "total_score": round(float(total), 2),
            "matched_skills": [s.strip() for s in matched_csv.split(",") if s.strip()],
            "missing_skills": [s.strip() for s in missing_csv.split(",") if s.strip()],
            "recommendation": str(row.get("recommendation") or "").strip(),
            "notes": str(row.get("annotator_notes") or "").strip(),
        }
    return grades


def compare_ats_annotators(
    grades_a: Dict[str, dict],
    grades_b: Dict[str, dict],
    threshold: float = DISAGREEMENT_THRESHOLD,
) -> Tuple[dict, List[dict]]:
    """Tính Pearson r / Spearman ρ / ICC / MAE và liệt kê các cặp chênh > threshold điểm."""
    if set(grades_a.keys()) != set(grades_b.keys()):
        raise ValueError("Danh sách pair_id giữa Người A và Người B không khớp nhau.")

    ordered = sorted(grades_a.keys())
    scores_a = [grades_a[pid]["total_score"] for pid in ordered]
    scores_b = [grades_b[pid]["total_score"] for pid in ordered]
    agreement = compute_human_ats_agreement(scores_a, scores_b)

    large_diffs: List[dict] = []
    for pid in ordered:
        sa = grades_a[pid]["total_score"]
        sb = grades_b[pid]["total_score"]
        if abs(sa - sb) > threshold:
            large_diffs.append({
                "pair_id": pid,
                "score_A": sa,
                "score_B": sb,
                "abs_diff": round(abs(sa - sb), 2),
                "notes_A": grades_a[pid]["notes"],
                "notes_B": grades_b[pid]["notes"],
                "final_consensus_score": "",
                "adjudication_reason": "",
            })
    return agreement, large_diffs


def export_ats_disagreements_csv(path: Path, diffs: List[dict]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    fieldnames = [
        "pair_id", "score_A", "score_B", "abs_diff",
        "notes_A", "notes_B", "final_consensus_score", "adjudication_reason",
    ]
    with path.open("w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=fieldnames)
        w.writeheader()
        for row in diffs:
            w.writerow(row)


def freeze_ats_gold_dataset(
    blind_json_path: Path,
    grades_a: Dict[str, dict],
    grades_b: Dict[str, dict],
    agreement: dict,
    adjudicated: Optional[Dict[str, Tuple[float, str]]],
    out_gold_path: Path,
    out_audit_path: Path,
    threshold: float = DISAGREEMENT_THRESHOLD,
) -> dict:
    """Khóa cứng `Data/nckh/ats_test_60_gold.json` khi đạt Gate Pearson r >= 0.80 và đã xử lý mọi ca lệch > 15 điểm."""
    if not agreement["gate_passed_pearson_ge_0_80"]:
        raise ValueError(
            f"KHÔNG THỂ KHÓA CHUẨN VÀNG ATS: Pearson r = {agreement['pearson_r']} < 0.80. "
            "Cần hiệu chuẩn lại Rubric giữa 2 người chấm trước khi freeze."
        )

    pool_rows = json.loads(blind_json_path.read_text(encoding="utf-8"))
    gold_items: List[dict] = []
    adjudicated_log: List[dict] = []

    for row in pool_rows:
        pid = row["pair_id"]
        ga = grades_a[pid]
        gb = grades_b[pid]
        diff = abs(ga["total_score"] - gb["total_score"])

        if diff > threshold:
            if not adjudicated or pid not in adjudicated:
                raise ValueError(f"Thiếu điểm phân xử cuối cùng cho ca lệch lớn {pid} (A={ga['total_score']}, B={gb['total_score']}).")
            gold_score, reason = adjudicated[pid]
            was_adj = True
            adjudicated_log.append({
                "pair_id": pid,
                "score_A": ga["total_score"],
                "score_B": gb["total_score"],
                "final_consensus_score": gold_score,
                "adjudication_reason": reason,
            })
        else:
            gold_score = round((ga["total_score"] + gb["total_score"]) / 2.0, 2)
            reason = "Trung bình đồng thuận giữa 2 người chấm độc lập (chênh <= 15 điểm)."
            was_adj = False

        rec = "Strong Fit" if gold_score >= 75 else ("Potential Fit" if gold_score >= 45 else "Weak Fit")
        gold_items.append({
            "pair_id": pid,
            "cv_id": row["cv_id"],
            "cv_language": row["cv_language"],
            "cv_text": row["cv_text"],
            "jd_id": row["jd_id"],
            "jd_title": row["jd_title"],
            "jd_text": row["jd_text"],
            "jd_skills_extracted": row.get("jd_skills_extracted", []),
            "gold_match_score": gold_score,
            "gold_recommendation": rec,
            "annotator_A_score": ga["total_score"],
            "annotator_B_score": gb["total_score"],
            "gold_matched_skills_union": sorted(set(ga["matched_skills"]) | set(gb["matched_skills"])),
            "gold_missing_skills_union": sorted(set(ga["missing_skills"]) | set(gb["missing_skills"])),
            "was_adjudicated": was_adj,
            "adjudication_reason": reason,
        })

    gold_obj = {
        "dataset_metadata": {
            "dataset_name": "SmartCV-ATS-Test-60-Gold (Human Ceiling Verified)",
            "version": "2.0",
            "frozen_at": datetime.now(timezone.utc).isoformat(),
            "data_freeze_status": "LOCKED_FOR_RQ2_EVALUATION",
            "total_pairs": len(gold_items),
            "human_ceiling_agreement": agreement,
            "adjudicated_large_diff_count": len(adjudicated_log),
        },
        "pairs": gold_items,
    }

    out_gold_path.parent.mkdir(parents=True, exist_ok=True)
    out_gold_path.write_text(json.dumps(gold_obj, indent=2, ensure_ascii=False), encoding="utf-8", newline="\n")
    gold_sha = hashlib.sha256(out_gold_path.read_bytes()).hexdigest()

    audit_log = {
        "timestamp": datetime.now(timezone.utc).isoformat(),
        "frozen_gold_file": str(out_gold_path),
        "frozen_gold_sha256": gold_sha,
        "human_ceiling_agreement": agreement,
        "adjudicated_cases": adjudicated_log,
    }
    out_audit_path.write_text(json.dumps(audit_log, indent=2, ensure_ascii=False), encoding="utf-8", newline="\n")
    return audit_log


def load_adjudicated_scores(path: Path) -> Dict[str, Tuple[float, str]]:
    out: Dict[str, Tuple[float, str]] = {}
    with path.open("r", encoding="utf-8-sig", newline="") as f:
        for row in csv.DictReader(f):
            pid = str(row.get("pair_id") or "").strip()
            sc = _parse_optional_num(row.get("final_consensus_score"))
            if pid and sc is not None:
                out[pid] = (round(sc, 2), str(row.get("adjudication_reason") or "").strip())
    return out


def main():
    parser = argparse.ArgumentParser(description="Tính tương quan 2 người chấm ATS & khóa tập 60 cặp chuẩn vàng")
    parser.add_argument("--annotator-a", type=Path, required=True)
    parser.add_argument("--annotator-b", type=Path, required=True)
    parser.add_argument("--adjudicated", type=Path, default=None)
    parser.add_argument("--blind-json", type=Path, default=DEFAULT_BLIND_JSON)
    parser.add_argument("--out-disagreements", type=Path, default=None)
    parser.add_argument("--out-gold", type=Path, default=DEFAULT_OUT_GOLD)
    parser.add_argument("--out-audit", type=Path, default=DEFAULT_OUT_AUDIT)
    parser.add_argument("--freeze", action="store_true")
    args = parser.parse_args()

    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")

    ga = load_ats_human_grades(args.annotator_a)
    gb = load_ats_human_grades(args.annotator_b)
    agreement, diffs = compare_ats_annotators(ga, gb)

    print("=== ĐỒNG THUẬN CHUYÊN GIA ATS (HUMAN CEILING) ===")
    print(json.dumps(agreement, indent=2, ensure_ascii=False))
    print(f"Số cặp chênh > {DISAGREEMENT_THRESHOLD} điểm: {len(diffs)}")

    if args.out_disagreements:
        export_ats_disagreements_csv(args.out_disagreements, diffs)
        print(f"Đã xuất danh sách ca lệch lớn tại: {args.out_disagreements}")

    if args.freeze:
        adj = load_adjudicated_scores(args.adjudicated) if args.adjudicated else None
        audit = freeze_ats_gold_dataset(
            args.blind_json, ga, gb, agreement, adj, args.out_gold, args.out_audit
        )
        print(f"ĐÃ KHÓA CHUẨN VÀNG ATS! SHA-256: {audit['frozen_gold_sha256']}")


if __name__ == "__main__":
    main()
