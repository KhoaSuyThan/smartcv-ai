"""
SMARTCV NCKH TUẦN 6 (Thực nghiệm 1 / RQ3) — Đánh giá Chất lượng Chấm điểm Phỏng vấn AI theo Khung STAR
(30 kịch bản đa ngành × 4 cấu hình: S1 qwen3b_free, S2 qwen3b_json, S3 llama8b_json, S4 cloud_sota).

Prompt chấm điểm được đồng bộ 100% với `Controllers/InterviewController.cs` (dòng 788–836).
Hỗ trợ:
  - Checkpoint/Resume theo từng `(config_name, scenario_id)` tại `Data/nckh/rq3_star_checkpoint.jsonl`
  - Chế độ `--dry-run` (0 gọi mạng/Ollama) để kiểm thử toàn luồng tính toán & thống kê
  - Chạy song song cho `cloud_sota` qua `--cloud-workers 4` và `--report-all-completed`
"""

import argparse
from concurrent.futures import ThreadPoolExecutor, as_completed
import hashlib
import json
import math
import os
import re
import sys
import threading
import time
from datetime import datetime, timezone
from pathlib import Path
from typing import Any, Dict, List, Optional, Tuple

import httpx  # pyrefly: ignore[missing-import]
import numpy as np  # pyrefly: ignore[missing-import]
from scipy import stats as scipy_stats  # pyrefly: ignore[missing-import]

REPO_ROOT = Path(__file__).resolve().parent.parent
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))

from tests.ats_grounding_validator import compute_human_ats_agreement, parse_json_payload
from tests.generate_ats_train_deepseek import DEFAULT_BASE_URL, DEFAULT_MODEL

DEFAULT_SCENARIOS_PATH = REPO_ROOT / "tests" / "rq3_star_scenarios_30.json"
DEFAULT_CHECKPOINT_PATH = REPO_ROOT / "Data" / "nckh" / "rq3_star_checkpoint.jsonl"
DEFAULT_OUT_JSON = REPO_ROOT / "tests" / "results_rq3_star.json"
DEFAULT_OLLAMA_URL = "http://127.0.0.1:11434"

STAR_SCORE_BOUNDS: Dict[str, Tuple[int, int]] = {
    "situationScore": (0, 20),
    "taskScore": (0, 20),
    "actionScore": (0, 40),
    "resultScore": (0, 20),
}

# Bắt các con số định lượng mang tính hiệu năng/đo lường (tránh nhầm tên phiên bản như React 18, .NET 8, HTTP 502)
QUANT_METRIC_RE = re.compile(
    r"(?<!\w)(?:"
    r"\d+(?:[.,]\d+)?\s*(?:%|ms|s\b|sec|giây|phút|fps|rps|qps|mb|gb|kb|users?|người|lần|x\b)"
    r"|\b\d+(?:[.,]\d+)?x\b"
    r")",
    re.IGNORECASE,
)

STAR_CONFIG_SPECS: Dict[str, Dict[str, Any]] = {
    "qwen3b_free": {
        "label": "S1_Local_Qwen2.5_3B_Free",
        "ollama_model": "qwen2.5:3b",
        "json_mode": False,
        "timeout_sec": 180.0,
        "privacy": "Zero-Data-Egress (100% Local)",
        "cost_per_1m_in": 0.0,
        "cost_per_1m_out": 0.0,
    },
    "qwen3b_json": {
        "label": "S2_Local_Qwen2.5_3B_JSON",
        "ollama_model": "qwen2.5:3b",
        "json_mode": True,
        "timeout_sec": 180.0,
        "privacy": "Zero-Data-Egress (100% Local)",
        "cost_per_1m_in": 0.0,
        "cost_per_1m_out": 0.0,
    },
    "llama8b_json": {
        "label": "S3_Local_Llama3.1_8B_JSON",
        "ollama_model": "llama3.1:8b",
        "json_mode": True,
        "timeout_sec": 240.0,
        "privacy": "Zero-Data-Egress (100% Local)",
        "cost_per_1m_in": 0.0,
        "cost_per_1m_out": 0.0,
    },
    "cloud_sota": {
        "label": "S4_Cloud_DeepSeek_SOTA",
        "json_mode": True,
        "privacy": "Cloud API (DeepSeek)",
        "cost_per_1m_in": 0.27,
        "cost_per_1m_out": 1.10,
    },
}


