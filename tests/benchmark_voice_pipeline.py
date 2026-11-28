"""
SMARTCV NCKH TUẦN 6 (Thực nghiệm 2 / RQ3) — Benchmark Voice AI Hybrid Pipeline:
  1. Speech-to-Text (`faster-whisper base`, `int8`, 8 threads CPU, đồng bộ `AiMatchService/main.py`):
     - Đo WER (Word Error Rate), CER (Character Error Rate), Technical Term Recall (%) và RTF (Real-Time Factor)
       trên 15 mẫu âm thanh WAV PCM 16kHz Mono thuộc 3 nhóm: Tiếng Việt thuần (5), Việt–Anh Code-switching (5), Tiếng Anh (5).
     - Đối chứng `V1_Baseline_Production` vs `V2_TechDomain_InitialPrompt` (cùng model, 0 tốn thêm RAM).
  2. Text-to-Speech (`edge-tts` + SHA-256 Disk Cache):
     - Đo độ trễ Cache Miss (gọi tổng hợp giọng nói) vs Cache Hit (đọc cache đĩa) và hệ số tăng tốc.
"""

import argparse
import asyncio
import hashlib
import io
import json
import re
import sys
import time
import wave
from datetime import datetime, timezone
from pathlib import Path
from typing import Any, Dict, List, Optional, Tuple

import av  # pyrefly: ignore[missing-import]
import edge_tts  # pyrefly: ignore[missing-import]
import numpy as np  # pyrefly: ignore[missing-import]
import soundfile as sf  # pyrefly: ignore[missing-import]
from faster_whisper import WhisperModel  # pyrefly: ignore[missing-import]

REPO_ROOT = Path(__file__).resolve().parent.parent
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))

DEFAULT_AUDIO_DIR = REPO_ROOT / "Data" / "nckh" / "voice_v2"
DEFAULT_OUT_JSON = REPO_ROOT / "tests" / "results_rq3_voice.json"

TECH_INITIAL_PROMPT = (
    "ASP.NET Core, Entity Framework, SQL Server, PostgreSQL, Redis, Docker, Kubernetes, "
    "Kafka, ReactJS, TypeScript, Vue, Python, FastAPI, GitHub Actions, CI/CD, JWT, RESTful API, Microservices."
)

