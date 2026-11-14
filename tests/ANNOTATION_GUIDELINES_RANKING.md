# HƯỚNG DẪN GÁN NHÃN ĐÁNH GIÁ CHẤT LƯỢNG XẾP HẠNG (SMARTCV-13)
# RANKING RELEVANCE ANNOTATION GUIDELINES & PROTOCOL

Tài liệu này xác lập tiêu chuẩn khoa học để xây dựng và thẩm định tập dữ liệu đánh giá chất lượng xếp hạng (Information Retrieval / Relevance Ranking) cho bài toán gợi ý việc làm theo hồ sơ ứng viên (CV-to-Job Matching) trong dự án SmartCV.

---

## 1. CÂU HỎI NGHIÊN CỨU & PHẠM VI ĐÁNH GIÁ (GIAI ĐOẠN 1)

* **Câu hỏi nghiên cứu:** Trên cùng một hồ sơ ứng viên ($CV$) và cùng một danh sách công việc ứng viên ($Candidate\ JDs$), thuật toán **Semantic Hybrid** có xếp các việc làm phù hợp lên vị trí cao hơn thuật toán **Keyword Matching** hay không?
* **Quy ước Listwise Ranking:**
  * Mỗi hồ sơ $CV$ đóng vai trò là một **Truy vấn (Query $Q$)**.
  * Mỗi tin tuyển dụng đóng vai trò là một **Mục ứng viên (Candidate Item $D$)**.
  * Mỗi cặp $(Q, D)$ được gán một nhãn mức độ liên quan $y \in \{0, 1, 2\}$ bởi con người trước khi chạy thực nghiệm.
  * Mọi thuật toán tham gia đối chứng bắt buộc phải nhận cùng một danh sách ứng viên $C_Q = \{D_1, D_2, \dots, D_M\}$ cho cùng một truy vấn $Q$.

---

## 2. THANG ĐO MỨC ĐỘ LIÊN QUAN (RELEVANCE SCALE)

Người chấm (Annotator) đánh giá dựa trên mức độ đáp ứng năng lực giữa nội dung CV và yêu cầu của JD theo thang 3 mức (Graded Relevance):

| Nhãn ($y$) | Mức độ | Định nghĩa tiêu chuẩn đánh giá |
| :---: | :--- | :--- |
| **0** | **Không phù hợp (Irrelevant)** | • Ứng viên lệch ngành hoàn toàn (ví dụ: Kế toán nộp DevOps).<br>• Hoặc ứng viên thiếu toàn bộ các kỹ năng kỹ thuật cốt lõi bắt buộc của JD.<br>• Hoặc ứng viên chỉ có 1 kỹ năng phụ/điểm cộng nhưng không có chuyên môn chính (Bẫy False Positive). |
| **1** | **Phù hợp một phần (Partially Relevant)** | • Ứng viên đáp ứng được một phần các yêu cầu cơ bản (nền tảng chung về lập trình, logic, cơ sở dữ liệu).<br>• Thiếu một số kỹ năng cốt lõi quan trọng hoặc thiếu số năm kinh nghiệm yêu cầu.<br>• Hoặc ứng viên thuộc trường hợp chuyển mảng (ví dụ: Java Developer ứng tuyển vị trí .NET Core Developer). |
| **2** | **Rất phù hợp (Highly Relevant)** | • Ứng viên đáp ứng đầy đủ và vượt trội các yêu cầu cốt lõi bắt buộc.<br>• Kỹ năng đã được chứng minh qua các dự án hoặc kinh nghiệm thực chiến nêu rõ trong CV.<br>• Cấp bậc và chức danh tương thích với yêu cầu của vị trí tuyển dụng. |

---

## 3. NGUYÊN TẮC CHẤM NHÃN KHÁCH QUAN (ANNOTATION PRINCIPLES)

1. **Độc lập với thuật toán (Blind Evaluation):** Người chấm chỉ đọc nội dung thuần túy của CV và JD; tuyệt đối không được xem trước điểm số, xếp hạng hoặc giải thích do bất kỳ thuật toán nào tạo ra.
2. **Dựa trên bằng chứng văn bản (Evidence-based):** 
   - Đánh giá dựa trên những gì ứng viên thực sự viết trong CV. 
   - Không tự suy diễn ứng viên "chắc là biết" một kỹ năng nếu CV hoàn toàn không đề cập hoặc không có dự án chứng minh.
