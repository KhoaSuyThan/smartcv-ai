---
name: ai-pipeline
description: Hướng dẫn vận hành hệ thống AI của SmartCV gồm Ollama LLM Local, FastAPI AI Matcher, ATS Keyword Gap và Voice AI Hybrid.
---

# Kỹ năng Vận hành Hệ thống AI SmartCV (`ai-pipeline`)

Áp dụng khi kiểm tra, mở rộng hoặc tối ưu các thành phần AI trong dự án SmartCV (Ollama, ATS Matching, Phỏng vấn AI Mock Interview, Cover Letter).

## 1. Dịch vụ LLM Cục bộ (Ollama Service)
* **Thành phần:** `Services/OllamaService.cs` kết nối với Ollama chạy local (mặc định cổng `http://localhost:11434`).
* **Mô hình khuyến nghị:** `qwen2.5:7b`, `llama3.1:8b`, `mistral` hoặc các mô hình tối ưu tiếng Việt.
* **Nguyên tắc an toàn:**
  * Luôn cấu hình timeout hợp lý (30 - 60 giây).
  * Xử lý ngoại lệ kết nối khi dịch vụ Ollama chưa được bật (`HttpRequestException`).
  * Có cơ chế fallback về phản hồi tĩnh hoặc gợi ý người dùng khởi động `ollama serve`.
  * Ép định dạng JSON có cấu trúc khi thực hiện các tác vụ trích xuất hoặc chấm điểm tiêu chí.

## 2. Dịch vụ AI So khớp ATS (`AiMatchService`)
* **Thành phần:** Dịch vụ Python FastAPI chạy tại `http://localhost:8000` (khởi chạy qua `run_ai_server.bat`).
* **Chức năng chính:**
  * Tính điểm độ tương đồng ngữ nghĩa giữa CV và JD (Cosine Similarity từ Sentence Transformers / TF-IDF).
  * Phân tích **Keyword Gap** (SMARTCV-14): So sánh từ khóa kỹ năng cốt lõi giữa hồ sơ ứng viên và yêu cầu tuyển dụng.
  * Hỗ trợ viết lại bullet kinh nghiệm theo phương pháp STAR / XYZ (SMARTCV-15).
* **Quy chuẩn gọi API từ ASP.NET Core:**
  * Đóng gói payload sạch: loại bỏ ký tự điều khiển lạ, giới hạn độ dài ký tự đầu vào để tránh tràn RAM bộ đệm NLP.

## 3. Module Voice AI Hybrid (Phỏng vấn Thử nghiệm - Mock Interview)
* **Luồng STT (Speech-to-Text) Hai Tầng:**
  * **Tầng 1 (Live Preview):** Web Speech API trên trình duyệt (`continuous=true`, `interimResults=true`) giúp người dùng nhìn thấy bản nháp tức thì với độ trễ 0ms.
  * **Tầng 2 (Chốt hoặc Fallback):** Khi bấm Dừng thu âm, nếu Web Speech đã có kết quả thì chốt ngay; nếu rỗng hoặc trình duyệt không hỗ trợ Web Speech (Firefox), mới gửi audio WAV sang Faster-Whisper backend.
* **Luồng TTS (Text-to-Speech):**
  * Ưu tiên Edge TTS với giọng tiếng Việt tự nhiên (`vi-VN-HoaiMyNeural` hoặc `vi-VN-NamMinhNeural`).
  * Cache âm thanh đã sinh để tránh gọi lại nhiều lần cho cùng một câu hỏi.

## 4. Benchmark Tài nguyên & Độ trễ (SMARTCV-18)
* Khi tối ưu hoặc benchmark AI:
  * Đo thời gian phản hồi (Latency - ms).
  * Đo mức tiêu thụ RAM và CPU/GPU.
  * Đảm bảo giao diện người dùng không bị đóng băng (freezing) bằng cách dùng cơ chế bất đồng bộ `async/await` và hiệu ứng loading trực quan.
