"""
SMARTCV NCKH TUẦN 4 (RQ2) — Tách Group Split không rò rỉ dữ liệu theo `cv_id` tạo:
  1. `SmartCV-ATS-Test` (60 cặp CV–JD): Xuất bộ chấm mù CSV (UTF-8-BOM) + JSON cho 2 người chấm độc lập
     theo Rubric 4 tiêu chí (0–100) để xác lập trần tham chiếu con người (Human Ceiling, Pearson r >= 0.80).
  2. `SmartCV-ATS-Train-Candidates` (450 cặp CV–JD): Tách rời tuyệt đối 100% `cv_id` so với tập Test
     (và ưu tiên không trùng `cv_id` với 50 CV của Ranking v2), phủ đều 3 dải điểm Cao / Trung bình / Thấp,
     sẵn sàng cho script Teacher Distillation DeepSeek (`generate_ats_train_deepseek.py`).

Chạy 100% cục bộ (0 gọi Cloud API), tái lập hoàn toàn với `seed = 2026`.
"""

import argparse
import csv
import hashlib
import json
import os
import random
import sys
from collections import Counter
from datetime import datetime, timezone
from pathlib import Path
from typing import Dict, List, Set, Tuple

os.environ["KMP_DUPLICATE_LIB_OK"] = "TRUE"

import numpy as np  # pyrefly: ignore[missing-import]
from sentence_transformers import SentenceTransformer  # pyrefly: ignore[missing-import]

REPO_ROOT = Path(__file__).resolve().parent.parent
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))

from AiMatchService.ats_scorer import score_ats_candidate
from tests.build_ranking_pool_v2 import (
    INPUT_CVS_V2,
    INPUT_JDS_V4,
    PRIMARY_DENSE_MODEL,
    extract_cv_structured,
    extract_jd_structured,
)

RANKING_POOL_A_PATH = REPO_ROOT / "Data" / "nckh" / "annotation_v2" / "pool_600_blind_annotator_A.json"
OUT_ATS_DIR = REPO_ROOT / "Data" / "nckh" / "ats_v2"
OUT_MANIFEST = REPO_ROOT / "tests" / "ats_datasets_v2_manifest.json"

