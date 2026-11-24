"""
SMARTCV NCKH TUẦN 4 (RQ2) — Teacher Distillation sinh tập huấn luyện QLoRA `SmartCV-ATS-Train` (~400 mẫu)
qua DeepSeek API (hoặc bất kỳ OpenAI-compatible API nào) có bộ lọc Grounding chống bịa bằng chứng.

Nguyên tắc an toàn & tiết kiệm chi phí:
  1. Đọc API key từ biến môi trường `$env:DEEPSEEK_API_KEY` (TUYỆT ĐỐI không hardcode key).
  2. Lớp kiểm tra PII cuối cùng (egress guard) xác minh CV không chứa Email/SĐT thô trước khi gọi mạng.
  3. Hỗ trợ `--dry-run` (chạy kiểm thử toàn bộ luồng prompt/checkpoint/validator với 0 cuộc gọi API).
  4. Hỗ trợ `--limit 10` để test thử 10 mẫu thật (< $0.01) trước khi chạy toàn bộ 450 ứng viên.
  5. Checkpoint/Resume theo từng `pair_id` tại `Data/nckh/ats_v2/ats_train_raw_checkpoint.jsonl`
     để nếu ngắt kết nối chạy lại sẽ bỏ qua các mẫu đã gọi, không tốn tiền lặp lại.
  6. Tự động lọc bằng `ats_grounding_validator.validate_ats_sample` -> chỉ xuất mẫu 100% đạt Schema &
     Grounding vào `Data/nckh/ats_train_400_verified.jsonl` (định dạng ChatML sẵn sàng cho Unsloth/TRL QLoRA).

Ví dụ chạy thử 10 mẫu thật với DeepSeek:
  $env:DEEPSEEK_API_KEY="sk-..."
  AiMatchService\\venv\\Scripts\\python.exe tests/generate_ats_train_deepseek.py --limit 10
"""

import argparse
import hashlib
import json
import os
import re
import sys
import time
from datetime import datetime, timezone
from pathlib import Path
from typing import Dict, List, Optional, Tuple

import httpx  # pyrefly: ignore[missing-import]

REPO_ROOT = Path(__file__).resolve().parent.parent
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))

from tests.ats_grounding_validator import validate_ats_sample

DEFAULT_CANDIDATES = REPO_ROOT / "Data" / "nckh" / "ats_v2" / "ats_train_450_candidates.json"
DEFAULT_CHECKPOINT = REPO_ROOT / "Data" / "nckh" / "ats_v2" / "ats_train_raw_checkpoint.jsonl"
DEFAULT_OUT_JSONL = REPO_ROOT / "Data" / "nckh" / "ats_train_400_verified.jsonl"
DEFAULT_REPORT = REPO_ROOT / "tests" / "ats_train_generation_report.json"

DEFAULT_BASE_URL = "https://api.deepseek.com/chat/completions"
DEFAULT_MODEL = "deepseek-chat"

# Lớp kiểm tra bảo mật PII cuối cùng trước khi dữ liệu rời máy lên Cloud API
RAW_EMAIL_RE = re.compile(r"\b[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}\b")
RAW_PHONE_RE = re.compile(r"(?<!\d)(?:\+84|0)(?:[\s.\-]?\d){8,10}(?!\d)")

SYSTEM_PROMPT_ATS = """Bạn là hệ thống đánh giá mức độ phù hợp hồ sơ ATS (Applicant Tracking System) chuẩn khoa học của SmartCV.
Hãy chấm điểm cặp CV ứng viên (đã ẩn danh PII) và Tin tuyển dụng (JD) theo đúng Rubric 4 tiêu chí (tổng 100 điểm):
- hard_skills_40 (0..40): Mức độ đáp ứng kỹ năng kỹ thuật cốt lõi bắt buộc trong JD.
- experience_projects_30 (0..30): Mức độ chứng minh kỹ năng qua dự án thực tế / kinh nghiệm làm việc.
- role_seniority_fit_20 (0..20): Độ tương thích vai trò (Frontend/Backend/Mobile/AI/QA/DevOps/BA) và số năm kinh nghiệm.
- presentation_evidence_10 (0..10): Mức độ rõ ràng, có số liệu/bằng chứng cụ thể trong CV.

QUY TẮC BẮT BUỘC:
1. Chỉ trả về DUY NHẤT 1 JSON hợp lệ, KHÔNG kèm chữ giải thích hay Markdown fence bên ngoài.
2. Tổng 4 tiêu chí trong sub_scores PHẢI bằng match_score (sai số tối đa 0-1 điểm).
3. Với mỗi mục trong matched_skills, trường `evidence_quote` PHẢI là trích đoạn NGUYÊN VĂN (exact substring) sao chép trực tiếp từ văn bản CV được cung cấp — TUYỆT ĐỐI KHÔNG tự viết lại hay bịa kỹ năng không có trong CV.
4. `recommendation` chỉ được nhận 1 trong 3 giá trị: "Strong Fit" (>=75), "Potential Fit" (45-74), "Weak Fit" (<45).

Định dạng JSON bắt buộc:
{
  "match_score": 0,
  "sub_scores": {
    "hard_skills_40": 0,
    "experience_projects_30": 0,
    "role_seniority_fit_20": 0,
    "presentation_evidence_10": 0
  },
  "matched_skills": [
    {"skill": "Tên kỹ năng", "evidence_quote": "trích nguyên văn từ CV"}
  ],
  "missing_skills": ["Kỹ năng JD yêu cầu nhưng CV thiếu"],
  "strengths": ["Điểm mạnh bám sát bằng chứng trong CV"],
  "gaps_and_suggestions": ["Điểm thiếu hụt và gợi ý cải thiện cụ thể"],
  "recommendation": "Strong Fit | Potential Fit | Weak Fit"
}"""


