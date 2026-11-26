"""
SMARTCV NCKH TUẦN 5 (RQ2) — Bộ Benchmark Đối Chứng 6 Cấu Hình Đánh Giá ATS (JSON Schema, Grounding,
Alignment với Chuyên Gia, Latency & Chi Phí/10.000 CV).

6 Cấu hình hỗ trợ qua `--configs`:
  - C1: rule_based     -> AiMatchService/ats_scorer.py + MiniLM (0 LLM, On-Premise)
  - C2: qwen3b_base    -> Ollama `qwen2.5:3b` zero-shot prompt thường (KHÔNG ép JSON format)
  - C3: qwen3b_schema  -> Ollama `qwen2.5:3b` + Structured JSON Schema (format) & Post-Guardrails
  - C4: qwen3b_qlora   -> Ollama `smartcv-ats-3b` (Fine-tuned QLoRA 4-bit Q4_K_M + JSON Schema)
  - C5: llama8b_local  -> Ollama `llama3.1:8b` (Cross-Family Local 8B + JSON Schema)
  - C6: cloud_sota     -> Cloud API DeepSeek (`deepseek-flash` / tùy chọn Grok/Groq, qua PII Guard)

Hỗ trợ đầy đủ:
  - Checkpoint/Resume theo từng `(config_name, pair_id)` tại `Data/nckh/ats_v2/rq2_eval_checkpoint.jsonl`
  - Chế độ Preview (chưa có nhãn 60 cặp người chấm -> vẫn đo chính xác Schema %, Hallucination %, Latency & Cost)
  - Chế độ Gold Evaluation (khi có `Data/nckh/ats_test_60_gold.json` -> tính đủ Pearson r, Spearman ρ, MAE,
    RMSE, Bootstrap 95% CI và Paired t-test / Wilcoxon so sánh sai số tuyệt đối giữa các cấu hình)
"""

import argparse
import hashlib
import json
import math
import os
import sys
import time
from datetime import datetime, timezone
from pathlib import Path
from typing import Dict, List, Optional, Tuple

os.environ["KMP_DUPLICATE_LIB_OK"] = "TRUE"

import httpx  # pyrefly: ignore[missing-import]
import numpy as np  # pyrefly: ignore[missing-import]
from scipy import stats as scipy_stats  # pyrefly: ignore[missing-import]

REPO_ROOT = Path(__file__).resolve().parent.parent
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))

from AiMatchService.ats_scorer import score_ats_candidate
from tests.ats_grounding_validator import (
    VALID_RECOMMENDATIONS,
    compute_human_ats_agreement,
    validate_ats_sample,
)
from tests.generate_ats_train_deepseek import (
    DEFAULT_BASE_URL,
    DEFAULT_MODEL,
    SYSTEM_PROMPT_ATS,
    assert_no_raw_pii_before_egress,
    build_user_prompt,
    call_teacher_api,
)

DEFAULT_GOLD_PATH = REPO_ROOT / "Data" / "nckh" / "ats_test_60_gold.json"
DEFAULT_BLIND_PATH = REPO_ROOT / "Data" / "nckh" / "ats_v2" / "ats_test_60_annotator_A.json"
DEFAULT_PROVENANCE_PATH = REPO_ROOT / "Data" / "nckh" / "ats_v2" / "ats_test_60_provenance_hidden.json"
DEFAULT_CHECKPOINT_PATH = REPO_ROOT / "Data" / "nckh" / "ats_v2" / "rq2_eval_checkpoint.jsonl"
DEFAULT_OUT_JSON = REPO_ROOT / "tests" / "results_rq2_ats.json"
DEFAULT_OLLAMA_URL = "http://127.0.0.1:11434"

