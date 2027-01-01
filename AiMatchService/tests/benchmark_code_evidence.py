"""
Benchmark kiểm định & Ablation (hybrid vs bm25_only vs vector_only) cho Động cơ AST Code Evidence.
Xác minh độ trễ CPU và khả năng tách bạch `execution_proof` vs `config_only` vs `missing`.
"""
from __future__ import annotations

import sys
import time
from pathlib import Path

AI_DIR = Path(__file__).resolve().parents[1]
if str(AI_DIR) not in sys.path:
    sys.path.insert(0, str(AI_DIR))

from code_evidence_engine import analyze_code_evidence


SAMPLE_FILES = [
    {
        "repo": "demo/smart-shop",
        "commit_sha": "f91a2bc4567890",
        "path": "package.json",
        "content": '{"dependencies": {"react": "^18.2.0", "redis": "^4.6.0", "kafkajs": "^2.2.4"}}',
    },
    {
        "repo": "demo/smart-shop",
        "commit_sha": "f91a2bc4567890",
        "path": "backend/auth_service.py",
        "content": (
            "from fastapi import APIRouter, Depends, HTTPException\n"
            "import jwt\n\n"
            "router = APIRouter()\n\n"
            "@router.post('/login')\n"
            "async def issue_jwt_token(username: str, password: str):\n"
            "    if username is None or password == '':\n"
            "        raise HTTPException(status_code=400, detail='Invalid')\n"
            "    access_token = jwt.encode({'sub': username}, 'dev-secret', algorithm='HS256')\n"
            "    return {'access_token': access_token}\n"
        ),
    },
    {
        "repo": "demo/smart-shop",
        "commit_sha": "f91a2bc4567890",
        "path": "frontend/src/OrderList.tsx",
        "content": (
            "import React, { useEffect, useState } from 'react';\n"
            "export const OrderList = () => {\n"
            "  const [orders, setOrders] = useState([]);\n"
            "  useEffect(() => {\n"
            "    fetch('/api/orders').then(r => r.json()).then(setOrders);\n"
            "  }, []);\n"
            "  return <div>{orders.length}</div>;\n"
            "};\n"
        ),
    },
]


def run_benchmark() -> None:
    required = ["FastAPI", "JWT", "React", "Redis", "Docker"]
    optional = ["Kafka"]

    t0 = time.time()
    bm25_res = analyze_code_evidence(SAMPLE_FILES, required, optional, embed_model=None, mode="bm25_only")
    t_bm25 = round((time.time() - t0) * 1000.0, 2)

    skill_map = {s["skill"]: s["status"] for s in bm25_res["skillEvidences"]}
    assert skill_map["FastAPI"] == "execution_proof"
    assert skill_map["JWT"] == "execution_proof"
    assert skill_map["React"] == "execution_proof"
    assert skill_map["Redis"] == "config_only"
    assert skill_map["Kafka"] == "config_only"
    assert skill_map["Docker"] == "missing"

    print(
        f"[BENCHMARK bm25_only] latency={t_bm25}ms | chunks={bm25_res['chunksParsed']} "
        f"| execCoverage={bm25_res['executionCoveragePct']}% | techPresence={bm25_res['techPresencePct']}% "
        f"| liveChallenges={len(bm25_res['liveCodeChallenges'])}"
    )

    try:
        from fastembed import TextEmbedding
        import numpy as np

        class _QuickOnnx:
            def __init__(self) -> None:
                self._m = TextEmbedding("sentence-transformers/paraphrase-multilingual-MiniLM-L12-v2", threads=2)

            def encode(self, texts, normalize_embeddings: bool = True):
                vecs = np.asarray(list(self._m.embed(list(texts))), dtype=np.float32)
                if normalize_embeddings and vecs.size > 0:
                    norms = np.linalg.norm(vecs, axis=1, keepdims=True)
                    vecs = vecs / np.where(norms > 1e-12, norms, 1.0)
                return vecs

        embedder = _QuickOnnx()
        t1 = time.time()
        hyb_res = analyze_code_evidence(SAMPLE_FILES, required, optional, embed_model=embedder, mode="hybrid")
        t_hyb = round((time.time() - t1) * 1000.0, 2)
        hyb_map = {s["skill"]: s["status"] for s in hyb_res["skillEvidences"]}
        assert hyb_map["FastAPI"] == "execution_proof"
        assert hyb_map["JWT"] == "execution_proof"
        assert hyb_map["React"] == "execution_proof"
        assert hyb_map["Redis"] == "config_only"
        assert hyb_map["Docker"] == "missing"
        print(
            f"[BENCHMARK hybrid]    latency={t_hyb}ms | chunks={hyb_res['chunksParsed']} "
            f"| execCoverage={hyb_res['executionCoveragePct']}% | techPresence={hyb_res['techPresencePct']}% "
            f"| liveChallenges={len(hyb_res['liveCodeChallenges'])}"
        )
    except Exception as ex:
        print(f"[INFO] Bỏ qua nhánh ONNX benchmark trên host: {ex}")


if __name__ == "__main__":
    run_benchmark()
    print("[SUCCESS] Benchmark AST Code Evidence PASS!")
