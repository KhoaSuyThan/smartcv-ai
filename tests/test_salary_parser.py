"""
Test suite chuyên biệt kiểm thử thuật toán bóc tách mức lương tối đa (Salary Parser).
Mô phỏng 100% logic của HomeController.ParseMaxSalary trong C#.
Đảm bảo bao phủ các trường hợp biên: số thập phân dấu chấm/phẩy, lương năm, USD, số đầy đủ, chuỗi không đơn vị và thỏa thuận.
"""

import re
import unittest

USD_TO_VND_RATE = 25400.0


def parse_max_salary(salary: str | None) -> float:
    """Mô phỏng chính xác thuật toán ParseMaxSalary trong C# HomeController."""
    if not salary or not salary.strip():
        return -1.0

    s = salary.strip().lower()

    # Các từ khóa không xác định
    unknown_keywords = [
        "thỏa thuận", "thoả thuận", "cạnh tranh", 
        "theo quy định", "theo hợp đồng", "negotiable", "thương lượng"
    ]
    if any(k in s for k in unknown_keywords):
        return -1.0

    try:
        is_per_year = any(k in s for k in ["/ year", "/year", "per year", "/năm", "/nam", "mỗi năm"])

        # 1. Dạng K / year (USD)
        if is_per_year and "k" in s:
            matches_k = re.findall(r"(\d+(?:[.,]\d+)?)\s*k", s, re.IGNORECASE)
            if matches_k:
                max_val = max(float(m.replace(",", ".")) for m in matches_k)
                if max_val > 0:
                    return (max_val * 1000.0 * USD_TO_VND_RATE) / 12.0

        # 1.2. Dạng Triệu / năm
        if is_per_year and ("triệu" in s or "trieu" in s or re.search(r"\btr\b", s)):
            matches_yr_tr = re.findall(r"(\d+(?:[.,]\d+)?)", s)
            if matches_yr_tr:
                max_val = max(float(m.replace(",", ".")) for m in matches_yr_tr)
                if max_val > 0:
                    return (max_val * 1_000_000.0) / 12.0

        # 2. Dạng số đầy đủ có phân tách hàng nghìn (ví dụ: "15.000.000 - 25.000.000 VNĐ")
        matches_full = re.findall(r"\b(\d{1,3}(?:[.,]\d{3}){2,})\b", s)
        if matches_full:
            clean_nums = [float(re.sub(r"[.,]", "", m)) for m in matches_full]
            max_val = max(clean_nums)
            if max_val > 0:
                return max_val / 12.0 if is_per_year else max_val

        # 3. Dạng "triệu" hoặc "tr" (hỗ trợ số thập phân dấu chấm/phẩy)
        if "triệu" in s or "trieu" in s or re.search(r"\btr\b", s):
            matches_tr = re.findall(r"(\d+(?:[.,]\d+)?)", s)
            if matches_tr:
                max_val = max(float(m.replace(",", ".")) for m in matches_tr)
                if max_val > 0:
                    return max_val * 1_000_000.0

        # 4. Dạng USD / $ (hỗ trợ cả hậu tố 'k' như $2k - $3k, 2.5K USD và số đầy đủ như $1000 - $2500)
        if "usd" in s or "$" in s:
            # 4.1. Kiểm tra nếu có hậu tố 'k' (ví dụ: "$2k - $3k", "2.5K USD/tháng")
            matches_usd_k = re.findall(r"(\d+(?:[.,]\d+)?)\s*k", s, re.IGNORECASE)
            if matches_usd_k:
                max_val_k = max(float(m.replace(",", ".")) for m in matches_usd_k)
                if max_val_k > 0:
                    monthly_vnd = max_val_k * 1000.0 * USD_TO_VND_RATE
                    return monthly_vnd / 12.0 if is_per_year else monthly_vnd

            # 4.2. Dạng USD thông thường không có 'k'
            matches_usd = re.findall(r"(\d[\d,.]*)", s)
            if matches_usd:
                clean_usd = [float(re.sub(r"[,.]", "", m)) for m in matches_usd]
                max_val = max(clean_usd)
                if max_val > 0:
                    return (max_val * USD_TO_VND_RATE) / 12.0 if is_per_year else (max_val * USD_TO_VND_RATE)

        # 5. Chuỗi số không ghi rõ đơn vị
        general_nums = re.findall(r"(\d+(?:[.,]\d+)?)", s)
        if general_nums:
            max_val = max(float(m.replace(",", ".")) for m in general_nums)
            if max_val > 0:
                if max_val <= 150:
                    return max_val * 1_000_000.0
                if max_val <= 10000:
                    return max_val * USD_TO_VND_RATE
                return max_val
    except Exception:
        pass

    return -1.0


