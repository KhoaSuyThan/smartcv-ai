"""
SMARTCV NCKH TUẦN 6 (RQ3 Thực nghiệm 2) — Bộ Kiểm Thử Tự Động cho Voice Pipeline Benchmark:
  1. Kiểm chứng thuật toán tính WER / CER và Technical Term Recall.
  2. Kiểm chứng đủ 15 mẫu âm thanh (5 VN_Pure / 5 VN_CodeSwitch / 5 EN_Tech).
  3. Kiểm thử end-to-end `--dry-run` xuất đúng báo cáo TTS Cache & STT V1/V2.
"""

import sys
import tempfile
import unittest
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parent.parent
if str(REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(REPO_ROOT))

from tests.benchmark_voice_pipeline import (
    VOICE_SAMPLES_15,
    compute_tech_term_recall,
    compute_wer_cer,
    run_voice_benchmark,
)


class TestBenchmarkVoicePipeline(unittest.TestCase):
    def test_01_wer_cer_and_tech_term_recall_math(self):
        wer0, cer0 = compute_wer_cer("Xin chào ASP.NET Core!", "xin chào asp net core")
        self.assertEqual(wer0, 0.0)
        self.assertEqual(cer0, 0.0)

        wer1, cer1 = compute_wer_cer("tôi dùng Docker và Redis", "tôi dùng Docker và")
        self.assertGreater(wer1, 15.0)
        self.assertGreater(cer1, 15.0)

        hit, total = compute_tech_term_recall(["ASP.NET Core", "Redis"], "Em dùng ASP.NET Core và red is.")
        self.assertEqual(total, 2)
        self.assertEqual(hit, 2)

    def test_02_voice_samples_15_balanced_groups(self):
        self.assertEqual(len(VOICE_SAMPLES_15), 15)
        groups = {}
        for s in VOICE_SAMPLES_15:
            groups[s["group"]] = groups.get(s["group"], 0) + 1
        self.assertEqual(groups, {"VN_Pure": 5, "VN_CodeSwitch": 5, "EN_Tech": 5})

    def test_03_dryrun_voice_benchmark(self):
        with tempfile.TemporaryDirectory() as tmp:
            tdir = Path(tmp)
            rep = run_voice_benchmark(tdir / "audio", tdir / "voice_rep.json", dry_run=True)
            self.assertEqual(rep["metadata"]["num_audio_samples"], 15)
            v1 = rep["stt_configs"]["V1_Whisper_Base_Production"]["overall"]
            self.assertEqual(v1["mean_wer_pct"], 0.0)
            self.assertEqual(v1["tech_term_recall_pct"], 100.0)


if __name__ == "__main__":
    unittest.main(verbosity=2)
