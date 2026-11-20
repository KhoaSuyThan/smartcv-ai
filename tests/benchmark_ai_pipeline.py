"""
SMARTCV-18: Script Đo Kiểm Hiệu Năng & Tài Nguyên Pipeline AI (AI Pipeline Performance Benchmark)
Đo lường độ trễ (Latency), thông lượng (Throughput), tài nguyên CPU/RAM:
1. Semantic Job Matcher (FastAPI / PyTorch MiniLM-L12-v2 384-dim):
   - Cold start vs Warm run
   - Latency breakdown: Text cleaning, Vector embedding, Scoring/Knockout
   - RAM baseline (Idle RSS), RAM peak, CPU utilization
2. AI Rewrite Bullet (Ollama Local qwen2.5:3b):
   - Prompt generation latency, Tokens Per Second (TPS)
   - Kích thước input ngắn, trung bình, dài
3. Concurrency Stress Test:
   - Tải đồng thời N = 1, 5, 10, 20 requests
   - Throughput (RPS), Latency P50/P90/P95, Tỉ lệ hoàn tất/lỗi

Xuất kết quả đo đạc thô vào: tests/benchmark_results.json
"""

import os
import sys
import time
import json
import math
import platform
from typing import List, Dict, Any, Tuple
from concurrent.futures import ThreadPoolExecutor, as_completed

if hasattr(sys.stdout, 'reconfigure'):
    sys.stdout.reconfigure(encoding='utf-8')

os.environ["KMP_DUPLICATE_LIB_OK"] = "TRUE"

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
sys.path.insert(0, os.path.join(REPO_ROOT, "AiMatchService"))

try:
    import psutil
except ImportError:
    psutil = None

import requests
import numpy as np

# Thông tin phần cứng & hệ thống
def get_system_hardware_info() -> Dict[str, Any]:
    info = {
        "os": platform.platform(),
        "python_version": platform.python_version(),
        "machine": platform.machine(),
        "processor": platform.processor(),
        "cpu_physical_cores": psutil.cpu_count(logical=False) if psutil else "N/A",
        "cpu_logical_cores": psutil.cpu_count(logical=True) if psutil else "N/A",
        "total_ram_gb": round(psutil.virtual_memory().total / (1024**3), 2) if psutil else "N/A"
    }
    return info

def get_current_process_ram_mb() -> float:
    if psutil:
        proc = psutil.Process(os.getpid())
        return round(proc.memory_info().rss / (1024 * 1024), 2)
    return 0.0

# Dữ liệu thử nghiệm chuẩn hóa
SAMPLE_CV = {
    "title": "Senior Backend .NET Core Developer",
    "skills": ["C#", ".NET Core", "ASP.NET Core", "SQL Server", "Entity Framework", "RESTful API", "Docker", "Redis", "Microservices", "Git"],
    "experience": "Có 4 năm kinh nghiệm thiết kế kiến trúc backend vi dịch vụ Microservices, tối ưu hóa truy vấn CSDL SQL Server và xây dựng API RESTful hiệu năng cao cho hệ thống thương mại điện tử phục vụ hơn 500,000 người dùng hàng ngày. Tích hợp Redis cache giảm 45% thời gian phản hồi API và đóng gói container Docker triển khai CI/CD."
}

SAMPLE_JDS = [
    {
        "job_id": f"JD-BENCH-{i:02d}",
        "title": "Kỹ sư Lập trình Backend .NET Core / C#",
        "requirements": "Yêu cầu 3+ năm kinh nghiệm C#, ASP.NET Core, SQL Server, Entity Framework Core, RESTful API. Hiểu biết về Redis cache, Docker container và kiến trúc Microservices là lợi thế lớn.",
        "description": "Tham gia thiết kế và bảo trì hệ thống thanh toán điện tử, viết unit test và tích hợp các đối tác ngân hàng qua cổng bảo mật cao."
    }
    for i in range(1, 11)
]

SAMPLE_BULLETS = {
    "short": "Phát triển các module chức năng quản lý người dùng và sản phẩm bằng C# và SQL Server.",
    "medium": "Trực tiếp chỉ đạo kỹ thuật và xây dựng hệ thống thanh toán qua cổng điện tử, tối ưu hóa câu lệnh SQL Server giúp giảm tải 30% thời gian xử lý cơ sở dữ liệu cho 50,000 người dùng.",
    "long": "Thiết kế và triển khai kiến trúc vi dịch vụ Microservices sử dụng ASP.NET Core và Docker, cấu hình Redis Cache để lưu trữ phiên làm việc phân tán, giúp hệ thống chịu tải mượt mà trong các đợt cao điểm khuyến mãi với lưu lượng truy cập hơn 200,000 request/phút, bảo đảm độ sẵn sàng 99.9%."
}