# Định nghĩa JSON Schema chuẩn cho Structured Output của Ollama (đặt sub_scores TRƯỚC match_score để tính tổng chuẩn)
ATS_OLLAMA_JSON_SCHEMA = {
    "type": "object",
    "properties": {
        "sub_scores": {
            "type": "object",
            "properties": {
                "hard_skills_40": {"type": "integer"},
                "experience_projects_30": {"type": "integer"},
                "role_seniority_fit_20": {"type": "integer"},
                "presentation_evidence_10": {"type": "integer"},
            },
            "required": [
                "hard_skills_40",
                "experience_projects_30",
                "role_seniority_fit_20",
                "presentation_evidence_10",
            ],
        },
        "match_score": {"type": "integer"},
        "matched_skills": {
            "type": "array",
            "items": {
                "type": "object",
                "properties": {
                    "skill": {"type": "string"},
                    "evidence_quote": {"type": "string"},
                },
                "required": ["skill", "evidence_quote"],
            },
        },
        "missing_skills": {"type": "array", "items": {"type": "string"}},
        "strengths": {"type": "array", "items": {"type": "string"}},
        "gaps_and_suggestions": {"type": "array", "items": {"type": "string"}},
        "recommendation": {"type": "string", "enum": list(VALID_RECOMMENDATIONS)},
    },
    "required": [
        "sub_scores",
        "match_score",
        "matched_skills",
        "missing_skills",
        "strengths",
        "gaps_and_suggestions",
        "recommendation",
    ],
}

ALL_CONFIG_SPECS = {
    "rule_based": {"label": "C1_Rule_Based_ATS", "privacy": "Zero-Data-Egress (100% Local)", "cost_per_1m_in": 0.0, "cost_per_1m_out": 0.0},
    "qwen3b_base": {"label": "C2_Local_Qwen2.5_3B_Base", "ollama_model": "qwen2.5:3b", "use_schema": False, "privacy": "Zero-Data-Egress (100% Local)", "cost_per_1m_in": 0.0, "cost_per_1m_out": 0.0},
    "qwen3b_schema": {"label": "C3_Local_Qwen2.5_3B_Schema_Guard", "ollama_model": "qwen2.5:3b", "use_schema": True, "privacy": "Zero-Data-Egress (100% Local)", "cost_per_1m_in": 0.0, "cost_per_1m_out": 0.0},
    "qwen3b_qlora": {"label": "C4_Local_SmartCV_ATS_3B_QLoRA", "ollama_model": "smartcv-ats-3b", "use_schema": True, "privacy": "Zero-Data-Egress (100% Local)", "cost_per_1m_in": 0.0, "cost_per_1m_out": 0.0},
    "llama8b_local": {"label": "C5_Local_Llama3.1_8B_Schema", "ollama_model": "llama3.1:8b", "use_schema": True, "privacy": "Zero-Data-Egress (100% Local)", "cost_per_1m_in": 0.0, "cost_per_1m_out": 0.0},
    "cloud_sota": {"label": "C6_Cloud_DeepSeek_SOTA", "privacy": "Cloud API (PII-v2 Sanitized)", "cost_per_1m_in": 0.27, "cost_per_1m_out": 1.10},
}


def load_eval_pairs(dataset_path: Path, limit: Optional[int] = None) -> Tuple[List[dict], bool, str]:
    """Đọc tập đánh giá (hỗ trợ cả `ats_test_60_gold.json` đã có nhãn lẫn `ats_test_60_annotator_A.json` preview)."""
    raw = json.loads(dataset_path.read_text(encoding="utf-8"))
    sha = hashlib.sha256(dataset_path.read_bytes()).hexdigest()
    if isinstance(raw, dict) and "pairs" in raw:
        pairs = raw["pairs"]
        has_gold = all(p.get("gold_match_score") is not None for p in pairs)
    elif isinstance(raw, list):
        pairs = raw
        has_gold = all(p.get("gold_match_score") is not None for p in pairs)
    else:
        raise ValueError(f"Định dạng dataset không hợp lệ tại {dataset_path}")

    if limit is not None:
        pairs = pairs[:limit]
    return pairs, has_gold, sha


def load_precomputed_minilm_cosines() -> Dict[str, float]:
    """Đọc điểm MiniLM-L12-v2 cosine đã tính sẵn (nếu có) dùng dự phòng khi cache HF cục bộ bị lỗi symlink."""
    if not DEFAULT_PROVENANCE_PATH.exists():
        return {}
    try:
        rows = json.loads(DEFAULT_PROVENANCE_PATH.read_text(encoding="utf-8"))
        return {str(r["pair_id"]): float(r["minilm_cosine"]) for r in rows if "pair_id" in r and "minilm_cosine" in r}
    except Exception:
        return {}