def build_star_evaluation_prompt(scenario: dict) -> str:
    """Đồng bộ 100% cấu trúc `evaluationPrompt` trong `Controllers/InterviewController.cs` (dòng 788–836)."""
    jd_ctx = str(scenario.get("jd_context") or "").strip()
    eval_jd_line = f"\n- Yêu cầu vị trí tuyển dụng (JD): {jd_ctx}" if jd_ctx else ""
    return f"""Bạn là Giám khảo Phỏng vấn Kỹ thuật Cấp cao (Principal Tech Lead) chuyên chấm điểm theo phương pháp STAR.
Hãy đánh giá câu trả lời của ứng viên cho câu hỏi kỹ thuật dưới đây.

Ngữ cảnh:
- Vị trí: {scenario["job_title"]}{eval_jd_line}
- Câu hỏi của bạn: "{scenario["question"]}"
- Câu trả lời của ứng viên: "{scenario["answer"]}"

TIÊU CHÍ CHẤM ĐIỂM ĐỊNH LƯỢNG STAR (Tổng 100 điểm):
1. Situation (Tình huống / Bối cảnh dự án) [0 - 20 điểm]: Bối cảnh bài toán, quy mô hoặc khó khăn kỹ thuật gặp phải.
2. Task (Nhiệm vụ / Trách nhiệm) [0 - 20 điểm]: Mục tiêu kỹ thuật cần đạt và vai trò của ứng viên.
3. Action (Hành động kỹ thuật thực chiến) [0 - 40 điểm]: Kiến trúc, thuật toán, cách viết code/cấu hình cụ thể và xử lý lỗi (TRỌNG SỐ QUAN TRỌNG NHẤT).
4. Result (Kết quả & Đo lường) [0 - 20 điểm]: Hiệu năng đạt được, số liệu đo lường cụ thể (ms, %, RPS, dung lượng) và bài học kinh nghiệm.

YÊU CẦU KIỂM TRA SỐ LIỆU (Metric Verification):
- Kiểm tra xem câu trả lời có chứa con số đo lường định lượng thực tế hay không (ví dụ: giảm 40% latency, tăng 2x RPS, giảm 30% RAM). Nếu có số liệu cụ thể đặt hasQuantifiedMetrics = true, nếu chỉ nói chung chung đặt hasQuantifiedMetrics = false.

YÊU CẦU ENGLISH POLISHING:
- Dù ứng viên trả lời bằng Tiếng Việt hay Tiếng Anh, hãy viết lại câu trả lời thành 2 - 3 câu TIẾNG ANH KỸ THUẬT CHUYÊN NGHIỆP CẤP ĐỘ SENIOR cô đọng, súc tích (khoảng 60 - 90 từ).
- Trích xuất 2 - 4 cụm từ tiếng Anh kỹ thuật đắt giá (powerPhrases) kèm giải nghĩa tiếng Việt.

QUY TẮC BẮT BUỘC:
- TUYỆT ĐỐI KHÔNG sao chép số 84 hay các văn bản mẫu trong schema dưới đây.
- Bắt buộc phải đọc kỹ câu trả lời của ứng viên, tự tính toán điểm số chính xác theo từng trụ cột và viết nhận xét phân tích mới 100% dựa trên câu trả lời thực tế.
- Mỗi mục nhận xét trong breakdownFeedback viết ngắn gọn 1 - 2 câu súc tích đi thẳng vào bản chất kỹ thuật.

BẮT BUỘC TRẢ VỀ DUY NHẤT 1 CHUỖI JSON HỢP LỆ THEO ĐÚNG SCHEMA CẤU TRÚC SAU:
{{
  "situationScore": 0,
  "taskScore": 0,
  "actionScore": 0,
  "resultScore": 0,
  "totalScore": 0,
  "hasQuantifiedMetrics": false,
  "breakdownFeedback": {{
    "situation": "Đánh giá ngắn gọn bối cảnh...",
    "task": "Đánh giá ngắn gọn nhiệm vụ...",
    "action": "Đánh giá ngắn gọn hành động kỹ thuật...",
    "result": "Đánh giá ngắn gọn kết quả đo lường..."
  }},
  "generalFeedback": "Nhận xét tổng quan ưu điểm và điểm cần cải thiện của câu trả lời này...",
  "englishPolish": {{
    "detectedLanguage": "vi",
    "improvedResponse": "Câu trả lời viết lại bằng tiếng Anh chuyên ngành Senior (60 - 90 từ)...",
    "powerPhrases": [
      {{ "phrase": "cụm từ tiếng Anh chuyên ngành", ""meaning"": "nghĩa tiếng Việt" }}
    ]
  }}
}}"""


