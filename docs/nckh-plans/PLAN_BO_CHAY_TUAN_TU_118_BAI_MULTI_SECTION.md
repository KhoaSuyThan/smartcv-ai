# Kế hoạch Triển khai Bộ Chạy Tuần Tự Tự Động 118 Bài Multi-Section (Automated Sequential Batch Runner)

**Ngày lập:** 26/10/2026  
**Căn cứ kế hoạch cha:** `PLAN_TACH_VA_CHUAN_HOA_JD_CON.md`  
**Mục tiêu:** Xử lý tuần tự và tự động toàn bộ 118 bài viết cha multi-section còn lại trong hàng đợi `section_splitter_expansion_queue_v1.json`, phân lô thành các batch nhỏ có kiểm định riêng, lưu checkpoint sau mỗi batch và ngắt mạch (circuit breaker) nếu phát hiện bất thường, không làm gián đoạn tiến độ và không lan truyền lỗi.

---

## 1. Phân Lô Thực Hiện (Batch Partitioning)

- **Tổng số bài cha cần xử lý:** 118 bài viết mang trạng thái `PENDING_SPLIT` trong `queue_multi_jd_sectioned`.
- **Kích thước mỗi lô:** 10 – 15 bài cha / batch.
- **Dự kiến:** Khoảng 10 batch (từ `BATCH_02` đến `BATCH_11`).
  *(Lưu ý: `BATCH_01` đã gồm 8 bài cha đầu tiên; bài `ART_0366` được ghi nhận thuộc `BATCH_02_PILOT`).*

---

## 2. Quy Trình Xử Lý Trong Từng Batch (Batch Execution Workflow)

Mỗi bài cha trong batch sẽ đi qua pipeline 5 bước khép kín:

```
[Bài cha thô Unicode] 
   --> 1. Nhận diện tiêu đề vai trò & offsets ranh giới không chồng lấn
   --> 2. Phân tách khối nội dung (Mô tả, Yêu cầu, Quyền lợi, Shared context)
   --> 3. Trích xuất kỹ năng chuẩn hóa có bằng chứng nguyên văn 100%
   --> 4. Kiểm định tự động 7 tiêu chuẩn (Validator)
   --> 5. Lưu Checkpoint & Cập nhật Queue
```

### Xử lý Ngoại lệ An Toàn (Safe Fallback):
- Nếu bài cha chỉ liệt kê tên chức danh mà không có mô tả/yêu cầu riêng từng vị trí:
  $\rightarrow$ Đánh dấu `BATCH_XX_SKIPPED_INSUFFICIENT_DETAIL` trong queue, không sinh candidate rác.
- Nếu bài cha có URL trùng baseline (`possible_existing_jd: true`):
  $\rightarrow$ Đánh dấu cờ đối soát trùng lặp `POSSIBLE_DUPLICATE_BASELINE` để rà soát kỹ.

---

## 3. Cơ Chế Ngắt Mạch (Circuit Breaker & Checkpointing)

1. **Kiểm định từng Batch:**
   - Ranh giới: $0 \le \text{char\_start} < \text{char\_end} \le \text{len(raw\_article\_text)}$.
   - Khớp chuỗi: 100% text của responsibilities, requirements, benefits, provenance và evidence spans phải tìm thấy nguyên văn trong bài thô.
   - PII check: 0 email cá nhân, số điện thoại trong các trường nghiệp vụ.
   - Training lock: `is_train_eligible: false`.
2. **Hành vi khi có lỗi:**
   - DỪNG NGAY LẬP TỨC vòng lặp xử lý.
   - Giữ nguyên trạng thái checkpoint của các batch trước đã hoàn tất.
   - Xuất báo cáo chẩn đoán nguyên nhân lỗi tại bài viết/batch cụ thể để người dùng can thiệp.
3. **Lưu Checkpoint:**
   - `Data/processed/section_splitter_batch_XX_candidates.json`
   - `Data/normalized/section_splitter_batch_XX_normalized_v1.json`
   - Cập nhật trực tiếp `section_splitter_expansion_queue_v1.json`.

---

## 4. Danh Mục Tệp Tin Đầu Ra Dự Kiến

1. Các cặp tệp candidates và normalized theo từng batch (`batch_02` đến `batch_11`).
2. Cập nhật trạng thái của 118 bài cha trong `section_splitter_expansion_queue_v1.json`.
3. Báo cáo tổng kết toàn bộ quá trình chạy tự động tại `Data/normalized/history/reports/automated_expansion_run_report_v1.md`.
4. Cập nhật bảng kiểm kê tổng thể `v3_candidate_inventory_matrix_v2.json`.