VOICE_SAMPLES_15: List[Dict[str, Any]] = [
    # Nhóm 1: Tiếng Việt thuần (5 mẫu)
    {
        "sample_id": "VOICE-VN-01",
        "group": "VN_Pure",
        "language": "vi",
        "tts_voice": "vi-VN-HoaiMyNeural",
        "tech_terms": [],
        "text": "Trong đồ án tốt nghiệp vừa qua, em đảm nhận vai trò trưởng nhóm phân tích yêu cầu và thiết kế cơ sở dữ liệu cho hệ thống quản lý tuyển dụng.",
    },
    {
        "sample_id": "VOICE-VN-02",
        "group": "VN_Pure",
        "language": "vi",
        "tts_voice": "vi-VN-NamMinhNeural",
        "tech_terms": [],
        "text": "Khi khách hàng thay đổi quy trình duyệt hồ sơ sát ngày nghiệm thu, em đã tổ chức họp nhanh để thống nhất lại phạm vi công việc.",
    },
    {
        "sample_id": "VOICE-VN-03",
        "group": "VN_Pure",
        "language": "vi",
        "tts_voice": "vi-VN-HoaiMyNeural",
        "tech_terms": [],
        "text": "Em luôn ưu tiên kiểm tra kỹ dữ liệu đầu vào và viết tài liệu hướng dẫn rõ ràng để các thành viên khác dễ dàng bảo trì.",
    },
    {
        "sample_id": "VOICE-VN-04",
        "group": "VN_Pure",
        "language": "vi",
        "tts_voice": "vi-VN-NamMinhNeural",
        "tech_terms": [],
        "text": "Điểm mạnh lớn nhất của em là khả năng tự học nhanh công nghệ mới và bình tĩnh xử lý sự cố khi hệ thống gặp tải cao.",
    },
    {
        "sample_id": "VOICE-VN-05",
        "group": "VN_Pure",
        "language": "vi",
        "tts_voice": "vi-VN-HoaiMyNeural",
        "tech_terms": [],
        "text": "Sau khi tối ưu lại luồng xử lý chính, thời gian chờ phản hồi của người dùng đã giảm xuống đáng kể và ổn định hơn trước.",
    },
    # Nhóm 2: Tiếng Việt pha thuật ngữ kỹ thuật Anh (Code-switching - 5 mẫu)
    {
        "sample_id": "VOICE-CS-01",
        "group": "VN_CodeSwitch",
        "language": "vi",
        "tts_voice": "vi-VN-NamMinhNeural",
        "tech_terms": ["ASP.NET Core", "SQL Server", "Redis", "Entity Framework"],
        "text": "Em xây dựng backend bằng ASP.NET Core kết hợp Entity Framework với SQL Server và dùng Redis để lưu bộ nhớ đệm.",
    },
    {
        "sample_id": "VOICE-CS-02",
        "group": "VN_CodeSwitch",
        "language": "vi",
        "tts_voice": "vi-VN-HoaiMyNeural",
        "tech_terms": ["Docker", "GitHub Actions", "CI/CD"],
        "text": "Nhóm em đóng gói toàn bộ dịch vụ bằng Docker và thiết lập quy trình CI/CD tự động thông qua GitHub Actions.",
    },
    {
        "sample_id": "VOICE-CS-03",
        "group": "VN_CodeSwitch",
        "language": "vi",
        "tts_voice": "vi-VN-NamMinhNeural",
        "tech_terms": ["RESTful API", "JWT", "PostgreSQL"],
        "text": "Hệ thống cung cấp RESTful API có xác thực bằng JWT token và lưu trữ dữ liệu chính trên cơ sở dữ liệu PostgreSQL.",
    },
    {
        "sample_id": "VOICE-CS-04",
        "group": "VN_CodeSwitch",
        "language": "vi",
        "tts_voice": "vi-VN-HoaiMyNeural",
        "tech_terms": ["ReactJS", "TypeScript", "Python", "FastAPI"],
        "text": "Giao diện người dùng viết bằng ReactJS và TypeScript kết nối trực tiếp tới dịch vụ trí tuệ nhân tạo Python FastAPI.",
    },
    {
        "sample_id": "VOICE-CS-05",
        "group": "VN_CodeSwitch",
        "language": "vi",
        "tts_voice": "vi-VN-NamMinhNeural",
        "tech_terms": ["Kafka", "Kubernetes", "Microservices"],
        "text": "Để tách luồng gửi thông báo bất đồng bộ trong kiến trúc Microservices, tụi em sử dụng Kafka và triển khai trên Kubernetes.",
    },
    # Nhóm 3: Tiếng Anh phỏng vấn kỹ thuật (5 mẫu)
    {
        "sample_id": "VOICE-EN-01",
        "group": "EN_Tech",
        "language": "en",
        "tts_voice": "en-US-JennyNeural",
        "tech_terms": ["SQL Server", "Redis", "latency"],
        "text": "We added a composite index in SQL Server and introduced Redis caching, which reduced API latency significantly.",
    },
    {
        "sample_id": "VOICE-EN-02",
        "group": "EN_Tech",
        "language": "en",
        "tts_voice": "en-US-GuyNeural",
        "tech_terms": ["Docker", "Kubernetes", "deployment"],
        "text": "By using multi-stage Docker builds, we reduced container size and automated zero-downtime deployment on Kubernetes.",
    },
    {
        "sample_id": "VOICE-EN-03",
        "group": "EN_Tech",
        "language": "en",
        "tts_voice": "en-US-JennyNeural",
        "tech_terms": ["React", "TypeScript", "virtualization"],
        "text": "In our React and TypeScript dashboard, I applied list virtualization and code splitting to eliminate frame drops.",
    },
    {
        "sample_id": "VOICE-EN-04",
        "group": "EN_Tech",
        "language": "en",
        "tts_voice": "en-US-GuyNeural",
        "tech_terms": ["Python", "FastAPI", "embeddings"],
        "text": "Our Python FastAPI service precomputes normalized vector embeddings in memory to keep semantic search fast.",
    },
    {
        "sample_id": "VOICE-EN-05",
        "group": "EN_Tech",
        "language": "en",
        "tts_voice": "en-US-JennyNeural",
        "tech_terms": ["Kafka", "idempotency", "dead letter"],
        "text": "To prevent duplicate payments, we implemented idempotency keys in Redis and routed failed Kafka events to a dead letter topic.",
    },
]