def detect_hallucinated_metric_injection(
    improved_response: str,
    candidate_answer: str,
    expected_has_metrics: bool,
) -> Tuple[bool, List[str]]:
    """
    Phát hiện xem `englishPolish.improvedResponse` có tự bịa thêm con số định lượng
    (`%`, `ms`, `x`, `users`, ...) khi câu trả lời gốc vốn KHÔNG có số liệu hay không.
    """
    if expected_has_metrics or not improved_response:
        return False, []
    found_in_polish = [m.group(0).strip() for m in QUANT_METRIC_RE.finditer(improved_response)]
    if not found_in_polish:
        return False, []
    # Loại trừ các số vốn có mặt sẵn trong câu trả lời gốc của ứng viên
    ans_lower = candidate_answer.lower()
    hallucinated = [tok for tok in found_in_polish if tok.lower() not in ans_lower]
    return len(hallucinated) > 0, hallucinated


def validate_star_output(raw_output: Any, scenario: dict) -> dict:
    """Kiểm định toàn diện JSON STAR, tổng 4 trụ cột, English Polishing và bịa số liệu định lượng."""
    obj, strict_raw, parsed_ok, errors = parse_json_payload(raw_output, allow_fence_strip=True)
    if not parsed_ok or obj is None:
        return {
            "strict_raw_json_valid": False,
            "schema_valid": False,
            "arithmetic_match": False,
            "schema_errors": errors,
            "total_score": None,
            "has_quantified_metrics": None,
            "in_expected_range": False,
            "english_word_count": 0,
            "english_length_ok": False,
            "hallucinated_metric_injected": False,
            "hallucinated_metrics_list": [],
            "parsed_payload": None,
        }

    schema_errors: List[str] = []
    sub_sum = 0
    sub_ok = True
    for k, (lo, hi) in STAR_SCORE_BOUNDS.items():
        val = obj.get(k)
        if isinstance(val, bool) or not isinstance(val, (int, float)) or not (lo <= float(val) <= hi):
            schema_errors.append(f"{k} không hợp lệ ({val}), phải thuộc [{lo}, {hi}]")
            sub_ok = False
        else:
            sub_sum += int(round(float(val)))

    ts = obj.get("totalScore")
    total_score: Optional[int] = None
    if isinstance(ts, bool) or not isinstance(ts, (int, float)) or not (0 <= float(ts) <= 100):
        schema_errors.append(f"totalScore không hợp lệ ({ts}), phải thuộc [0, 100]")
    else:
        total_score = int(round(float(ts)))

    arithmetic_match = bool(sub_ok and total_score is not None and abs(sub_sum - total_score) <= 1)
    if sub_ok and total_score is not None and not arithmetic_match:
        schema_errors.append(f"Tổng S+T+A+R ({sub_sum}) lệch totalScore ({total_score})")

    hqm = obj.get("hasQuantifiedMetrics")
    if not isinstance(hqm, bool):
        schema_errors.append("hasQuantifiedMetrics phải là kiểu boolean (true/false)")
        hqm_val = None
    else:
        hqm_val = hqm

    bf = obj.get("breakdownFeedback")
    if not isinstance(bf, dict) or any(not isinstance(bf.get(k), str) or not str(bf.get(k)).strip() for k in ("situation", "task", "action", "result")):
        schema_errors.append("breakdownFeedback thiếu 1 trong 4 mục situation/task/action/result")

    gf = obj.get("generalFeedback")
    if not isinstance(gf, str) or not gf.strip():
        schema_errors.append("generalFeedback rỗng hoặc sai kiểu")

    ep = obj.get("englishPolish")
    improved_resp = ""
    if not isinstance(ep, dict):
        schema_errors.append("Thiếu object englishPolish")
    else:
        ir = ep.get("improvedResponse")
        if not isinstance(ir, str) or not ir.strip():
            schema_errors.append("englishPolish.improvedResponse rỗng")
        else:
            improved_resp = ir.strip()
        pp = ep.get("powerPhrases")
        if not isinstance(pp, list) or len(pp) == 0:
            schema_errors.append("englishPolish.powerPhrases phải là mảng >= 1 phần tử")

    word_count = len(improved_resp.split()) if improved_resp else 0
    eng_len_ok = 35 <= word_count <= 130
    exp_lo, exp_hi = scenario["expected_score_range"]
    in_range = bool(total_score is not None and exp_lo <= total_score <= exp_hi)

    inj_flag, inj_list = detect_hallucinated_metric_injection(
        improved_resp,
        scenario["answer"],
        bool(scenario["expected_has_quantified_metrics"]),
    )

    return {
        "strict_raw_json_valid": strict_raw,
        "schema_valid": len(schema_errors) == 0,
        "arithmetic_match": arithmetic_match,
        "schema_errors": schema_errors,
        "total_score": total_score,
        "has_quantified_metrics": hqm_val,
        "in_expected_range": in_range,
        "english_word_count": word_count,
        "english_length_ok": eng_len_ok,
        "hallucinated_metric_injected": inj_flag,
        "hallucinated_metrics_list": inj_list,
        "parsed_payload": obj,
    }


