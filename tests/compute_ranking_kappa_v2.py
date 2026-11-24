"""
SMARTCV NCKH TUẦN 2 (Giai đoạn B2) — Công cụ Tính Quadratic Weighted Kappa (κ_w),
Xuất danh sách bất đồng cho Người phân xử (Adjudicator) và Khóa cứng Dataset `SmartCV-Rank-v2.0` (600 cặp).

Cài đặt thuần thư viện chuẩn Python (không cần scikit-learn), hỗ trợ đọc CSV (Excel) hoặc JSON.

Ví dụ chạy sau khi 2 thành viên chấm xong:
  python tests/compute_ranking_kappa_v2.py ^
    --annotator-a Data/nckh/annotation_v2/pool_600_blind_annotator_A.csv ^
    --annotator-b Data/nckh/annotation_v2/pool_600_blind_annotator_B.csv ^
    --out-disagreements Data/nckh/annotation_v2/disagreements_for_adjudicator.csv

Khi có nhãn phân xử cuối cùng và muốn khóa cứng tập 600 cặp (Gate κ_w >= 0.75):
  python tests/compute_ranking_kappa_v2.py ^
    --annotator-a ... --annotator-b ... --adjudicated ... --freeze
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
DEFAULT_BLIND_JSON = REPO_ROOT / "Data" / "nckh" / "annotation_v2" / "pool_600_blind_annotator_A.json"
DEFAULT_FROZEN_DATASET = REPO_ROOT / "Data" / "nckh" / "ranking_dataset_v2_600.json"
DEFAULT_AUDIT_LOG = REPO_ROOT / "Data" / "nckh" / "ranking_v2_audit_log.json"

VALID_LABELS = (0, 1, 2)
KAPPA_GATE_THRESHOLD = 0.75


def load_annotations(path: Path, label_col: str = "relevance_label") -> Dict[str, dict]:
    """Đọc tệp gán nhãn định dạng CSV hoặc JSON và chuẩn hóa theo khóa tổng hợp `record_id`."""
    suffix = path.suffix.lower()
    records: Dict[str, dict] = {}

    if suffix == ".json":
        data = json.loads(path.read_text(encoding="utf-8"))
        for row in data:
            rid = str(row.get("record_id") or "").strip()
            if not rid:
                continue
            raw_lbl = row.get(label_col)
            lbl = None if raw_lbl in (None, "") else int(raw_lbl)
            if lbl is not None and lbl not in VALID_LABELS:
                raise ValueError(f"Nhãn không hợp lệ ({lbl}) tại {rid} trong {path.name}; chỉ chấp nhận 0, 1, 2.")
            records[rid] = {
                "record_id": rid,
                "label": lbl,
                "notes": str(row.get("annotator_notes") or row.get("ground_truth_reason") or "").strip(),
            }
    elif suffix == ".csv":
        with path.open("r", encoding="utf-8-sig", newline="") as f:
            reader = csv.DictReader(f)
            for row in reader:
                rid = str(row.get("record_id") or "").strip()
                if not rid:
                    continue
                raw_lbl = (row.get(label_col) or "").strip()
                lbl = None if raw_lbl == "" else int(raw_lbl)
                if lbl is not None and lbl not in VALID_LABELS:
                    raise ValueError(f"Nhãn không hợp lệ ({lbl}) tại {rid} trong {path.name}; chỉ chấp nhận 0, 1, 2.")
                records[rid] = {
                    "record_id": rid,
                    "label": lbl,
                    "notes": str(row.get("annotator_notes") or row.get("ground_truth_reason") or "").strip(),
                }
    else:
        raise ValueError(f"Định dạng không hỗ trợ: {path.suffix} (chỉ nhận .csv hoặc .json)")

    return records


def compute_agreement_metrics(labels_a: List[int], labels_b: List[int]) -> dict:
    """
    Tính chính xác các chỉ số đồng thuận giữa 2 người chấm trên thang thứ bậc {0, 1, 2}:
      - Raw Agreement (%)
      - Adjacent Agreement (|a - b| <= 1, %)
      - Extreme Disagreement (|a - b| == 2, count)
      - Unweighted Cohen's Kappa (κ)
      - Quadratic Weighted Kappa (κ_w): w_{ij} = (i - j)^2 / (K - 1)^2
      - Confusion Matrix 3x3
    """
    if len(labels_a) != len(labels_b) or len(labels_a) == 0:
        raise ValueError("Hai danh sách nhãn phải khác rỗng và có cùng độ dài.")

    n = len(labels_a)
    k = len(VALID_LABELS)
    conf = [[0 for _ in range(k)] for _ in range(k)]
    exact_matches = 0
    adjacent_matches = 0
    extreme_diffs = 0

    for a, b in zip(labels_a, labels_b):
        if a not in VALID_LABELS or b not in VALID_LABELS:
            raise ValueError(f"Nhãn ngoài miền {VALID_LABELS}: ({a}, {b})")
        conf[a][b] += 1
        diff = abs(a - b)
        if diff == 0:
            exact_matches += 1
        if diff <= 1:
            adjacent_matches += 1
        if diff == 2:
            extreme_diffs += 1

    # Phân bố biên của người chấm A (hàng) và người chấm B (cột)
    hist_a = [sum(conf[i][j] for j in range(k)) for i in range(k)]
    hist_b = [sum(conf[i][j] for i in range(k)) for j in range(k)]

    # Unweighted Cohen's Kappa
    p_o = exact_matches / n
    p_e = sum((hist_a[i] * hist_b[i]) for i in range(k)) / (n * n)
    cohen_kappa = 1.0 if p_e == 1.0 else (p_o - p_e) / (1.0 - p_e)

    # Quadratic Weighted Kappa (QWK)
    num = 0.0
    den = 0.0
    denom_scale = float((k - 1) ** 2)
    for i in range(k):
        for j in range(k):
            w = ((i - j) ** 2) / denom_scale
            expected_ij = (hist_a[i] * hist_b[j]) / float(n)
            num += w * conf[i][j]
            den += w * expected_ij
    qwk = 1.0 if den == 0.0 else (1.0 - (num / den))

    return {
        "total_compared": n,
        "exact_matches": exact_matches,
        "raw_agreement_pct": round(p_o * 100.0, 2),
        "adjacent_agreement_pct": round((adjacent_matches / n) * 100.0, 2),
        "disagreement_count": n - exact_matches,
        "extreme_disagreement_0_vs_2_count": extreme_diffs,
        "cohen_kappa": round(cohen_kappa, 4),
        "quadratic_weighted_kappa": round(qwk, 4),
        "gate_passed_qwk_ge_0_75": qwk >= KAPPA_GATE_THRESHOLD,
        "confusion_matrix_3x3_rows_A_cols_B": conf,
        "distribution_annotator_A": {str(i): hist_a[i] for i in range(k)},
        "distribution_annotator_B": {str(i): hist_b[i] for i in range(k)},
    }


def collect_disagreements(
    ann_a: Dict[str, dict],
    ann_b: Dict[str, dict],
) -> Tuple[List[str], List[int], List[int], List[dict]]:
    """Đối chiếu từng record_id, xác minh không thiếu nhãn và liệt kê các ca lệch nhãn."""
    keys_a = set(ann_a.keys())
    keys_b = set(ann_b.keys())
    if keys_a != keys_b:
        missing_b = sorted(keys_a - keys_b)[:5]
        missing_a = sorted(keys_b - keys_a)[:5]
        raise ValueError(f"Tập record_id giữa 2 người chấm không khớp (thiếu ở B: {missing_b}, thiếu ở A: {missing_a}).")

    ordered_ids = sorted(keys_a)
    labels_a: List[int] = []
    labels_b: List[int] = []
    disagreements: List[dict] = []

    for rid in ordered_ids:
        la = ann_a[rid]["label"]
        lb = ann_b[rid]["label"]
        if la is None or lb is None:
            raise ValueError(f"Thiếu nhãn gán tại {rid} (A={la}, B={lb}). Vui lòng chấm đủ trước khi tổng hợp.")
        labels_a.append(la)
        labels_b.append(lb)
        if la != lb:
            disagreements.append({
                "record_id": rid,
                "label_A": la,
                "label_B": lb,
                "abs_diff": abs(la - lb),
                "notes_A": ann_a[rid]["notes"],
                "notes_B": ann_b[rid]["notes"],
                "final_consensus_label": "",
                "adjudication_reason": "",
            })
    return ordered_ids, labels_a, labels_b, disagreements


def export_disagreements_csv(path: Path, disagreements: List[dict]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    fieldnames = [
        "record_id",
        "label_A",
        "label_B",
        "abs_diff",
        "notes_A",
        "notes_B",
        "final_consensus_label",
        "adjudication_reason",
    ]
    with path.open("w", encoding="utf-8-sig", newline="") as f:
        writer = csv.DictWriter(f, fieldnames=fieldnames)
        writer.writeheader()
        for row in disagreements:
            writer.writerow(row)


def build_frozen_dataset(
    blind_pool_path: Path,
    ann_a: Dict[str, dict],
    ann_b: Dict[str, dict],
    metrics: dict,
    adjudicated: Optional[Dict[str, dict]],
    out_dataset_path: Path,
    out_audit_path: Path,
) -> dict:
    """
    Khóa cứng tập `ranking_dataset_v2_600.json` theo cấu trúc Listwise (50 queries × 12 candidates)
    khi thỏa mãn cổng nghiệm thu Tuần 2 (`quadratic_weighted_kappa >= 0.75`) và đã phân xử mọi ca lệch.
    """
    if not metrics["gate_passed_qwk_ge_0_75"]:
        raise ValueError(
            f"KHÔNG THỂ KHÓA DỮ LIỆU: Quadratic Weighted Kappa = {metrics['quadratic_weighted_kappa']} < {KAPPA_GATE_THRESHOLD}. "
            "Nhóm cần rà soát lại hướng dẫn gán nhãn và chấm hiệu chỉnh trước khi freeze."
        )

    pool_rows = json.loads(blind_pool_path.read_text(encoding="utf-8"))
    by_query: Dict[str, dict] = {}
    adjudicated_log = []
    final_label_dist = {0: 0, 1: 0, 2: 0}

    for row in pool_rows:
        rid = row["record_id"]
        la = ann_a[rid]["label"]
        lb = ann_b[rid]["label"]
        if la == lb:
            final_lbl = la
            reason = ann_a[rid]["notes"] or ann_b[rid]["notes"] or "Đồng thuận trực tiếp giữa 2 người chấm độc lập."
            was_adj = False
        else:
            if not adjudicated or rid not in adjudicated or adjudicated[rid]["label"] is None:
                raise ValueError(f"Thiếu nhãn phân xử cuối cùng cho ca bất đồng {rid} (A={la}, B={lb}).")
            final_lbl = adjudicated[rid]["label"]
            reason = adjudicated[rid]["notes"] or f"Phân xử bởi người thứ 3 (A={la}, B={lb} -> {final_lbl})."
            was_adj = True
            adjudicated_log.append({
                "record_id": rid,
                "label_A": la,
                "label_B": lb,
                "final_consensus_label": final_lbl,
                "adjudication_reason": reason,
            })

        final_label_dist[final_lbl] += 1
        qid = row["query_id"]
        if qid not in by_query:
            by_query[qid] = {
                "query_id": qid,
                "cv": {
                    "cv_id": row["cv_id"],
                    "language": row["cv_language"],
                    "title_hint": row["cv_title_hint"],
                    "skills_extracted": row["cv_skills_extracted"],
                    "experience_section": row.get("cv_experience_section", ""),
                    "raw_clean_text": row["cv_text"],
                },
                "candidates": [],
            }

        by_query[qid]["candidates"].append({
            "record_id": rid,
            "job_id": row["jd_id"],
            "title": row["jd_title"],
            "company_anonymized": row["jd_company_anonymized"],
            "seniority": row.get("jd_seniority", ""),
            "experience_min_years": row.get("jd_exp_min_years"),
            "requirements": row.get("jd_requirements", ""),
            "description": row.get("jd_responsibilities", ""),
            "full_text": row["jd_text"],
            "ground_truth_label": final_lbl,
            "ground_truth_reason": reason,
            "was_adjudicated": was_adj,
        })

    ordered_queries = [by_query[k] for k in sorted(by_query.keys())]
    dataset_obj = {
        "dataset_metadata": {
            "dataset_name": "SmartCV-Rank-v2.0 (50 Real Student CVs x 12 Real V4 JDs = 600 Pairs)",
            "version": "2.0",
            "frozen_at": datetime.now(timezone.utc).isoformat(),
            "data_freeze_status": "LOCKED_FOR_EVALUATION",
            "num_queries": len(ordered_queries),
            "total_pairs": metrics["total_compared"],
            "inter_annotator_agreement": {
                "quadratic_weighted_kappa": metrics["quadratic_weighted_kappa"],
                "cohen_kappa": metrics["cohen_kappa"],
                "raw_agreement_pct": metrics["raw_agreement_pct"],
                "adjudicated_pairs_count": len(adjudicated_log),
            },
            "final_label_distribution": {str(k): v for k, v in final_label_dist.items()},
        },
        "queries": ordered_queries,
    }

    out_dataset_path.parent.mkdir(parents=True, exist_ok=True)
    serialized = json.dumps(dataset_obj, indent=2, ensure_ascii=False)
    out_dataset_path.write_text(serialized, encoding="utf-8", newline="\n")
    # Băm trực tiếp byte thực tế trên đĩa để SHA-256 khớp 100% giữa Windows/Linux
    dataset_sha = hashlib.sha256(out_dataset_path.read_bytes()).hexdigest()

    audit_log = {
        "timestamp": datetime.now(timezone.utc).isoformat(),
        "frozen_dataset_file": str(out_dataset_path),
        "frozen_dataset_sha256": dataset_sha,
        "agreement_metrics": metrics,
        "final_label_distribution": {str(k): v for k, v in final_label_dist.items()},
        "adjudicated_cases": adjudicated_log,
    }
    out_audit_path.write_text(json.dumps(audit_log, indent=2, ensure_ascii=False), encoding="utf-8")
    return audit_log


def main():
    parser = argparse.ArgumentParser(description="Tính Quadratic Weighted Kappa & khóa tập SmartCV-Rank-v2.0")
    parser.add_argument("--annotator-a", type=Path, required=True, help="Đường dẫn tệp chấm của Người A (.csv/.json)")
    parser.add_argument("--annotator-b", type=Path, required=True, help="Đường dẫn tệp chấm của Người B (.csv/.json)")
    parser.add_argument("--adjudicated", type=Path, default=None, help="Đường dẫn tệp nhãn phân xử cho các ca bất đồng")
    parser.add_argument("--blind-pool", type=Path, default=DEFAULT_BLIND_JSON, help="Tệp JSON pool gốc chứa toàn văn CV/JD")
    parser.add_argument("--out-disagreements", type=Path, default=None, help="Xuất danh sách các ca lệch nhãn ra CSV")
    parser.add_argument("--out-dataset", type=Path, default=DEFAULT_FROZEN_DATASET, help="Đầu ra tập ranking_dataset_v2_600.json")
    parser.add_argument("--out-audit", type=Path, default=DEFAULT_AUDIT_LOG, help="Đầu ra nhật ký kiểm toán đồng thuận")
    parser.add_argument("--freeze", action="store_true", help="Khóa cứng tập dữ liệu nếu đạt κ_w >= 0.75 và đã phân xử đủ")
    args = parser.parse_args()

    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")

    ann_a = load_annotations(args.annotator_a)
    ann_b = load_annotations(args.annotator_b)
    _ids, labels_a, labels_b, disagreements = collect_disagreements(ann_a, ann_b)
    metrics = compute_agreement_metrics(labels_a, labels_b)

    print("=== KẾT QUẢ ĐỒNG THUẬN GÁN NHÃN (SMARTCV-RANK-V2.0) ===")
    print(json.dumps(metrics, indent=2, ensure_ascii=False))

    if args.out_disagreements:
        export_disagreements_csv(args.out_disagreements, disagreements)
        print(f"Đã xuất {len(disagreements)} ca bất đồng tới: {args.out_disagreements}")

    if args.freeze:
        adjudicated = load_annotations(args.adjudicated, label_col="final_consensus_label") if args.adjudicated else None
        audit = build_frozen_dataset(
            blind_pool_path=args.blind_pool,
            ann_a=ann_a,
            ann_b=ann_b,
            metrics=metrics,
            adjudicated=adjudicated,
            out_dataset_path=args.out_dataset,
            out_audit_path=args.out_audit,
        )
        print(f"ĐÃ KHÓA CỨNG DATASET! SHA-256: {audit['frozen_dataset_sha256']}")


if __name__ == "__main__":
    main()