# ==============================================================================
# 1. BENCHMARK SEMANTIC JOB MATCHER (COLD START, LATENCY BREAKDOWN, RAM)
# ==============================================================================

def benchmark_semantic_job_matcher() -> Dict[str, Any]:
    print("\n" + "=" * 80)
    print("PHẦN 1: BENCHMARK SEMANTIC JOB MATCHER (PyTorch MiniLM-L12-v2 384-dim)")
    print("=" * 80)

    ram_initial_mb = get_current_process_ram_mb()
    print(f">> RAM tiến trình ban đầu (trước khi nạp model): {ram_initial_mb} MB")

    # 1.1. Đo Cold Start (Thời gian nạp model SentenceTransformer)
    t_load_start = time.perf_counter_ns()
    from sentence_transformers import SentenceTransformer
    from candidate_job_matcher import CandidateJobMatchRequest, JobInputDto, match_candidate_with_jobs

    model = SentenceTransformer("paraphrase-multilingual-MiniLM-L12-v2")
    t_load_end = time.perf_counter_ns()
    cold_start_ms = round((t_load_end - t_load_start) / 1e6, 2)
    ram_after_model_mb = get_current_process_ram_mb()
    model_ram_mb = round(ram_after_model_mb - ram_initial_mb, 2)

    print(f"✅ Cold Start (Nạp mô hình): {cold_start_ms} ms")
    print(f"✅ RAM sau nạp mô hình: {ram_after_model_mb} MB (Mô hình chiếm dụng: ~{model_ram_mb} MB)")

    # Chuẩn bị payload 1 CV + 10 JDs
    job_dtos = [
        JobInputDto(
            job_id=jd["job_id"],
            title=jd["title"],
            requirements=jd["requirements"],
            description=jd["description"],
            location=""
        )
        for jd in SAMPLE_JDS
    ]
    cv_clean_text = f"Vị trí: {SAMPLE_CV['title']}\nKỹ năng: {', '.join(SAMPLE_CV['skills'])}\nKinh nghiệm: {SAMPLE_CV['experience']}"
    req = CandidateJobMatchRequest(
        resume_id=1,
        cv_title=SAMPLE_CV["title"],
        cv_text=cv_clean_text,
        cv_skills=SAMPLE_CV["skills"],
        cv_experience=SAMPLE_CV["experience"],
        jobs=job_dtos
    )

    # 1.2. Warm-up (Chạy 2 lượt khởi động để JIT compiler & CPU cache ổn định)
    print(">> Đang chạy warm-up 2 lượt...")
    for _ in range(2):
        _ = match_candidate_with_jobs(model, req)

    # 1.3. Đo đạc Warm Latency qua 10 lượt lấy mẫu
    print(">> Đang đo đạc 10 lượt suy luận liên tiếp (1 CV vs 10 JDs)...")
    latencies = []
    breakdown_text_cleaning = []
    breakdown_embedding = []
    breakdown_scoring_rules = []
    peak_ram_mb = ram_after_model_mb

    for run_idx in range(10):
        t0 = time.perf_counter_ns()

        # Bước A: Text cleaning
        t_a0 = time.perf_counter_ns()
        jd_texts = [f"{j.title}\nYêu cầu: {j.requirements}\nMô tả: {j.description}" for j in job_dtos]
        t_a1 = time.perf_counter_ns()

        # Bước B: Dense Vector Embedding
        t_b0 = time.perf_counter_ns()
        _cv_vec = model.encode(cv_clean_text, normalize_embeddings=True)
        _jd_vecs = model.encode(jd_texts, batch_size=len(jd_texts), normalize_embeddings=True)
        t_b1 = time.perf_counter_ns()

        # Bước C: Scoring & Knockout Rules
        t_c0 = time.perf_counter_ns()
        res = match_candidate_with_jobs(model, req)
        t_c1 = time.perf_counter_ns()

        total_lat = (t_c1 - t0) / 1e6
        latencies.append(total_lat)
        breakdown_text_cleaning.append((t_a1 - t_a0) / 1e6)
        breakdown_embedding.append((t_b1 - t_b0) / 1e6)
        breakdown_scoring_rules.append((t_c1 - t_c0) / 1e6)

        current_ram = get_current_process_ram_mb()
        if current_ram > peak_ram_mb:
            peak_ram_mb = current_ram

    latencies_sorted = sorted(latencies)
    p50 = round(np.percentile(latencies_sorted, 50), 2)
    p90 = round(np.percentile(latencies_sorted, 90), 2)
    p95 = round(np.percentile(latencies_sorted, 95), 2)
    mean_lat = round(float(np.mean(latencies_sorted)), 2)
    std_lat = round(float(np.std(latencies_sorted)), 2)

    avg_cleaning = round(float(np.mean(breakdown_text_cleaning)), 2)
    avg_embedding = round(float(np.mean(breakdown_embedding)), 2)
    avg_scoring = round(float(np.mean(breakdown_scoring_rules)), 2)

    print(f"📊 Kết quả Warm Latency (1 CV vs 10 JDs):")
    print(f"   * Mean: {mean_lat} ms (± {std_lat} ms)")
    print(f"   * P50 (Median): {p50} ms | P90: {p90} ms | P95: {p95} ms")
    print(f"   * Phân rã thời gian: Text Cleaning: {avg_cleaning} ms | Embedding: {avg_embedding} ms | Scoring & Rules: {avg_scoring} ms")
    print(f"   * RAM Đỉnh (Peak RSS): {peak_ram_mb} MB")

    return {
        "model_name": "paraphrase-multilingual-MiniLM-L12-v2",
        "vector_dimensions": 384,
        "cold_start_ms": cold_start_ms,
        "ram_idle_mb": ram_initial_mb,
        "ram_model_loaded_mb": ram_after_model_mb,
        "ram_peak_mb": peak_ram_mb,
        "warm_latency_ms": {
            "mean": mean_lat,
            "std": std_lat,
            "p50": p50,
            "p90": p90,
            "p95": p95,
            "min": round(min(latencies), 2),
            "max": round(max(latencies), 2)
        },
        "latency_breakdown_ms": {
            "text_cleaning": avg_cleaning,
            "dense_vector_embedding": avg_embedding,
            "scoring_and_knockout_rules": avg_scoring
        }
    }