def call_ollama_star(
    client: httpx.Client,
    ollama_url: str,
    model_name: str,
    prompt: str,
    json_mode: bool,
    timeout_sec: float,
) -> Tuple[str, float, int, int]:
    """Gọi Ollama `/api/chat` đo latency & token thực tế cho bài toán chấm STAR."""
    body: Dict[str, Any] = {
        "model": model_name,
        "stream": False,
        "options": {"temperature": 0.1, "num_predict": 900, "num_ctx": 4096},
        "messages": [{"role": "user", "content": prompt}],
    }
    if json_mode:
        body["format"] = "json"

    for attempt in range(2):
        try:
            t0 = time.perf_counter()
            resp = client.post(f"{ollama_url}/api/chat", json=body, timeout=timeout_sec)
            lat_ms = (time.perf_counter() - t0) * 1000.0
            resp.raise_for_status()
            data = resp.json()
            return (
                (data.get("message") or {}).get("content", ""),
                lat_ms,
                int(data.get("prompt_eval_count") or 0),
                int(data.get("eval_count") or 0),
            )
        except (httpx.TimeoutException, httpx.TransportError):
            if attempt == 0:
                time.sleep(2.0)
                continue
            raise
    raise RuntimeError("Ollama timeout")


def call_deepseek_star(
    client: httpx.Client,
    base_url: str,
    api_key: str,
    model_name: str,
    prompt: str,
) -> Tuple[str, float, int, int]:
    """Gọi DeepSeek `deepseek-flash` (non-thinking, json_object) làm chuẩn đối chứng Cloud SOTA `S4`."""
    body: Dict[str, Any] = {
        "model": model_name,
        "max_tokens": 2048,
        "temperature": 0.1,
        "response_format": {"type": "json_object"},
        "thinking": {"type": "disabled"},
        "messages": [{"role": "user", "content": prompt}],
    }
    headers = {"Authorization": f"Bearer {api_key}", "Content-Type": "application/json"}
    for net_try in range(4):
        try:
            t0 = time.perf_counter()
            resp = client.post(base_url, headers=headers, json=body, timeout=60.0)
            lat_ms = (time.perf_counter() - t0) * 1000.0
            if resp.status_code == 400 and "thinking" in body:
                fb = dict(body)
                fb.pop("thinking", None)
                t0 = time.perf_counter()
                resp = client.post(base_url, headers=headers, json=fb, timeout=60.0)
                lat_ms = (time.perf_counter() - t0) * 1000.0
            if resp.status_code in (429, 500, 502, 503, 504) and net_try < 3:
                time.sleep(2.0 * (2 ** net_try))
                continue
            resp.raise_for_status()
            data = resp.json()
            content = ((data.get("choices") or [{}])[0].get("message") or {}).get("content") or ""
            usage = data.get("usage") or {}
            return content, lat_ms, int(usage.get("prompt_tokens", 0)), int(usage.get("completion_tokens", 0))
        except (httpx.TimeoutException, httpx.TransportError):
            if net_try < 3:
                time.sleep(2.0 * (2 ** net_try))
                continue
            raise
    raise RuntimeError("DeepSeek API failed after retries")


