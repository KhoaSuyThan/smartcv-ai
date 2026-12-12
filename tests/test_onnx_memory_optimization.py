"""
Unit tests kiểm chứng gói tối ưu tài nguyên ONNX (Cách 1) cho AiMatchService:
  1. Đọc cấu hình mặc định theo môi trường (development vs production) và biến môi trường SMARTCV_ONNX_*.
  2. Kẹp batch_size theo trần max_batch_size trong OnnxEmbeddingModel.encode().
  3. CV Vector LRU Cache + JD Vector LRU Cache (HIT/MISS, invalidation khi đổi nội dung, thread-safety).
  4. Không suy giảm độ chính xác ngữ nghĩa giữa chế độ mặc định và chế độ tiết kiệm RAM ONNX (< 1e-5).
  5. Xác minh cấu hình tối ưu RAM trong docker-compose.aws.yml.
"""

import concurrent.futures
import os
import sys
import threading
import unittest
from pathlib import Path
from unittest import mock

import numpy as np

REPO_ROOT = Path(__file__).resolve().parent.parent
AI_DIR = REPO_ROOT / "AiMatchService"
for p in (str(REPO_ROOT), str(AI_DIR)):
    if p not in sys.path:
        sys.path.insert(0, p)

import candidate_job_matcher as cjm


class _CountingFakeModel:
    """Model giả lập xác định để đếm số lần encode và ghi nhận batch_size truyền vào."""

    def __init__(self, max_batch_size: int = 8):
        self.max_batch_size = max_batch_size
        self.encode_calls = []
        self._lock = threading.Lock()

    def encode(self, sentences, normalize_embeddings: bool = True, batch_size=None, **kwargs):
        is_single = isinstance(sentences, str)
        texts = [sentences] if is_single else list(sentences)
        with self._lock:
            self.encode_calls.append({"count": len(texts), "batch_size": batch_size})

        vecs = []
        for idx, text in enumerate(texts):
            seed = abs(hash(text)) % (2**31 - 1)
            rng = np.random.default_rng(seed)
            v = rng.normal(size=384).astype(np.float32)
            v = v / np.linalg.norm(v)
            vecs.append(v)

        arr = np.asarray(vecs, dtype=np.float32)
        return arr[0] if is_single else arr


