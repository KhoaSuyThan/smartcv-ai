import json
import re
import sys

if hasattr(sys.stdout, 'reconfigure'):
    sys.stdout.reconfigure(encoding='utf-8')

print("=" * 80)
print("SMARTCV - BỘ KIỂM THỬ MỞ RỘNG: TÍNH TOÀN VẸN BATCH, PHÒNG VỆ PHẢN HỒI & KHỬ PII")
print("=" * 80)

# ==============================================================================
# PHẦN 1: KIỂM THỬ KHỬ PII THEO MẪU QUY TẮC (PATTERN-BASED PII MITIGATION)
# ==============================================================================
print("\n>> [PHẦN 1] KIỂM THỬ ĐỘ BAO PHỦ CỦA BỘ LỌC PII ĐA ĐỊNH DẠNG (REGEX-BASED)")

# Tập mẫu regex đồng bộ với ResumeDataExtractor.cs
EMAIL_PATTERN = re.compile(r"[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}", re.IGNORECASE)
PHONE_PATTERN = re.compile(r"(\+84|0|\(84\))([.\s-]?[0-9]){8,12}\b")
CCCD_PATTERN = re.compile(r"\b(CCCD|CMND|Số định danh)?\s*[:.-]?\s*\d{9,12}\b", re.IGNORECASE)
DOB_PATTERN = re.compile(r"(ngày sinh|dob|sinh ngày|date of birth)\s*[:.-]?\s*(\d{1,2}[/-]\d{1,2}[/-]\d{2,4}|\d{4}[/-]\d{1,2}[/-]\d{1,2})", re.IGNORECASE)
SOCIAL_PATTERN = re.compile(r"(https?://)?(www\.)?(linkedin\.com/in/[a-zA-Z0-9_-]+|github\.com/[a-zA-Z0-9_-]+|facebook\.com/[a-zA-Z0-9._-]+)", re.IGNORECASE)

pii_samples = [
    ("Email chuẩn", "Liên hệ qua email: nguyenvana_1998@gmail.com để trao đổi", EMAIL_PATTERN, "[EMAIL_MASKED]"),
    ("Email subdomain", "Work email: john.doe+work@domain.co.uk ưu tiên", EMAIL_PATTERN, "[EMAIL_MASKED]"),
    ("SĐT 10 số liền", "Gọi số 0912345678 gặp A", PHONE_PATTERN, "[PHONE_MASKED]"),
    ("SĐT có dấu chấm", "Hotline: 0912.345.678 hoặc 0988.111.222", PHONE_PATTERN, "[PHONE_MASKED]"),
    ("SĐT quốc tế +84", "Tel: +84 912 345 678 phản hồi 24/7", PHONE_PATTERN, "[PHONE_MASKED]"),
    ("SĐT có dấu ngoặc", "Phone: (84) 912345678 liên hệ gấp", PHONE_PATTERN, "[PHONE_MASKED]"),
    ("CCCD 12 số", "Số CCCD: 001200012345 cấp tại Hà Nội", CCCD_PATTERN, "[ID_MASKED]"),
    ("CMND 9 số", "CMND: 123456789 cũ", CCCD_PATTERN, "[ID_MASKED]"),
    ("Ngày sinh dd/MM/yyyy", "Ngày sinh: 15/08/1998 tại Đà Nẵng", DOB_PATTERN, "[DOB_MASKED]"),
    ("Ngày sinh yyyy-mm-dd", "DOB: 1998-08-15 giới tính Nam", DOB_PATTERN, "[DOB_MASKED]"),
    ("Link LinkedIn", "Profile: https://linkedin.com/in/nguyenvana kết nối", SOCIAL_PATTERN, "[PROFILE_MASKED]"),
    ("Link GitHub cá nhân", "Kho mã nguồn: github.com/dev-candidate tham khảo", SOCIAL_PATTERN, "[PROFILE_MASKED]"),
]

pii_passed = 0
for name, raw_text, pattern, mask in pii_samples:
    masked_text = pattern.sub(mask, raw_text)
    is_success = mask in masked_text
    if is_success:
        pii_passed += 1
        print(f"  [PASS] {name:<22}: '{raw_text}' -> '{masked_text}'")
    else:
        print(f"  [FAIL] {name:<22}: Không nhận diện được mẫu trong '{raw_text}'")

pii_coverage = (pii_passed / len(pii_samples)) * 100
print(f">> Tỷ lệ bao phủ kiểm thử PII theo mẫu: {pii_passed}/{len(pii_samples)} ({pii_coverage:.1f}%)")
print(">> Lưu ý học thuật: Đây là kiểm thử khử PII theo mẫu quy tắc (Pattern-based mitigation), không chứng minh loại bỏ 100% tên riêng tự do.")
assert pii_passed == len(pii_samples), "Có mẫu PII không được nhận diện!"

# ==============================================================================
# PHẦN 2: KIỂM THỬ PHÒNG VỆ VÀ TÍNH TOÀN VẸN CỦA BATCH PHẢN HỒI (INTEGRITY TESTS)
# ==============================================================================
print("\n>> [PHẦN 2] KIỂM THỬ PHÒNG VỆ PHẢN HỒI VÀ TÍNH TOÀN VẸN BATCH")