# ==============================================================================
# 2. BENCHMARK AI REWRITE BULLET (OLLAMA LOCAL FIRST)
# ==============================================================================

def benchmark_ollama_rewrite() -> Dict[str, Any]:
    print("\n" + "=" * 80)
    print("PHẦN 2: BENCHMARK AI REWRITE BULLET POINT (Ollama Local First)")
    print("=" * 80)

    ollama_endpoint = "http://127.0.0.1:11434/api/generate"
    model_name = "qwen2.5:3b"

    # Kiểm tra service Ollama
    model_obj = None
    try:
        check_resp = requests.get("http://127.0.0.1:11434/api/tags", timeout=3)
        if check_resp.status_code != 200:
            print("❌ Không kết nối được tới Ollama (Status != 200).")
            return {"status": "UNAVAILABLE", "error": "HTTP status not 200"}
        raw_models = check_resp.json().get("models", [])
        available_models = [m["name"] for m in raw_models]
        print(f">> Danh sách models trong Ollama: {available_models}")
        # Ưu tiên qwen2.5:3b, nếu không thì lấy model đầu tiên có qwen/llama
        model_obj = next((m for m in raw_models if "qwen2.5" in m.get("name", "")), raw_models[0] if raw_models else None)
        if model_obj:
            model_name = model_obj.get("name", model_name)
    except Exception as e:
        print(f"❌ Không kết nối được tới Ollama Service: {e}")
        return {"status": "UNAVAILABLE", "error": str(e)}

    print(f">> Model sử dụng đo kiểm: {model_name}")

    model_metadata = {}
    if model_obj:
        details = model_obj.get("details", {})
        size_bytes = model_obj.get("size", 0)
        model_metadata = {
            "parameter_size": details.get("parameter_size", "N/A"),
            "quantization_level": details.get("quantization_level", "N/A"),
            "format": details.get("format", "N/A"),
            "file_size_bytes": size_bytes,
            "file_size_gb": round(size_bytes / (1024**3), 2)
        }

    def call_ollama(bullet_text: str) -> Dict[str, Any]:
        prompt = (
            "Bạn là chuyên gia cố vấn nghề nghiệp và tối ưu CV chuẩn ATS.\n"
            "Hãy viết lại duy nhất 1 câu mô tả kinh nghiệm sau đây theo chuẩn STAR (Situation, Task, Action, Result):\n"
            f"Văn bản gốc: \"{bullet_text}\"\n"
            "QUY TẮC BẮT BUỘC:\n"
            "1. Chỉ sử dụng thông tin có sẵn, tuyệt đối KHÔNG tự bịa số liệu hay công nghệ không có trong câu gốc.\n"
            "2. Bắt đầu bằng động từ hành động mạnh mẽ và xuất đúng 1 câu duy nhất."
        )
        payload = {
            "model": model_name,
            "prompt": prompt,
            "stream": False,
            "options": {
                "temperature": 0.3,
                "top_p": 0.9,
                "num_predict": 120
            }
        }
        t0 = time.perf_counter_ns()
        resp = requests.post(ollama_endpoint, json=payload, timeout=45)
        t1 = time.perf_counter_ns()
        lat_ms = (t1 - t0) / 1e6

        if resp.status_code == 200:
            data = resp.json()
            eval_count = data.get("eval_count", 0)
            eval_dur_ns = data.get("eval_duration", 1)
            tps = round(eval_count / (eval_dur_ns / 1e9), 2) if eval_dur_ns > 0 else 0.0
            return {
                "success": True,
                "latency_ms": round(lat_ms, 2),
                "eval_count": eval_count,
                "tps": tps,
                "output_text": data.get("response", "").strip()
            }
        else:
            return {"success": False, "latency_ms": round(lat_ms, 2), "error": resp.text}

    # Warm-up 1 lần để Ollama nạp model lên VRAM/RAM
    print(">> Đang gửi 1 request warm-up để Ollama nạp model vào bộ nhớ...")
    _ = call_ollama(SAMPLE_BULLETS["short"])

    results_by_length = {}

    for length_type, sample_text in SAMPLE_BULLETS.items():
        print(f">> Đang đo kích thước: {length_type.upper()} ({len(sample_text)} ký tự)...")
        runs = []
        for _ in range(3):
            r = call_ollama(sample_text)
            if r["success"]:
                runs.append(r)

        if runs:
            lats = [x["latency_ms"] for x in runs]
            tpss = [x["tps"] for x in runs]
            eval_counts = [x["eval_count"] for x in runs]
            results_by_length[length_type] = {
                "input_length_chars": len(sample_text),
                "output_tokens_mean": round(float(np.mean(eval_counts)), 1),
                "latency_mean_ms": round(float(np.mean(lats)), 2),
                "latency_p50_ms": round(float(np.percentile(lats, 50)), 2),
                "latency_p90_ms": round(float(np.percentile(lats, 90)), 2),
                "tokens_per_second_mean": round(float(np.mean(tpss)), 2),
                "sample_output": runs[0]["output_text"]
            }
            print(f"   * Độ trễ: {results_by_length[length_type]['latency_mean_ms']} ms | Tốc độ sinh: {results_by_length[length_type]['tokens_per_second_mean']} tokens/s")

    return {
        "status": "SUCCESS",
        "provider": "Ollama Local (127.0.0.1:11434)",
        "model_name": model_name,
        "model_metadata": model_metadata,
        "benchmarks_by_length": results_by_length
    }