def build_user_prompt(cv_text: str, jd_text: str) -> str:
    return (
        "Hãy đánh giá cặp CV và JD dưới đây và trả về đúng JSON Schema yêu cầu.\n\n"
        f"=== HỒ SƠ ỨNG VIÊN (CV ĐÃ ẨN DANH PII) ===\n{cv_text[:2800]}\n\n"
        f"=== TIN TUYỂN DỤNG (JD) ===\n{jd_text[:1800]}"
    )


def assert_no_raw_pii_before_egress(cv_text: str, pair_id: str) -> None:
    """Chặn tuyệt đối việc gửi văn bản còn chứa Email hoặc SĐT thô ra Cloud API."""
    if RAW_EMAIL_RE.search(cv_text):
        raise RuntimeError(f"CHẶN BẢO MẬT ({pair_id}): Phát hiện Email thô trong CV trước khi gửi API!")
    if RAW_PHONE_RE.search(cv_text):
        raise RuntimeError(f"CHẶN BẢO MẬT ({pair_id}): Phát hiện SĐT thô trong CV trước khi gửi API!")


def build_synthetic_dryrun_response(pair: dict) -> str:
    """Tạo phản hồi giả lập hợp lệ 100% cho chế độ --dry-run (0 gọi mạng) dựa trên bằng chứng thực trong CV."""
    cv_text = pair["cv_text"]
    lines = [ln.strip() for ln in cv_text.splitlines() if len(ln.strip()) >= 12 and not ln.strip().startswith("[")]
    quote = lines[0][:120] if lines else cv_text[:80]
    score = int(max(10, min(95, pair.get("rule_based_ats_score", 55))))
    hs = int(round(score * 0.40))
    ex = int(round(score * 0.30))
    rs = int(round(score * 0.20))
    pr = max(0, min(10, score - hs - ex - rs))
    total = hs + ex + rs + pr
    rec = "Strong Fit" if total >= 75 else ("Potential Fit" if total >= 45 else "Weak Fit")

    # Lấy 1 từ có thật trong dòng trích dẫn làm kỹ năng mẫu cho dry-run
    matched = []
    for candidate_sk in ("Python", "Java", "C#", "JavaScript", "React", "SQL", "Docker", "Git", "HTML", "CSS", "Node.js", "Flutter"):
        if candidate_sk.lower() in cv_text.lower():
            # Tìm đúng dòng chứa kỹ năng đó để quote là exact substring
            q_line = next((ln.strip()[:140] for ln in cv_text.splitlines() if candidate_sk.lower() in ln.lower()), quote)
            matched.append({"skill": candidate_sk, "evidence_quote": q_line})
            if len(matched) >= 2:
                break

    payload = {
        "match_score": total,
        "sub_scores": {
            "hard_skills_40": hs,
            "experience_projects_30": ex,
            "role_seniority_fit_20": rs,
            "presentation_evidence_10": pr,
        },
        "matched_skills": matched,
        "missing_skills": ["Kubernetes"],
        "strengths": ["Hồ sơ trình bày có cấu trúc và nêu rõ công nghệ sử dụng."],
        "gaps_and_suggestions": ["Bổ sung thêm số liệu định lượng kết quả dự án."],
        "recommendation": rec,
    }
    return json.dumps(payload, ensure_ascii=False)