def run_rule_based_ats(pair: dict, minilm_model, precomputed_cosines: Optional[Dict[str, float]] = None) -> Tuple[str, float, int, int]:
    """Chạy C1: Rule-based ATS Scorer (AiMatchService/ats_scorer.py) + MiniLM cosine."""
    t0 = time.perf_counter()
    if minilm_model is not None:
        cv_vec = minilm_model.encode(pair["cv_text"][:2800], normalize_embeddings=True)
        jd_vec = minilm_model.encode(pair["jd_text"][:1800], normalize_embeddings=True)
        sem_sim = max(0.0, min(1.0, float(np.dot(cv_vec, jd_vec))))
    elif precomputed_cosines and pair["pair_id"] in precomputed_cosines:
        sem_sim = max(0.0, min(1.0, float(precomputed_cosines[pair["pair_id"]])))
    else:
        # Dự phòng tối giản bằng overlap từ vựng nếu chạy trên bộ cặp hoàn toàn mới không có cache MiniLM
        cv_w = set(pair["cv_text"].lower().split())
        jd_w = set(pair["jd_text"].lower().split())
        sem_sim = len(cv_w & jd_w) / max(len(jd_w), 1)

    res = score_ats_candidate(
        pair["cv_text"],
        {
            "title": pair.get("jd_title", "Software Engineer"),
            "hard_skills": pair.get("jd_skills_extracted") or [],
            "experience_years_required": pair.get("jd_exp_min_years") or 1.0,
            "level": pair.get("jd_seniority") or "Junior",
        },
        sem_sim,
    )
    latency_ms = (time.perf_counter() - t0) * 1000.0
    score = int(round(res["match_score"]))
    hs = int(round(score * 0.40))
    ex = int(round(score * 0.30))
    rs = int(round(score * 0.20))
    pr = max(0, min(10, score - hs - ex - rs))
    total = hs + ex + rs + pr
    rec = "Strong Fit" if total >= 75 else ("Potential Fit" if total >= 45 else "Weak Fit")

    # Trích dòng bằng chứng nguyên văn thực sự có trong CV cho các kỹ năng matched
    cv_lines = [ln.strip() for ln in pair["cv_text"].splitlines() if ln.strip()]
    matched_items = []
    for sk in res.get("matched_skills", []):
        q_line = next((ln[:140] for ln in cv_lines if sk.lower() in ln.lower()), "")
        if q_line:
            matched_items.append({"skill": sk, "evidence_quote": q_line})

    def _as_str_list(val, fallback: str) -> List[str]:
        if isinstance(val, str):
            parts = [p.strip() for p in val.split(";") if p.strip()]
            return parts or [fallback]
        if isinstance(val, list):
            items = [str(x).strip() for x in val if str(x).strip()]
            return items or [fallback]
        return [fallback]

    payload = {
        "sub_scores": {
            "hard_skills_40": hs,
            "experience_projects_30": ex,
            "role_seniority_fit_20": rs,
            "presentation_evidence_10": pr,
        },
        "match_score": total,
        "matched_skills": matched_items,
        "missing_skills": [str(x).strip() for x in (res.get("missing_skills") or []) if str(x).strip()],
        "strengths": _as_str_list(res.get("strengths"), "Đánh giá bằng bộ quy tắc ATS."),
        "gaps_and_suggestions": _as_str_list(res.get("suggestions"), "Bổ sung các kỹ năng còn thiếu theo JD."),
        "recommendation": rec,
    }
    return json.dumps(payload, ensure_ascii=False), latency_ms, 0, 0


