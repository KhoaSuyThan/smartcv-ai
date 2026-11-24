"""
SMARTCV NCKH TUẦN 6 (RQ4) — Benchmark Hệ Thống End-to-End Qua HTTP REST Thật (FastAPI + Ollama).
Khắc phục hạn chế đo in-process của SMARTCV-18:
  1. Tự khởi chạy tiến trình `uvicorn main:app` thật trên cổng riêng (mặc định 127.0.0.1:8019)
     và BẮT BUỘC tắt tiến trình giải phóng cổng trong khối `finally:`.
  2. Đo tách biệt RSS RAM (WorkingSet MB) của tiến trình FastAPI, RSS RAM tiến trình Ollama (nếu bật)
     và CPU Utilization (%) thực tế qua Win32 API (không cần cài thêm psutil).
  3. 4 Kịch bản đo qua HTTP (`httpx.AsyncClient`) dùng CV sạch PII v2 & JD V4 thật:
     - Kịch bản 1: `/api/match/fast-filter` trên 3.320 CV (`pii_v2` Vector Cache)
     - Kịch bản 2: `/api/match/candidate-jobs` (`v2.1`): Cold Cache (100% JD mới) vs Warm Cache (LRU Hit) cho 10 & 20 JD
     - Kịch bản 3: HTTP Concurrency Stress Test (N = 1, 5, 10, 20 concurrent clients — Warm & Cold)
     - Kịch bản 4: Ollama Local Streaming (`/api/generate`) đo TTFT & TPS nếu dịch vụ Ollama đang bật (11434)

Đầu ra: `tests/results_rq4_e2e.json`
"""

import argparse
import asyncio
import ctypes
import json
import os
import platform
import socket
import subprocess
import sys
import time
from ctypes import wintypes
from datetime import datetime, timezone
from pathlib import Path
from typing import Dict, List, Optional, Tuple

import httpx  # pyrefly: ignore[missing-import]
import numpy as np  # pyrefly: ignore[missing-import]

REPO_ROOT = Path(__file__).resolve().parent.parent
AI_SERVICE_DIR = REPO_ROOT / "AiMatchService"
INPUT_CVS_V2 = REPO_ROOT / "Data" / "nckh" / "Clean_CVs_PII_v2.json"
INPUT_JDS_V4 = REPO_ROOT / "Data" / "normalized" / "jd_normalized_approved_v4.json"
DEFAULT_OUT_JSON = REPO_ROOT / "tests" / "results_rq4_e2e.json"


# ==============================================================================
# ĐO TÀI NGUYÊN HỆ THỐNG CHÍNH XÁC TRÊN WINDOWS (WIN32 API THUẦN PYTHON)
# ==============================================================================

class _PROCESS_MEMORY_COUNTERS(ctypes.Structure):
    _fields_ = [
        ("cb", wintypes.DWORD),
        ("PageFaultCount", wintypes.DWORD),
        ("PeakWorkingSetSize", ctypes.c_size_t),
        ("WorkingSetSize", ctypes.c_size_t),
        ("QuotaPeakPagedPoolUsage", ctypes.c_size_t),
        ("QuotaPagedPoolUsage", ctypes.c_size_t),
        ("QuotaPeakNonPagedPoolUsage", ctypes.c_size_t),
        ("QuotaNonPagedPoolUsage", ctypes.c_size_t),
        ("PagefileUsage", ctypes.c_size_t),
        ("PeakPagefileUsage", ctypes.c_size_t),
    ]


class _MEMORYSTATUSEX(ctypes.Structure):
    _fields_ = [
        ("dwLength", wintypes.DWORD),
        ("dwMemoryLoad", wintypes.DWORD),
        ("ullTotalPhys", ctypes.c_ulonglong),
        ("ullAvailPhys", ctypes.c_ulonglong),
        ("ullTotalPageFile", ctypes.c_ulonglong),
        ("ullAvailPageFile", ctypes.c_ulonglong),
        ("ullTotalVirtual", ctypes.c_ulonglong),
        ("ullAvailVirtual", ctypes.c_ulonglong),
        ("ullAvailExtendedVirtual", ctypes.c_ulonglong),
    ]