class TestOnnxMemoryOptimization(unittest.TestCase):
    def setUp(self):
        with cjm._VECTOR_CACHE_LOCK:
            cjm._JD_VECTOR_CACHE.clear()
            cjm._CV_VECTOR_CACHE.clear()

    def test_01_resolve_runtime_config_dev_and_prod(self):
        """Kiểm chứng mặc định Production tự siết RAM và cho phép ghi đè bằng biến môi trường."""
        import main as ai_main

        clean_env = {
            k: v
            for k, v in os.environ.items()
            if not k.startswith("SMARTCV_ONNX_")
        }
        with mock.patch.dict(os.environ, clean_env, clear=True):
            prod_cfg = ai_main.resolve_onnx_runtime_config("production")
            dev_cfg = ai_main.resolve_onnx_runtime_config("development")

        self.assertEqual(prod_cfg["threads"], 1)
        self.assertFalse(prod_cfg["enable_cpu_mem_arena"])
        self.assertEqual(prod_cfg["max_batch_size"], 8)
        self.assertTrue(prod_cfg["serialize_inference"])
        self.assertFalse(prod_cfg["lazy_load"])

        self.assertGreaterEqual(dev_cfg["threads"], 1)
        self.assertTrue(dev_cfg["enable_cpu_mem_arena"])
        self.assertEqual(dev_cfg["max_batch_size"], 32)
        self.assertFalse(dev_cfg["serialize_inference"])

        override_env = {
            **clean_env,
            "SMARTCV_ONNX_THREADS": "2",
            "SMARTCV_ONNX_ENABLE_CPU_MEM_ARENA": "false",
            "SMARTCV_ONNX_MAX_BATCH_SIZE": "6",
            "SMARTCV_ONNX_SERIALIZE_INFERENCE": "true",
            "SMARTCV_ONNX_LAZY_LOAD": "true",
        }
        with mock.patch.dict(os.environ, override_env, clear=True):
            custom_cfg = ai_main.resolve_onnx_runtime_config("development")

        self.assertEqual(custom_cfg["threads"], 2)
        self.assertFalse(custom_cfg["enable_cpu_mem_arena"])
        self.assertEqual(custom_cfg["max_batch_size"], 6)
        self.assertTrue(custom_cfg["serialize_inference"])
        self.assertTrue(custom_cfg["lazy_load"])

    def test_02_onnx_adapter_clamps_batch_size_and_serializes(self):
        """Kiểm chứng OnnxEmbeddingModel luôn kẹp effective_batch <= max_batch_size."""
        import main as ai_main

        recorded_batches = []

        class _FakeTextEmbedding:
            def __init__(self, **kwargs):
                self.init_kwargs = kwargs

            def embed(self, texts, batch_size=32):
                recorded_batches.append(batch_size)
                for _ in texts:
                    yield np.ones(384, dtype=np.float32)

        with mock.patch.object(ai_main, "TextEmbedding", _FakeTextEmbedding):
            adapter = ai_main.OnnxEmbeddingModel(
                "sentence-transformers/paraphrase-multilingual-MiniLM-L12-v2",
                config={
                    "threads": 1,
                    "enable_cpu_mem_arena": False,
                    "max_batch_size": 8,
                    "serialize_inference": True,
                    "lazy_load": False,
                },
            )

        self.assertEqual(adapter._embedder.init_kwargs["threads"], 1)
        self.assertFalse(adapter._embedder.init_kwargs["enable_cpu_mem_arena"])
        self.assertFalse(adapter._embedder.init_kwargs["lazy_load"])

        # Caller cố truyền batch_size=64 vẫn phải bị kẹp về 8
        out = adapter.encode(["cv1", "cv2", "cv3"], batch_size=64)
        self.assertEqual(out.shape, (3, 384))
        self.assertEqual(recorded_batches[-1], 8)
        # Kiểm tra vector đã chuẩn hóa L2
        self.assertAlmostEqual(float(np.linalg.norm(out[0])), 1.0, places=5)

    def test_03_cv_and_jd_cache_hit_invalidation_and_no_forced_batch(self):
        """Kiểm chứng CV/JD LRU cache tránh encode thừa và tự tạo lại khi nội dung CV thay đổi."""
        fake_model = _CountingFakeModel(max_batch_size=8)
        jobs = [
            cjm.JobInputDto(
                job_id=f"job-{i}",
                title="Backend .NET Developer",
                requirements="C#, ASP.NET Core, SQL Server, REST API",
                description="Phát triển hệ thống web tuyển dụng hiệu năng cao.",
            )
            for i in range(5)
        ]

        req1 = cjm.CandidateJobMatchRequest(
            resume_id=476,
            cv_title="Backend .NET Developer",
            cv_text="Kinh nghiệm 2 năm phát triển ASP.NET Core, C#, SQL Server, Entity Framework Core, REST API và Docker.",
            cv_skills=["C#", "ASP.NET Core", "SQL Server", "Docker"],
            jobs=jobs,
        )

        # Lần 1: Cache MISS -> encode 1 CV + 5 JD (không truyền ép batch_size=5)
        res1 = cjm.match_candidate_with_jobs(fake_model, req1)
        self.assertTrue(res1.success)
        self.assertEqual(len(fake_model.encode_calls), 2)
        self.assertIsNone(fake_model.encode_calls[1]["batch_size"])

        # Lần 2 với cùng CV + cùng Jobs: Cache HIT 100% -> 0 lần gọi encode mới
        res2 = cjm.match_candidate_with_jobs(fake_model, req1)
        self.assertTrue(res2.success)
        self.assertEqual(len(fake_model.encode_calls), 2)
        self.assertEqual(
            [r.match_score for r in res1.results],
            [r.match_score for r in res2.results],
        )

        # Lần 3 sửa nội dung CV -> CV cache MISS (encode 1 lần), JD vẫn HIT
        req_updated = req1.model_copy(
            update={
                "cv_text": "Kinh nghiệm 3 năm phát triển Python FastAPI, Docker, Kubernetes, PostgreSQL và AWS EC2."
            }
        )
        res3 = cjm.match_candidate_with_jobs(fake_model, req_updated)
        self.assertTrue(res3.success)
        self.assertEqual(len(fake_model.encode_calls), 3)
        self.assertEqual(fake_model.encode_calls[2]["count"], 1)

    def test_04_vector_caches_thread_safety(self):
        """Kiểm chứng ghi/đọc đồng thời _CV_VECTOR_CACHE và _JD_VECTOR_CACHE từ nhiều luồng không lỗi."""
        vec = np.ones(384, dtype=np.float32) / np.sqrt(384.0)

        def _worker(idx: int):
            for step in range(25):
                cjm.set_cached_cv_vector(idx, f"cv content {step}", vec)
                got_cv = cjm.get_cached_cv_vector(idx, f"cv content {step}")
                self.assertIsNotNone(got_cv)

                cjm.set_cached_jd_vector(f"job-{idx}", f"jd content {step}", vec)
                got_jd = cjm.get_cached_jd_vector(f"job-{idx}", f"jd content {step}")
                self.assertIsNotNone(got_jd)

        with concurrent.futures.ThreadPoolExecutor(max_workers=8) as pool:
            futures = [pool.submit(_worker, i) for i in range(8)]
            for fut in futures:
                fut.result()

    def test_05_real_onnx_accuracy_parity_low_ram_vs_default(self):
        """Kiểm chứng vector đầu ra của ONNX chế độ tiết kiệm RAM trùng khớp chế độ mặc định (< 1e-5)."""
        import main as ai_main

        sample_texts = [
            "Lập trình viên Backend ASP.NET Core, C#, SQL Server, Docker và REST API.",
            "Tuyển dụng Kỹ sư AI Python FastAPI, ONNX Runtime, RAG và AWS EC2.",
        ]

        vec_default = ai_main.model.encode(sample_texts, normalize_embeddings=True)
        low_ram_model = ai_main.OnnxEmbeddingModel(
            "sentence-transformers/paraphrase-multilingual-MiniLM-L12-v2",
            config={
                "threads": 1,
                "enable_cpu_mem_arena": False,
                "max_batch_size": 8,
                "serialize_inference": True,
                "lazy_load": False,
            },
        )
        vec_low_ram = low_ram_model.encode(sample_texts, normalize_embeddings=True)

        cos_0 = float(np.dot(vec_default[0], vec_low_ram[0]))
        cos_1 = float(np.dot(vec_default[1], vec_low_ram[1]))
        self.assertGreater(cos_0, 0.99999)
        self.assertGreater(cos_1, 0.99999)

    def test_06_docker_compose_aws_has_onnx_ram_guards(self):
        """Kiểm chứng docker-compose.aws.yml đã khai báo đầy đủ cờ tối ưu ONNX và volume Playwright."""
        compose_text = (REPO_ROOT / "docker-compose.aws.yml").read_text(encoding="utf-8")
        for token in (
            "SMARTCV_ONNX_THREADS=1",
            "SMARTCV_ONNX_ENABLE_CPU_MEM_ARENA=false",
            "SMARTCV_ONNX_MAX_BATCH_SIZE=8",
            "SMARTCV_ONNX_SERIALIZE_INFERENCE=true",
            "OMP_NUM_THREADS=1",
            "ai_vector_cache:/app/cache",
            "playwright_cache:/root/.cache/ms-playwright",
        ):
            self.assertIn(token, compose_text)

    def test_07_job_vector_index_sync_persistence_and_skip(self):
        """Kiểm chứng JobVectorIndexStore lưu/nạp đĩa atomic và bỏ qua re-encode khi MD5 không đổi."""
        import tempfile

        fake_model = _CountingFakeModel(max_batch_size=8)
        jobs = [
            cjm.JobInputDto(
                job_id=str(100 + i),
                title=f"AI Engineer #{i}",
                requirements="Python, RAG, LLM, FastAPI, ONNX",
                description="Phát triển hệ thống AI Agent và tìm kiếm ngữ nghĩa.",
            )
            for i in range(4)
        ]

        with tempfile.TemporaryDirectory() as tmpdir:
            npz_path = Path(tmpdir) / "jd_test.npz"
            meta_path = Path(tmpdir) / "jd_test.json"

            store1 = cjm.JobVectorIndexStore(npz_path=npz_path, meta_path=meta_path)
            r1 = store1.sync_jobs(fake_model, jobs)
            self.assertEqual(r1["encoded_count"], 4)
            self.assertEqual(r1["skipped_count"], 0)
            self.assertTrue(npz_path.exists())
            self.assertTrue(meta_path.exists())

            # Nạp lại từ đĩa ở instance mới -> gọi sync lại phải skip 100%
            store2 = cjm.JobVectorIndexStore(npz_path=npz_path, meta_path=meta_path)
            self.assertEqual(store2.count(), 4)
            r2 = store2.sync_jobs(fake_model, jobs)
            self.assertEqual(r2["encoded_count"], 0)
            self.assertEqual(r2["skipped_count"], 4)

    def test_08_global_rank_puts_ai_jobs_above_mobile_and_accounting(self):
        """Kiểm chứng xếp hạng toàn cục bằng ONNX thật đưa tin AI/ML lên trên Mobile và Kế toán."""
        import tempfile
        import main as ai_main

        jobs = [
            cjm.JobInputDto(
                job_id="1",
                title="Lập Trình Viên Mobile (Android + iOS)",
                requirements="Kotlin, Swift, Flutter, Firebase",
                description="Phát triển ứng dụng di động trên Android và iOS.",
            ),
            cjm.JobInputDto(
                job_id="2",
                title="Kế Toán Tổng Hợp",
                requirements="MISA, Excel, báo cáo thuế, kế toán tài chính",
                description="Lập báo cáo tài chính và kê khai thuế hàng tháng.",
            ),
            cjm.JobInputDto(
                job_id="3",
                title="AI Engineer Intern (RAG & LLM)",
                requirements="Python, PyTorch, RAG, LLM APIs, FastAPI, Docker, ONNX Runtime",
                description="Xây dựng hệ thống RAG, AI Agent và tối ưu suy luận mô hình ngôn ngữ.",
            ),
            cjm.JobInputDto(
                job_id="4",
                title="Machine Learning / NLP Engineer",
                requirements="Python, NLP, Vector Embeddings, ONNX, Docker",
                description="Nghiên cứu mô hình xử lý ngôn ngữ tự nhiên và tìm kiếm ngữ nghĩa.",
            ),
        ]

        ai_cv = (
            "AI Engineer Intern. Hands-on experience in Python, PyTorch, ONNX Runtime, RAG pipelines, "
            "LLM APIs, FastAPI, QLoRA fine-tuning, Ollama, Gemini API, Docker, PostgreSQL."
        )

        with tempfile.TemporaryDirectory() as tmpdir:
            store = cjm.JobVectorIndexStore(
                npz_path=Path(tmpdir) / "jd_rank.npz",
                meta_path=Path(tmpdir) / "jd_rank.json",
            )
            store.sync_jobs(ai_main.model, jobs)
            rank = store.rank_job_ids(ai_main.model, 479, ai_cv, ["1", "2", "3", "4"])

            self.assertTrue(rank["success"])
            self.assertEqual(rank["indexed_count"], 4)
            # Top 2 bắt buộc phải là 2 tin AI/ML ("3" và "4"), xếp trên Mobile ("1") và Kế toán ("2")
            self.assertEqual(set(rank["ranked_job_ids"][:2]), {"3", "4"})

            # Lần 2 (warm CV cache) phải siêu nhanh (< 50ms)
            rank_warm = store.rank_job_ids(ai_main.model, 479, ai_cv, ["1", "2", "3", "4"])
            self.assertLess(rank_warm["latency_ms"], 50.0)

    def test_09_global_hybrid_rank_exact_monotonic_parity_with_stage2(self):
        """Kiểm chứng Vòng 1 Hybrid khớp 100% điểm MatchScore Vòng 2 (đơn điệu giảm dần qua mọi trang)."""
        import tempfile
        import main as ai_main

        jobs = [
            cjm.JobInputDto(
                job_id="10",
                title="Frontend Developer (Vue.js / React)",
                requirements="Vue.js, React, TypeScript, Tailwind CSS, Figma",
                description="Xây dựng giao diện SPA hiện đại và tối ưu UX.",
            ),
            cjm.JobInputDto(
                job_id="11",
                title="Backend Developer (.NET Core / SQL Server)",
                requirements="C#, ASP.NET Core, SQL Server, REST API, Docker, Redis",
                description="Thiết kế và tối ưu hệ thống Backend quy mô lớn bằng .NET Core.",
            ),
            cjm.JobInputDto(
                job_id="12",
                title="Full-Stack .NET & Vue Developer",
                requirements="C#, ASP.NET Core, Vue.js, SQL Server, Git",
                description="Phát triển sản phẩm web full-stack trên ASP.NET Core và Vue.js.",
            ),
            cjm.JobInputDto(
                job_id="13",
                title="Nhân Viên Kinh Doanh B2B",
                requirements="Giao tiếp, đàm phán, lập kế hoạch bán hàng",
                description="Phát triển khách hàng doanh nghiệp mới.",
            ),
            cjm.JobInputDto(
                job_id="14",
                title="Backend Developer Intern (C# / .NET)",
                requirements="C#, ASP.NET Core, SQL Server, Entity Framework, Git",
                description="Tham gia phát triển Web API bằng C# ASP.NET Core và SQL Server.",
            ),
        ]

        cv_title = "Backend Developer Intern"
        cv_skills = ["C#", "ASP.NET Core", "SQL Server", "Docker", "REST API", "Git"]
        cv_exp = "Xây dựng REST API bằng C#, ASP.NET Core, SQL Server và triển khai Docker trên dự án SmartCV."
        cv_text = f"{cv_title}. Kỹ năng: {', '.join(cv_skills)}. Kinh nghiệm: {cv_exp}"

        with tempfile.TemporaryDirectory() as tmpdir:
            store = cjm.JobVectorIndexStore(
                npz_path=Path(tmpdir) / "jd_hybrid.npz",
                meta_path=Path(tmpdir) / "jd_hybrid.json",
            )
            store.sync_jobs(ai_main.model, jobs)

            rank = store.rank_job_ids(
                ai_main.model,
                resume_id=480,
                cv_text=cv_text,
                candidate_job_ids=[j.job_id for j in jobs],
                cv_title=cv_title,
                cv_skills=cv_skills,
                cv_experience=cv_exp,
            )
            self.assertTrue(rank["success"])

            # Đối chiếu điểm Vòng 2 cho toàn bộ danh sách theo đúng thứ tự Vòng 1 trả về
            ordered_jobs = [next(j for j in jobs if j.job_id == jid) for jid in rank["ranked_job_ids"]]
            stage2 = cjm.match_candidate_with_jobs(
                ai_main.model,
                cjm.CandidateJobMatchRequest(
                    resume_id=480,
                    cv_title=cv_title,
                    cv_text=cv_text,
                    cv_skills=cv_skills,
                    cv_experience=cv_exp,
                    jobs=ordered_jobs,
                ),
            )
            scores = [r.match_score for r in stage2.results]
            # Điểm Vòng 2 phải giảm dần đơn điệu 100% theo đúng thứ tự Vòng 1 (không bao giờ trang sau > trang trước)
            self.assertEqual(scores, sorted(scores, reverse=True), f"Thứ tự điểm không đơn điệu: {scores}")


if __name__ == "__main__":
    unittest.main()
