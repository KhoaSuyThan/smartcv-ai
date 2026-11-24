"""
SMARTCV NCKH TUẦN 6 (Phần 3 / RQ4) — Kiểm Thử Tự Động Kết Quả Benchmark HTTP End-to-End
(`tests/results_rq4_e2e.json`) và Xác Minh Giải Phóng Cổng Mạng An Toàn.
"""

import json
import socket
import unittest
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parent.parent
RQ4_JSON = REPO_ROOT / "tests" / "results_rq4_e2e.json"


class TestBenchmarkHttpE2eRq4(unittest.TestCase):
    def test_01_rq4_results_complete_and_port_released(self):
        """Xác minh đủ 4 kịch bản HTTP E2E, chạy đúng pii_v2 + Matcher v2.1 và cổng thử nghiệm đã được giải phóng."""
        self.assertTrue(RQ4_JSON.exists(), "Chưa chạy tests/benchmark_http_e2e_rq4.py")
        data = json.loads(RQ4_JSON.read_text(encoding="utf-8"))

        meta = data["metadata"]
        self.assertEqual(meta["mode"], "LIVE_HTTP_SUBPROCESS")
        self.assertTrue(meta["port_released_after_test"], "Tiến trình thử nghiệm phải giải phóng cổng sau khi chạy xong")

        # Xác minh thực tế cổng 8019 hiện tại đang trống
        with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as s:
            s.settimeout(0.5)
            self.assertNotEqual(s.connect_ex((meta["host"], meta["port_used"])), 0, f"Cổng {meta['port_used']} vẫn đang bị chiếm dụng!")

        # Kịch bản 1: Fast Filter trên 3.320 CV pii_v2
        s1 = data["scenario_1_fast_filter_3320_pii_v2"]
        self.assertEqual(s1["dataset_version"], "pii_v2")
        self.assertEqual(s1["total_cvs_scanned"], 3320)
        self.assertGreater(s1["fastapi_rss_mb"], 100.0)
        self.assertGreater(s1["http_e2e_latency"]["p50_ms"], 0.0)

        # Kịch bản 2: Cold vs Warm Cache LRU Hit (Warm phải nhanh hơn Cold rõ rệt trên cả batch 10 và 20 JD)
        s2 = data["scenario_2_cold_vs_warm_cache_v2_1"]
        for key in ("batch_10_jds", "batch_20_jds"):
            b = s2[key]
            self.assertEqual(b["algorithm_version"], "v2.1-semantic-hybrid")
            self.assertGreater(b["warm_speedup_factor"], 1.5, f"Warm LRU Cache phải tăng tốc > 1.5x ở {key}")
            self.assertLess(b["warm_cache_100pct_lru_hit"]["mean_ms"], b["cold_cache_100pct_miss"]["mean_ms"])

        # Kịch bản 3: HTTP Concurrency N = 1, 5, 10, 20 -> 0 lỗi
        s3 = data["scenario_3_http_concurrency_warm"]
        self.assertEqual([r["concurrency_n"] for r in s3], [1, 5, 10, 20])
        for row in s3:
            self.assertEqual(row["error_count"], 0, f"HTTP Concurrency N={row['concurrency_n']} có lỗi!")
            self.assertGreater(row["throughput_rps"], 0.0)
            self.assertGreater(row["fastapi_rss_mb"], 100.0)

        # Kịch bản 3B: Cold Concurrency N = 5 -> 0 lỗi
        s3b = data["scenario_3b_http_concurrency_cold_n5"]
        self.assertEqual(s3b["error_count"], 0)
        self.assertEqual(s3b["concurrency_n"], 5)

        # Kịch bản 4: Ollama đã được đo hoặc ghi nhận trạng thái offline minh bạch
        s4 = data["scenario_4_ollama_local_streaming"]
        self.assertIn(s4["status"], {"completed", "skipped_ollama_offline", "skipped_no_local_model"})


if __name__ == "__main__":
    unittest.main(verbosity=2)