class _FILETIME(ctypes.Structure):
    _fields_ = [("dwLowDateTime", wintypes.DWORD), ("dwHighDateTime", wintypes.DWORD)]


def _ft_to_int(ft: _FILETIME) -> int:
    return (ft.dwHighDateTime << 32) | ft.dwLowDateTime


def get_system_cpu_times() -> Tuple[int, int, int]:
    """Đọc (idle, kernel, user) ticks từ Win32 GetSystemTimes để tính CPU% thực tế."""
    idle, kernel, user = _FILETIME(), _FILETIME(), _FILETIME()
    ctypes.windll.kernel32.GetSystemTimes(ctypes.byref(idle), ctypes.byref(kernel), ctypes.byref(user))
    return _ft_to_int(idle), _ft_to_int(kernel), _ft_to_int(user)


def compute_cpu_percent(t1: Tuple[int, int, int], t2: Tuple[int, int, int]) -> float:
    idle_d = t2[0] - t1[0]
    kernel_d = t2[1] - t1[1]
    user_d = t2[2] - t1[2]
    total_d = kernel_d + user_d
    if total_d <= 0:
        return 0.0
    busy = max(0, total_d - idle_d)
    return round((busy / total_d) * 100.0, 2)


class _PROCESSENTRY32W(ctypes.Structure):
    _fields_ = [
        ("dwSize", wintypes.DWORD),
        ("cntUsage", wintypes.DWORD),
        ("th32ProcessID", wintypes.DWORD),
        ("th32DefaultHeapID", ctypes.POINTER(ctypes.c_ulong)),
        ("th32ModuleID", wintypes.DWORD),
        ("cntThreads", wintypes.DWORD),
        ("th32ParentProcessID", wintypes.DWORD),
        ("pcPriClassBase", wintypes.LONG),
        ("dwFlags", wintypes.DWORD),
        ("szExeFile", wintypes.WCHAR * 260),
    ]


def _snapshot_processes() -> List[Tuple[int, int, str]]:
    """Lấy danh sách (pid, parent_pid, exe_name) toàn hệ thống bằng Win32 CreateToolhelp32Snapshot."""
    TH32CS_SNAPPROCESS = 0x00000002
    snap = ctypes.windll.kernel32.CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0)
    if snap == ctypes.c_void_p(-1).value:
        return []
    rows: List[Tuple[int, int, str]] = []
    try:
        entry = _PROCESSENTRY32W()
        entry.dwSize = ctypes.sizeof(_PROCESSENTRY32W)
        ok = ctypes.windll.kernel32.Process32FirstW(snap, ctypes.byref(entry))
        while ok:
            rows.append((int(entry.th32ProcessID), int(entry.th32ParentProcessID), entry.szExeFile.lower()))
            ok = ctypes.windll.kernel32.Process32NextW(snap, ctypes.byref(entry))
    finally:
        ctypes.windll.kernel32.CloseHandle(snap)
    return rows


def get_process_rss_mb(pid: int) -> Tuple[float, float]:
    """Đọc (current_rss_mb, peak_rss_mb) của 1 PID (dùng PROCESS_QUERY_LIMITED_INFORMATION an toàn trên Windows)."""
    PROCESS_QUERY_LIMITED_INFORMATION = 0x1000
    handle = ctypes.windll.kernel32.OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, False, pid)
    if not handle:
        return 0.0, 0.0
    try:
        pmc = _PROCESS_MEMORY_COUNTERS()
        pmc.cb = ctypes.sizeof(_PROCESS_MEMORY_COUNTERS)
        ok = ctypes.windll.psapi.GetProcessMemoryInfo(handle, ctypes.byref(pmc), pmc.cb)
        if not ok:
            return 0.0, 0.0
        cur_mb = pmc.WorkingSetSize / (1024 * 1024)
        peak_mb = pmc.PeakWorkingSetSize / (1024 * 1024)
        return cur_mb, peak_mb
    finally:
        ctypes.windll.kernel32.CloseHandle(handle)