def normalize_for_wer(text: str) -> str:
    """Chuẩn hóa văn bản về chữ thường, tách dấu gạch/chấm thành khoảng trắng để tính WER/CER công bằng."""
    s = (text or "").lower().strip()
    s = re.sub(r"[,.;:!?\"'()\[\]{}\-/]+", " ", s)
    s = re.sub(r"\s+", " ", s).strip()
    return s


def levenshtein_distance(seq_a: List[str] | str, seq_b: List[str] | str) -> int:
    """Tính khoảng cách Levenshtein chuẩn (hỗ trợ cả list từ cho WER lẫn chuỗi ký tự cho CER)."""
    m, n = len(seq_a), len(seq_b)
    if m == 0:
        return n
    if n == 0:
        return m
    prev = list(range(n + 1))
    for i in range(1, m + 1):
        curr = [i] + [0] * n
        ca = seq_a[i - 1]
        for j in range(1, n + 1):
            cost = 0 if ca == seq_b[j - 1] else 1
            curr[j] = min(prev[j] + 1, curr[j - 1] + 1, prev[j - 1] + cost)
        prev = curr
    return prev[n]


def compute_wer_cer(reference: str, hypothesis: str) -> Tuple[float, float]:
    """Trả về (WER %, CER %) chuẩn hóa trong [0, 100+]."""
    ref_norm = normalize_for_wer(reference)
    hyp_norm = normalize_for_wer(hypothesis)

    ref_words = ref_norm.split()
    hyp_words = hyp_norm.split()
    wer = (levenshtein_distance(ref_words, hyp_words) / max(len(ref_words), 1)) * 100.0

    ref_chars = ref_norm.replace(" ", "")
    hyp_chars = hyp_norm.replace(" ", "")
    cer = (levenshtein_distance(ref_chars, hyp_chars) / max(len(ref_chars), 1)) * 100.0
    return round(wer, 2), round(cer, 2)


def compute_tech_term_recall(tech_terms: List[str], hypothesis: str) -> Tuple[int, int]:
    """Đếm số thuật ngữ kỹ thuật mục tiêu xuất hiện đúng trong bản phiên âm."""
    if not tech_terms:
        return 0, 0
    hyp_norm = normalize_for_wer(hypothesis).replace(" ", "")
    matched = 0
    for term in tech_terms:
        t_norm = normalize_for_wer(term).replace(" ", "")
        if t_norm and t_norm in hyp_norm:
            matched += 1
    return matched, len(tech_terms)


def decode_mp3_bytes_to_wav16k(mp3_bytes: bytes, wav_path: Path) -> float:
    """Giải mã MP3 từ Edge-TTS bằng PyAV sang chuẩn WAV PCM 16kHz Mono đúng như Web Client."""
    resampler = av.AudioResampler(format="s16", layout="mono", rate=16000)
    chunks: List[np.ndarray] = []
    with av.open(io.BytesIO(mp3_bytes), format="mp3") as container:
        for frame in container.decode(audio=0):
            for out_frame in resampler.resample(frame):
                arr = out_frame.to_ndarray()
                chunks.append(arr.reshape(-1))
        for out_frame in resampler.resample(None):
            arr = out_frame.to_ndarray()
            chunks.append(arr.reshape(-1))

    pcm = np.concatenate(chunks) if chunks else np.zeros(0, dtype=np.int16)
    wav_path.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(wav_path), "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(16000)
        wf.writeframes(pcm.astype(np.int16).tobytes())
    return len(pcm) / 16000.0


async def synthesize_edge_tts_mp3(text: str, voice: str) -> bytes:
    """Gọi Edge-TTS tổng hợp MP3 bytes (giống logic `/api/speech/tts` trong `AiMatchService/main.py`)."""
    communicate = edge_tts.Communicate(text, voice, rate="+0%")
    buf = io.BytesIO()
    async for chunk in communicate.stream():
        if chunk["type"] == "audio":
            buf.write(chunk["data"])
    return buf.getvalue()