class TestSalaryParser(unittest.TestCase):
    def test_decimal_numbers(self):
        """Kiểm thử số thập phân dạng dấu chấm và dấu phẩy."""
        self.assertEqual(parse_max_salary("1.5 - 2.5 triệu"), 2_500_000.0)
        self.assertEqual(parse_max_salary("2,5 - 3,5 triệu"), 3_500_000.0)
        self.assertEqual(parse_max_salary("8,5 - 15 triệu"), 15_000_000.0)
        self.assertEqual(parse_max_salary("12.5 triệu VNĐ/Tháng"), 12_500_000.0)

    def test_yearly_salaries(self):
        """Kiểm thử lương theo năm quy đổi sang tháng."""
        # 195K USD / year -> 195 * 1000 * 25400 / 12 = 412,750,000 VND
        expected_195k = (195.0 * 1000.0 * 25400.0) / 12.0
        self.assertAlmostEqual(parse_max_salary("145K - 195K / year"), expected_195k, places=2)

        # 120K USD / year -> 120 * 1000 * 25400 / 12 = 254,000,000 VND
        expected_120k = (120.0 * 1000.0 * 25400.0) / 12.0
        self.assertAlmostEqual(parse_max_salary("90K - 120K / year"), expected_120k, places=2)

        # 240 triệu / năm -> 240 * 1,000,000 / 12 = 20,000,000 VND
        self.assertEqual(parse_max_salary("120 - 240 triệu/năm"), 20_000_000.0)

    def test_full_format_vnd(self):
        """Kiểm thử định dạng số đầy đủ hàng triệu."""
        self.assertEqual(parse_max_salary("15.000.000 - 25.000.000 VNĐ"), 25_000_000.0)
        self.assertEqual(parse_max_salary("8,000,000 - 12,000,000 VND"), 12_000_000.0)

    def test_usd_monthly(self):
        """Kiểm thử USD theo tháng dạng đầy đủ."""
        self.assertEqual(parse_max_salary("$1000 - $2500"), 2500.0 * 25400.0)
        self.assertEqual(parse_max_salary("1500 USD"), 1500.0 * 25400.0)

    def test_usd_with_k_suffix(self):
        """Kiểm thử USD dạng có hậu tố K ($2k - $3k, 2.5K USD/tháng)."""
        self.assertEqual(parse_max_salary("$2k - $3k"), 3000.0 * 25400.0)
        self.assertEqual(parse_max_salary("2.5K USD/tháng"), 2500.0 * 25400.0)
        self.assertEqual(parse_max_salary("$1.5k - $2k"), 2000.0 * 25400.0)

    def test_unspecified_units(self):
        """Kiểm thử chuỗi lương không ghi rõ đơn vị."""
        self.assertEqual(parse_max_salary("15 - 20"), 20_000_000.0)
        self.assertEqual(parse_max_salary("35"), 35_000_000.0)

    def test_non_fixed_salaries(self):
        """Kiểm thử các chuỗi lương không cố định (xếp cuối cùng)."""
        self.assertEqual(parse_max_salary("Thỏa thuận"), -1.0)
        self.assertEqual(parse_max_salary("Thoả thuận"), -1.0)
        self.assertEqual(parse_max_salary("Cạnh tranh"), -1.0)
        self.assertEqual(parse_max_salary("Theo quy định"), -1.0)
        self.assertEqual(parse_max_salary("Theo hợp đồng"), -1.0)
        self.assertEqual(parse_max_salary(""), -1.0)
        self.assertEqual(parse_max_salary(None), -1.0)

    def test_sorting_monotonicity(self):
        """Kiểm thử tính đơn điệu khi sắp xếp giảm dần một danh sách lương hỗn hợp."""
        sample_salaries = [
            "Thỏa thuận",
            "8 - 15 triệu",
            "145K - 195K / year",
            "100 triệu VNĐ/Tháng",
            "20 - 30 triệu VNĐ/Tháng",
            "Cạnh tranh",
            "90K - 120K / year",
            "15.000.000 - 25.000.000 VNĐ",
            "1.5 - 2.5 triệu"
        ]

        sorted_list = sorted(sample_salaries, key=lambda s: parse_max_salary(s), reverse=True)

        parsed_values = [parse_max_salary(s) for s in sorted_list]
        for i in range(len(parsed_values) - 1):
            self.assertGreaterEqual(
                parsed_values[i], parsed_values[i + 1],
                f"Lỗi sắp xếp: {sorted_list[i]} ({parsed_values[i]}) đứng trước {sorted_list[i+1]} ({parsed_values[i+1]})"
            )

        # 195K/year (~412M) phải đứng đầu, Thỏa thuận và Cạnh tranh (-1) phải đứng cuối
        self.assertEqual(sorted_list[0], "145K - 195K / year")
        self.assertEqual(sorted_list[1], "90K - 120K / year")
        self.assertEqual(sorted_list[2], "100 triệu VNĐ/Tháng")
        self.assertEqual(sorted_list[-1] in ["Thỏa thuận", "Cạnh tranh"], True)
        self.assertEqual(sorted_list[-2] in ["Thỏa thuận", "Cạnh tranh"], True)


if __name__ == "__main__":
    unittest.main()