3. **Phân định rõ Kỹ năng cốt lõi vs Kỹ năng phụ:**
   - Kỹ năng cốt lõi (Core Requirements): Là các kỹ năng bắt buộc để làm việc (ví dụ: Backend .NET bắt buộc phải có C#, ASP.NET Core, SQL Server).
   - Kỹ năng cộng điểm (Bonus/Preferred): Là kỹ năng phụ trợ (ví dụ: "biết thêm Vue/React là lợi thế"). Sự xuất hiện của kỹ năng phụ không được phép biến một CV trái ngành thành "Phù hợp cao".

---

## 4. QUY TRÌNH XỬ LÝ ĐỒNG THUẬN VÀ BẤT ĐỒNG (CONSENSUS PROTOCOL)

* **Chấm độc lập:** Mỗi cặp $(CV, JD)$ trong tập đánh giá được gán nhãn độc lập bởi ít nhất 2 thành viên nghiên cứu.
* **Đo lường mức độ đồng thuận:** Sử dụng tỷ lệ phần trăm đồng thuận thô (Raw Agreement %). Ngưỡng đồng thuận ban đầu $\ge 85\%$ là **tiêu chí kiểm soát chất lượng nội bộ (Internal Quality Threshold)** do nhóm nghiên cứu tự thiết lập để kích hoạt phiên đối soát; đây không phải là khẳng định bảo đảm chung về tính tin cậy tuyệt đối của dữ liệu.
* **Xử lý bất đồng:** Với các trường hợp lệch nhãn (ví dụ Người A chấm 1, Người B chấm 2):
  1. Hai người chấm ngồi lại đối chiếu trực tiếp các dòng bằng chứng trong CV và yêu cầu bắt buộc trong JD.
  2. Tra cứu danh mục kỹ năng chuẩn (Skill Taxonomy) của SmartCV.
  3. Thống nhất nhãn cuối cùng (Consensus Label), ghi rõ lý do chốt vào trường `ground_truth_reason` và lưu vết vào tệp biên bản kiểm toán `tests/annotation_audit_log_pilot.json`.
* **Khóa dữ liệu (Data Freeze):** Khi tập dữ liệu đã hoàn tất đối soát, toàn bộ nhãn được khóa cố định. Tuyệt đối không được phép sửa nhãn sau khi đã thấy kết quả chạy của thuật toán.

---

## 5. HỒ SƠ ĐỐI SOÁT & GIỚI HẠN CỦA TẬP PILOT 6 TRUY VẤN (PROVENANCE & LIMITATIONS)

1. **Phân định danh tính bản ghi (Composite Key):**
   - Để tránh nhầm lẫn khi cùng một JD xuất hiện trong nhiều truy vấn khác nhau, mỗi mẫu đánh giá được định danh duy nhất bằng cặp khóa tổng hợp: `record_id = query_id + ":" + job_id` (ví dụ `Q-01:JD-NET-01`).
2. **Nguồn gốc dữ liệu (Dataset Provenance):**
   - Tập dữ liệu [tests/ranking_evaluation_dataset.json](file:///c:/Users/aaa/Pictures/DoAnWeb_CS/DoAnWeb/tests/ranking_evaluation_dataset.json) là **Tập tình huống thử nghiệm chuyên môn có chủ đích (Curated Scenario-based Pilot Benchmark)** được thiết kế nhằm kiểm định luồng xếp hạng và độ nhạy của thuật toán trước các bẫy biên (Boundary Cases).
3. **Giới hạn học thuật cần ghi rõ trong báo cáo:**
   - Tập pilot gồm 6 Queries $\times$ 6 Candidate JDs (36 cặp) có quy mô nhỏ, phục vụ mục đích kiểm định tính đúng đắn của logic xếp hạng và đo lường sơ bộ; **chưa phải là mẫu ngẫu nhiên đại diện cho toàn bộ phân bố việc làm của thị trường tuyển dụng thực tế**.
   - Khi công bố kết quả nghiên cứu trong đồ án, nhóm bắt buộc phải trích dẫn rõ nguồn gốc và giới hạn này, không được suy diễn thành kết quả tuyển dụng thực tế.
