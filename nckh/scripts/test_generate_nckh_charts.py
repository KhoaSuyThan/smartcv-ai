"""
Unit tests kiểm định liêm chính dữ liệu và chất lượng xuất bản của bộ 9 biểu đồ NCKH (300 DPI).
"""

import json
import sys
import tempfile
import unittest
from pathlib import Path

PROJECT_ROOT = Path(__file__).resolve().parents[2]
SCRIPTS_DIR = PROJECT_ROOT / "nckh" / "scripts"
if str(SCRIPTS_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPTS_DIR))

import generate_nckh_charts as gen  # noqa: E402


class TestGenerateNckhCharts(unittest.TestCase):
    def test_01_all_9_raw_json_sources_exist_and_valid(self) -> None:
        """Tất cả 9 tệp JSON nguồn thực nghiệm bắt buộc phải tồn tại và đọc hợp lệ."""
        data, hashes = gen.load_all_sources(gen.RAW_SOURCES)
        self.assertEqual(len(data), 9)
        self.assertEqual(len(hashes), 9)
        for key, digest in hashes.items():
            self.assertEqual(len(digest), 64, f"SHA-256 không hợp lệ cho nguồn {key}")
        # Xác nhận đã khóa chuẩn vàng cho cả RQ1 và RQ2
        self.assertEqual(data["rq1_gold"]["dataset_metadata"]["total_pairs"], 600)
        self.assertTrue(data["rq2_ats"]["metadata"]["has_human_gold_labels"])
        self.assertEqual(data["rq2_gold"]["dataset_metadata"]["total_pairs"], 60)

    def test_02_generate_all_9_charts_300dpi_and_manifest(self) -> None:
        """Chạy sinh đầy đủ 9 biểu đồ trong thư mục tạm, kiểm tra độ phân giải cao và SHA-256."""
        with tempfile.TemporaryDirectory() as tmpdir:
            out_dir = Path(tmpdir)
            manifest = gen.generate_all_charts(out_dir)
            self.assertEqual(manifest["dpi"], 300)
            self.assertEqual(manifest["total_figures"], 9)
            self.assertEqual(len(manifest["figures"]), 9)
            self.assertTrue((out_dir / "chart_manifest.json").exists())

            for fig in manifest["figures"]:
                img_path = out_dir / fig["filename"]
                self.assertTrue(img_path.exists(), f"Thiếu ảnh {fig['filename']}")
                self.assertGreater(img_path.stat().st_size, 40_000, f"Ảnh quá nhẹ bất thường: {fig['filename']}")
                w, h = fig["dimensions_px"]
                self.assertGreaterEqual(w, 2500, f"Độ rộng pixel quá thấp cho chuẩn 300 DPI: {fig['filename']} ({w}px)")
                self.assertGreaterEqual(h, 1300, f"Chiều cao pixel quá thấp cho chuẩn 300 DPI: {fig['filename']} ({h}px)")
                self.assertEqual(fig["sha256"], gen.compute_sha256(img_path))

    def test_03_published_nckh_charts_directory_synced_with_manifest(self) -> None:
        """Xác minh thư mục xuất bản nckh/charts khớp 100% SHA-256 với chart_manifest.json và raw sources."""
        manifest_path = gen.DEFAULT_OUTPUT_DIR / "chart_manifest.json"
        if not manifest_path.exists():
            self.skipTest("Chưa sinh nckh/charts/chart_manifest.json trước khi chạy test đồng bộ.")
        with manifest_path.open("r", encoding="utf-8") as f:
            manifest = json.load(f)

        self.assertEqual(manifest["total_figures"], 9)
        for rel_path, expected_sha in manifest["raw_sources_sha256"].items():
            actual_sha = gen.compute_sha256(PROJECT_ROOT / rel_path)
            self.assertEqual(
                actual_sha,
                expected_sha,
                f"Tệp dữ liệu gốc {rel_path} đã thay đổi so với manifest biểu đồ — cần tái sinh!",
            )
        for fig in manifest["figures"]:
            img_path = gen.DEFAULT_OUTPUT_DIR / fig["filename"]
            self.assertTrue(img_path.exists())
            self.assertEqual(gen.compute_sha256(img_path), fig["sha256"])


if __name__ == "__main__":
    unittest.main()