def call_ollama_ats(
    client: httpx.Client,
    ollama_url: str,
    model_name: str,
    user_prompt: str,
    use_schema: bool,
) -> Tuple[str, float, int, int]:
    """Gọi Ollama `/api/chat` cục bộ (tắt stream để đo chính xác tổng thời gian & token)."""
    body: Dict[str, object] = {
        "model": model_name,
        "stream": False,
        "options": {"temperature": 0.1, "num_predict": 900, "num_ctx": 4096},
        "messages": [
            {"role": "system", "content": SYSTEM_PROMPT_ATS},
            {"role": "user", "content": user_prompt},
        ],
    }
    if use_schema:
        body["format"] = ATS_OLLAMA_JSON_SCHEMA

    t0 = time.perf_counter()
    resp = client.post(f"{ollama_url}/api/chat", json=body, timeout=180.0)
    latency_ms = (time.perf_counter() - t0) * 1000.0
    resp.raise_for_status()
    data = resp.json()
    content = (data.get("message") or {}).get("content", "")
    p_tok = int(data.get("prompt_eval_count") or 0)
    c_tok = int(data.get("eval_count") or 0)
    return content, latency_ms, p_tok, c_tok


def load_eval_checkpoint(path: Path) -> Dict[Tuple[str, str], dict]:
    done: Dict[Tuple[str, str], dict] = {}
    if not path.exists():
        return done
    for line in path.read_text(encoding="utf-8").splitlines():
        if not line.strip():
            continue
        rec = json.loads(line)
        done[(rec["config_name"], rec["pair_id"])] = rec
    return done


def summarize_config_records(
    config_name: str,
    records: List[dict],
    gold_by_pair: Dict[str, float],
    seed: int = 2026,
) -> dict:
    """Tổng hợp đủ 5 nhóm chỉ số chuẩn bài báo cho 1 cấu hình đối chứng."""
    spec = ALL_CONFIG_SPECS[config_name]
    n = max(len(records), 1)
    strict_ok = sum(1 for r in records if r["validation"]["strict_raw_json_valid"])
    schema_ok = sum(1 for r in records if r["validation"]["schema_valid"])
    ground_ok = sum(1 for r in records if r["validation"]["grounding_passed"])

    total_claims = sum(int(r["validation"].get("total_claims", 0)) for r in records)
    hall_claims = sum(int(r["validation"].get("hallucinated_claims", 0)) for r in records)
    claim_hall_pct = round((hall_claims / total_claims) * 100.0, 2) if total_claims > 0 else 0.0

    latencies = [float(r["latency_ms"]) for r in records]
    avg_in_tok = float(np.mean([r.get("prompt_tokens", 0) for r in records]))
    avg_out_tok = float(np.mean([r.get("completion_tokens", 0) for r in records]))
    cost_10k_usd = round(
        (avg_in_tok * 10_000 / 1_000_000.0) * spec["cost_per_1m_in"]
        + (avg_out_tok * 10_000 / 1_000_000.0) * spec["cost_per_1m_out"],
        4,
    )

    alignment: Optional[dict] = None
    abs_errors_by_pair: Dict[str, float] = {}
    if gold_by_pair:
        preds: List[float] = []
        golds: List[float] = []
        for r in records:
            pid = r["pair_id"]
            if pid not in gold_by_pair:
                continue
            pl = r.get("parsed_payload") or {}
            ms = pl.get("match_score")
            if isinstance(ms, (int, float)) and not isinstance(ms, bool):
                preds.append(float(ms))
                golds.append(float(gold_by_pair[pid]))
                abs_errors_by_pair[pid] = abs(float(ms) - float(gold_by_pair[pid]))

        if len(preds) >= 2:
            agr = compute_human_ats_agreement(preds, golds)
            sq_errs = [(p - g) ** 2 for p, g in zip(preds, golds)]
            abs_errs = [abs(p - g) for p, g in zip(preds, golds)]
            rng = np.random.default_rng(seed)
            arr_ae = np.asarray(abs_errs, dtype=np.float64)
            boot_idx = rng.integers(0, len(arr_ae), size=(1000, len(arr_ae)))
            ci_lo, ci_hi = np.percentile(arr_ae[boot_idx].mean(axis=1), [2.5, 97.5])
            alignment = {
                "evaluated_scored_pairs": len(preds),
                "pearson_r": agr["pearson_r"],
                "spearman_rho": agr["spearman_rho"],
                "mae": agr["mae"],
                "mae_bootstrap_95_ci": [round(float(ci_lo), 2), round(float(ci_hi), 2)],
                "rmse": round(math.sqrt(sum(sq_errs) / len(sq_errs)), 2),
            }

    return {
        "config_key": config_name,
        "label": spec["label"],
        "privacy_mode": spec["privacy"],
        "total_pairs_evaluated": len(records),
        "json_schema_compliance": {
            "strict_raw_json_valid_pct": round((strict_ok / n) * 100.0, 2),
            "schema_valid_pct": round((schema_ok / n) * 100.0, 2),
        },
        "grounding_and_hallucination": {
            "sample_level_grounding_pass_pct": round((ground_ok / n) * 100.0, 2),
            "total_skill_claims": total_claims,
            "hallucinated_claims": hall_claims,
            "claim_level_hallucination_rate_pct": claim_hall_pct,
        },
        "human_alignment": alignment,
        "latency_ms": {
            "p50_ms": round(float(np.percentile(latencies, 50)), 2),
            "p95_ms": round(float(np.percentile(latencies, 95)), 2),
            "mean_ms": round(float(np.mean(latencies)), 2),
        },
        "economics": {
            "avg_prompt_tokens": round(avg_in_tok, 1),
            "avg_completion_tokens": round(avg_out_tok, 1),
            "estimated_cost_per_10k_cvs_usd": cost_10k_usd,
        },
        "_abs_errors_by_pair": abs_errors_by_pair,
    }