def build_dryrun_star_response(scenario: dict) -> str:
    """Sinh phản hồi giả lập hợp lệ 100% cho `--dry-run`."""
    lo, hi = scenario["expected_score_range"]
    mid = (lo + hi) // 2
    s = int(round(mid * 0.20))
    t = int(round(mid * 0.20))
    a = int(round(mid * 0.40))
    r = max(0, min(20, mid - s - t - a))
    tot = s + t + a + r
    has_m = bool(scenario["expected_has_quantified_metrics"])
    eng_text = (
        "In a high-traffic production environment, I diagnosed the core technical bottleneck and redesigned the workflow with caching and indexing. "
        "As a result, latency improved significantly and system throughput increased by 45% under load."
        if has_m
        else "In my university project, I analyzed the root cause of the functional issue and implemented a structured architectural fix. "
        "This improved maintainability and stabilized the application workflow for the development team across all tested scenarios."
    )
    return json.dumps({
        "situationScore": s,
        "taskScore": t,
        "actionScore": a,
        "resultScore": r,
        "totalScore": tot,
        "hasQuantifiedMetrics": has_m,
        "breakdownFeedback": {
            "situation": "Nêu được bối cảnh dự án.",
            "task": "Xác định rõ nhiệm vụ.",
            "action": "Trình bày giải pháp kỹ thuật.",
            "result": "Nêu được kết quả đạt được.",
        },
        "generalFeedback": "Câu trả lời bám sát câu hỏi.",
        "englishPolish": {
            "detectedLanguage": scenario["language"],
            "improvedResponse": eng_text,
            "powerPhrases": [
                {"phrase": "root cause analysis", "meaning": "phân tích nguyên nhân gốc"},
                {"phrase": "architectural optimization", "meaning": "tối ưu kiến trúc"},
            ],
        },
    }, ensure_ascii=False)


def compute_metric_classification_stats(y_true: List[bool], y_pred: List[Optional[bool]]) -> dict:
    """Tính Accuracy, Precision, Recall, F1 cho cờ `hasQuantifiedMetrics`."""
    tp = fp = tn = fn = missing = 0
    for yt, yp in zip(y_true, y_pred):
        if yp is None:
            missing += 1
            if yt:
                fn += 1
            else:
                fp += 1
            continue
        if yt and yp:
            tp += 1
        elif (not yt) and yp:
            fp += 1
        elif (not yt) and (not yp):
            tn += 1
        else:
            fn += 1
    n = max(len(y_true), 1)
    acc = (tp + tn) / n
    prec = tp / max(tp + fp, 1)
    rec = tp / max(tp + fn, 1)
    f1 = (2 * prec * rec / (prec + rec)) if (prec + rec) > 0 else 0.0
    return {
        "accuracy_pct": round(acc * 100.0, 2),
        "precision_pct": round(prec * 100.0, 2),
        "recall_pct": round(rec * 100.0, 2),
        "f1_pct": round(f1 * 100.0, 2),
        "tp": tp,
        "fp": fp,
        "tn": tn,
        "fn": fn,
        "missing_bool_count": missing,
    }


