"""
Unit test kiểm định tính toàn vẹn và nhất quán của bộ tài liệu công bố trong nckh/final/.
"""

import re
import unittest
from pathlib import Path

PROJECT_ROOT = Path(__file__).resolve().parents[2]
FINAL_DIR = PROJECT_ROOT / "nckh" / "final"
CHARTS_DIR = PROJECT_ROOT / "nckh" / "charts"


class TestNckhFinalIntegrity(unittest.TestCase):
    def test_01_final_documents_exist_and_non_empty(self) -> None:
        """Cả 3 tài liệu công bố trong nckh/final phải tồn tại và đủ nội dung thực chất."""
        expected_files = [
            ("BAO_CAO_TONG_KET_NCKH.md", 12_000),
            ("PAPER_DRAFT_SMARTCV_IMRAD.md", 5_000),
            ("DEFENSE_QA_AND_TRACEABILITY.md", 3_000),
        ]
        for fname, min_bytes in expected_files:
            fpath = FINAL_DIR / fname
            self.assertTrue(fpath.exists(), f"Thiếu tài liệu {fname}")
            self.assertGreater(fpath.stat().st_size, min_bytes, f"Tài liệu {fname} quá ngắn bất thường")

    def test_02_report_embeds_all_9_existing_charts_and_20_refs(self) -> None:
        """Báo cáo tổng kết phải nhúng đủ 9 ảnh fig1..fig9 hợp lệ và đủ 20 nguồn tham khảo [1]..[20]."""
        report_path = FINAL_DIR / "BAO_CAO_TONG_KET_NCKH.md"
        text = report_path.read_text(encoding="utf-8")

        chart_links = re.findall(r"!\[[^\]]*\]\((\.\./charts/fig\d+_[^)]+\.png)\)", text)
        self.assertEqual(len(chart_links), 9, f"Phải nhúng đủ 9 biểu đồ, hiện thấy {len(chart_links)}")
        for rel in chart_links:
            resolved = (FINAL_DIR / rel).resolve()
            self.assertTrue(resolved.exists(), f"Đường dẫn ảnh bị gãy: {rel}")
            self.assertEqual(resolved.parent, CHARTS_DIR.resolve())

        for idx in range(1, 21):
            self.assertIn(f"[{idx}]", text, f"Thiếu tài liệu tham khảo [{idx}] trong Báo cáo Tổng kết")

    def test_03_no_local_file_urls_in_nckh_markdown(self) -> None:
        """Mọi tài liệu Markdown trong nckh/ phải dùng đường dẫn tương đối chuẩn GitHub, không dính file:/// cục bộ."""
        md_files = [PROJECT_ROOT / "nckh" / "README.md", *sorted(FINAL_DIR.glob("*.md"))]
        for md_path in md_files:
            content = md_path.read_text(encoding="utf-8")
            self.assertNotIn("file:///", content, f"Phát hiện đường dẫn cục bộ file:/// trong {md_path.name}")
            self.assertNotRegex(content, r"[A-Za-z]:/Users/", f"Phát hiện đường dẫn máy cá nhân trong {md_path.name}")


if __name__ == "__main__":
    unittest.main()