def get_process_tree_rss_mb(root_pid: int) -> Tuple[float, float]:
    """Đo tổng (current_rss_mb, peak_rss_mb) của cả cây tiến trình (bao gồm python con do venv launcher sinh ra)."""
    procs = _snapshot_processes()
    children_map: Dict[int, List[int]] = {}
    for pid, ppid, _name in procs:
        children_map.setdefault(ppid, []).append(pid)

    tree_pids: List[int] = []
    queue = [root_pid]
    seen = {root_pid}
    while queue:
        cur = queue.pop(0)
        tree_pids.append(cur)
        for ch in children_map.get(cur, []):
            if ch not in seen:
                seen.add(ch)
                queue.append(ch)

    total_cur = 0.0
    total_peak = 0.0
    for pid in tree_pids:
        c, p = get_process_rss_mb(pid)
        total_cur += c
        total_peak += p
    return round(total_cur, 2), round(total_peak, 2)


def get_ollama_processes_rss_mb() -> Dict[str, object]:
    """Đo tổng RSS RAM riêng biệt của mọi tiến trình Ollama (`ollama.exe`, `ollama_llama_server.exe`, runner con)."""
    procs = _snapshot_processes()
    ollama_roots = [pid for pid, _ppid, name in procs if "ollama" in name or "llama_server" in name]
    children_map: Dict[int, List[int]] = {}
    for pid, ppid, _name in procs:
        children_map.setdefault(ppid, []).append(pid)

    seen = set(ollama_roots)
    queue = list(ollama_roots)
    while queue:
        cur = queue.pop(0)
        for ch in children_map.get(cur, []):
            if ch not in seen:
                seen.add(ch)
                queue.append(ch)

    total_rss = 0.0
    for pid in seen:
        c, _ = get_process_rss_mb(pid)
        total_rss += c
    return {"pids": sorted(seen), "total_rss_mb": round(total_rss, 2)}


def get_hardware_info() -> dict:
    mem = _MEMORYSTATUSEX()
    mem.dwLength = ctypes.sizeof(_MEMORYSTATUSEX)
    ctypes.windll.kernel32.GlobalMemoryStatusEx(ctypes.byref(mem))
    return {
        "os": platform.platform(),
        "python_version": platform.python_version(),
        "processor": platform.processor(),
        "cpu_logical_cores": os.cpu_count(),
        "total_ram_gb": round(mem.ullTotalPhys / (1024 ** 3), 2),
        "available_ram_gb_at_start": round(mem.ullAvailPhys / (1024 ** 3), 2),
    }


def summarize_latencies(latencies_ms: List[float]) -> dict:
    arr = np.asarray(latencies_ms, dtype=np.float64)
    if len(arr) == 0:
        return {"count": 0, "min_ms": 0.0, "p50_ms": 0.0, "p90_ms": 0.0, "p95_ms": 0.0, "max_ms": 0.0, "mean_ms": 0.0}
    return {
        "count": int(len(arr)),
        "min_ms": round(float(np.min(arr)), 2),
        "p50_ms": round(float(np.percentile(arr, 50)), 2),
        "p90_ms": round(float(np.percentile(arr, 90)), 2),
        "p95_ms": round(float(np.percentile(arr, 95)), 2),
        "max_ms": round(float(np.max(arr)), 2),
        "mean_ms": round(float(np.mean(arr)), 2),
    }


def is_port_open(host: str, port: int) -> bool:
    with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as s:
        s.settimeout(0.5)
        return s.connect_ex((host, port)) == 0