def call_teacher_api(
    client: httpx.Client,
    base_url: str,
    api_key: str,
    model_name: str,
    user_prompt: str,
    retry_feedback: Optional[str] = None,
) -> Tuple[str, int, int]:
    """Gọi OpenAI-compatible Chat Completions (DeepSeek / Grok / Groq) với response_format=json_object."""
    messages = [
        {"role": "system", "content": SYSTEM_PROMPT_ATS},
        {"role": "user", "content": user_prompt},
    ]
    if retry_feedback:
        messages.append({"role": "user", "content": f"Lần trước đầu ra bị lỗi kiểm định: {retry_feedback}. Hãy trả lại đúng JSON chuẩn và đảm bảo evidence_quote chép nguyên văn từ CV."})

    resp = client.post(
        base_url,
        headers={
            "Authorization": f"Bearer {api_key}",
            "Content-Type": "application/json",
        },
        json={
            "model": model_name,
            "temperature": 0.2,
            "max_tokens": 1000,
            "response_format": {"type": "json_object"},
            "messages": messages,
        },
        timeout=60.0,
    )
    resp.raise_for_status()
    data = resp.json()
    content = data["choices"][0]["message"]["content"]
    usage = data.get("usage") or {}
    return content, int(usage.get("prompt_tokens", 0)), int(usage.get("completion_tokens", 0))


def load_checkpoint(path: Path) -> Dict[str, dict]:
    done: Dict[str, dict] = {}
    if not path.exists():
        return done
    for line in path.read_text(encoding="utf-8").splitlines():
        if not line.strip():
            continue
        rec = json.loads(line)
        done[rec["pair_id"]] = rec
    return done


def run_generation(
    candidates_path: Path,
    checkpoint_path: Path,
    out_jsonl_path: Path,
    report_path: Path,
    *,
    dry_run: bool = False,
    limit: Optional[int] = None,
    target_valid: int = 400,
    base_url: str = DEFAULT_BASE_URL,
    model_name: str = DEFAULT_MODEL,
    api_key_env: str = "DEEPSEEK_API_KEY",
    max_retries: int = 1,
) -> dict:
    candidates = json.loads(candidates_path.read_text(encoding="utf-8"))
    if limit is not None:
        candidates = candidates[:limit]

    api_key = ""
    if not dry_run:
        api_key = os.environ.get(api_key_env, "").strip()
        if not api_key:
            raise EnvironmentError(
                f"Chưa thiết lập biến môi trường `{api_key_env}`. "
                f"Hãy chạy `$env:{api_key_env}='sk-...'` rồi chạy lại (hoặc dùng `--dry-run` để kiểm thử cục bộ)."
            )

    checkpoint_path.parent.mkdir(parents=True, exist_ok=True)
    existing = load_checkpoint(checkpoint_path)

    total_prompt_tokens = 0
    total_completion_tokens = 0
    newly_called = 0
    valid_records: List[dict] = []

    with httpx.Client() as client, checkpoint_path.open("a", encoding="utf-8", newline="\n") as ckpt_file:
        for pair in candidates:
            pid = pair["pair_id"]
            if pid in existing:
                rec = existing[pid]
                if rec.get("validation", {}).get("overall_passed"):
                    valid_records.append(rec)
                continue

            if len(valid_records) >= target_valid:
                break

            assert_no_raw_pii_before_egress(pair["cv_text"], pid)
            user_prompt = build_user_prompt(pair["cv_text"], pair["jd_text"])

            attempt = 0
            retry_feedback = None
            last_raw = ""
            last_val = {}
            p_tok = 0
            c_tok = 0

            while attempt <= max_retries:
                attempt += 1
                if dry_run:
                    raw_out = build_synthetic_dryrun_response(pair)
                    pt, ct = len(user_prompt) // 4, len(raw_out) // 4
                else:
                    raw_out, pt, ct = call_teacher_api(client, base_url, api_key, model_name, user_prompt, retry_feedback)
                    time.sleep(0.15)

                p_tok += pt
                c_tok += ct
                newly_called += 1
                last_raw = raw_out
                last_val = validate_ats_sample(raw_out, pair["cv_text"])
                if last_val["overall_passed"]:
                    break
                retry_feedback = "; ".join(last_val["schema_errors"][:3]) or f"{len(last_val['ungrounded_details'])} evidence_quote không khớp văn bản CV"

            total_prompt_tokens += p_tok
            total_completion_tokens += c_tok

            record = {
                "pair_id": pid,
                "cv_id": pair["cv_id"],
                "jd_id": pair["jd_id"],
                "sampling_bucket": pair.get("sampling_bucket"),
                "model_name": "DRY_RUN_SYNTHETIC" if dry_run else model_name,
                "attempts": attempt,
                "prompt_tokens": p_tok,
                "completion_tokens": c_tok,
                "user_prompt": user_prompt,
                "raw_output": last_raw,
                "validation": {
                    "overall_passed": last_val["overall_passed"],
                    "strict_raw_json_valid": last_val["strict_raw_json_valid"],
                    "schema_valid": last_val["schema_valid"],
                    "grounding_passed": last_val["grounding_passed"],
                    "hallucination_rate_pct": last_val["hallucination_rate_pct"],
                    "schema_errors": last_val["schema_errors"],
                    "ungrounded_count": len(last_val["ungrounded_details"]),
                },
                "parsed_payload": last_val["parsed_payload"],
            }
            ckpt_file.write(json.dumps(record, ensure_ascii=False) + "\n")
            ckpt_file.flush()
            existing[pid] = record
            if record["validation"]["overall_passed"]:
                valid_records.append(record)

    # Xuất tập huấn luyện ChatML chuẩn cho QLoRA Unsloth / TRL SFTTrainer
    out_jsonl_path.parent.mkdir(parents=True, exist_ok=True)
    with out_jsonl_path.open("w", encoding="utf-8", newline="\n") as out_f:
        for rec in valid_records:
            chatml = {
                "pair_id": rec["pair_id"],
                "cv_id": rec["cv_id"],
                "jd_id": rec["jd_id"],
                "messages": [
                    {"role": "system", "content": SYSTEM_PROMPT_ATS},
                    {"role": "user", "content": rec["user_prompt"]},
                    {"role": "assistant", "content": json.dumps(rec["parsed_payload"], ensure_ascii=False)},
                ],
            }
            out_f.write(json.dumps(chatml, ensure_ascii=False) + "\n")

    all_recs = [existing[p["pair_id"]] for p in candidates if p["pair_id"] in existing]
    n_proc = max(len(all_recs), 1)
    n_schema_ok = sum(1 for r in all_recs if r["validation"]["schema_valid"])
    n_ground_ok = sum(1 for r in all_recs if r["validation"]["grounding_passed"])
    n_overall_ok = sum(1 for r in all_recs if r["validation"]["overall_passed"])

    # Ước tính chi phí tham khảo DeepSeek (~$0.27/1M input, ~$1.10/1M output)
    est_cost_usd = round((total_prompt_tokens / 1_000_000) * 0.27 + (total_completion_tokens / 1_000_000) * 1.10, 5)

    report = {
        "title": "SmartCV NCKH RQ2 — ATS Train Teacher Distillation & Grounding Filter Report",
        "timestamp": datetime.now(timezone.utc).isoformat(),
        "mode": "DRY_RUN" if dry_run else "LIVE_API",
        "model_name": "DRY_RUN_SYNTHETIC" if dry_run else model_name,
        "processed_pairs": len(all_recs),
        "newly_called_requests": newly_called,
        "schema_pass_count": n_schema_ok,
        "schema_pass_rate_pct": round((n_schema_ok / n_proc) * 100.0, 2),
        "grounding_pass_count": n_ground_ok,
        "grounding_pass_rate_pct": round((n_ground_ok / n_proc) * 100.0, 2),
        "verified_train_samples_exported": n_overall_ok,
        "output_jsonl_file": str(out_jsonl_path),
        "output_jsonl_sha256": hashlib.sha256(out_jsonl_path.read_bytes()).hexdigest(),
        "new_run_prompt_tokens": total_prompt_tokens,
        "new_run_completion_tokens": total_completion_tokens,
        "estimated_new_run_cost_usd": 0.0 if dry_run else est_cost_usd,
    }
    report_path.write_text(json.dumps(report, indent=2, ensure_ascii=False), encoding="utf-8", newline="\n")
    return report


