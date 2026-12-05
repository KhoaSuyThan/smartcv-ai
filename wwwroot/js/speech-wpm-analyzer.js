// Bộ đo tốc độ nói (WPM) từ transcript và thời lượng nói thực, loại khoảng dừng dài (SMARTCV-24)
// Đồng bộ thuật toán 1:1 với SpeechWpmService.cs, hỗ trợ cả trình duyệt lẫn Node.js unit test.
(function (root, factory) {
    const api = factory();
    if (typeof module === 'object' && module.exports) {
        module.exports = api;
    }
    if (root) {
        root.SmartCvWpmAnalyzer = api;
    }
})(typeof globalThis !== 'undefined' ? globalThis : this, function () {
    'use strict';

    const STORAGE_KEY = 'smartcv_voice_wpm_config_v1';

    const DEFAULT_DISCLAIMER =
        'Gợi ý luyện tập (mang tính tham khảo, không phải đánh giá năng lực tuyệt đối): Ngưỡng chậm/vừa/nhanh có thể cấu hình theo thói quen trình bày. Độ chính xác WPM phụ thuộc chất lượng micro, phân đoạn VAD và sai số transcript STT.';

    const DEFAULT_CONFIG = {
        longPauseThresholdSeconds: 1.5,
        minSpeakingSeconds: 2.0,
        minWordCount: 5,
        vietnameseSlowMaxWpm: 110,
        vietnameseFastMinWpm: 160,
        englishSlowMaxWpm: 115,
        englishFastMinWpm: 165
    };

    function sanitizeConfig(raw, baseConfig) {
        const ref = Object.assign({}, DEFAULT_CONFIG, baseConfig || {});
        if (!raw || typeof raw !== 'object') return ref;

        const out = Object.assign({}, ref);
        const pauseTh = Number(raw.longPauseThresholdSeconds);
        if (Number.isFinite(pauseTh) && pauseTh >= 0.5 && pauseTh <= 5.0) {
            out.longPauseThresholdSeconds = Math.round(pauseTh * 100) / 100;
        }
        const minSec = Number(raw.minSpeakingSeconds);
        if (Number.isFinite(minSec) && minSec >= 0.5 && minSec <= 15.0) {
            out.minSpeakingSeconds = Math.round(minSec * 100) / 100;
        }
        const minWords = parseInt(raw.minWordCount, 10);
        if (Number.isFinite(minWords) && minWords >= 1 && minWords <= 50) {
            out.minWordCount = minWords;
        }

        const viSlow = parseInt(raw.vietnameseSlowMaxWpm, 10);
        if (Number.isFinite(viSlow) && viSlow >= 50 && viSlow <= 220) {
            out.vietnameseSlowMaxWpm = viSlow;
        }
        const viFast = parseInt(raw.vietnameseFastMinWpm, 10);
        if (Number.isFinite(viFast) && viFast >= out.vietnameseSlowMaxWpm + 15 && viFast <= 320) {
            out.vietnameseFastMinWpm = viFast;
        }

        const enSlow = parseInt(raw.englishSlowMaxWpm, 10);
        if (Number.isFinite(enSlow) && enSlow >= 50 && enSlow <= 220) {
            out.englishSlowMaxWpm = enSlow;
        }
        const enFast = parseInt(raw.englishFastMinWpm, 10);
        if (Number.isFinite(enFast) && enFast >= out.englishSlowMaxWpm + 15 && enFast <= 320) {
            out.englishFastMinWpm = enFast;
        }
        return out;
    }

    function loadSavedConfig(serverDefaults) {
        const base = sanitizeConfig(serverDefaults, DEFAULT_CONFIG);
        try {
            if (typeof window !== 'undefined' && window.localStorage) {
                const raw = window.localStorage.getItem(STORAGE_KEY);
                if (raw) {
                    return sanitizeConfig(JSON.parse(raw), base);
                }
            }
        } catch (e) { }
        return base;
    }

    function saveConfig(config, serverDefaults) {
        const clean = sanitizeConfig(config, serverDefaults);
        try {
            if (typeof window !== 'undefined' && window.localStorage) {
                window.localStorage.setItem(STORAGE_KEY, JSON.stringify(clean));
            }
        } catch (e) { }
        return clean;
    }

    function resetSavedConfig(serverDefaults) {
        try {
            if (typeof window !== 'undefined' && window.localStorage) {
                window.localStorage.removeItem(STORAGE_KEY);
            }
        } catch (e) { }
        return sanitizeConfig(serverDefaults, DEFAULT_CONFIG);
    }

    function countWords(transcript) {
        if (typeof transcript !== 'string') return 0;
        const clean = transcript.normalize('NFC').trim();
        if (!clean) return 0;
        const m = clean.match(/[\p{L}\p{N}]+/gu);
        return m ? m.length : 0;
    }

    function normalizeLang(language) {
        return String(language || '').toLowerCase().startsWith('en') ? 'en' : 'vi';
    }

    function getThresholds(language, cfg) {
        const lang = normalizeLang(language);
        return lang === 'en'
            ? { slowMaxWpm: cfg.englishSlowMaxWpm, fastMinWpm: cfg.englishFastMinWpm }
            : { slowMaxWpm: cfg.vietnameseSlowMaxWpm, fastMinWpm: cfg.vietnameseFastMinWpm };
    }

    function getMeasurementLabel(mode) {
        switch (mode) {
            case 'acoustic_vad': return 'Đo âm học (Faster-Whisper VAD)';
            case 'estimated_client_vad': return 'Ước lượng (Web Audio VAD)';
            case 'estimated_timer': return 'Ước lượng (Đồng hồ thu âm)';
            case 'keyboard_only': return 'Nhập bàn phím';
            default: return 'Không có dữ liệu âm thanh';
        }
    }

    function buildRuleSummary(threshold) {
        const t = Number(threshold || 1.5).toFixed(1);
        return `Loại khoảng lặng đầu/cuối và các khoảng dừng dài >= ${t}s; chỉ tính thời lượng phát âm và nhịp nghỉ tự nhiên < ${t}s.`;
    }

    function classifyPace(wpm, language, config) {
        const cfg = sanitizeConfig(config);
        const { slowMaxWpm, fastMinWpm } = getThresholds(language, cfg);
        if (!Number.isFinite(wpm) || wpm <= 0) {
            return {
                paceCategory: 'unavailable',
                paceLabel: 'Chưa đủ dữ liệu',
                slowMaxWpm,
                fastMinWpm,
                practiceGuidance: 'Chưa đủ dữ liệu để phân loại nhịp độ.'
            };
        }
        if (wpm < slowMaxWpm) {
            return {
                paceCategory: 'slow',
                paceLabel: 'Chậm',
                slowMaxWpm,
                fastMinWpm,
                practiceGuidance: `Gợi ý luyện tập: Nhịp nói hiện dưới ${slowMaxWpm} WPM — bạn có thể rút ngắn các khoảng ngập ngừng giữa ý để câu trả lời liền mạch hơn.`
            };
        }
        if (wpm > fastMinWpm) {
            return {
                paceCategory: 'fast',
                paceLabel: 'Nhanh',
                slowMaxWpm,
                fastMinWpm,
                practiceGuidance: `Gợi ý luyện tập: Nhịp nói trên ${fastMinWpm} WPM — nên ngắt nhịp nhẹ ở các điểm nhấn kỹ thuật/số liệu để người nghe dễ theo dõi.`
            };
        }
        return {
            paceCategory: 'optimal',
            paceLabel: 'Vừa',
            slowMaxWpm,
            fastMinWpm,
            practiceGuidance: `Gợi ý luyện tập: Nhịp nói nằm trong vùng gợi ý (${slowMaxWpm}–${fastMinWpm} WPM), độ rõ ý tương đối cân bằng.`
        };
    }

    function round2(n) {
        return Math.round((Number(n) || 0) * 100) / 100;
    }

    function round1(n) {
        return Math.round((Number(n) || 0) * 10) / 10;
    }

    /**
     * Client RMS Energy VAD: phân tách các phân đoạn có tiếng nói từ buffer PCM mono 16kHz
     * để dùng khi không kết nối được Faster-Whisper (chỉ gán nhãn Ước lượng, không giả lập đo âm học server).
     */
    function extractSpeechSegmentsFromPcm(samples, sampleRate, options) {
        if (!samples || !samples.length || !sampleRate || sampleRate <= 0) {
            return [];
        }
        const frameDurationSec = (options && options.frameDurationSec) || 0.05; // 50ms
        const frameSize = Math.max(160, Math.floor(sampleRate * frameDurationSec));
        const frameRms = [];

        for (let offset = 0; offset + frameSize <= samples.length; offset += frameSize) {
            let sumSq = 0;
            for (let i = 0; i < frameSize; i++) {
                const s = samples[offset + i];
                sumSq += s * s;
            }
            frameRms.push(Math.sqrt(sumSq / frameSize));
        }

        if (frameRms.length === 0) return [];

        const sortedRms = frameRms.slice().sort((a, b) => a - b);
        const noiseFloor = sortedRms[Math.floor(sortedRms.length * 0.2)] || 0;
        const peakRms = sortedRms[sortedRms.length - 1] || 0;
        if (peakRms < 0.008) {
            return [];
        }

        // Ngưỡng động dựa trên noise floor + sàn tối thiểu 0.012 tránh bắt nhiễu quạt nhỏ
        const energyThreshold = Math.max(0.012, Math.min(peakRms * 0.35, noiseFloor * 2.6 + 0.008));
        const activeFlags = frameRms.map((r) => r >= energyThreshold);

        // Hangover 4 khung (~200ms) để giữ âm cuối từ không bị cắt cụt
        const smoothed = activeFlags.slice();
        let hangover = 0;
        for (let i = 0; i < activeFlags.length; i++) {
            if (activeFlags[i]) {
                hangover = 4;
            } else if (hangover > 0) {
                smoothed[i] = true;
                hangover--;
            }
        }

        const segments = [];
        let segStartIdx = -1;
        for (let i = 0; i < smoothed.length; i++) {
            if (smoothed[i] && segStartIdx === -1) {
                segStartIdx = i;
            } else if (!smoothed[i] && segStartIdx !== -1) {
                const st = round2(segStartIdx * frameDurationSec);
                const en = round2(i * frameDurationSec);
                if (en - st >= 0.15) {
                    segments.push({ start: st, end: en, text: '' });
                }
                segStartIdx = -1;
            }
        }

        if (segStartIdx !== -1) {
            const st = round2(segStartIdx * frameDurationSec);
            const en = round2(samples.length / sampleRate);
            if (en - st >= 0.15) {
                segments.push({ start: st, end: en, text: '' });
            }
        }

        // Gộp các đoạn cách nhau rất ngắn (< 0.25s)
        if (segments.length <= 1) return segments;
        const merged = [segments[0]];
        for (let i = 1; i < segments.length; i++) {
            const prev = merged[merged.length - 1];
            const cur = segments[i];
            if (cur.start - prev.end < 0.25) {
                prev.end = cur.end;
            } else {
                merged.push(cur);
            }
        }
        return merged;
    }

    function buildErrorResult(status, errorMessage, language, config, extra) {
        const cfg = sanitizeConfig(config);
        const lang = normalizeLang(language);
        const { slowMaxWpm, fastMinWpm } = getThresholds(lang, cfg);
        const mode = (extra && extra.measurementMode) || 'none';
        const threshold = cfg.longPauseThresholdSeconds;

        return {
            status: status || 'stt_error',
            measurementMode: mode,
            measurementLabel: getMeasurementLabel(mode),
            isAcousticMeasured: mode === 'acoustic_vad',
            language: lang,
            wordCount: (extra && extra.wordCount) || 0,
            totalRecordingSeconds: round2((extra && extra.totalRecordingSeconds) || 0),
            effectiveSpeakingSeconds: round2((extra && extra.effectiveSpeakingSeconds) || 0),
            longPauseSeconds: round2((extra && extra.longPauseSeconds) || 0),
            longPauseCount: (extra && extra.longPauseCount) || 0,
            leadingTrailingSilenceSeconds: round2((extra && extra.leadingTrailingSilenceSeconds) || 0),
            longPauseThresholdSeconds: threshold,
            wpm: null,
            paceCategory: 'unavailable',
            paceLabel: status === 'stt_error' ? 'Lỗi nhận dạng STT' : 'Chưa đủ dữ liệu',
            slowMaxWpm,
            fastMinWpm,
            practiceGuidance: (extra && extra.practiceGuidance)
                || (status === 'stt_error'
                    ? 'Lỗi kết nối hoặc timeout nhận dạng giọng nói STT nên không đo được WPM. Bạn vẫn có thể giữ/chỉnh bản nháp hoặc gõ phím.'
                    : 'Transcript rỗng hoặc đoạn nói quá ngắn để tính WPM đáng tin cậy.'),
            ruleSummary: buildRuleSummary(threshold),
            disclaimer: DEFAULT_DISCLAIMER,
            errorMessage: errorMessage || null
        };
    }

    function computeWpmFromSegments(params) {
        const p = params || {};
        const cfg = sanitizeConfig(p.config);
        const lang = normalizeLang(p.language);
        const threshold = cfg.longPauseThresholdSeconds;
        const mode = p.measurementMode || 'acoustic_vad';
        const isAcoustic = mode === 'acoustic_vad';
        const wordCount = countWords(p.transcript || '');
        const { slowMaxWpm, fastMinWpm } = getThresholds(lang, cfg);
        let totalSec = Number.isFinite(p.totalRecordingSeconds) && p.totalRecordingSeconds > 0
            ? round2(p.totalRecordingSeconds)
            : 0;

        if (wordCount === 0) {
            return buildErrorResult('empty_transcript', 'Transcript rỗng hoặc chưa bắt được từ rõ ràng.', lang, cfg, {
                measurementMode: mode,
                wordCount: 0,
                totalRecordingSeconds: totalSec,
                leadingTrailingSilenceSeconds: totalSec
            });
        }

        const rawSegs = Array.isArray(p.segments) ? p.segments : [];
        const validSegs = rawSegs
            .filter((s) => s && Number.isFinite(s.start) && Number.isFinite(s.end) && s.end > Math.max(0, s.start))
            .map((s) => ({ start: Math.max(0, Number(s.start)), end: Number(s.end) }))
            .sort((a, b) => a.start - b.start);

        if (validSegs.length === 0) {
            const estMode = mode === 'acoustic_vad' ? 'estimated_timer' : mode;
            if (totalSec < cfg.minSpeakingSeconds || wordCount < cfg.minWordCount) {
                return buildErrorResult('insufficient_data', null, lang, cfg, {
                    measurementMode: estMode,
                    wordCount,
                    totalRecordingSeconds: totalSec,
                    effectiveSpeakingSeconds: totalSec,
                    practiceGuidance: `Dữ liệu quá ngắn (${wordCount} từ / ${totalSec.toFixed(1)}s, cần tối thiểu ${cfg.minWordCount} từ và ${cfg.minSpeakingSeconds.toFixed(1)}s) nên không phân loại nhịp độ.`
                });
            }
            const estWpm = round1((wordCount * 60) / totalSec);
            const cls = classifyPace(estWpm, lang, cfg);
            return {
                status: 'ok',
                measurementMode: estMode,
                measurementLabel: getMeasurementLabel(estMode),
                isAcousticMeasured: false,
                language: lang,
                wordCount,
                totalRecordingSeconds: totalSec,
                effectiveSpeakingSeconds: totalSec,
                longPauseSeconds: 0,
                longPauseCount: 0,
                leadingTrailingSilenceSeconds: 0,
                longPauseThresholdSeconds: threshold,
                wpm: estWpm,
                paceCategory: cls.paceCategory,
                paceLabel: cls.paceLabel,
                slowMaxWpm,
                fastMinWpm,
                practiceGuidance: cls.practiceGuidance,
                ruleSummary: buildRuleSummary(threshold),
                disclaimer: DEFAULT_DISCLAIMER,
                errorMessage: null
            };
        }

        const merged = [validSegs[0]];
        for (let i = 1; i < validSegs.length; i++) {
            const cur = merged[merged.length - 1];
            const next = validSegs[i];
            if (next.start <= cur.end) {
                cur.end = Math.max(cur.end, next.end);
            } else {
                merged.push(next);
            }
        }

        if (totalSec <= 0) {
            totalSec = round2(merged[merged.length - 1].end);
        }

        let speechSum = 0;
        for (const s of merged) {
            speechSum += (s.end - s.start);
        }

        let shortPauseSum = 0;
        let longPauseSum = 0;
        let longPauseCount = 0;

        for (let i = 1; i < merged.length; i++) {
            const gap = merged[i].start - merged[i - 1].end;
            if (gap <= 0) continue;
            if (gap >= threshold) {
                longPauseSum += gap;
                longPauseCount++;
            } else {
                shortPauseSum += gap;
            }
        }

        const edgeSilence = round2(merged[0].start + Math.max(0, totalSec - merged[merged.length - 1].end));
        const effectiveSeconds = round2(Math.max(0.1, speechSum + shortPauseSum));
        longPauseSum = round2(longPauseSum);

        if (effectiveSeconds < cfg.minSpeakingSeconds || wordCount < cfg.minWordCount) {
            return buildErrorResult('insufficient_data', null, lang, cfg, {
                measurementMode: mode,
                wordCount,
                totalRecordingSeconds: totalSec,
                effectiveSpeakingSeconds: effectiveSeconds,
                longPauseSeconds: longPauseSum,
                longPauseCount,
                leadingTrailingSilenceSeconds: edgeSilence,
                practiceGuidance: `Đoạn nói thực quá ngắn (${wordCount} từ / ${effectiveSeconds.toFixed(1)}s, cần tối thiểu ${cfg.minWordCount} từ và ${cfg.minSpeakingSeconds.toFixed(1)}s) nên không đánh giá chậm/vừa/nhanh.`
            });
        }

        const wpm = round1((wordCount * 60) / effectiveSeconds);
        const cls = classifyPace(wpm, lang, cfg);

        return {
            status: 'ok',
            measurementMode: mode,
            measurementLabel: getMeasurementLabel(mode),
            isAcousticMeasured: isAcoustic,
            language: lang,
            wordCount,
            totalRecordingSeconds: totalSec,
            effectiveSpeakingSeconds: effectiveSeconds,
            longPauseSeconds: longPauseSum,
            longPauseCount,
            leadingTrailingSilenceSeconds: edgeSilence,
            longPauseThresholdSeconds: threshold,
            wpm,
            paceCategory: cls.paceCategory,
            paceLabel: cls.paceLabel,
            slowMaxWpm,
            fastMinWpm,
            practiceGuidance: cls.practiceGuidance,
            ruleSummary: buildRuleSummary(threshold),
            disclaimer: DEFAULT_DISCLAIMER,
            errorMessage: null
        };
    }

    function recalculateMetricsForTranscript(existingMetrics, newTranscript, overrideConfig) {
        if (!existingMetrics || typeof existingMetrics !== 'object') return null;

        const cfg = sanitizeConfig(overrideConfig || {
            longPauseThresholdSeconds: existingMetrics.longPauseThresholdSeconds,
            vietnameseSlowMaxWpm: existingMetrics.language === 'vi' ? existingMetrics.slowMaxWpm : undefined,
            vietnameseFastMinWpm: existingMetrics.language === 'vi' ? existingMetrics.fastMinWpm : undefined,
            englishSlowMaxWpm: existingMetrics.language === 'en' ? existingMetrics.slowMaxWpm : undefined,
            englishFastMinWpm: existingMetrics.language === 'en' ? existingMetrics.fastMinWpm : undefined
        });

        const lang = normalizeLang(existingMetrics.language);
        const wordCount = countWords(newTranscript || '');
        const effSec = Number(existingMetrics.effectiveSpeakingSeconds || 0);
        const threshold = cfg.longPauseThresholdSeconds;
        const { slowMaxWpm, fastMinWpm } = getThresholds(lang, cfg);

        if (wordCount === 0) {
            return Object.assign({}, existingMetrics, {
                status: 'empty_transcript',
                wordCount: 0,
                wpm: null,
                paceCategory: 'unavailable',
                paceLabel: 'Chưa đủ dữ liệu',
                slowMaxWpm,
                fastMinWpm,
                longPauseThresholdSeconds: threshold,
                practiceGuidance: 'Transcript rỗng nên không tính WPM.'
            });
        }

        if (effSec < cfg.minSpeakingSeconds || wordCount < cfg.minWordCount) {
            return Object.assign({}, existingMetrics, {
                status: 'insufficient_data',
                wordCount,
                wpm: null,
                paceCategory: 'unavailable',
                paceLabel: 'Chưa đủ dữ liệu',
                slowMaxWpm,
                fastMinWpm,
                longPauseThresholdSeconds: threshold,
                practiceGuidance: `Dữ liệu quá ngắn (${wordCount} từ / ${effSec.toFixed(1)}s) nên không phân loại WPM.`
            });
        }

        const wpm = round1((wordCount * 60) / effSec);
        const cls = classifyPace(wpm, lang, cfg);
        return Object.assign({}, existingMetrics, {
            status: 'ok',
            wordCount,
            wpm,
            paceCategory: cls.paceCategory,
            paceLabel: cls.paceLabel,
            slowMaxWpm,
            fastMinWpm,
            longPauseThresholdSeconds: threshold,
            practiceGuidance: cls.practiceGuidance,
            ruleSummary: buildRuleSummary(threshold),
            disclaimer: DEFAULT_DISCLAIMER
        });
    }

    function summarizeSession(answersList, config) {
        const cfg = sanitizeConfig(config);
        const items = Array.isArray(answersList) ? answersList : [];
        let totalVoiceAnswers = 0;
        let acousticAnswersCount = 0;
        let estimatedAnswersCount = 0;
        let totalWordsMeasured = 0;
        let totalEffectiveSpeakingSeconds = 0;
        let totalLongPauseSeconds = 0;
        let totalLongPauseCount = 0;
        let viWords = 0;
        let enWords = 0;

        for (const item of items) {
            const m = item && item.metrics ? item.metrics : item;
            if (!m || typeof m !== 'object') continue;
            totalVoiceAnswers++;
            if (m.isAcousticMeasured) acousticAnswersCount++;
            else if (m.measurementMode === 'estimated_client_vad' || m.measurementMode === 'estimated_timer') {
                estimatedAnswersCount++;
            }

            if (m.status === 'ok' && m.effectiveSpeakingSeconds > 0 && Number.isFinite(m.wpm)) {
                totalWordsMeasured += m.wordCount || 0;
                totalEffectiveSpeakingSeconds += m.effectiveSpeakingSeconds || 0;
                totalLongPauseSeconds += m.longPauseSeconds || 0;
                totalLongPauseCount += m.longPauseCount || 0;
                if (m.language === 'en') enWords += (m.wordCount || 0);
                else viWords += (m.wordCount || 0);
            }
        }

        totalEffectiveSpeakingSeconds = round2(totalEffectiveSpeakingSeconds);
        totalLongPauseSeconds = round2(totalLongPauseSeconds);

        let averageWpm = null;
        let paceCategory = 'unavailable';
        let paceLabel = 'Chưa có dữ liệu giọng nói';
        let practiceGuidance = totalVoiceAnswers > 0
            ? 'Các lượt thu âm vừa qua chưa đủ dữ liệu hợp lệ để tổng hợp WPM trung bình.'
            : 'Chưa có lượt trả lời bằng giọng nói nào (các câu hiện tại được nhập bằng bàn phím).';

        if (totalWordsMeasured > 0 && totalEffectiveSpeakingSeconds > 0) {
            averageWpm = round1((totalWordsMeasured * 60) / totalEffectiveSpeakingSeconds);
            const dominantLang = enWords > viWords ? 'en' : 'vi';
            const cls = classifyPace(averageWpm, dominantLang, cfg);
            paceCategory = cls.paceCategory;
            paceLabel = cls.paceLabel;
            practiceGuidance = cls.practiceGuidance;
        }

        return {
            totalVoiceAnswers,
            acousticAnswersCount,
            estimatedAnswersCount,
            totalWordsMeasured,
            totalEffectiveSpeakingSeconds,
            totalLongPauseSeconds,
            totalLongPauseCount,
            longPauseThresholdSeconds: cfg.longPauseThresholdSeconds,
            averageWpm,
            paceCategory,
            paceLabel,
            practiceGuidance,
            ruleSummary: buildRuleSummary(cfg.longPauseThresholdSeconds),
            disclaimer: DEFAULT_DISCLAIMER,
            answers: items
        };
    }

    const VI_DIACRITIC_RE = /[àáảãạăằắẳẵặâầấẩẫậèéẻẽẹêềếểễệìíỉĩịòóỏõọôồốổỗộơờớởỡợùúủũụưừứửữựỳýỷỹỵđ]/i;
    const COMMON_EN_TECH_SET = new Set([
        'the', 'and', 'for', 'with', 'that', 'this', 'from', 'have', 'were', 'was', 'are', 'using', 'used',
        'api', 'sql', 'server', 'redis', 'docker', 'kubernetes', 'react', 'reactjs', 'vue', 'typescript', 'javascript',
        'python', 'fastapi', 'java', 'spring', 'boot', 'dotnet', 'asp', 'net', 'core', 'entity', 'framework',
        'microservices', 'kafka', 'jwt', 'github', 'actions', 'ci', 'cd', 'cloud', 'aws', 'azure', 'backend', 'frontend',
        'database', 'cache', 'latency', 'throughput', 'system', 'service', 'model', 'query', 'index', 'pipeline'
    ]);

    function detectLanguageMix(transcript, requestedLang) {
        const fallback = normalizeLang(requestedLang);
        if (typeof transcript !== 'string' || !transcript.trim()) {
            return { detectedLanguageMix: fallback, englishWordRatioPercent: fallback === 'en' ? 100 : 0 };
        }
        const tokens = (transcript.normalize('NFC').match(/[\p{L}\p{N}]+/gu) || [])
            .filter(t => /[\p{L}]/u.test(t));
        if (!tokens.length) {
            return { detectedLanguageMix: fallback, englishWordRatioPercent: fallback === 'en' ? 100 : 0 };
        }
        let viMarked = 0;
        let enLikely = 0;
        for (const tok of tokens) {
            if (VI_DIACRITIC_RE.test(tok)) {
                viMarked++;
            } else if (COMMON_EN_TECH_SET.has(tok.toLowerCase()) || (tok.length >= 4 && /^[\x00-\x7F]+$/.test(tok))) {
                enLikely++;
            }
        }
        const enRatio = round1((enLikely * 100) / tokens.length);
        if (viMarked === 0 && enRatio >= 55) return { detectedLanguageMix: 'en', englishWordRatioPercent: enRatio };
        if (viMarked > 0 && enRatio >= 15 && enRatio <= 75) return { detectedLanguageMix: 'vi-en', englishWordRatioPercent: enRatio };
        return { detectedLanguageMix: fallback, englishWordRatioPercent: enRatio };
    }

    function computePacingStability(chunkWpms) {
        if (!Array.isArray(chunkWpms) || chunkWpms.length < 2) {
            return { pacingStabilityScore: null, pacingStabilityLabel: '' };
        }
        const mean = chunkWpms.reduce((a, b) => a + b, 0) / chunkWpms.length;
        if (mean <= 0) return { pacingStabilityScore: null, pacingStabilityLabel: '' };
        const variance = chunkWpms.reduce((s, v) => s + Math.pow(v - mean, 2), 0) / chunkWpms.length;
        const cv = Math.sqrt(variance) / mean;
        const score = round1(Math.max(0, Math.min(100, (1 - cv * 1.5) * 100)));
        const label = score >= 80 ? 'Ổn định' : (score >= 60 ? 'Dao động nhẹ' : 'Nhịp chưa đều');
        return { pacingStabilityScore: score, pacingStabilityLabel: label };
    }

    /**
     * Đo WPM cấp từng từ (Word-Level Acoustic Alignment) từ mảng words của Faster-Whisper (word_timestamps=True).
     * Tự tách khoảng dừng dài nội câu (>= 1.5s), tính độ ổn định nhịp độ và nhận diện Code-switching VI-EN.
     */
    function computeWpmFromWordTimings(params) {
        const p = params || {};
        const cfg = sanitizeConfig(p.config);
        const transcript = String(p.transcript || '');
        const wordsRaw = Array.isArray(p.words) ? p.words : [];
        const segments = Array.isArray(p.segments) ? p.segments : [];
        const langInfo = detectLanguageMix(transcript, p.language);
        const lang = langInfo.detectedLanguageMix === 'en' ? 'en' : normalizeLang(p.language);
        const wordCount = countWords(transcript);
        const threshold = cfg.longPauseThresholdSeconds;

        const validWords = wordsRaw
            .filter(w => w && Number.isFinite(Number(w.start)) && Number.isFinite(Number(w.end)) && String(w.word || '').trim().length > 0)
            .map(w => ({
                start: Math.max(0, Number(w.start)),
                end: Math.max(Math.max(0, Number(w.start)), Number(w.end)),
                word: String(w.word).trim()
            }))
            .sort((a, b) => a.start - b.start);

        if (wordCount === 0 || validWords.length < 2) {
            const fb = computeWpmFromSegments(p);
            fb.detectedLanguageMix = langInfo.detectedLanguageMix;
            fb.englishWordRatioPercent = langInfo.englishWordRatioPercent;
            fb.wordLevelAligned = false;
            return fb;
        }

        let safeTotal = Number.isFinite(Number(p.totalRecordingSeconds)) && Number(p.totalRecordingSeconds) > 0
            ? round2(Number(p.totalRecordingSeconds))
            : round2(validWords[validWords.length - 1].end);

        let speechSum = 0;
        let shortPauseSum = 0;
        let longPauseSum = 0;
        let longPauseCount = 0;
        const chunkWpms = [];
        let chunkWords = Math.max(1, countWords(validWords[0].word));
        let chunkStart = validWords[0].start;
        let chunkLastEnd = validWords[0].end;

        for (let i = 0; i < validWords.length; i++) {
            const cur = validWords[i];
            speechSum += Math.max(0.02, cur.end - cur.start);
            if (i === 0) continue;

            const gap = cur.start - validWords[i - 1].end;
            if (gap >= threshold) {
                longPauseSum += gap;
                longPauseCount++;
                const dur = chunkLastEnd - chunkStart;
                if (chunkWords >= 4 && dur >= 1.2) chunkWpms.push((chunkWords * 60) / dur);
                chunkWords = Math.max(1, countWords(cur.word));
                chunkStart = cur.start;
                chunkLastEnd = cur.end;
            } else {
                if (gap > 0) shortPauseSum += gap;
                chunkWords += Math.max(1, countWords(cur.word));
                chunkLastEnd = Math.max(chunkLastEnd, cur.end);
            }
        }
        const finalDur = chunkLastEnd - chunkStart;
        if (chunkWords >= 4 && finalDur >= 1.2) chunkWpms.push((chunkWords * 60) / finalDur);
        if (chunkWpms.length === 1 && validWords.length >= 12) {
            const mid = Math.floor(validWords.length / 2);
            const d1 = validWords[mid - 1].end - validWords[0].start;
            const d2 = validWords[validWords.length - 1].end - validWords[mid].start;
            if (d1 >= 1 && d2 >= 1) {
                chunkWpms.length = 0;
                chunkWpms.push((mid * 60) / d1, ((validWords.length - mid) * 60) / d2);
            }
        }

        const effectiveSpeakingSeconds = round2(Math.max(0.1, speechSum + shortPauseSum));
        const edgeSilence = round2(validWords[0].start + Math.max(0, safeTotal - validWords[validWords.length - 1].end));
        longPauseSum = round2(longPauseSum);

        let segLongPauses = 0;
        for (let i = 1; i < segments.length; i++) {
            if (Number(segments[i].start) - Number(segments[i - 1].end) >= threshold) segLongPauses++;
        }
        const intraSentenceLongPauseCount = Math.max(0, longPauseCount - segLongPauses);

        // Nội suy ngưỡng cho câu Code-switching VI-EN
        let mixCfg = cfg;
        if (langInfo.detectedLanguageMix === 'vi-en') {
            mixCfg = Object.assign({}, cfg, {
                vietnameseSlowMaxWpm: Math.round((cfg.vietnameseSlowMaxWpm + cfg.englishSlowMaxWpm) / 2),
                vietnameseFastMinWpm: Math.round((cfg.vietnameseFastMinWpm + cfg.englishFastMinWpm) / 2)
            });
        }

        const thresholds = getThresholds(lang, mixCfg);
        if (effectiveSpeakingSeconds < cfg.minSpeakingSeconds || wordCount < cfg.minWordCount) {
            return {
                status: 'insufficient_data',
                measurementMode: 'acoustic_vad',
                measurementLabel: 'Đo âm học cấp từng từ (Whisper Word-Level)',
                isAcousticMeasured: true,
                wordLevelAligned: true,
                intraSentenceLongPauseCount,
                pacingStabilityScore: null,
                pacingStabilityLabel: '',
                detectedLanguageMix: langInfo.detectedLanguageMix,
                englishWordRatioPercent: langInfo.englishWordRatioPercent,
                language: lang,
                wordCount,
                totalRecordingSeconds: safeTotal,
                effectiveSpeakingSeconds,
                longPauseSeconds: longPauseSum,
                longPauseCount,
                leadingTrailingSilenceSeconds: edgeSilence,
                longPauseThresholdSeconds: threshold,
                wpm: null,
                paceCategory: 'unavailable',
                paceLabel: 'Chưa đủ dữ liệu',
                slowMaxWpm: thresholds.slowMaxWpm,
                fastMinWpm: thresholds.fastMinWpm,
                practiceGuidance: `Đoạn nói thực quá ngắn (${wordCount} từ / ${effectiveSpeakingSeconds.toFixed(1)}s).`,
                ruleSummary: buildRuleSummary(threshold),
                disclaimer: DEFAULT_DISCLAIMER,
                errorMessage: null
            };
        }

        const wpm = round1((wordCount * 60) / effectiveSpeakingSeconds);
        const cls = classifyPace(wpm, lang, mixCfg);
        const stability = computePacingStability(chunkWpms);

        return {
            status: 'ok',
            measurementMode: 'acoustic_vad',
            measurementLabel: 'Đo âm học cấp từng từ (Whisper Word-Level)',
            isAcousticMeasured: true,
            wordLevelAligned: true,
            intraSentenceLongPauseCount,
            pacingStabilityScore: stability.pacingStabilityScore,
            pacingStabilityLabel: stability.pacingStabilityLabel,
            detectedLanguageMix: langInfo.detectedLanguageMix,
            englishWordRatioPercent: langInfo.englishWordRatioPercent,
            language: lang,
            wordCount,
            totalRecordingSeconds: safeTotal,
            effectiveSpeakingSeconds,
            longPauseSeconds: longPauseSum,
            longPauseCount,
            leadingTrailingSilenceSeconds: edgeSilence,
            longPauseThresholdSeconds: threshold,
            wpm,
            paceCategory: cls.paceCategory,
            paceLabel: cls.paceLabel,
            slowMaxWpm: cls.slowMaxWpm,
            fastMinWpm: cls.fastMinWpm,
            practiceGuidance: cls.practiceGuidance,
            ruleSummary: buildRuleSummary(threshold),
            disclaimer: DEFAULT_DISCLAIMER,
            errorMessage: null
        };
    }

    return {
        DEFAULT_CONFIG,
        DEFAULT_DISCLAIMER,
        STORAGE_KEY,
        sanitizeConfig,
        loadSavedConfig,
        saveConfig,
        resetSavedConfig,
        countWords,
        classifyPace,
        detectLanguageMix,
        extractSpeechSegmentsFromPcm,
        buildErrorResult,
        computeWpmFromSegments,
        computeWpmFromWordTimings,
        recalculateMetricsForTranscript,
        summarizeSession,
        getMeasurementLabel,
        buildRuleSummary
    };
});
