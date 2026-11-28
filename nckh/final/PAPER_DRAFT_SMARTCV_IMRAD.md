# SmartCV: A Local Multi-Model AI Framework for Privacy-Preserving Resume Screening, QLoRA ATS Evaluation, and STAR Interview Coaching

**Authors:** Nguyen Vo Le Khoa, Tran Thanh Hiep, Nguyen Thanh Nhat Nam, Tran Duc Huy  
**Affiliation:** Faculty of Information Technology, Ho Chi Minh City University of Technology (HUTECH)  

---

## Abstract

Automated recruitment platforms increasingly rely on Large Language Models (LLMs), yet sending unredacted resumes to cloud APIs creates Personally Identifiable Information (PII) exposure risks and recurring inference costs, while single-model designs fail to balance millisecond batch retrieval against structured rubric reasoning. We propose **SmartCV**, a three-tier **Local Multi-Model AI Framework** designed for commodity CPU servers (`0 MB` GPU VRAM): (1) a 7-layer **PII Sanitizer v2** preserving technical vocabulary; (2) **Semantic Hybrid Matcher `v2.1`** combining multilingual Bi-Encoder embeddings (`MiniLM-L12-v2`), LRU caching, Longest-Match N-gram tokenization, project-evidence weighting, and knockout heuristics; and (3) a 4-bit QLoRA fine-tuned **`smartcv-ats-3b`** evaluator paired with a **STAR Interview & Voice Hybrid Pipeline** (`faster-whisper` + `edge-tts` cache). Experiments across `3,320` real resumes and `325` job descriptions show that PII Sanitizer v2 cuts residual PII leakage from `94.82%` to **`0.06%`** (`99.522%` technical keyword preservation). On the `600`-pair `SmartCV-Rank-v2.0` benchmark ($\kappa_w = 0.8661$), `Hybrid v2.1` achieves the top `MAP` (`0.8316`) and `R@5` (`0.5995`), significantly outperforming lexical baselines and `v2.0` ($p < 0.05$). On a `60`-pair human-annotated ATS gold set (human ceiling $r = 0.9884$), `smartcv-ats-3b` reduces skill hallucination by **`8.2×`** over constrained decoding (`41.89% → 5.13%`), reaches **`Pearson r = 0.8495`** ($p < 0.011$ vs. Rule-based, Base 3B, Schema 3B, and Llama-8B) at **`$0.00`** API cost, and serves `3,320`-CV fast filtering in `39.79 ms` (`P50`) within `~3.03 GB` combined RAM.

---

## 1. Introduction