def run_voice_benchmark(
    audio_dir: Path,
    out_json_path: Path,
    *,
    dry_run: bool = False,
) -> dict:
    """Chạy trọn bộ Thực nghiệm 2: TTS Cache Miss/Hit + Faster-Whisper STT V1 vs V2 trên 15 mẫu."""
    audio_dir.mkdir(parents=True, exist_ok=True)
    tts_cache_dir = audio_dir / "tts_cache"
    tts_cache_dir.mkdir(parents=True, exist_ok=True)

    # 1. Tổng hợp 15 mẫu âm thanh WAV 16kHz & đo TTS Cache Miss vs Cache Hit
    tts_miss_ms: List[float] = []
    tts_hit_ms: List[float] = []
    sample_audio_meta: Dict[str, dict] = {}

    for sc in VOICE_SAMPLES_15:
        sid = sc["sample_id"]
        wav_path = audio_dir / f"{sid}.wav"
        cache_key = hashlib.sha256(f"{sc['tts_voice']}|+0%|{sc['text']}".encode("utf-8")).hexdigest()
        mp3_cache = tts_cache_dir / f"{cache_key}.mp3"

        if dry_run:
            dur = 4.0
            pcm = np.zeros(int(16000 * dur), dtype=np.int16)
            with wave.open(str(wav_path), "wb") as wf:
                wf.setnchannels(1)
                wf.setsampwidth(2)
                wf.setframerate(16000)
                wf.writeframes(pcm.tobytes())
            tts_miss_ms.append(320.0)
            tts_hit_ms.append(1.5)
        else:
            t0 = time.perf_counter()
            mp3_bytes = asyncio.run(synthesize_edge_tts_mp3(sc["text"], sc["tts_voice"]))
            miss_lat = (time.perf_counter() - t0) * 1000.0
            mp3_cache.write_bytes(mp3_bytes)
            tts_miss_ms.append(miss_lat)

            t1 = time.perf_counter()
            _ = mp3_cache.read_bytes()
            hit_lat = (time.perf_counter() - t1) * 1000.0
            tts_hit_ms.append(hit_lat)

            dur = decode_mp3_bytes_to_wav16k(mp3_bytes, wav_path)

        sample_audio_meta[sid] = {"wav_path": wav_path, "duration_sec": round(dur, 2)}

    # 2. Chạy Faster-Whisper `base int8` CPU (8 threads) cho V1 (Baseline) và V2 (+Tech Initial Prompt)
    w_model = None
    model_load_ms = 0.0
    if not dry_run:
        t_load = time.perf_counter()
        w_model = WhisperModel("base", device="cpu", compute_type="int8", cpu_threads=8)
        model_load_ms = round((time.perf_counter() - t_load) * 1000.0, 2)

    stt_configs = [
        ("V1_Whisper_Base_Production", None),
        ("V2_Whisper_Base_TechPrompt", TECH_INITIAL_PROMPT),
    ]
    stt_results: Dict[str, Any] = {}

    for cfg_name, init_prompt in stt_configs:
        per_sample: List[dict] = []
        by_group: Dict[str, List[dict]] = {}
        total_tech_hit = 0
        total_tech_all = 0

        for sc in VOICE_SAMPLES_15:
            sid = sc["sample_id"]
            meta = sample_audio_meta[sid]
            dur = max(float(meta["duration_sec"]), 0.1)

            if dry_run:
                hyp = sc["text"]
                lat_ms = 250.0
            else:
                audio_data, _ = sf.read(str(meta["wav_path"]))
                if len(audio_data.shape) > 1:
                    audio_data = audio_data.mean(axis=1)
                t0 = time.perf_counter()
                segments, _ = w_model.transcribe(  # type: ignore[union-attr]
                    audio_data.astype(np.float32),
                    language=sc["language"],
                    beam_size=5,
                    vad_filter=True,
                    vad_parameters=dict(min_silence_duration_ms=500),
                    initial_prompt=init_prompt if (init_prompt and sc["group"] != "VN_Pure") else None,
                )
                hyp = " ".join(seg.text.strip() for seg in segments if seg.text.strip())
                lat_ms = (time.perf_counter() - t0) * 1000.0

            wer, cer = compute_wer_cer(sc["text"], hyp)
            rtf = round((lat_ms / 1000.0) / dur, 4)
            t_hit, t_all = compute_tech_term_recall(sc["tech_terms"], hyp)
            total_tech_hit += t_hit
            total_tech_all += t_all

            row = {
                "sample_id": sid,
                "group": sc["group"],
                "language": sc["language"],
                "duration_sec": dur,
                "latency_ms": round(lat_ms, 2),
                "rtf": rtf,
                "wer_pct": wer,
                "cer_pct": cer,
                "tech_matched": t_hit,
                "tech_total": t_all,
                "reference": sc["text"],
                "hypothesis": hyp,
            }
            per_sample.append(row)
            by_group.setdefault(sc["group"], []).append(row)

        group_summary = {
            grp: {
                "n": len(items),
                "mean_wer_pct": round(float(np.mean([x["wer_pct"] for x in items])), 2),
                "mean_cer_pct": round(float(np.mean([x["cer_pct"] for x in items])), 2),
                "mean_rtf": round(float(np.mean([x["rtf"] for x in items])), 4),
                "p50_latency_ms": round(float(np.percentile([x["latency_ms"] for x in items], 50)), 2),
            }
            for grp, items in by_group.items()
        }

        stt_results[cfg_name] = {
            "overall": {
                "n_samples": len(per_sample),
                "mean_wer_pct": round(float(np.mean([x["wer_pct"] for x in per_sample])), 2),
                "mean_cer_pct": round(float(np.mean([x["cer_pct"] for x in per_sample])), 2),
                "mean_rtf": round(float(np.mean([x["rtf"] for x in per_sample])), 4),
                "p50_latency_ms": round(float(np.percentile([x["latency_ms"] for x in per_sample], 50)), 2),
                "p95_latency_ms": round(float(np.percentile([x["latency_ms"] for x in per_sample], 95)), 2),
                "tech_term_recall_pct": round((total_tech_hit / max(total_tech_all, 1)) * 100.0, 2),
                "tech_terms_matched": total_tech_hit,
                "tech_terms_total": total_tech_all,
            },
            "by_group": group_summary,
            "samples": per_sample,
        }

    p50_miss = float(np.percentile(tts_miss_ms, 50))
    p50_hit = float(np.percentile(tts_hit_ms, 50))
    report = {
        "metadata": {
            "title": "SmartCV NCKH RQ3 — Voice Pipeline Benchmark Report (Faster-Whisper STT & Edge-TTS Cache)",
            "timestamp": datetime.now(timezone.utc).isoformat(),
            "mode": "DRY_RUN" if dry_run else "LIVE",
            "whisper_model": "base (compute_type=int8, cpu_threads=8)",
            "whisper_model_load_ms": model_load_ms,
            "num_audio_samples": len(VOICE_SAMPLES_15),
        },
        "tts_cache_benchmark": {
            "p50_cache_miss_ms": round(p50_miss, 2),
            "p95_cache_miss_ms": round(float(np.percentile(tts_miss_ms, 95)), 2),
            "p50_cache_hit_ms": round(p50_hit, 3),
            "cache_speedup_factor": round(p50_miss / max(p50_hit, 0.01), 1),
        },
        "stt_configs": stt_results,
    }
    out_json_path.parent.mkdir(parents=True, exist_ok=True)
    out_json_path.write_text(json.dumps(report, indent=2, ensure_ascii=False), encoding="utf-8", newline="\n")
    return report


def main():
    parser = argparse.ArgumentParser(description="Benchmark RQ3 Thực nghiệm 2 — Voice AI Pipeline")
    parser.add_argument("--audio-dir", type=Path, default=DEFAULT_AUDIO_DIR)
    parser.add_argument("--out", type=Path, default=DEFAULT_OUT_JSON)
    parser.add_argument("--dry-run", action="store_true")
    args = parser.parse_args()

    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")

    rep = run_voice_benchmark(args.audio_dir, args.out, dry_run=args.dry_run)
    tts = rep["tts_cache_benchmark"]
    print(f"\n=== TTS CACHE: Miss P50={tts['p50_cache_miss_ms']}ms | Hit P50={tts['p50_cache_hit_ms']}ms | Speedup={tts['cache_speedup_factor']}x ===")
    for k, v in rep["stt_configs"].items():
        ov = v["overall"]
        print(
            f"  {k:<28} | WER={ov['mean_wer_pct']:>5.2f}% | CER={ov['mean_cer_pct']:>5.2f}% | "
            f"TechRecall={ov['tech_term_recall_pct']:>5.1f}% | RTF={ov['mean_rtf']:.4f} | P50={ov['p50_latency_ms']:.1f}ms"
        )


if __name__ == "__main__":
    main()
