# Kế hoạch Chi tiết Giai đoạn 6 — Kiểm Định Toàn Diện, Tạo Bản Export Giảm Định Danh & Tổng Kết Nghiệm Thu

**Ngày lập:** 26/10/2026  
**Căn cứ kế hoạch cha:** `PLAN_TONG_THE_MO_RONG_VA_XUAT_DATASET.md` & `PLAN_DUYET_VA_PHAT_HANH_V3.md`  
**Mục tiêu cốt lõi:**
1. Thực thi bộ kiểm định cuối cùng (Final Validator) kiểm tra 7 tiêu chuẩn chất lượng trên toàn bộ các tập dữ liệu chuẩn hóa đã đóng gói.
2. Xây dựng bản xuất giảm định danh phục vụ ứng dụng runtime của hệ thống SmartCV (`Data/normalized/jd_project_export_v1.json`), loại bỏ triệt để mọi thông tin nhạy cảm (tên công ty thật, URL nguồn, email, số điện thoại, tên recruiter) nhưng bảo toàn 100% cấu trúc nghiệp vụ (trách nhiệm, yêu cầu, quyền lợi, kỹ năng chuẩn hóa).
3. Thiết lập bảng ánh xạ định danh ẩn danh (`company_anonymized`) và ma trận truy vết an toàn nội bộ (`Data/processed/jd_project_export_id_mapping_v1.json`).
4. Xuất bản Manifest Project Export (`Data/normalized/jd_project_export_v1_manifest.json`) đối soát mã băm SHA-256 toàn vẹn.
5. Lập Báo cáo Tổng kết Nghiệm thu Dự án Mở rộng Tập JD (`Data/normalized/history/reports/dataset_expansion_phase6_final_report_v1.md`).

---

## 1. Bộ Tiêu Chuẩn Kiểm Định Cuối Cùng (7 Final Validation Standards)

Bộ validator cuối cùng sẽ quét và kiểm tra bắt buộc:
1. **Tính Bất Biến & Duy Nhất ID:** Baseline 40 JD khớp 100% SHA-256 (`4854c7d3...`), 0 trùng ID trong toàn bộ tập dữ liệu.
2. **Khớp Chuỗi Nguồn (Span Fidelity):** 100% source spans trong các candidate mới khớp nguyên văn văn bản thô từ `khoacntt_articles_encoding_v1.json`.
3. **Kỹ Năng Chuẩn Hóa:** Canonical skill không bị trùng lặp trong cùng một JD; 100% kỹ năng có bằng chứng trích xuất nguyên văn.
4. **Nhất Quán Khử Trùng (Deduplication Consistency):** 100% bản ghi có quyết định trùng lặp rõ ràng trong ma trận kiểm kê `v3_candidate_inventory_matrix_v1.json`.
5. **Kiểm Soát An Toàn PII (Zero Contact PII):** Bản export runtime không chứa email cá nhân, số điện thoại hoặc định danh recruiter.
6. **Bảo Toàn Cờ Huấn Luyện (Training Lock):** Duy trì tuyệt đối `is_train_eligible: false` trên toàn bộ tập dữ liệu. Không tạo train JSONL.
7. **Toàn Vẹn Chữ Ký Số (Cryptographic Hashes):** Toàn bộ tệp đầu vào/đầu ra có mã băm SHA-256 khớp chính xác giữa file thực tế và manifest.

---

## 2. Đặc Tả Bản Xuất Giảm Định Danh (`jd_project_export_v1.json`)

Tách biệt rõ ràng 2 phạm vi truy cập:
- **Bản Internal Provenance (`jd_normalized_approved_v3.json`):** Lưu trữ nội bộ để kiểm toán, giữ URL, contact spans, parent IDs, offsets. Quyền truy cập: `INTERNAL_REVIEW_ONLY`.
- **Bản Project-Use Minimized (`jd_project_export_v1.json`):** Phục vụ giao diện người dùng, Matching Engine và gợi ý lộ trình nghề nghiệp. Quyền truy cập: `PROJECT_RUNTIME_USE`.

### Cấu trúc trường bản Project Export:
```json
{
  "jd_id": "JD_0003",
  "company_anonymized": "[COMPANY_001]",
  "role_title_normalized": "Network Engineer",
  "job_level": "Fresher / Junior",
  "responsibilities": [...],
  "requirements": [...],
  "benefits": [...],
  "skills": [
    {
      "skill_name": "Networking",
      "skill_type": "technical",
      "category": "Infrastructure",
      "is_required": true
    }
  ],
  "quality_metrics": {
    "responsibilities_count": 4,
    "requirements_count": 6,
    "skills_count": 5
  },
  "access_control": "PROJECT_RUNTIME_USE",
  "pii_mask_status": "PII_AUDITED_VERIFIED"
}
```

---

## 3. Danh Mục Tệp Tin Đầu Ra Giai Đoạn 6

1. `Data/normalized/jd_project_export_v1.json` — Tệp dữ liệu JD giảm định danh dùng trong ứng dụng.
2. `Data/processed/jd_project_export_id_mapping_v1.json` — Tệp ánh xạ định danh ẩn danh nội bộ.
3. `Data/normalized/jd_project_export_v1_manifest.json` — Tệp manifest chữ ký toàn vẹn của bản export.
4. `Data/normalized/history/reports/dataset_expansion_phase6_final_report_v1.md` — Báo cáo tổng kết toàn diện Giai đoạn 6.
5. Cập nhật `CHANGELOG.md` và `AI_USAGE_LOG.md`.
6. Biên dịch kiểm tra hệ thống `dotnet build -t:Compile`.