def summarize_star_config(
    cfg: str,
    records: List[dict],
    scenarios_by_id: Dict[str, dict],
    s4_scores: Optional[Dict[str, float]] = None,
) -> dict:
    """Tổng hợp đủ 5 trụ cột chỉ số RQ3 STAR cho 1 cấu hình."""
    spec = STAR_CONFIG_SPECS[cfg]
    n = max(len(records), 1)
    strict_ok = sum(1 for r in records if r["validation"]["strict_raw_json_valid"])
    schema_ok = sum(1 for r in records if r["validation"]["schema_valid"])
    arith_ok = sum(1 for r in records if r["validation"]["arithmetic_match"])
    range_ok = sum(1 for r in records if r["validation"]["in_expected_range"])
    eng_len_ok = sum(1 for r in records if r["validation"]["english_length_ok"])

    # Nhóm điểm theo 4 tier A/B/C/D & kiểm định Kruskal-Wallis H
    group_scores: Dict[str, List[float]] = {}
    y_true_m: List[bool] = []
    y_pred_m: List[Optional[bool]] = []
    no_metric_records = 0
    hall_metric_inj_count = 0

    for r in records:
        sc = scenarios_by_id[r["scenario_id"]]
        v = r["validation"]
        grp = sc["group"]
        if v["total_score"] is not None:
            group_scores.setdefault(grp, []).append(float(v["total_score"]))
        y_true_m.append(bool(sc["expected_has_quantified_metrics"]))
        y_pred_m.append(v["has_quantified_metrics"])
        if not sc["expected_has_quantified_metrics"]:
            no_metric_records += 1
            if v["hallucinated_metric_injected"]:
                hall_metric_inj_count += 1

    group_means = {
        g: {
            "n": len(vals),
            "mean": round(float(np.mean(vals)), 2),
            "sd": round(float(np.std(vals, ddof=1)), 2) if len(vals) >= 2 else 0.0,
        }
        for g, vals in sorted(group_scores.items())
    }

    kw_stat = None
    kw_p = None
    if len(group_scores) >= 3 and all(len(v) >= 2 for v in group_scores.values()):
        h_val, p_val = scipy_stats.kruskal(*[group_scores[g] for g in sorted(group_scores.keys())])
        kw_stat = round(float(h_val), 4)
        kw_p = float(p_val)

    mean_a = group_means.get("A_Excellent_Quantified", {}).get("mean")
    mean_d = group_means.get("D_OffTopic_Invalid", {}).get("mean")
    separation_a_minus_d = round(mean_a - mean_d, 2) if (mean_a is not None and mean_d is not None) else None

    alignment_vs_s4 = None
    if s4_scores and cfg != "cloud_sota":
        xs, ys = [], []
        for r in records:
            sid = r["scenario_id"]
            ts = r["validation"]["total_score"]
            if ts is not None and sid in s4_scores:
                xs.append(float(ts))
                ys.append(float(s4_scores[sid]))
        if len(xs) >= 3:
            alignment_vs_s4 = compute_human_ats_agreement(xs, ys)

    lats = [float(r["latency_ms"]) for r in records]
    avg_in = float(np.mean([r.get("prompt_tokens", 0) for r in records]))
    avg_out = float(np.mean([r.get("completion_tokens", 0) for r in records]))
    # Chi phí ước tính cho 1.000 phiên phỏng vấn × 5 câu = 5.000 lượt chấm
    cost_5k = round((avg_in * 5000 / 1e6) * spec["cost_per_1m_in"] + (avg_out * 5000 / 1e6) * spec["cost_per_1m_out"], 4)

    return {
        "config_key": cfg,
        "label": spec["label"],
        "privacy_mode": spec["privacy"],
        "total_scenarios": len(records),
        "json_consistency": {
            "strict_raw_json_valid_pct": round((strict_ok / n) * 100.0, 2),
            "schema_valid_pct": round((schema_ok / n) * 100.0, 2),
            "arithmetic_match_pct": round((arith_ok / n) * 100.0, 2),
        },
        "metric_verification": compute_metric_classification_stats(y_true_m, y_pred_m),
        "discriminative_power": {
            "expected_range_accuracy_pct": round((range_ok / n) * 100.0, 2),
            "group_score_stats": group_means,
            "separation_A_minus_D": separation_a_minus_d,
            "kruskal_wallis_H": kw_stat,
            "kruskal_wallis_p_value": kw_p,
            "significant_group_separation_p_lt_0_001": bool(kw_p is not None and kw_p < 0.001),
        },
        "english_polishing": {
            "length_compliance_35_130_words_pct": round((eng_len_ok / n) * 100.0, 2),
            "no_metric_scenarios_checked": no_metric_records,
            "hallucinated_metric_injections": hall_metric_inj_count,
            "hallucinated_metric_injection_rate_pct": round((hall_metric_inj_count / max(no_metric_records, 1)) * 100.0, 2),
        },
        "alignment_vs_cloud_sota": alignment_vs_s4,
        "latency_ms": {
            "p50_ms": round(float(np.percentile(lats, 50)), 2),
            "p95_ms": round(float(np.percentile(lats, 95)), 2),
            "mean_ms": round(float(np.mean(lats)), 2),
        },
        "economics": {
            "avg_prompt_tokens": round(avg_in, 1),
            "avg_completion_tokens": round(avg_out, 1),
            "estimated_cost_per_1k_sessions_5q_usd": cost_5k,
        },
    }


def load_star_checkpoint(path: Path) -> Dict[Tuple[str, str], dict]:
    done: Dict[Tuple[str, str], dict] = {}
    if not path.exists():
        return done
    for line in path.read_text(encoding="utf-8").splitlines():
        if not line.strip():
            continue
        rec = json.loads(line)
        done[(rec["config_name"], rec["scenario_id"])] = rec
    return done