def main():
    parser = argparse.ArgumentParser(description="Sinh tập SmartCV-ATS-Train (~400 mẫu) qua DeepSeek API + Grounding Filter")
    parser.add_argument("--candidates", type=Path, default=DEFAULT_CANDIDATES)
    parser.add_argument("--checkpoint", type=Path, default=DEFAULT_CHECKPOINT)
    parser.add_argument("--out-jsonl", type=Path, default=DEFAULT_OUT_JSONL)
    parser.add_argument("--out-report", type=Path, default=DEFAULT_REPORT)
    parser.add_argument("--dry-run", action="store_true", help="Chạy thử cục bộ 0 gọi API để kiểm thử pipeline")
    parser.add_argument("--limit", type=int, default=None, help="Giới hạn số cặp xử lý (vd: --limit 10 để test pilot)")
    parser.add_argument("--target-valid", type=int, default=400, help="Số mẫu hợp lệ mục tiêu (mặc định 400)")
    parser.add_argument("--base-url", type=str, default=DEFAULT_BASE_URL)
    parser.add_argument("--model", type=str, default=DEFAULT_MODEL)
    parser.add_argument("--api-key-env", type=str, default="DEEPSEEK_API_KEY")
    args = parser.parse_args()

    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")

    report = run_generation(
        args.candidates,
        args.checkpoint,
        args.out_jsonl,
        args.out_report,
        dry_run=args.dry_run,
        limit=args.limit,
        target_valid=args.target_valid,
        base_url=args.base_url,
        model_name=args.model,
        api_key_env=args.api_key_env,
    )
    print(json.dumps(report, indent=2, ensure_ascii=False))


if __name__ == "__main__":
    main()