def load_real_samples() -> Tuple[dict, List[dict]]:
    """Nạp 1 CV sạch PII v2 thật & 30 JD V4 thật để chạy tải HTTP đúng dữ liệu thực tế."""
    cvs = json.loads(INPUT_CVS_V2.read_text(encoding="utf-8"))
    jds = json.loads(INPUT_JDS_V4.read_text(encoding="utf-8"))

    # Chọn 1 CV có đầy đủ kỹ năng & kinh nghiệm thực tế
    sample_cv = next(c for c in cvs if int((c.get("stats") or {}).get("word_count_v2") or 0) >= 300)
    cv_text = sample_cv.get("raw_clean_text", "")[:2600]
    exp_list = (sample_cv.get("sections") or {}).get("experience") or []
    cv_exp = "\n".join(x for x in exp_list if isinstance(x, str))[:1500] or cv_text[:1200]
    cv_payload = {
        "resume_id": 9901,
        "cv_title": "Software Engineer / Backend Developer",
        "cv_text": cv_text,
        "cv_skills": ["Java", "Node.js", "Spring Boot", "React", "SQL", "REST API", "Git"],
        "cv_experience": cv_exp,
    }

    jd_list = []
    for j in jds[:30]:
        reqs = "\n".join(
            (it.get("text", "") if isinstance(it, dict) else str(it))
            for it in (j.get("requirements") or [])
        )[:900]
        resps = "\n".join(
            (it.get("text", "") if isinstance(it, dict) else str(it))
            for it in (j.get("responsibilities") or [])
        )[:900]
        jd_list.append({
            "job_id": str(j.get("jd_id")),
            "title": str(j.get("role_title_normalized") or j.get("role_title_original") or "Software Engineer"),
            "requirements": reqs,
            "description": resps,
            "location": str(j.get("location") or "HCM"),
        })
    return cv_payload, jd_list


async def wait_for_fastapi_ready(base_url: str, timeout_s: float = 90.0) -> float:
    t0 = time.perf_counter()
    async with httpx.AsyncClient(timeout=5.0) as client:
        while time.perf_counter() - t0 < timeout_s:
            try:
                r = await client.get(f"{base_url}/docs")
                if r.status_code == 200:
                    return round(time.perf_counter() - t0, 2)
            except Exception:
                pass
            await asyncio.sleep(0.5)
    raise TimeoutError(f"FastAPI tại {base_url} không phản hồi sau {timeout_s}s.")