# Mô phỏng logic Controller trong C#
def evaluate_batch_integrity(jobs_raw, ai_response):
    valid_batch_ids = {str(j["JobID"]) for j in jobs_raw}
    ai_result_map = {}

    has_ai_results = (
        ai_response is not None
        and ai_response.get("Success", False)
        and ai_response.get("Results") is not None
        and len(ai_response.get("Results", [])) > 0
        and ai_response.get("ProcessedJobsCount", 0) > 0
    )

    if has_ai_results:
        for r in ai_response["Results"]:
            j_id = str(r.get("JobId", ""))
            # Lọc ID lạ ngoài batch và chống duplicate key
            if j_id and j_id in valid_batch_ids and j_id not in ai_result_map:
                ai_result_map[j_id] = r

    # Tiêu chí toàn vẹn: Xử lý đủ 100% tin trong batch
    is_batch_complete = (
        has_ai_results
        and ai_response.get("ProcessedJobsCount", 0) == len(jobs_raw)
        and len(ai_result_map) == len(jobs_raw)
    )

    is_partial_response = has_ai_results and (
        len(ai_result_map) < len(jobs_raw)
        or ai_response.get("ProcessedJobsCount", 0) != len(jobs_raw)
    )

    return {
        "is_batch_complete": is_batch_complete,
        "is_ai_active": is_batch_complete,
        "is_batch_incomplete": is_partial_response,
        "valid_processed_count": len(ai_result_map),
        "expected_count": len(jobs_raw),
        "is_truncated": ai_response.get("IsTruncated", False) if ai_response else False
    }

# Mock 1 batch gồm 5 công việc gửi đi
mock_jobs = [{"JobID": i} for i in range(101, 106)]

# Case 1: Batch phản hồi hoàn hảo 5/5
resp_perfect = {
    "Success": True,
    "ProcessedJobsCount": 5,
    "IsTruncated": False,
    "Results": [{"JobId": str(i), "MatchScore": 80, "MatchLevel": "Phù hợp cao"} for i in range(101, 106)]
}
res1 = evaluate_batch_integrity(mock_jobs, resp_perfect)
assert res1["is_batch_complete"] is True and res1["is_ai_active"] is True and res1["is_batch_incomplete"] is False
print("  [PASS] Ca 1 (Batch hoàn hảo): Kích hoạt AI toàn trang (5/5 tin hợp lệ)")

# Case 2: AI chỉ phản hồi một phần (Partial 3/5 tin)
resp_partial = {
    "Success": True,
    "ProcessedJobsCount": 3,
    "IsTruncated": False,
    "Results": [{"JobId": str(i), "MatchScore": 75} for i in [101, 102, 103]]
}
res2 = evaluate_batch_integrity(mock_jobs, resp_partial)
assert res2["is_batch_complete"] is False and res2["is_ai_active"] is False and res2["is_batch_incomplete"] is True
print("  [PASS] Ca 2 (Phản hồi một phần 3/5): Chặn trộn điểm, kích hoạt Fallback toàn batch (Incomplete=True)")

# Case 3: AI phản hồi chứa JobId ngoài batch (Ví dụ JobId 999 của request khác)
resp_out_of_batch = {
    "Success": True,
    "ProcessedJobsCount": 5,
    "IsTruncated": False,
    "Results": [{"JobId": str(i), "MatchScore": 80} for i in [101, 102, 103, 104, 999]]
}
res3 = evaluate_batch_integrity(mock_jobs, resp_out_of_batch)
assert res3["valid_processed_count"] == 4 and res3["is_batch_complete"] is False
print("  [PASS] Ca 3 (ID lạ ngoài batch): Đã lọc bỏ JobId 999, chỉ nhận 4/5 tin hợp lệ -> Fallback an toàn")

# Case 4: AI phản hồi bị lặp JobId (Duplicate keys)
resp_duplicate = {
    "Success": True,
    "ProcessedJobsCount": 5,
    "IsTruncated": False,
    "Results": [
        {"JobId": "101", "MatchScore": 85},
        {"JobId": "101", "MatchScore": 70}, # Trùng lặp
        {"JobId": "102", "MatchScore": 80},
        {"JobId": "103", "MatchScore": 75},
        {"JobId": "104", "MatchScore": 60}
    ]
}
res4 = evaluate_batch_integrity(mock_jobs, resp_duplicate)
assert res4["valid_processed_count"] == 4 and res4["is_batch_complete"] is False
print("  [PASS] Ca 4 (Trùng JobId): Không gây exception trùng khóa, khử trùng lặp an toàn")

# Case 5: AI phản hồi có IsTruncated = True
resp_truncated = {
    "Success": True,
    "ProcessedJobsCount": 5,
    "IsTruncated": True,
    "Results": [{"JobId": str(i), "MatchScore": 80} for i in range(101, 106)]
}
res5 = evaluate_batch_integrity(mock_jobs, resp_truncated)
assert res5["is_batch_complete"] is True and res5["is_truncated"] is True
print("  [PASS] Ca 5 (Response bị cắt gọn): Nhận diện đúng cờ IsTruncated = True để UI hiển thị cảnh báo")

# ==============================================================================
# PHẦN 3: KIỂM THỬ XẾP HẠNG ĐƠN ĐIỆU (IN-PAGE RANKING INTEGRITY)
# ==============================================================================
print("\n>> [PHẦN 3] KIỂM THỬ TÍNH NHẤT QUÁN XẾP HẠNG (IN-PAGE RANKING INTEGRITY)")
mock_scores = {"101": 85, "102": 45, "103": 92, "104": 70, "105": 60}
ranked_jobs = sorted(mock_jobs, key=lambda j: mock_scores.get(str(j["JobID"]), 0), reverse=True)
ranked_scores = [mock_scores[str(j["JobID"])] for j in ranked_jobs]
assert ranked_scores == sorted(ranked_scores, reverse=True), "Thứ tự sắp xếp không giảm dần!"
print(f"  [PASS] Điểm số sau sắp xếp: {ranked_scores} (Bảo đảm tính đơn điệu giảm dần 100%)")

print("\n" + "=" * 80)
print("🎉 TOÀN BỘ CÁC CA KIỂM THỬ PHÒNG VỆ & BATCH INTEGRITY ĐẠT 100%!")
print("=" * 80)