DOMAIN_ORDER = [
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


def sha256_file(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def load_ranking_v2_cv_ids() -> Set[str]:
    """Đọc tập 50 cv_id đã dùng ở Ranking v2 (nếu có) để tách bạch tối đa cho tập ATS Test."""
    if not RANKING_POOL_A_PATH.exists():
        return set()
    rows = json.loads(RANKING_POOL_A_PATH.read_text(encoding="utf-8"))
    return {str(r.get("cv_id")) for r in rows if r.get("cv_id")}


def deduplicate_eligible_cvs(raw_cvs: List[dict]) -> Tuple[List[dict], int]:
    """Khử trùng tuyệt đối theo `cv_id` (giữ bản giàu từ nhất) và lọc CV đủ nội dung phân tích ATS."""
    best_by_id: Dict[str, dict] = {}
    for cv in raw_cvs:
        cid = str(cv.get("cv_id") or "").strip()
        if not cid:
            continue
        wc = int((cv.get("stats") or {}).get("word_count_v2") or 0)
        prev = best_by_id.get(cid)
        if prev is None or wc > int((prev.get("stats") or {}).get("word_count_v2") or 0):
            best_by_id[cid] = cv

    eligible = []
    for cid in sorted(best_by_id.keys()):
        st = extract_cv_structured(best_by_id[cid])
        if st["word_count_v2"] >= 110 and len(st["extracted_keywords"]) >= 2 and st["language"] in {"en", "vi", "mixed"}:
            eligible.append(st)
    return eligible, len(best_by_id)


def stratified_group_pick(
    pool_by_domain: Dict[str, List[dict]],
    used_cv_ids: Set[str],
    total_target: int,
    rng: random.Random,
) -> List[dict]:
    """Rút phân tầng theo 10 nhóm nghề IT (cân bằng EN/VI) đảm bảo không trùng `used_cv_ids`."""
    selected: List[dict] = []
    per_domain = total_target // len(DOMAIN_ORDER)

    def pick_from(candidates: List[dict], quota: int) -> List[dict]:
        en = [c for c in candidates if c["language"] == "en" and c["cv_id"] not in used_cv_ids]
        vi = [c for c in candidates if c["language"] != "en" and c["cv_id"] not in used_cv_ids]
        rng.shuffle(en)
        rng.shuffle(vi)
        want_en = quota // 2
        want_vi = quota - want_en
        out = en[:want_en] + vi[:want_vi]
        rem = quota - len(out)
        if rem > 0:
            out.extend((en[want_en:] + vi[want_vi:])[:rem])
        return out

    for dom in DOMAIN_ORDER:
        picked = pick_from(pool_by_domain.get(dom, []), per_domain)
        for c in picked:
            selected.append(c)
            used_cv_ids.add(c["cv_id"])

    while len(selected) < total_target:
        progressed = False
        for dom in DOMAIN_ORDER:
            if len(selected) >= total_target:
                break
            rem = [c for c in pool_by_domain.get(dom, []) if c["cv_id"] not in used_cv_ids]
            if rem:
                one = pick_from(rem, 1)
                if one:
                    selected.append(one[0])
                    used_cv_ids.add(one[0]["cv_id"])
                    progressed = True
        if not progressed:
            break

    return selected


def assign_balanced_jds(
    cvs: List[dict],
    jd_items: List[dict],
    sim_matrix: np.ndarray,
    prefix: str,
    rng: random.Random,
) -> Tuple[List[dict], List[dict]]:
    """
    Ghép mỗi CV với 1 JD V4 theo tỷ lệ đều 3 tầng độ phù hợp (1/3 High, 1/3 Medium, 1/3 Low)
    để thang điểm 0–100 của cả tập Test 60 lẫn Train 450 phân bố cân đối không bị lệch về 1 phía.
    """
    n_cvs = len(cvs)
    buckets = (["high_fit_bucket", "medium_fit_bucket", "low_fit_bucket"] * ((n_cvs // 3) + 1))[:n_cvs]
    rng.shuffle(buckets)

    blind_rows: List[dict] = []
    provenance_rows: List[dict] = []

    for idx, (cv, bucket) in enumerate(zip(cvs, buckets)):
        sims = sim_matrix[idx]
        order = np.argsort(-sims, kind="mergesort").tolist()

        if bucket == "high_fit_bucket":
            # Chọn 1 trong Top-5 JD tương đồng cao nhất (ưu tiên cùng domain)
            same_dom_top = [j for j in order[:15] if jd_items[j]["domain"] == cv["domain"]]
            cand_pool = same_dom_top[:5] if same_dom_top else order[:5]
        elif bucket == "medium_fit_bucket":
            # Chọn JD vùng trung gian (hạng 15..60)
            cand_pool = order[15:60]
        else:
            # Chọn JD khác nhóm nghề ở nửa dưới (hạng 140..300)
            diff_dom_low = [j for j in order[140:] if jd_items[j]["domain"] != cv["domain"]]
            cand_pool = diff_dom_low[:40] if diff_dom_low else order[140:]

        jd_idx = rng.choice(cand_pool)
        jd = jd_items[jd_idx]
        sem_sim = float(sims[jd_idx])

        # Tính trước điểm Rule-based ATS (chỉ lưu vào provenance ẩn làm baseline tham chiếu)
        rb_eval = score_ats_candidate(
            cv["raw_clean_text"],
            {
                "title": jd["title"],
                "hard_skills": jd["extracted_keywords"],
                "experience_years_required": jd["experience_min_years"] or 1.0,
                "level": jd["seniority"] or "Junior",
            },
            sem_sim,
        )

        pair_id = f"{prefix}-{idx + 1:03d}"
        blind_rows.append({
            "pair_id": pair_id,
            "cv_id": cv["cv_id"],
            "cv_language": cv["language"],
            "cv_title_hint": cv["title_hint"],
            "cv_skills_extracted": cv["extracted_keywords"],
            "cv_text": cv["raw_clean_text"],
            "jd_id": jd["jd_id"],
            "jd_title": jd["title"],
            "jd_company_anonymized": jd["company_anonymized"],
            "jd_seniority": jd["seniority"],
            "jd_exp_min_years": jd["experience_min_years"],
            "jd_skills_extracted": jd["extracted_keywords"],
            "jd_text": jd["full_text"],
            "hard_skills_40": None,
            "experience_projects_30": None,
            "role_seniority_fit_20": None,
            "presentation_evidence_10": None,
            "total_match_score_100": None,
            "matched_skills_csv": "",
            "missing_skills_csv": "",
            "recommendation": "",
            "annotator_notes": "",
        })
        provenance_rows.append({
            "pair_id": pair_id,
            "cv_id": cv["cv_id"],
            "cv_domain": cv["domain"],
            "cv_language": cv["language"],
            "jd_id": jd["jd_id"],
            "jd_domain": jd["domain"],
            "sampling_bucket": bucket,
            "minilm_cosine": round(sem_sim, 4),
            "rule_based_ats_score": rb_eval["match_score"],
        })

    # Trộn mù thứ tự dòng để người chấm không đoán được tầng high/medium/low
    combined = list(zip(blind_rows, provenance_rows))
    rng.shuffle(combined)
    blind_shuffled = [x[0] for x in combined]
    prov_shuffled = [x[1] for x in combined]
    return blind_shuffled, prov_shuffled


def write_ats_test_csv(path: Path, rows: List[dict]) -> None:
    """Xuất CSV chấm mù Rubric 4 tiêu chí (0–100) mở không lỗi phông tiếng Việt trên Excel."""
    fieldnames = [
        "pair_id",
        "cv_id",
        "cv_language",
        "cv_title_hint",
        "cv_skills_extracted",
        "cv_excerpt",
        "jd_id",
        "jd_title",
        "jd_seniority",
        "jd_exp_min_years",
        "jd_skills_extracted",
        "jd_excerpt",
        "hard_skills_40",
        "experience_projects_30",
        "role_seniority_fit_20",
        "presentation_evidence_10",
        "total_match_score_100",
        "matched_skills_csv",
        "missing_skills_csv",
        "recommendation",
        "annotator_notes",
    ]
    with path.open("w", encoding="utf-8-sig", newline="") as f:
        writer = csv.DictWriter(f, fieldnames=fieldnames)
        writer.writeheader()
        for r in rows:
            writer.writerow({
                "pair_id": r["pair_id"],
                "cv_id": r["cv_id"],
                "cv_language": r["cv_language"],
                "cv_title_hint": r["cv_title_hint"],
                "cv_skills_extracted": ", ".join(r["cv_skills_extracted"]),
                "cv_excerpt": r["cv_text"][:1800],
                "jd_id": r["jd_id"],
                "jd_title": r["jd_title"],
                "jd_seniority": r["jd_seniority"],
                "jd_exp_min_years": "" if r["jd_exp_min_years"] is None else r["jd_exp_min_years"],
                "jd_skills_extracted": ", ".join(r["jd_skills_extracted"]),
                "jd_excerpt": r["jd_text"][:1500],
                "hard_skills_40": "",
                "experience_projects_30": "",
                "role_seniority_fit_20": "",
                "presentation_evidence_10": "",
                "total_match_score_100": "",
                "matched_skills_csv": "",
                "missing_skills_csv": "",
                "recommendation": "",
                "annotator_notes": "",
            })


def main():
    parser = argparse.ArgumentParser(description="Tách Group Split 0 rò rỉ theo cv_id: 60 ATS Test + 450 ATS Train")
    parser.add_argument("--seed", type=int, default=2026)
    parser.add_argument("--test-size", type=int, default=60)
    parser.add_argument("--train-size", type=int, default=450)
    args = parser.parse_args()

    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")

    raw_cvs = json.loads(INPUT_CVS_V2.read_text(encoding="utf-8"))
    raw_jds = json.loads(INPUT_JDS_V4.read_text(encoding="utf-8"))

    eligible_cvs, total_unique_cv_ids = deduplicate_eligible_cvs(raw_cvs)
    jd_items = [extract_jd_structured(j) for j in raw_jds]
    ranking_v2_ids = load_ranking_v2_cv_ids()

    pool_by_domain: Dict[str, List[dict]] = {}
    for c in eligible_cvs:
        pool_by_domain.setdefault(c["domain"], []).append(c)

    rng = random.Random(args.seed)
    # Ưu tiên tránh trùng với 50 CV Ranking v2 cho tập ATS Test 60
    used_ids: Set[str] = set(ranking_v2_ids)
    test_cvs = stratified_group_pick(pool_by_domain, used_ids, args.test_size, rng)
    test_cv_ids = {c["cv_id"] for c in test_cvs}

    # Rút 450 CV Train hoàn toàn tách biệt cv_id với Test 60 (và cũng không trùng Ranking 50)
    train_cvs = stratified_group_pick(pool_by_domain, used_ids, args.train_size, rng)
    train_cv_ids = {c["cv_id"] for c in train_cvs}

    overlap_test_train = test_cv_ids & train_cv_ids
    assert len(overlap_test_train) == 0, f"PHÁT HIỆN DATA LEAKAGE: trùng {len(overlap_test_train)} cv_id giữa Test và Train!"

    print(f"[1/3] Group Split sạch 0 rò rỉ: {len(test_cvs)} ATS Test cv_id, {len(train_cvs)} ATS Train cv_id (từ {total_unique_cv_ids} cv_id duy nhất).")

    # Mã hóa MiniLM-L12-v2 để ghép cặp đa dạng 3 tầng High / Medium / Low
    print(f"[2/3] Đang mã hóa {len(test_cvs) + len(train_cvs)} CV & {len(jd_items)} JD V4 bằng {PRIMARY_DENSE_MODEL}...")
    model = SentenceTransformer(PRIMARY_DENSE_MODEL)
    jd_vecs = np.asarray(
        model.encode([j["full_text"][:2000] for j in jd_items], normalize_embeddings=True, batch_size=32, show_progress_bar=False),
        dtype=np.float32,
    )
    test_vecs = np.asarray(
        model.encode([c["raw_clean_text"][:3000] for c in test_cvs], normalize_embeddings=True, batch_size=32, show_progress_bar=False),
        dtype=np.float32,
    )
    train_vecs = np.asarray(
        model.encode([c["raw_clean_text"][:3000] for c in train_cvs], normalize_embeddings=True, batch_size=64, show_progress_bar=False),
        dtype=np.float32,
    )

    test_blind, test_prov = assign_balanced_jds(test_cvs, jd_items, np.dot(test_vecs, jd_vecs.T), "ATS-TEST", rng)
    train_blind, train_prov = assign_balanced_jds(train_cvs, jd_items, np.dot(train_vecs, jd_vecs.T), "ATS-TRAIN", rng)

    # Ghi toàn bộ tệp vào Data/nckh/ats_v2/ (gitignored)
    OUT_ATS_DIR.mkdir(parents=True, exist_ok=True)
    test_a_json = OUT_ATS_DIR / "ats_test_60_annotator_A.json"
    test_b_json = OUT_ATS_DIR / "ats_test_60_annotator_B.json"
    test_a_csv = OUT_ATS_DIR / "ats_test_60_annotator_A.csv"
    test_b_csv = OUT_ATS_DIR / "ats_test_60_annotator_B.csv"
    test_prov_json = OUT_ATS_DIR / "ats_test_60_provenance_hidden.json"
    train_cand_json = OUT_ATS_DIR / "ats_train_450_candidates.json"

    test_payload = json.dumps(test_blind, indent=2, ensure_ascii=False)
    test_a_json.write_text(test_payload, encoding="utf-8", newline="\n")
    test_b_json.write_text(test_payload, encoding="utf-8", newline="\n")
    write_ats_test_csv(test_a_csv, test_blind)
    write_ats_test_csv(test_b_csv, test_blind)
    test_prov_json.write_text(json.dumps(test_prov, indent=2, ensure_ascii=False), encoding="utf-8", newline="\n")

    # Gắn nhãn bucket vào tập ứng viên train (phục vụ sinh Teacher Distillation đa dạng)
    prov_by_pid = {p["pair_id"]: p for p in train_prov}
    train_candidates_enriched = []
    for row in train_blind:
        p = prov_by_pid[row["pair_id"]]
        train_candidates_enriched.append({
            "pair_id": row["pair_id"],
            "cv_id": row["cv_id"],
            "cv_domain": p["cv_domain"],
            "cv_language": row["cv_language"],
            "cv_text": row["cv_text"],
            "jd_id": row["jd_id"],
            "jd_domain": p["jd_domain"],
            "jd_title": row["jd_title"],
            "jd_text": row["jd_text"],
            "sampling_bucket": p["sampling_bucket"],
            "minilm_cosine": p["minilm_cosine"],
            "rule_based_ats_score": p["rule_based_ats_score"],
        })
    train_cand_json.write_text(json.dumps(train_candidates_enriched, indent=2, ensure_ascii=False), encoding="utf-8", newline="\n")

    manifest = {
        "title": "SmartCV NCKH RQ2 — ATS Group-Split Datasets Manifest (60 Gold Test + 450 Train Candidates)",
        "timestamp": datetime.now(timezone.utc).isoformat(),
        "seed": args.seed,
        "source_cvs_sha256": sha256_file(INPUT_CVS_V2),
        "source_jds_sha256": sha256_file(INPUT_JDS_V4),
        "data_leakage_audit": {
            "total_unique_cv_ids_in_corpus": total_unique_cv_ids,
            "ats_test_unique_cv_ids": len(test_cv_ids),
            "ats_train_unique_cv_ids": len(train_cv_ids),
            "ranking_v2_excluded_cv_ids": len(ranking_v2_ids),
            "overlap_cv_ids_test_vs_train": len(overlap_test_train),
            "overlap_cv_ids_test_vs_ranking_v2": len(test_cv_ids & ranking_v2_ids),
            "overlap_cv_ids_train_vs_ranking_v2": len(train_cv_ids & ranking_v2_ids),
        },
        "ats_test_60_summary": {
            "total_pairs": len(test_blind),
            "domain_distribution": dict(sorted(Counter(p["cv_domain"] for p in test_prov).items())),
            "language_distribution": dict(sorted(Counter(r["cv_language"] for r in test_blind).items())),
            "bucket_distribution": dict(sorted(Counter(p["sampling_bucket"] for p in test_prov).items())),
            "blind_test_sha256": sha256_file(test_a_json),
        },
        "ats_train_450_summary": {
            "total_pairs": len(train_candidates_enriched),
            "domain_distribution": dict(sorted(Counter(p["cv_domain"] for p in train_prov).items())),
            "language_distribution": dict(sorted(Counter(r["cv_language"] for r in train_blind).items())),
            "bucket_distribution": dict(sorted(Counter(p["sampling_bucket"] for p in train_prov).items())),
            "train_candidates_sha256": sha256_file(train_cand_json),
        },
        "outputs_gitignored": {
            "ats_test_60_annotator_A_csv": "Data/nckh/ats_v2/ats_test_60_annotator_A.csv",
            "ats_test_60_annotator_B_csv": "Data/nckh/ats_v2/ats_test_60_annotator_B.csv",
            "ats_test_60_provenance_hidden": "Data/nckh/ats_v2/ats_test_60_provenance_hidden.json",
            "ats_train_450_candidates_json": "Data/nckh/ats_v2/ats_train_450_candidates.json",
        },
    }
    OUT_MANIFEST.write_text(json.dumps(manifest, indent=2, ensure_ascii=False), encoding="utf-8", newline="\n")

    print(f"[3/3] Hoàn tất! 60 ATS Test (0 trùng cv_id với Train/Ranking) + 450 ATS Train Candidates.")
    print("Test 60 buckets:", manifest["ats_test_60_summary"]["bucket_distribution"])
    print("Train 450 buckets:", manifest["ats_train_450_summary"]["bucket_distribution"])


if __name__ == "__main__":
    main()