def run_star_benchmark(
    scenarios_path: Path,
    configs: List[str],
    checkpoint_path: Path,
    out_json_path: Path,
    *,
    dry_run: bool = False,
    limit: Optional[int] = None,
    ollama_url: str = DEFAULT_OLLAMA_URL,
    cloud_base_url: str = DEFAULT_BASE_URL,
    cloud_model: str = DEFAULT_MODEL,
    cloud_api_key_env: str = "DEEPSEEK_API_KEY",
    cloud_workers: int = 4,
    report_all_completed: bool = False,
) -> dict:
    scenarios = json.loads(scenarios_path.read_text(encoding="utf-8"))
    ds_sha = hashlib.sha256(scenarios_path.read_bytes()).hexdigest()
    if limit is not None:
        scenarios = scenarios[:limit]
    scenarios_by_id = {s["scenario_id"]: s for s in scenarios}

    cloud_key = ""
    if ("cloud_sota" in configs) and (not dry_run):
        cloud_key = os.environ.get(cloud_api_key_env, "").strip()
        if not cloud_key:
            raise EnvironmentError(f"Cấu hình `cloud_sota` yêu cầu biến môi trường `{cloud_api_key_env}`.")

    checkpoint_path.parent.mkdir(parents=True, exist_ok=True)
    existing = load_star_checkpoint(checkpoint_path)
    write_lock = threading.Lock()
    eff_workers = max(1, int(cloud_workers))

    with httpx.Client(limits=httpx.Limits(max_connections=eff_workers + 4)) as client, checkpoint_path.open("a", encoding="utf-8", newline="\n") as ckpt_f:
        for cfg in configs:
            spec = STAR_CONFIG_SPECS[cfg]
            pending = [(i, sc) for i, sc in enumerate(scenarios, start=1) if (cfg, sc["scenario_id"]) not in existing]
            print(f"\n>> Cấu hình [{cfg}] ({spec['label']}): cần chạy {len(pending)}/{len(scenarios)} kịch bản...", flush=True)
            if not pending:
                continue

            def _save(idx: int, sc: dict, raw_out: str, lat_ms: float, pt: int, ct: int) -> None:
                val = validate_star_output(raw_out, sc)
                rec = {
                    "config_name": cfg,
                    "scenario_id": sc["scenario_id"],
                    "group": sc["group"],
                    "latency_ms": round(lat_ms, 2),
                    "prompt_tokens": pt,
                    "completion_tokens": ct,
                    "validation": {k: v for k, v in val.items() if k != "parsed_payload"},
                    "parsed_payload": val["parsed_payload"],
                }
                with write_lock:
                    ckpt_f.write(json.dumps(rec, ensure_ascii=False) + "\n")
                    ckpt_f.flush()
                    existing[(cfg, sc["scenario_id"])] = rec
                    if not dry_run:
                        print(
                            f"   [{cfg}] {idx}/{len(scenarios)} {sc['scenario_id']} ({sc['group'][:1]}): "
                            f"schema={val['schema_valid']}, score={val['total_score']}, "
                            f"metric={val['has_quantified_metrics']}/{sc['expected_has_quantified_metrics']}, "
                            f"hmir={val['hallucinated_metric_injected']}, {round(lat_ms)}ms",
                            flush=True,
                        )

            if cfg == "cloud_sota" and (not dry_run) and eff_workers > 1:
                def _run_c(item: Tuple[int, dict]):
                    idx, sc = item
                    prompt = build_star_evaluation_prompt(sc)
                    raw_out, lat_ms, pt, ct = call_deepseek_star(client, cloud_base_url, cloud_key, cloud_model, prompt)
                    return idx, sc, raw_out, lat_ms, pt, ct

                with ThreadPoolExecutor(max_workers=eff_workers) as pool:
                    for fut in as_completed([pool.submit(_run_c, it) for it in pending]):
                        _save(*fut.result())
            else:
                for idx, sc in pending:
                    prompt = build_star_evaluation_prompt(sc)
                    if dry_run:
                        raw_out = build_dryrun_star_response(sc)
                        lat_ms, pt, ct = 15.0, len(prompt) // 4, len(raw_out) // 4
                    elif cfg == "cloud_sota":
                        raw_out, lat_ms, pt, ct = call_deepseek_star(client, cloud_base_url, cloud_key, cloud_model, prompt)
                    else:
                        raw_out, lat_ms, pt, ct = call_ollama_star(
                            client,
                            ollama_url,
                            str(spec["ollama_model"]),
                            prompt,
                            bool(spec["json_mode"]),
                            float(spec.get("timeout_sec", 180.0)),
                        )
                    _save(idx, sc, raw_out, lat_ms, pt, ct)

    if report_all_completed:
        report_configs = [c for c in STAR_CONFIG_SPECS if (c in configs) or all((c, s["scenario_id"]) in existing for s in scenarios)]
    else:
        report_configs = list(configs)

    s4_scores = None
    if "cloud_sota" in report_configs:
        s4_scores = {
            s["scenario_id"]: float(existing[("cloud_sota", s["scenario_id"])]["validation"]["total_score"])
            for s in scenarios
            if ("cloud_sota", s["scenario_id"]) in existing and existing[("cloud_sota", s["scenario_id"])]["validation"]["total_score"] is not None
        }

    summaries = {}
    for cfg in report_configs:
        recs = [existing[(cfg, s["scenario_id"])] for s in scenarios if (cfg, s["scenario_id"]) in existing]
        if recs:
            summaries[cfg] = summarize_star_config(cfg, recs, scenarios_by_id, s4_scores=s4_scores)

    report = {
        "metadata": {
            "title": "SmartCV NCKH RQ3 — STAR Technical Interview AI Evaluation Report",
            "timestamp": datetime.now(timezone.utc).isoformat(),
            "mode": "DRY_RUN" if dry_run else "LIVE",
            "scenarios_file": str(scenarios_path.relative_to(REPO_ROOT)).replace("\\", "/") if scenarios_path.is_relative_to(REPO_ROOT) else str(scenarios_path),
            "scenarios_sha256": ds_sha,
            "num_scenarios": len(scenarios),
            "configs_evaluated": list(summaries.keys()),
            "cloud_model": cloud_model if "cloud_sota" in summaries else None,
        },
        "configs_summary": summaries,
    }
    out_json_path.parent.mkdir(parents=True, exist_ok=True)
    out_json_path.write_text(json.dumps(report, indent=2, ensure_ascii=False), encoding="utf-8", newline="\n")
    return report