async def run_benchmarks(base_url: str, uvicorn_pid: int, ollama_url: str) -> dict:
    cv_payload, jd_list = load_real_samples()
    idle_rss, idle_peak = get_process_tree_rss_mb(uvicorn_pid)
    print(f"[2/5] FastAPI sẵn sàng (PID={uvicorn_pid}, Idle Tree RSS={idle_rss} MB). Bắt đầu 4 kịch bản HTTP E2E...")

    async with httpx.AsyncClient(base_url=base_url, timeout=60.0) as client:
        # ----------------------------------------------------------------------
        # KỊCH BẢN 1: /api/match/fast-filter (Quét Vector Cache 3.320 CV pii_v2)
        # ----------------------------------------------------------------------
        # 1 warm-up call
        warm_r = await client.post("/api/match/fast-filter", json={"jd_text": jd_list[0]["title"] + "\n" + jd_list[0]["requirements"], "top_k": 25})
        warm_r.raise_for_status()
        warm_data = warm_r.json()
        assert warm_data.get("dataset_version") == "pii_v2", f"FastAPI không chạy pii_v2: {warm_data.get('dataset_version')}"
        assert warm_data.get("total_scanned") == 3320

        ff_http_ms: List[float] = []
        ff_server_ms: List[float] = []
        cpu_t1 = get_system_cpu_times()
        for i in range(15):
            jd = jd_list[i % len(jd_list)]
            t0 = time.perf_counter()
            resp = await client.post("/api/match/fast-filter", json={"jd_text": f"{jd['title']}\n{jd['requirements']}", "top_k": 25})
            dt = (time.perf_counter() - t0) * 1000.0
            resp.raise_for_status()
            d = resp.json()
            assert d["success"] and d["dataset_version"] == "pii_v2"
            ff_http_ms.append(dt)
            ff_server_ms.append(float(d["latency_ms"]))
        cpu_t2 = get_system_cpu_times()
        ff_rss, ff_peak = get_process_tree_rss_mb(uvicorn_pid)

        scenario_1 = {
            "endpoint": "/api/match/fast-filter",
            "dataset_version": warm_data["dataset_version"],
            "total_cvs_scanned": warm_data["total_scanned"],
            "requests": len(ff_http_ms),
            "http_e2e_latency": summarize_latencies(ff_http_ms),
            "server_reported_latency": summarize_latencies(ff_server_ms),
            "fastapi_rss_mb": ff_rss,
            "fastapi_peak_rss_mb": ff_peak,
            "system_cpu_pct": compute_cpu_percent(cpu_t1, cpu_t2),
        }
        print(f"  ✓ Kịch bản 1 (fast-filter 3.320 CV pii_v2): P50={scenario_1['http_e2e_latency']['p50_ms']}ms, P95={scenario_1['http_e2e_latency']['p95_ms']}ms")

        # ----------------------------------------------------------------------
        # KỊCH BẢN 2: /api/match/candidate-jobs (v2.1) — Cold Cache vs Warm Cache
        # ----------------------------------------------------------------------
        scenario_2 = {}
        observed_algo_version = ""
        for batch_size in (10, 20):
            cold_ms: List[float] = []
            warm_ms: List[float] = []

            # Cold Cache: 5 lượt, mỗi lượt gán job_id hoàn toàn mới để LRU Cache miss 100%
            for rnd in range(5):
                cold_jobs = [{**jd_list[k], "job_id": f"COLD-B{batch_size}-R{rnd}-{k}"} for k in range(batch_size)]
                t0 = time.perf_counter()
                r = await client.post("/api/match/candidate-jobs", json={**cv_payload, "jobs": cold_jobs})
                dt = (time.perf_counter() - t0) * 1000.0
                r.raise_for_status()
                body = r.json()
                assert body["success"] and body["processed_jobs_count"] == batch_size
                observed_algo_version = body["algorithm_version"]
                cold_ms.append(dt)

            # Warm Cache: nạp cố định 1 batch rồi chạy lại 10 lượt liên tiếp (100% LRU Hit trên JD)
            warm_jobs = [{**jd_list[k], "job_id": f"WARM-B{batch_size}-{k}"} for k in range(batch_size)]
            r_seed = await client.post("/api/match/candidate-jobs", json={**cv_payload, "jobs": warm_jobs})
            r_seed.raise_for_status()
            for _ in range(10):
                t0 = time.perf_counter()
                r = await client.post("/api/match/candidate-jobs", json={**cv_payload, "jobs": warm_jobs})
                dt = (time.perf_counter() - t0) * 1000.0
                r.raise_for_status()
                assert r.json()["success"]
                warm_ms.append(dt)

            cold_sum = summarize_latencies(cold_ms)
            warm_sum = summarize_latencies(warm_ms)
            speedup = round(cold_sum["mean_ms"] / max(warm_sum["mean_ms"], 0.01), 2)
            scenario_2[f"batch_{batch_size}_jds"] = {
                "batch_size": batch_size,
                "algorithm_version": observed_algo_version,
                "cold_cache_100pct_miss": cold_sum,
                "warm_cache_100pct_lru_hit": warm_sum,
                "warm_speedup_factor": speedup,
            }
            print(f"  ✓ Kịch bản 2 (candidate-jobs {batch_size} JD): Cold Mean={cold_sum['mean_ms']}ms -> Warm Mean={warm_sum['mean_ms']}ms (nhanh gấp {speedup}x)")

        # ----------------------------------------------------------------------
        # KỊCH BẢN 3: HTTP Concurrency Stress Test (N = 1, 5, 10, 20)
        # ----------------------------------------------------------------------
        warm_10_jobs = [{**jd_list[k], "job_id": f"STRESS-WARM-{k}"} for k in range(10)]
        await client.post("/api/match/candidate-jobs", json={**cv_payload, "jobs": warm_10_jobs})

        async def fire_one(jobs_payload: List[dict]) -> Tuple[bool, float]:
            t0 = time.perf_counter()
            try:
                r = await client.post("/api/match/candidate-jobs", json={**cv_payload, "jobs": jobs_payload})
                dt = (time.perf_counter() - t0) * 1000.0
                return (r.status_code == 200 and r.json().get("success", False)), dt
            except Exception:
                return False, (time.perf_counter() - t0) * 1000.0

        concurrency_results = []
        for n_conc in (1, 5, 10, 20):
            # Chạy 2 đợt song song N request (tổng 2*N request HTTP thật) trên Warm Cache 10 JD
            cpu_a = get_system_cpu_times()
            wall_t0 = time.perf_counter()
            all_outcomes: List[Tuple[bool, float]] = []
            for _wave in range(2):
                wave_out = await asyncio.gather(*(fire_one(warm_10_jobs) for _ in range(n_conc)))
                all_outcomes.extend(wave_out)
            wall_s = time.perf_counter() - wall_t0
            cpu_b = get_system_cpu_times()

            ok_lat = [dt for ok, dt in all_outcomes if ok]
            errs = sum(1 for ok, _ in all_outcomes if not ok)
            rss_cur, rss_peak = get_process_tree_rss_mb(uvicorn_pid)
            row = {
                "concurrency_n": n_conc,
                "mode": "warm_cache_10_jds",
                "total_requests": len(all_outcomes),
                "success_count": len(ok_lat),
                "error_count": errs,
                "error_rate_pct": round((errs / len(all_outcomes)) * 100.0, 2),
                "wall_seconds": round(wall_s, 3),
                "throughput_rps": round(len(ok_lat) / max(wall_s, 0.001), 2),
                "latency": summarize_latencies(ok_lat),
                "fastapi_rss_mb": rss_cur,
                "fastapi_peak_rss_mb": rss_peak,
                "system_cpu_pct": compute_cpu_percent(cpu_a, cpu_b),
            }
            concurrency_results.append(row)
            print(
                f"  ✓ Kịch bản 3 (Warm N={n_conc:>2}): RPS={row['throughput_rps']:>5.2f}, "
                f"P50={row['latency']['p50_ms']:>6.1f}ms, P95={row['latency']['p95_ms']:>6.1f}ms, "
                f"RAM={rss_cur}MB, CPU={row['system_cpu_pct']}%, Err={errs}"
            )

        # Thêm 1 mức Cold Concurrency N=5 (mỗi request có 10 JD hoàn toàn mới) để đối chứng kịch bản xấu nhất
        cpu_c1 = get_system_cpu_times()
        wall_c0 = time.perf_counter()
        cold_coros = [
            fire_one([{**jd_list[k], "job_id": f"STRESS-COLD-N5-U{u}-{k}"} for k in range(10)])
            for u in range(5)
        ]
        cold_out = await asyncio.gather(*cold_coros)
        wall_cs = time.perf_counter() - wall_c0
        cpu_c2 = get_system_cpu_times()
        cold_ok = [dt for ok, dt in cold_out if ok]
        cold_errs = sum(1 for ok, _ in cold_out if not ok)
        c_rss, c_peak = get_process_tree_rss_mb(uvicorn_pid)
        cold_concurrency_n5 = {
            "concurrency_n": 5,
            "mode": "cold_cache_10_unique_jds_per_req",
            "total_requests": len(cold_out),
            "success_count": len(cold_ok),
            "error_count": cold_errs,
            "error_rate_pct": round((cold_errs / len(cold_out)) * 100.0, 2),
            "wall_seconds": round(wall_cs, 3),
            "throughput_rps": round(len(cold_ok) / max(wall_cs, 0.001), 2),
            "latency": summarize_latencies(cold_ok),
            "fastapi_rss_mb": c_rss,
            "fastapi_peak_rss_mb": c_peak,
            "system_cpu_pct": compute_cpu_percent(cpu_c1, cpu_c2),
        }
        print(
            f"  ✓ Kịch bản 3B (Cold N= 5): RPS={cold_concurrency_n5['throughput_rps']:>5.2f}, "
            f"P50={cold_concurrency_n5['latency']['p50_ms']:>6.1f}ms, P95={cold_concurrency_n5['latency']['p95_ms']:>6.1f}ms, "
            f"RAM={c_rss}MB, CPU={cold_concurrency_n5['system_cpu_pct']}%"
        )

    # --------------------------------------------------------------------------
    # KỊCH BẢN 4: Ollama Local Streaming (TTFT, TPS & RSS RAM riêng của Ollama)
    # --------------------------------------------------------------------------
    scenario_4 = await benchmark_ollama_streaming(ollama_url)

    final_rss, final_peak = get_process_tree_rss_mb(uvicorn_pid)
    return {
        "fastapi_process_memory_mb": {
            "idle_rss_mb": idle_rss,
            "final_rss_mb": final_rss,
            "peak_rss_mb": final_peak,
        },
        "scenario_1_fast_filter_3320_pii_v2": scenario_1,
        "scenario_2_cold_vs_warm_cache_v2_1": scenario_2,
        "scenario_3_http_concurrency_warm": concurrency_results,
        "scenario_3b_http_concurrency_cold_n5": cold_concurrency_n5,
        "scenario_4_ollama_local_streaming": scenario_4,
    }


