# Ghi chú tương lai: Luyện phỏng vấn theo JD

**Trạng thái:** Để sau; chưa thuộc phạm vi thẻ AI so khớp CV–JD tại `Home/Details`.

Khi triển khai, nút từ trang chi tiết cần mở trang luyện tập với đúng `jobId` được chọn sẵn. Backend phải xác minh JD còn công khai hoặc người dùng có quyền truy cập, rồi dùng yêu cầu chuyên môn của JD làm ngữ cảnh sinh câu hỏi.

Hiện luồng trắc nghiệm có thể dùng tiêu đề và yêu cầu của JD sau khi chọn chế độ **Theo JD**. Luồng STAR chưa đảm bảo luôn đưa nội dung JD vào prompt. Trước khi bật nút, cần nối và kiểm thử cả việc truyền JD, chọn sẵn JD, quyền truy cập và câu hỏi đầu ra; không hiển thị nút nếu chưa hoàn tất các phần đó.