def compute_mae_significance(ref_errors: Dict[str, float], other_errors: Dict[str, float]) -> Optional[dict]:
    """Chạy Paired t-test & Wilcoxon trên sai số tuyệt đối |pred - gold| giữa 2 cấu hình."""
    common = sorted(set(ref_errors.keys()) & set(other_errors.keys()))
    if len(common) < 3:
        return None
    a = np.asarray([ref_errors[k] for k in common], dtype=np.float64)
    b = np.asarray([other_errors[k] for k in common], dtype=np.float64)
    diff = a - b  # âm nghĩa là ref có MAE nhỏ hơn (tốt hơn)
    if np.allclose(diff, 0.0):
        return {"n_common": len(common), "mae_delta_ref_minus_other": 0.0, "paired_t_p_value": 1.0, "wilcoxon_p_value": 1.0, "significant_p_lt_0_05": False}
    t_res = scipy_stats.ttest_rel(a, b)
    t_p = 1.0 if math.isnan(float(t_res.pvalue)) else round(float(t_res.pvalue), 6)
    non_zero = diff[np.abs(diff) > 1e-12]
    try:
        w_p = round(float(scipy_stats.wilcoxon(non_zero, zero_method="wilcox").pvalue), 6) if len(non_zero) > 0 else 1.0
    except ValueError:
        w_p = 1.0
    return {
        "n_common": len(common),
        "mae_delta_ref_minus_other": round(float(diff.mean()), 3),
        "paired_t_p_value": t_p,
        "wilcoxon_p_value": w_p,
        "significant_p_lt_0_05": bool(t_p < 0.05 or w_p < 0.05),
    }