async def benchmark_ollama_streaming(ollama_url: str) -> dict:
    """Đo TTFT, TPS và RSS RAM tiến trình Ollama nếu máy đang bật dịch vụ Ollama tại cổng 11434."""
    async with httpx.AsyncClient(timeout=120.0) as client:
        try:
            r = await client.get(f"{ollama_url}/api/tags", timeout=2.5)
            r.raise_for_status()
            models = [m.get("name", "") for m in r.json().get("models", [])]
        except Exception as e:
            print(f"  ℹ Kịch bản 4 (Ollama): Ollama không bật trên {ollama_url} ({e.__class__.__name__}) -> bỏ qua an toàn.")
            return {
                "status": "skipped_ollama_offline",
                "ollama_url": ollama_url,
                "note": "Dịch vụ Ollama cục bộ chưa khởi chạy tại thời điểm benchmark; bật `ollama serve` rồi chạy lại để thu thêm số liệu TTFT/TPS/RAM Ollama.",
            }

        target_model = next((m for m in models if "qwen2.5:3b" in m.lower()), models[0] if models else "")
        if not target_model:
            return {"status": "skipped_no_local_model", "ollama_url": ollama_url, "available_models": models}

        prompts = [
            ("short", "Viết lại chuyên nghiệp hơn 1 dòng CV sau bằng tiếng Việt (tối đa 35 từ): Làm web bán hàng bằng ASP.NET Core và SQL Server."),
            ("medium", "Đánh giá nhanh 3 điểm mạnh ngắn gọn (tối đa 60 từ) cho ứng viên có kỹ năng C#, ASP.NET Core, Entity Framework Core, SQL Server, Docker ứng tuyển vị trí Backend .NET Intern."),
        ]

        rss_before = get_ollama_processes_rss_mb()
        runs = []
        for label, prompt in prompts:
            cpu_1 = get_system_cpu_times()
            t0 = time.perf_counter()
            ttft_ms = None
            eval_count = 0
            eval_duration_ns = 0

            async with client.stream(
                "POST",
                f"{ollama_url}/api/generate",
                json={"model": target_model, "prompt": prompt, "stream": True, "options": {"num_predict": 120, "temperature": 0.3}},
            ) as stream_resp:
                stream_resp.raise_for_status()
                async for line in stream_resp.aiter_lines():
                    if not line.strip():
                        continue
                    chunk = json.loads(line)
                    if ttft_ms is None and chunk.get("response"):
                        ttft_ms = round((time.perf_counter() - t0) * 1000.0, 2)
                    if chunk.get("done"):
                        eval_count = int(chunk.get("eval_count") or 0)
                        eval_duration_ns = int(chunk.get("eval_duration") or 0)
                        break

            total_ms = round((time.perf_counter() - t0) * 1000.0, 2)
            cpu_2 = get_system_cpu_times()
            tps = round(eval_count / (eval_duration_ns / 1e9), 2) if eval_duration_ns > 0 else 0.0
            rss_now = get_ollama_processes_rss_mb()

            # Đọc thêm dung lượng RAM + VRAM thực tế của model từ API nội bộ `/api/ps` của Ollama
            model_total_mb = 0.0
            model_vram_mb = 0.0
            try:
                ps_r = await client.get(f"{ollama_url}/api/ps", timeout=2.0)
                if ps_r.status_code == 200:
                    for pm in ps_r.json().get("models", []):
                        model_total_mb += float(pm.get("size") or 0) / (1024 * 1024)
                        model_vram_mb += float(pm.get("size_vram") or 0) / (1024 * 1024)
            except Exception:
                pass

            runs.append({
                "prompt_size": label,
                "ttft_ms": ttft_ms or total_ms,
                "total_latency_ms": total_ms,
                "generated_tokens": eval_count,
                "tokens_per_second": tps,
                "ollama_process_tree_rss_mb": rss_now["total_rss_mb"],
                "ollama_model_footprint_mb": round(model_total_mb, 2),
                "ollama_model_vram_mb": round(model_vram_mb, 2),
                "system_cpu_pct": compute_cpu_percent(cpu_1, cpu_2),
            })
            print(
                f"  ✓ Kịch bản 4 (Ollama {target_model} [{label}]): TTFT={runs[-1]['ttft_ms']}ms, "
                f"Total={total_ms}ms, TPS={tps}, Process RSS={rss_now['total_rss_mb']}MB, "
                f"Model Footprint={round(model_total_mb, 1)}MB (VRAM={round(model_vram_mb, 1)}MB)"
            )

        return {
            "status": "completed",
            "ollama_url": ollama_url,
            "model_tested": target_model,
            "ollama_rss_mb_before": rss_before["total_rss_mb"],
            "runs": runs,
        }