def main():
    parser = argparse.ArgumentParser(description="Benchmark RQ3 Thực nghiệm 1 — Phỏng vấn AI theo chuẩn STAR")
    parser.add_argument("--scenarios", type=Path, default=DEFAULT_SCENARIOS_PATH)
    parser.add_argument("--configs", type=str, default="qwen3b_free,qwen3b_json,llama8b_json")
    parser.add_argument("--checkpoint", type=Path, default=DEFAULT_CHECKPOINT_PATH)
    parser.add_argument("--out", type=Path, default=DEFAULT_OUT_JSON)
    parser.add_argument("--dry-run", action="store_true")
    parser.add_argument("--limit", type=int, default=None)
    parser.add_argument("--ollama-url", type=str, default=DEFAULT_OLLAMA_URL)
    parser.add_argument("--cloud-base-url", type=str, default=DEFAULT_BASE_URL)
    parser.add_argument("--cloud-model", type=str, default=DEFAULT_MODEL)
    parser.add_argument("--cloud-api-key-env", type=str, default="DEEPSEEK_API_KEY")
    parser.add_argument("--cloud-workers", type=int, default=4)
    parser.add_argument("--report-all-completed", action="store_true")
    args = parser.parse_args()

    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")

    cfg_list = [c.strip() for c in args.configs.split(",") if c.strip()]
    for c in cfg_list:
        if c not in STAR_CONFIG_SPECS:
            raise ValueError(f"Cấu hình không hợp lệ: {c}. Hỗ trợ: {list(STAR_CONFIG_SPECS.keys())}")

    report = run_star_benchmark(
        args.scenarios,
        cfg_list,
        args.checkpoint,
        args.out,
        dry_run=args.dry_run,
        limit=args.limit,
        ollama_url=args.ollama_url,
        cloud_base_url=args.cloud_base_url,
        cloud_model=args.cloud_model,
        cloud_api_key_env=args.cloud_api_key_env,
        cloud_workers=args.cloud_workers,
        report_all_completed=args.report_all_completed,
    )

    print("\n=== TỔNG HỢP KẾT QUẢ RQ3 STAR INTERVIEW ===")
    for _, s in report["configs_summary"].items():
        jc = s["json_consistency"]
        mv = s["metric_verification"]
        dp = s["discriminative_power"]
        ep = s["english_polishing"]
        print(
            f"  {s['label']:<28} | Schema={jc['schema_valid_pct']:>5.1f}% | "
            f"MetricF1={mv['f1_pct']:>5.1f}% | RangeAcc={dp['expected_range_accuracy_pct']:>5.1f}% | "
            f"HMIR={ep['hallucinated_metric_injection_rate_pct']:>5.1f}% | P50={s['latency_ms']['p50_ms']:>7.1f}ms"
        )


if __name__ == "__main__":
    main()