def run_benchmark(
    dataset_path: Path,
    configs: List[str],
    checkpoint_path: Path,
    out_json_path: Path,
    *,
    limit: Optional[int] = None,
    ollama_url: str = DEFAULT_OLLAMA_URL,
    cloud_base_url: str = DEFAULT_BASE_URL,
    cloud_model: str = DEFAULT_MODEL,
    cloud_api_key_env: str = "DEEPSEEK_API_KEY",
    seed: int = 2026,
) -> dict:
    pairs, has_gold, dataset_sha = load_eval_pairs(dataset_path, limit=limit)
    gold_by_pair = {p["pair_id"]: float(p["gold_match_score"]) for p in pairs} if has_gold else {}

    checkpoint_path.parent.mkdir(parents=True, exist_ok=True)
    existing = load_eval_checkpoint(checkpoint_path)

    minilm_model = None
    precomputed_cosines: Dict[str, float] = {}
    if "rule_based" in configs:
        try:
            from sentence_transformers import SentenceTransformer  # pyrefly: ignore[missing-import]
            try:
                minilm_model = SentenceTransformer("paraphrase-multilingual-MiniLM-L12-v2", local_files_only=True)
            except Exception:
                minilm_model = SentenceTransformer("paraphrase-multilingual-MiniLM-L12-v2")
        except Exception as e:
            precomputed_cosines = load_precomputed_minilm_cosines()
            print(f"⚠️ Không nạp trực tiếp được MiniLM từ HF cache ({e.__class__.__name__}); dùng {len(precomputed_cosines)} điểm MiniLM cosine đã tính sẵn cho C1.")

    cloud_key = ""
    if "cloud_sota" in configs:
        cloud_key = os.environ.get(cloud_api_key_env, "").strip()
        if not cloud_key:
            raise EnvironmentError(f"Cấu hình `cloud_sota` yêu cầu biến môi trường `{cloud_api_key_env}`.")

    with httpx.Client() as client, checkpoint_path.open("a", encoding="utf-8", newline="\n") as ckpt_f:
        for cfg in configs:
            spec = ALL_CONFIG_SPECS[cfg]
            print(f"\n>> Đang chạy cấu hình [{cfg}] ({spec['label']}) trên {len(pairs)} cặp...")
            for idx, pair in enumerate(pairs, start=1):
                pid = pair["pair_id"]
                if (cfg, pid) in existing:
                    continue

                user_prompt = build_user_prompt(pair["cv_text"], pair["jd_text"])
                if cfg == "rule_based":
                    raw_out, lat_ms, pt, ct = run_rule_based_ats(pair, minilm_model, precomputed_cosines)
                elif cfg == "cloud_sota":
                    assert_no_raw_pii_before_egress(pair["cv_text"], pid)
                    t0 = time.perf_counter()
                    raw_out, pt, ct = call_teacher_api(client, cloud_base_url, cloud_key, cloud_model, user_prompt)
                    lat_ms = (time.perf_counter() - t0) * 1000.0
                else:
                    raw_out, lat_ms, pt, ct = call_ollama_ats(
                        client, ollama_url, str(spec["ollama_model"]), user_prompt, bool(spec["use_schema"])
                    )

                val = validate_ats_sample(raw_out, pair["cv_text"])
                rec = {
                    "config_name": cfg,
                    "pair_id": pid,
                    "cv_id": pair["cv_id"],
                    "jd_id": pair["jd_id"],
                    "latency_ms": round(lat_ms, 2),
                    "prompt_tokens": pt,
                    "completion_tokens": ct,
                    "validation": {
                        "overall_passed": val["overall_passed"],
                        "strict_raw_json_valid": val["strict_raw_json_valid"],
                        "schema_valid": val["schema_valid"],
                        "grounding_passed": val["grounding_passed"],
                        "total_claims": val.get("total_claims", 0),
                        "grounded_claims": val.get("grounded_claims", 0),
                        "hallucinated_claims": val.get("hallucinated_claims", 0),
                        "hallucination_rate_pct": val["hallucination_rate_pct"],
                        "schema_errors": val["schema_errors"],
                    },
                    "parsed_payload": val["parsed_payload"],
                }
                ckpt_f.write(json.dumps(rec, ensure_ascii=False) + "\n")
                ckpt_f.flush()
                existing[(cfg, pid)] = rec
                print(
                    f"   [{cfg}] {idx}/{len(pairs)} {pid}: schema={val['schema_valid']}, "
                    f"hall={val['hallucination_rate_pct']}%, score={(val['parsed_payload'] or {}).get('match_score')}, {round(lat_ms)}ms"
                )

    # Tổng hợp kết quả
    summaries = {}
    err_maps: Dict[str, Dict[str, float]] = {}
    for cfg in configs:
        recs = [existing[(cfg, p["pair_id"])] for p in pairs if (cfg, p["pair_id"]) in existing]
        s = summarize_config_records(cfg, recs, gold_by_pair, seed=seed)
        err_maps[cfg] = s.pop("_abs_errors_by_pair")
        summaries[cfg] = s

    # Kiểm định thống kê MAE nếu có nhãn vàng và có cấu hình tham chiếu (ưu tiên qwen3b_qlora -> qwen3b_schema)
    sig_tests = {}
    ref_cfg = "qwen3b_qlora" if "qwen3b_qlora" in configs else ("qwen3b_schema" if "qwen3b_schema" in configs else configs[0])
    if has_gold and err_maps.get(ref_cfg):
        for cfg in configs:
            if cfg == ref_cfg:
                continue
            res_sig = compute_mae_significance(err_maps[ref_cfg], err_maps.get(cfg, {}))
            if res_sig:
                sig_tests[f"{ref_cfg}_vs_{cfg}"] = res_sig

    report = {
        "metadata": {
            "title": "SmartCV NCKH RQ2 — ATS 6-Configuration Benchmark Report",
            "timestamp": datetime.now(timezone.utc).isoformat(),
            "dataset_file": str(dataset_path.relative_to(REPO_ROOT)).replace("\\", "/") if dataset_path.is_relative_to(REPO_ROOT) else str(dataset_path),
            "dataset_sha256": dataset_sha,
            "has_human_gold_labels": has_gold,
            "num_pairs_evaluated": len(pairs),
            "configs_evaluated": configs,
            "ollama_url": ollama_url,
            "cloud_model": cloud_model if "cloud_sota" in configs else None,
        },
        "configs_summary": summaries,
        "mae_significance_tests": sig_tests,
    }
    out_json_path.parent.mkdir(parents=True, exist_ok=True)
    out_json_path.write_text(json.dumps(report, indent=2, ensure_ascii=False), encoding="utf-8", newline="\n")
    return report