def main():
    parser = argparse.ArgumentParser(description="Benchmark HTTP End-to-End RQ4 (FastAPI + Ollama)")
    parser.add_argument("--port", type=int, default=8019, help="Cổng tạm chạy uvicorn (tự giải phóng sau khi xong)")
    parser.add_argument("--ollama-url", type=str, default="http://127.0.0.1:11434")
    parser.add_argument("--out", type=Path, default=DEFAULT_OUT_JSON)
    args = parser.parse_args()

    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")

    host = "127.0.0.1"
    port = args.port
    if is_port_open(host, port):
        raise RuntimeError(f"Cổng {port} đang bị tiến trình khác chiếm dụng; hãy chọn --port khác.")

    base_url = f"http://{host}:{port}"
    hw = get_hardware_info()

    print(f"[1/5] Đang khởi chạy FastAPI thật tại {base_url} (uvicorn main:app)...")
    env = os.environ.copy()
    env["KMP_DUPLICATE_LIB_OK"] = "TRUE"
    proc = subprocess.Popen(
        [sys.executable, "-m", "uvicorn", "main:app", "--host", host, "--port", str(port), "--log-level", "warning"],
        cwd=str(AI_SERVICE_DIR),
        env=env,
        stdout=subprocess.DEVNULL,
        stderr=subprocess.DEVNULL,
    )

    try:
        startup_s = asyncio.run(wait_for_fastapi_ready(base_url, timeout_s=90.0))
        bench_data = asyncio.run(run_benchmarks(base_url, proc.pid, args.ollama_url))
    finally:
        print(f"[4/5] Đang tắt toàn bộ cây tiến trình FastAPI (PID={proc.pid}) để giải phóng cổng {port}...")
        subprocess.run(["taskkill", "/F", "/T", "/PID", str(proc.pid)], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        try:
            proc.wait(timeout=5)
        except subprocess.TimeoutExpired:
            proc.kill()
        time.sleep(0.5)

    port_freed = not is_port_open(host, port)
    report = {
        "metadata": {
            "title": "SmartCV NCKH RQ4 — End-to-End HTTP Benchmark Report (FastAPI + Ollama)",
            "timestamp": datetime.now(timezone.utc).isoformat(),
            "mode": "LIVE_HTTP_SUBPROCESS",
            "host": host,
            "port_used": port,
            "port_released_after_test": port_freed,
            "fastapi_cold_startup_seconds": startup_s,
            "hardware": hw,
        },
        **bench_data,
    }

    args.out.write_text(json.dumps(report, indent=2, ensure_ascii=False), encoding="utf-8", newline="\n")
    print(f"[5/5] Hoàn tất! Cổng {port} đã giải phóng={port_freed}. Kết quả lưu tại: {args.out}")


if __name__ == "__main__":
    main()