Small and medium enterprises (SMEs) face severe bottlenecks when screening high volumes of bilingual (English–Vietnamese) resumes. Legacy keyword/BM25 systems suffer from rank inversion and keyword stuffing, whereas cloud-only LLM pipelines expose sensitive personal attributes under data-protection regulations (e.g., GDPR and Vietnam's Decree 13/2023/ND-CP) and incur linear token costs. Furthermore, recruitment workflows span heterogeneous latency regimes: candidate filtering requires sub-100 ms retrieval, ATS evaluation demands grounded JSON reasoning, and mock interviews require multi-turn rubric scoring plus real-time speech processing.

We address four research questions:
- **RQ1:** Does *Semantic Hybrid Matcher `v2.1`* outperform lexical, dense, RRF, and `v2.0` baselines on a `600`-pair multilingual hard-negative benchmark, and which components drive performance?
- **RQ2:** Can 4-bit QLoRA distillation (`smartcv-ats-3b` trained on `400` grounded samples) eliminate the hallucination gap of constrained decoding and pass the $r \ge 0.80$ human alignment gate on CPU?
- **RQ3:** How reliably do local vs. cloud LLMs grade STAR interviews (`30` scenarios), and how effective are IT domain prompting (`faster-whisper`) and `SHA-256` audio caching (`edge-tts`) on CPU?
- **RQ4:** What privacy–utility and RAM/latency trade-offs emerge under live HTTP concurrency?

---

## 2. Related Work

Traditional probabilistic retrieval (**BM25** [1]) and rank fusion (**RRF** [2]) provide strong lexical and hybrid baselines, while **Sentence-BERT** [3], **Multilingual MiniLM** [4], **BGE-M3** [5], and **Multilingual E5** [6] enable cross-lingual dense matching. Recent resume–job matching frameworks (**ConFit v1–v3** [7, 8, 9]) highlight contrastive learning and LLM re-ranking, though typically assuming GPU clusters. For resource-constrained deployment, **LoRA** [10] and **QLoRA** [11] allow 4-bit fine-tuning of compact models such as **Qwen2.5** [12] and **DeepSeek-V3/R1** [13, 14] teachers. However, **JSONSchemaBench** [16] shows that grammar-constrained decoding does not prevent semantic hallucination, and **LLM-as-an-Interviewer** / voice studies [15, 17, 18, 19] leave open the empirical trade-off between local privacy and scoring fidelity.

---

## 3. Methodology

SmartCV separates web business logic (`ASP.NET Core`) from two local services (`127.0.0.1`): `AiMatchService` (`FastAPI`) and `Ollama` (`GGUF Q4_K_M`).

1. **PII Sanitizer v2:** A 7-stage offline pipeline combining regex normalization, ~115 Vietnamese surname dictionaries, and `TECH_DOMAIN_WHITELIST` (`97` IT keywords) to redact names, DOBs, addresses, phones, emails, and references without stripping `.NET`/`ASP.NET` tokens.
2. **Semantic Hybrid Matcher `v2.1`:** Combines `MiniLM-L12-v2` cosine similarity (`45%`, cached in a `2,000`-JD LRU cache) with a **Longest-Match N-gram Tokenizer**, **Project Evidence weighting** (`1.0` for skills proven in projects vs. `0.5` for listed-only skills), and **Knockout Heuristics** (`1-Evidence Cap` and `0.65×` missing must-have penalty).
3. **QLoRA ATS Distillation (`smartcv-ats-3b`):** `400` ChatML training examples generated via `deepseek-flash` (thinking disabled) and filtered by `ats_grounding_validator.py` (`360 Train / 40 Val` Group Split by `cv_id`). To prevent Ollama GBNF alphabetical key reordering (which placed `match_score` before `sub_scores`), `C4` uses `format="json"` preserving natural `sub_scores → match_score` reasoning plus deterministic post-guardrails.
4. **STAR & Voice Hybrid:** Synchronized 4-pillar STAR prompt checking quantified metrics and English polishing (`HMIR` hallucination metric), paired with `faster-whisper base int8` (`+IT initial_prompt`) and `edge-tts` `SHA-256` disk caching.

---

## 4. Experimental Setup

- **Datasets (Strict `cv_id` Group Split & `SHA-256` Freeze):** (i) `3,320` real CVs (`Clean_CVs_PII_v2`); (ii) `SmartCV-Rank-v2.0` (`50` CVs × `12` V4 JDs = `600` pairs via Multi-Retriever Pooling; 2 blind annotators + 114 adjudications; $\kappa_w = 0.8661$ [20]); (iii) `SmartCV-ATS-Test-60` (`60` pairs, `29 EN / 31 VI`, `0` overlap with `400` train samples; human ceiling $r = 0.9884$, `MAE = 4.38`); (iv) `SmartCV-STAR-30` (`10A/8B/6C/6D`) and `Voice-15` (`5 VN / 5 Code-Switch / 5 EN`).
- **Hardware:** Commodity Windows AMD64 CPU (`16` logical cores, `15.42 GB` RAM, **`0 MB` GPU VRAM**). QLoRA training ran on Colab T4 (`50.5` min, `8.7 GB` peak VRAM, final loss `0.473`).
- **Statistics:** `1,000`-resample Bootstrap `95% CI`, Paired $t$-test, Wilcoxon signed-rank, and Kruskal–Wallis tests.

---

## 5. Results and Discussion

### 5.1. Privacy Preservation (PII Sanitizer v2)
Across `3,320` CVs, residual PII dropped from `94.82%` (`v1`) to **`0.06%`** (`2` duplicate records of `cv_id=2305`), and from `93.0%` to **`0.0%`** on the `100`-CV stratified audit (`seed=42`), while preserving **`99.522%`** of `46,037` IT keyword occurrences.

### 5.2. RQ1 — CV–JD Ranking & Ablation (`600` Pairs)
As shown in **Fig. 1** (`../charts/fig1_rq1_ranking_8methods.png`) and **Fig. 2** (`../charts/fig2_rq1_ablation_study.png`), `Proposed_Hybrid_v2_1` leads all 8 methods in **`MAP` (`0.8316`)** and **`R@5` (`0.5995`)**, significantly outperforming `BL1` (`NDCG@3=0.5257`, $p=0.0035$), `BL2` (`0.5325`, $p=0.0038$), `BL3_BM25` (`0.5073`, $p=0.0057$), and `BL7_Hybrid_v2_0` (`0.5781`, $\Delta=+0.0558, p=0.0463$). Ablation confirms the Longest-Match Tokenizer is statistically essential (`-0.0558`, $p=0.0463$). However, `BL6_RRF_BM25_MiniLM` achieves higher `NDCG@3` (`0.6855` vs. `0.6339`, non-significant $p=0.1627$), and disabling `Project_Evidence` raises `NDCG@3` to `0.6775` ($p=0.0332$), revealing that hard project penalties can over-penalize concise student resumes.

### 5.3. RQ2 — Local QLoRA ATS Evaluation (`60` Gold Pairs)
As illustrated in **Fig. 3–6** (`../charts/fig3..fig6`), grammar-only constrained decoding (`C3`) boosts `Guard Schema` (`95.00%`) yet still hallucinates **`41.89%`** of skill claims (`r=0.2849`). Fine-tuning **`smartcv-ats-3b` (`C4`)** cuts hallucination by **`8.2×`** to **`5.13%`** (`16/312` claims), achieves **`Guard Schema = 98.33%`**, and passes the human alignment gate with **`Pearson r = 0.8495`**, **`Spearman ρ = 0.8461`**, and **`MAE = 13.45`** (`$0.00` API cost). Wilcoxon tests confirm `C4` significantly outperforms `C1` (`MAE=17.86, p=0.011`), `C2` (`20.23, p<0.001`), `C3` (`21.06, p<0.001`), and `C5_Llama-8B` (`18.87, p=0.010`, `3.45×` slower on CPU).

### 5.4. RQ3 & RQ4 — STAR Interview, Voice & HTTP End-to-End
- **STAR (`Fig. 7`):** All configurations separate tiers `A–D` ($p < 0.0001$). Local `S2_Qwen3B_JSON` achieves `100%` schema, `Metric F1 = 82.35%`, `r=0.8841`, and **`0.0%` HMIR** (vs. `15.0%` HMIR on `S4_DeepSeek` in `3/20` English rewrites), though capped at `70` points on Tiers A/B.
- **Voice (`Fig. 8`):** `Edge-TTS` `SHA-256` caching accelerates synthesis **`828.4×`** (`6,295.95 ms → 7.60 ms`). `Faster-Whisper base int8` runs at **`RTF = 0.1338`** on CPU; adding an IT `initial_prompt` cuts overall `WER` (`23.90% → 18.52%`) and reduces **Vietnamese–English code-switching WER by `16.46` points** (`48.66% → 32.20%`) at zero latency/RAM cost.
- **HTTP E2E (`Fig. 9`):** Fast-filtering `3,320` CVs takes `39.79 ms` (`P50`); LRU caching speeds 10-JD matching **`5.07×`** (`90.22 ms`); concurrency `N=1..20` sustains `~10.96 RPS` with `0%` errors; and total local RAM is **`~3.03 GB`** (`FastAPI 896 MB + Ollama 2,131 MB`, `0 MB` VRAM, `TTFT = 86.59 ms`).

---

## 6. Ethical Considerations, Threats to Validity & Limitations

1. **Residual PII & Bias:** `0.06%` duplicate-record phone leakage remains; redacting names/addresses mitigates demographic proxy bias, though rubric alignment requires periodic human audits.
2. **Hard-Rule Trade-off & Latency:** Hard knockout rules require soft-weighting calibration; local `3B` ATS inference (`10.83s` P50) suits asynchronous per-candidate evaluation rather than synchronous multi-user bursts; `edge-tts` requires Internet on cache misses.

---

## 7. Conclusion

SmartCV demonstrates that a thoughtfully decomposed **Local Multi-Model AI Framework** can achieve near-cloud ATS alignment (`r = 0.8495`), `8.2×` lower hallucination than schema-constrained prompting, real-time bilingual voice/retrieval performance, and strong PII protection on commodity CPU hardware at zero API cost.

---

## References

[1] Robertson & Zaragoza (2009), *FnTIR*. [2] Cormack et al. (2009), *SIGIR*. [3] Reimers & Gurevych (2019), *EMNLP*. [4] Reimers & Gurevych (2020), *EMNLP*. [5] Chen et al. (2024), *arXiv:2402.03216*. [6] Wang et al. (2024), *arXiv:2402.05672*. [7] Yu et al. (2024), *arXiv:2401.16349*. [8] Yu et al. (2025), *ACL Findings*. [9] Yu et al. (2026), *arXiv:2605.09760*. [10] Hu et al. (2022), *ICLR*. [11] Dettmers et al. (2023), *NeurIPS*. [12] Qwen Team (2024), *arXiv:2412.15115*. [13] DeepSeek-AI (2024), *arXiv:2412.19437*. [14] DeepSeek-AI (2025), *arXiv:2501.12948*. [15] Zheng et al. (2023), *NeurIPS*. [16] Geng et al. (2025), *ICML*. [17] Kim et al. (2025), *ACL Findings*. [18] Ansari et al. (2025), *arXiv:2507.16835*. [19] Anonymous (2026), *arXiv:2603.09995*. [20] Cohen (1968), *Psychological Bulletin*.