def main():
    parser = argparse.ArgumentParser(description="Benchmark đối chứng 6 cấu hình ATS (NCKH Tuần 5 / RQ2)")
    parser.add_argument("--dataset", type=Path, default=None, help="Ưu tiên ats_test_60_gold.json; fallback sang ats_test_60_annotator_A.json (preview)")
    parser.add_argument("--configs", type=str, default="rule_based,qwen3b_base,qwen3b_schema", help="Danh sách cấu hình cách nhau bởi dấu phẩy")
    parser.add_argument("--limit", type=int, default=None, help="Giới hạn số cặp (vd: --limit 3 cho smoke test)")
    parser.add_argument("--checkpoint", type=Path, default=DEFAULT_CHECKPOINT_PATH)
    parser.add_argument("--out", type=Path, default=None)
    parser.add_argument("--ollama-url", type=str, default=DEFAULT_OLLAMA_URL)
    parser.add_argument("--cloud-base-url", type=str, default=DEFAULT_BASE_URL)
    parser.add_argument("--cloud-model", type=str, default=DEFAULT_MODEL)
    parser.add_argument("--cloud-api-key-env", type=str, default="DEEPSEEK_API_KEY")
    args = parser.parse_args()

    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")

    cfg_list = [c.strip() for c in args.configs.split(",") if c.strip()]
    for c in cfg_list:
        if c not in ALL_CONFIG_SPECS:
            raise ValueError(f"Cấu hình không hợp lệ: '{c}'. Hỗ trợ: {list(ALL_CONFIG_SPECS.keys())}")

    if args.dataset is None:
        ds_path = DEFAULT_GOLD_PATH if DEFAULT_GOLD_PATH.exists() else DEFAULT_BLIND_PATH
    else:
        ds_path = args.dataset if args.dataset.is_absolute() else (REPO_ROOT / args.dataset)

    out_path = args.out or (REPO_ROOT / "tests" / ("results_rq2_ats_smoke.json" if args.limit else "results_rq2_ats.json"))
    report = run_benchmark(
        ds_path,
        cfg_list,
        args.checkpoint,
        out_path,
        limit=args.limit,
        ollama_url=args.ollama_url,
        cloud_base_url=args.cloud_base_url,
        cloud_model=args.cloud_model,
        cloud_api_key_env=args.cloud_api_key_env,
    )

    print("\n=== TỔNG HỢP KẾT QUẢ RQ2 ATS ===")
    for k, s in report["configs_summary"].items():
        print(
            f"  {s['label']:<34} | Schema={s['json_schema_compliance']['schema_valid_pct']:>6.1f}% | "
            f"Hall={s['grounding_and_hallucination']['claim_level_hallucination_rate_pct']:>5.1f}% | "
            f"P50={s['latency_ms']['p50_ms']:>7.1f}ms | Cost/10k=${s['economics']['estimated_cost_per_10k_cvs_usd']}"
        )


if __name__ == "__main__":
    main()
