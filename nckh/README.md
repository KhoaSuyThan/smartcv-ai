# KHO LƯU TRỮ NGHIÊN CỨU KHOA HỌC (NCKH) — SMARTCV

Thư mục `nckh/` được tách riêng khỏi mã nguồn ứng dụng Web để lưu trữ tập trung, sạch sẽ và có thể kiểm toán tái lập 100% toàn bộ sản phẩm công bố của đề tài NCKH SmartCV.

---

## 1. Cấu trúc Thư mục

```text
nckh/
├── README.md                              # Tài liệu hướng dẫn cấu trúc & kiểm toán tái lập
├── scripts/
│   ├── generate_nckh_charts.py            # Script sinh tự động 9 biểu đồ 300 DPI + chart_manifest.json
│   └── test_generate_nckh_charts.py       # Unit test kiểm định nguồn JSON, độ phân giải & SHA-256
├── charts/                                # Bộ 9 biểu đồ 300 DPI chuẩn xuất bản + chart_manifest.json
│   ├── chart_manifest.json                # Bảng truy xuất SHA-256 giữa raw JSON và ảnh PNG
│   ├── fig1_rq1_ranking_8methods.png
│   ├── fig2_rq1_ablation_study.png
│   ├── fig3_rq2_qlora_loss_curve.png
│   ├── fig4_rq2_ats_schema_hallucination.png
│   ├── fig5_rq2_ats_human_alignment.png
│   ├── fig6_rq2_latency_cost_pareto.png
│   ├── fig7_rq3_star_interview.png
│   ├── fig8_rq3_voice_wer_tts.png
│   └── fig9_rq4_e2e_ram_concurrency.png
└── final/                                 # Bộ tài liệu công bố NCKH hoàn chỉnh
    ├── BAO_CAO_TONG_KET_NCKH.md           # Báo cáo Tổng kết 4 Chương chuẩn HUTECH (đủ 9 hình + 20 TLTK)
    ├── PAPER_DRAFT_SMARTCV_IMRAD.md       # Bản thảo Bài báo Khoa học chuẩn IMRaD (6–8 trang)
    └── DEFENSE_QA_AND_TRACEABILITY.md     # Bộ 10 Câu hỏi Phản biện Hội đồng & Đáp án Định lượng
```

---

## 2. Nguyên tắc Liêm chính Khoa học & Truy xuất Nguồn gốc

- **100% số liệu trích từ kết quả thực đo đã khóa:** Script [generate_nckh_charts.py](scripts/generate_nckh_charts.py) đọc trực tiếp 9 tệp JSON gốc (`tests/results_rq1_ranking_v2.json`, `tests/results_rq1_ablation.json`, `Data/nckh/ranking_dataset_v2_600.json`, `tests/results_rq2_ats.json`, `tests/qlora_training_metrics.json`, `Data/nckh/ats_test_60_gold.json`, `tests/results_rq3_star.json`, `tests/results_rq3_voice.json`, `tests/results_rq4_e2e.json`), tuyệt đối không nội suy hoặc gán cứng số liệu.
- **Khóa mã băm SHA-256 hai chiều:** Mọi hình đều có chú thích tệp nguồn + SHA-256 rút gọn ở chân trang và được kiểm chứng đồng bộ qua [chart_manifest.json](charts/chart_manifest.json).

---

## 3. Danh mục 9 Biểu đồ Chuẩn Xuất bản (`300 DPI`)

| Hình | Câu hỏi NC | Nội dung chính | Tệp ảnh |
| :---: | :---: | :--- | :--- |
| **Fig. 1** | `RQ1` | Đối chứng 8 phương pháp xếp hạng (600 cặp) & Forest Plot $\Delta\text{NDCG@3}$ | [fig1_rq1_ranking_8methods.png](charts/fig1_rq1_ranking_8methods.png) |
| **Fig. 2** | `RQ1` | Ablation Study 5 cấu hình của Semantic Hybrid Matcher `v2.1` | [fig2_rq1_ablation_study.png](charts/fig2_rq1_ablation_study.png) |
| **Fig. 3** | `RQ2` | Đường cong Train / Validation Loss huấn luyện QLoRA 4-bit (`smartcv-ats-3b`) | [fig3_rq2_qlora_loss_curve.png](charts/fig3_rq2_qlora_loss_curve.png) |
| **Fig. 4** | `RQ2` | Tuân thủ JSON Schema (Strict/Raw/Post-Guard) & Tỷ lệ Ảo giác (`C1–C6`) | [fig4_rq2_ats_schema_hallucination.png](charts/fig4_rq2_ats_schema_hallucination.png) |
| **Fig. 5** | `RQ2` | Đối chiếu Chuẩn vàng Con người (`Pearson r`, `Spearman ρ`, `MAE` & Wilcoxon) | [fig5_rq2_ats_human_alignment.png](charts/fig5_rq2_ats_human_alignment.png) |
| **Fig. 6** | `RQ2` | Biểu đồ Pareto: Độ trễ CPU vs Chất lượng (`r`) vs Chi phí & Bảo mật | [fig6_rq2_latency_cost_pareto.png](charts/fig6_rq2_latency_cost_pareto.png) |
| **Fig. 7** | `RQ3` | Phỏng vấn AI chuẩn STAR (`30` kịch bản × `4` cấu hình: Phân tầng, F1, HMIR) | [fig7_rq3_star_interview.png](charts/fig7_rq3_star_interview.png) |
| **Fig. 8** | `RQ3` | Voice AI Pipeline: `WER` Faster-Whisper (`V1` vs `V2`) & Edge-TTS Cache | [fig8_rq3_voice_wer_tts.png](charts/fig8_rq3_voice_wer_tts.png) |
| **Fig. 9** | `RQ4` | HTTP E2E FastAPI + Ollama: Cold/Warm Cache, Concurrency `N=1..20` & RSS RAM | [fig9_rq4_e2e_ram_concurrency.png](charts/fig9_rq4_e2e_ram_concurrency.png) |

---

## 4. Lệnh Tái lập & Kiểm định Tự động

```powershell
# 1. Tái sinh toàn bộ 9 biểu đồ 300 DPI + chart_manifest.json
AiMatchService\venv\Scripts\python.exe nckh/scripts/generate_nckh_charts.py

# 2. Chạy unit test kiểm định tính toàn vẹn dữ liệu, SHA-256 & tài liệu final
AiMatchService\venv\Scripts\python.exe -m unittest nckh/scripts/test_generate_nckh_charts.py nckh/scripts/test_nckh_final_integrity.py -v
```