# ==============================================================================
# 3. BENCHMARK TẢI ĐỒNG THỜI (CONCURRENCY STRESS TEST)
# ==============================================================================

def benchmark_concurrency(model) -> Dict[str, Any]:
    print("\n" + "=" * 80)
    print("PHẦN 3: KIỂM THỬ TẢI ĐỒNG THỜI (CONCURRENCY STRESS TEST)")
    print("=" * 80)

    from candidate_job_matcher import CandidateJobMatchRequest, JobInputDto, match_candidate_with_jobs

    job_dtos = [
        JobInputDto(
            job_id=jd["job_id"],
            title=jd["title"],
            requirements=jd["requirements"],
            description=jd["description"],
            location=""
        )
        for jd in SAMPLE_JDS
    ]
    cv_clean_text = f"Vị trí: {SAMPLE_CV['title']}\nKỹ năng: {', '.join(SAMPLE_CV['skills'])}\nKinh nghiệm: {SAMPLE_CV['experience']}"
    req = CandidateJobMatchRequest(
        resume_id=1,
        cv_title=SAMPLE_CV["title"],
        cv_text=cv_clean_text,
        cv_skills=SAMPLE_CV["skills"],
        cv_experience=SAMPLE_CV["experience"],
        jobs=job_dtos
    )

    concurrency_levels = [1, 5, 10, 20]
    concurrency_results = {}

    def single_worker_task():
        t0 = time.perf_counter_ns()
        try:
            res = match_candidate_with_jobs(model, req)
            lat = (time.perf_counter_ns() - t0) / 1e6
            return {"success": True, "latency_ms": lat}
        except Exception as e:
            lat = (time.perf_counter_ns() - t0) / 1e6
            return {"success": False, "latency_ms": lat, "error": str(e)}

    for n in concurrency_levels:
        total_requests = n * 2  # mỗi concurrency level chạy 2 đợt
        print(f">> Đang đo mức đồng thời N = {n} (Tổng {total_requests} requests phát ra)...")

        t_batch_start = time.perf_counter_ns()
        latencies = []
        success_count = 0
        error_count = 0

        with ThreadPoolExecutor(max_workers=n) as executor:
            futures = [executor.submit(single_worker_task) for _ in range(total_requests)]
            for future in as_completed(futures):
                res = future.result()
                if res["success"]:
                    success_count += 1
                    latencies.append(res["latency_ms"])
                else:
                    error_count += 1

        t_batch_end = time.perf_counter_ns()
        total_time_sec = (t_batch_end - t_batch_start) / 1e9
        rps = round(success_count / max(0.001, total_time_sec), 2)

        if latencies:
            p50 = round(np.percentile(latencies, 50), 2)
            p90 = round(np.percentile(latencies, 90), 2)
            p95 = round(np.percentile(latencies, 95), 2)
            mean_lat = round(float(np.mean(latencies)), 2)
        else:
            p50 = p90 = p95 = mean_lat = 0.0

        concurrency_results[f"concurrency_{n}"] = {
            "concurrent_workers": n,
            "total_requests": total_requests,
            "success_requests": success_count,
            "error_requests": error_count,
            "total_time_seconds": round(total_time_sec, 2),
            "throughput_rps": rps,
            "latency_ms": {
                "mean": mean_lat,
                "p50": p50,
                "p90": p90,
                "p95": p95
            }
        }
        print(f"   * Throughput: {rps} RPS | Latency Mean: {mean_lat} ms | P95: {p95} ms | Lỗi: {error_count}")

    return concurrency_results

# ==============================================================================
# 4. CHẠY TOÀN BỘ VÀ XUẤT BÁO CÁO JSON
# ==============================================================================

def main():
    print("=" * 85)
    print("SMARTCV-18: HỆ THỐNG ĐO KIỂM HIỆU NĂNG VÀ TÀI NGUYÊN PIPELINE AI")
    print("=" * 85)

    hw_info = get_system_hardware_info()
    print(">> THÔNG SỐ HỆ THỐNG MÁY CHỦ THỰC NGHIỆM:")
    for k, v in hw_info.items():
        print(f"   * {k}: {v}")

    # Chạy Phần 1
    matcher_res = benchmark_semantic_job_matcher()

    # Nạp model dùng cho Phần 3
    from sentence_transformers import SentenceTransformer
    model = SentenceTransformer("paraphrase-multilingual-MiniLM-L12-v2")

    # Chạy Phần 2
    ollama_res = benchmark_ollama_rewrite()

    # Chạy Phần 3
    concurrency_res = benchmark_concurrency(model)

    final_report = {
        "metadata": {
            "title": "SmartCV AI Pipeline Performance & Resource Benchmark Report",
            "task_id": "SMARTCV-18",
            "timestamp": time.strftime("%Y-%m-%dT%H:%M:%S%z"),
            "hardware_and_environment": hw_info
        },
        "semantic_matcher_benchmark": matcher_res,
        "ollama_local_rewrite_benchmark": ollama_res,
        "concurrency_stress_benchmark": concurrency_res
    }

    out_file = os.path.join(REPO_ROOT, "tests", "benchmark_results.json")
    with open(out_file, "w", encoding="utf-8") as f:
        json.dump(final_report, f, ensure_ascii=False, indent=2)

    print("\n" + "=" * 85)
    print(f"🎉 Đã lưu kết quả đo đạc thô vào: {out_file}")
    print("=" * 85)

if __name__ == "__main__":
    main()
