// Bộ phân tích từ ngập ngừng / từ đệm song ngữ Việt - Anh (SMARTCV-25)
// Chạy đồng bộ cả phía trình duyệt và Node.js unit test, khớp thuật toán với FillerWordAnalysisService (C#).
(function (root, factory) {
    const api = factory();
    if (typeof module === 'object' && module.exports) {
        module.exports = api;
    }
    if (root) {
        root.SmartCvFillerAnalyzer = api;
    }
})(typeof globalThis !== 'undefined' ? globalThis : this, function () {
    'use strict';

    const DEFAULT_DISCLAIMER =
        'Lưu ý: Số liệu chỉ mang tính gợi ý luyện tập dựa trên transcript. Sai số nhận dạng giọng nói (STT) do nhiễu nền, tốc độ nói, ngắt nghỉ hoặc nhận nhầm/lặp từ có thể ảnh hưởng kết quả — bạn nên kiểm tra và chỉnh sửa transcript trước khi đối chiếu.';

    // Sắp xếp từ dài đến ngắn để ưu tiên khớp cụm từ dài nhất trước (Longest-Match)
    // Có thể nạp đè trực tiếp từ /data/filler-word-rules.json qua applyRulesConfig() (Single Source of Truth)
    let MULTI_WORD_RULES = [
        { tokens: ['at', 'the', 'end', 'of', 'the', 'day'], canonical: 'at the end of the day', language: 'en' },
        { tokens: ['về', 'cơ', 'bản', 'thì'], canonical: 'về cơ bản thì', language: 'vi' },
        { tokens: ['nói', 'chung', 'là'], canonical: 'nói chung là', language: 'vi' },
        { tokens: ['thật', 'ra', 'thì'], canonical: 'thật ra thì', language: 'vi' },
        { tokens: ['thực', 'ra', 'thì'], canonical: 'thực ra thì', language: 'vi' },
        { tokens: ['đại', 'khái', 'là'], canonical: 'đại khái là', language: 'vi' },
        { tokens: ['chính', 'xác', 'là'], canonical: 'chính xác là', language: 'vi' },
        { tokens: ['to', 'be', 'honest'], canonical: 'to be honest', language: 'en' },
        { tokens: ['về', 'cơ', 'bản'], canonical: 'về cơ bản', language: 'vi' },
        { tokens: ['cơ', 'bản', 'là'], canonical: 'cơ bản là', language: 'vi' },
        { tokens: ['kiểu', 'như'], canonical: 'kiểu như', language: 'vi' },
        { tokens: ['kiểu', 'là'], canonical: 'kiểu là', language: 'vi' },
        { tokens: ['nói', 'chung'], canonical: 'nói chung', language: 'vi' },
        { tokens: ['thật', 'ra'], canonical: 'thật ra', language: 'vi' },
        { tokens: ['thực', 'ra'], canonical: 'thực ra', language: 'vi' },
        { tokens: ['tức', 'là'], canonical: 'tức là', language: 'vi' },
        { tokens: ['nghĩa', 'là'], canonical: 'nghĩa là', language: 'vi' },
        { tokens: ['thì', 'là'], canonical: 'thì là', language: 'vi' },
        { tokens: ['gọi', 'là'], canonical: 'gọi là', language: 'vi' },
        { tokens: ['cái', 'kiểu'], canonical: 'cái kiểu', language: 'vi' },
        { tokens: ['đại', 'khái'], canonical: 'đại khái', language: 'vi' },
        { tokens: ['you', 'know'], canonical: 'you know', language: 'en' },
        { tokens: ['i', 'mean'], canonical: 'i mean', language: 'en' },
        { tokens: ['sort', 'of'], canonical: 'sort of', language: 'en' },
        { tokens: ['kind', 'of'], canonical: 'kind of', language: 'en' }
    ];

    let KIEU_PREV_TECH = new Set(['theo', 'một', 'các', 'nhiều', 'mọi', 'đủ', 'loại', 'từng', 'hai', 'ba']);
    let KIEU_NEXT_TECH = new Set([
        'dữ', 'biến', 'hàm', 'lớp', 'mẫu', 'mới', 'cũ', 'này', 'đó', 'kia',
        'gì', 'nào', 'cách', 'dáng', 'tóc', 'chữ', 'kiến', 'thiết'
    ]);

    let LIKE_PREV_VERB = new Set([
        'would', 'looks', 'look', 'looked', 'feel', 'feels', 'felt', 'sounds', 'sound',
        'something', 'anything', 'nothing', 'more', 'most', 'really', 'dont', 'didnt',
        'to', 'i', 'we', 'they', 'you', 'users', 'customers', 'people', 'seem', 'seems',
        'such', 'also', 'just',
        'act', 'acts', 'work', 'works', 'behave', 'behaves',
        'tool', 'tools', 'framework', 'frameworks', 'library', 'libraries',
        'technology', 'technologies', 'database', 'databases', 'service', 'services',
        'platform', 'platforms', 'language', 'languages', 'system', 'systems',
        'pattern', 'patterns', 'feature', 'features', 'stack', 'stacks', 'model', 'models'
    ]);

    let LIKE_NEXT_PREP_HINTS = new Set([
        'docker', 'redis', 'react', 'reactjs', 'vue', 'vuejs', 'angular', 'kubernetes', 'k8s',
        'sql', 'postgresql', 'mysql', 'mongodb', 'kafka', 'aws', 'azure', 'gcp', 'python',
        'fastapi', 'java', 'spring', 'dotnet', 'asp', 'typescript', 'javascript', 'node',
        'nodejs', 'git', 'github', 'jwt', 'microservices', 'ollama', 'qlora', 'mediapipe',
        'a', 'an', 'this', 'that', 'these', 'those'
    ]);

    let ACOUSTIC_HESITATION_PAUSE_SEC = 0.4;
    let ACOUSTIC_LOW_CONFIDENCE_THRESHOLD = 0.65;

    /**
     * Nạp bộ luật duy nhất từ /data/filler-word-rules.json để đồng bộ 100% giữa C# và JS.
     */
    function applyRulesConfig(cfg) {
        if (!cfg || typeof cfg !== 'object') return false;
        if (Array.isArray(cfg.multiWordRules) && cfg.multiWordRules.length > 0) {
            const valid = cfg.multiWordRules
                .filter(r => r && Array.isArray(r.tokens) && r.tokens.length >= 2 && r.canonical)
                .map(r => ({
                    tokens: r.tokens.map(t => String(t).normalize('NFC').toLowerCase()),
                    canonical: String(r.canonical),
                    language: r.language || 'vi'
                }))
                .sort((a, b) => b.tokens.length - a.tokens.length);
            if (valid.length > 0) MULTI_WORD_RULES = valid;
        }
        if (Array.isArray(cfg.kieuPrevTechnicalWords) && cfg.kieuPrevTechnicalWords.length > 0) {
            KIEU_PREV_TECH = new Set(cfg.kieuPrevTechnicalWords.map(w => String(w).normalize('NFC').toLowerCase()));
        }
        if (Array.isArray(cfg.kieuNextTechnicalWords) && cfg.kieuNextTechnicalWords.length > 0) {
            KIEU_NEXT_TECH = new Set(cfg.kieuNextTechnicalWords.map(w => String(w).normalize('NFC').toLowerCase()));
        }
        if (Array.isArray(cfg.likePrevVerbContextWords) && cfg.likePrevVerbContextWords.length > 0) {
            LIKE_PREV_VERB = new Set(cfg.likePrevVerbContextWords.map(w => String(w).normalize('NFC').toLowerCase()));
        }
        if (Array.isArray(cfg.likeNextPrepositionHints) && cfg.likeNextPrepositionHints.length > 0) {
            LIKE_NEXT_PREP_HINTS = new Set(cfg.likeNextPrepositionHints.map(w => String(w).normalize('NFC').toLowerCase()));
        }
        if (typeof cfg.acousticHesitationPauseSeconds === 'number' && cfg.acousticHesitationPauseSeconds > 0) {
            ACOUSTIC_HESITATION_PAUSE_SEC = cfg.acousticHesitationPauseSeconds;
        }
        if (typeof cfg.acousticLowConfidenceThreshold === 'number' && cfg.acousticLowConfidenceThreshold > 0) {
            ACOUSTIC_LOW_CONFIDENCE_THRESHOLD = cfg.acousticLowConfidenceThreshold;
        }
        return true;
    }

    const RE_VI_A = /^à+$/u;
    const RE_EN_A_LONG = /^a{2,}$/u;
    const RE_VI_U = /^ừ+$/u;
    const RE_VI_O = /^ờ+$/u;
    const RE_VI_O_LONG = /^ơ{2,}$/u;
    const RE_VI_UM = /^[ừư]+m+$/u;
    const RE_VI_OM = /^[ờơ]+m+$/u;
    const RE_VI_HUM = /^h[ừườơ]+m+$/u;
    const RE_EN_UM = /^u+h*m+$/u;
    const RE_EN_UH = /^u+h+$/u;
    const RE_EN_ERM = /^e+r+m+$/u;
    const RE_EN_ER = /^e+r+$/u;
    const RE_EN_AH = /^a+h+$/u;
    const RE_EN_HMM = /^h+m+$/u;

    function tokenize(normalizedText) {
        const regex = /[\p{L}\p{N}]+/gu;
        const tokens = [];
        let m;
        while ((m = regex.exec(normalizedText)) !== null) {
            tokens.push({
                index: tokens.length,
                start: m.index,
                length: m[0].length,
                rawLower: m[0].toLowerCase()
            });
        }
        return tokens;
    }

    function tryMatchSingleToken(normalizedText, tokens, idx) {
        const raw = tokens[idx].rawLower;

        if (RE_VI_UM.test(raw)) return { canonical: 'ừm', language: 'vi' };
        if (RE_VI_OM.test(raw)) return { canonical: 'ờm', language: 'vi' };
        if (RE_VI_HUM.test(raw)) return { canonical: 'hừm', language: 'vi' };
        if (RE_VI_U.test(raw)) return { canonical: 'ừ', language: 'vi' };
        if (RE_VI_O.test(raw) || raw === 'ơ' || RE_VI_O_LONG.test(raw)) return { canonical: 'ờ', language: 'vi' };
        if (RE_VI_A.test(raw) || RE_EN_A_LONG.test(raw)) return { canonical: 'à', language: 'vi' };

        if (RE_EN_UM.test(raw)) return { canonical: 'um', language: 'en' };
        if (RE_EN_UH.test(raw)) return { canonical: 'uh', language: 'en' };
        if (RE_EN_ERM.test(raw)) return { canonical: 'erm', language: 'en' };
        if (RE_EN_ER.test(raw)) {
            const nextTok = idx + 1 < tokens.length ? tokens[idx + 1].rawLower : '';
            if (nextTok === 'diagram' || nextTok === 'model') return null;
            return { canonical: 'er', language: 'en' };
        }
        if (RE_EN_AH.test(raw)) return { canonical: 'ah', language: 'en' };
        if (RE_EN_HMM.test(raw)) return { canonical: 'hmm', language: 'en' };

        if (raw === 'basically' || raw === 'actually' || raw === 'literally') {
            return { canonical: raw, language: 'en' };
        }

        if (raw === 'kiểu') {
            const prevTok = idx > 0 ? tokens[idx - 1].rawLower : '';
            const nextTok = idx + 1 < tokens.length ? tokens[idx + 1].rawLower : '';
            if (KIEU_PREV_TECH.has(prevTok) || KIEU_NEXT_TECH.has(nextTok)) {
                return null;
            }
            return { canonical: 'kiểu', language: 'vi' };
        }

        if (raw === 'like') {
            const prevTok = idx > 0 ? tokens[idx - 1].rawLower : '';
            const nextTok = idx + 1 < tokens.length ? tokens[idx + 1].rawLower : '';
            if (idx >= 2 && prevTok === 't') {
                const prevPrev = tokens[idx - 2];
                const gapStart = prevPrev.start + prevPrev.length;
                const gapLen = tokens[idx - 1].start - gapStart;
                if (
                    gapLen === 1 &&
                    normalizedText[gapStart] === '\'' &&
                    (prevPrev.rawLower === 'don' || prevPrev.rawLower === 'didn')
                ) {
                    return null;
                }
            }
            // Loại bỏ "like" khi đứng sau động từ/danh từ kỹ thuật ("tools like Docker", "is like a library")
            if (LIKE_PREV_VERB.has(prevTok) || LIKE_NEXT_PREP_HINTS.has(nextTok)) {
                return null;
            }
            return { canonical: 'like', language: 'en' };
        }

        return null;
    }

    function markSttDuplicates(tokens, rawMatches) {
        if (rawMatches.length <= 1) return;

        // 1. Gộp các từ đệm liên tiếp cùng canonical không có từ nội dung xen giữa
        for (let i = 1; i < rawMatches.length; i++) {
            const prev = rawMatches[i - 1];
            const curr = rawMatches[i];
            if (curr.startTok === prev.endTok + 1 && curr.match.canonical === prev.match.canonical) {
                curr.match.isSttDuplicate = true;
            }
        }

        // 2. Gộp lặp cụm 2..5 token liền kề y hệt nhau do STT restart
        const dupTokens = new Set();
        const n = tokens.length;
        let t = 0;
        while (t < n) {
            let foundLen = 0;
            const maxLen = Math.min(5, Math.floor((n - t) / 2));
            for (let len = maxLen; len >= 2; len--) {
                let exactRepeat = true;
                for (let k = 0; k < len; k++) {
                    if (tokens[t + k].rawLower !== tokens[t + len + k].rawLower) {
                        exactRepeat = false;
                        break;
                    }
                }
                if (exactRepeat) {
                    foundLen = len;
                    break;
                }
            }
            if (foundLen > 0) {
                for (let k = 0; k < foundLen; k++) {
                    dupTokens.add(t + foundLen + k);
                }
                t += foundLen * 2;
            } else {
                t++;
            }
        }

        if (dupTokens.size > 0) {
            for (const entry of rawMatches) {
                let inside = true;
                for (let tokIdx = entry.startTok; tokIdx <= entry.endTok; tokIdx++) {
                    if (!dupTokens.has(tokIdx)) {
                        inside = false;
                        break;
                    }
                }
                if (inside) {
                    entry.match.isSttDuplicate = true;
                }
            }
        }
    }

    function computeGuidance(totalWords, ratePercent) {
        if (!totalWords) {
            return { guidanceLevel: 'none', guidanceText: 'Chưa có dữ liệu transcript để phân tích.' };
        }
        if (ratePercent === 0) {
            return { guidanceLevel: 'none', guidanceText: 'Không phát hiện từ ngập ngừng rõ rệt trong transcript hiện tại.' };
        }
        if (ratePercent < 3.0) {
            return { guidanceLevel: 'low', guidanceText: 'Tần suất từ đệm thấp — diễn đạt khá mạch lạc.' };
        }
        if (ratePercent < 7.0) {
            return { guidanceLevel: 'moderate', guidanceText: 'Tần suất từ đệm ở mức trung bình — nên thử ngắt nhịp ngắn bằng im lặng thay cho từ đệm.' };
        }
        return { guidanceLevel: 'high', guidanceText: 'Tần suất từ đệm tương đối cao — nên đọc chậm lại và kiểm tra sai số nhận dạng nếu dùng micro.' };
    }

    /**
     * Đối chiếu từ đệm với mốc thời gian cấp từng từ (word_timestamps) từ Whisper
     * để gắn cờ ngập ngừng âm học (pauseBefore >= 0.4s hoặc độ tin cậy phát âm thấp).
     */
    function enrichAcousticHesitations(tokens, rawMatches, wordTimings) {
        if (!Array.isArray(rawMatches) || rawMatches.length === 0 || !Array.isArray(wordTimings) || wordTimings.length === 0) {
            return;
        }

        const wordRegex = /[\p{L}\p{N}]+/u;
        const alignedWords = [];
        for (const w of wordTimings) {
            if (!w || typeof w.word !== 'string') continue;
            const start = Number(w.start);
            const end = Number(w.end);
            if (!Number.isFinite(start) || !Number.isFinite(end)) continue;
            const m = wordRegex.exec(w.word.normalize('NFC').toLowerCase());
            if (!m) continue;
            const prob = Number(w.probability);
            alignedWords.push({
                norm: m[0],
                start,
                end,
                probability: Number.isFinite(prob) ? prob : 1.0
            });
        }
        if (alignedWords.length === 0) return;

        let wCursor = 0;
        for (const entry of rawMatches) {
            if (entry.match.isSttDuplicate || entry.startTok < 0 || entry.startTok >= tokens.length) continue;
            const targetTok = tokens[entry.startTok].rawLower;

            let foundIdx = -1;
            const nearStart = Math.max(wCursor, entry.startTok - 4);
            const nearEnd = Math.min(alignedWords.length, entry.startTok + 8);
            for (let i = nearStart; i < nearEnd; i++) {
                if (alignedWords[i].norm === targetTok) {
                    foundIdx = i;
                    break;
                }
            }
            if (foundIdx < 0) {
                for (let i = wCursor; i < alignedWords.length; i++) {
                    if (alignedWords[i].norm === targetTok) {
                        foundIdx = i;
                        break;
                    }
                }
            }
            if (foundIdx < 0) continue;

            wCursor = foundIdx + 1;
            const pauseBefore = foundIdx > 0
                ? Math.max(0, Math.round((alignedWords[foundIdx].start - alignedWords[foundIdx - 1].end) * 100) / 100)
                : 0;

            entry.match.pauseBeforeSeconds = pauseBefore;
            if (pauseBefore >= ACOUSTIC_HESITATION_PAUSE_SEC || alignedWords[foundIdx].probability < ACOUSTIC_LOW_CONFIDENCE_THRESHOLD) {
                entry.match.isAcousticHesitation = true;
            }
        }
    }

    function analyzeText(transcript, wordTimings) {
        const normalizedText = typeof transcript === 'string' ? transcript.normalize('NFC') : '';
        if (!normalizedText.trim()) {
            const g = computeGuidance(0, 0);
            return {
                totalWords: 0,
                fillerCount: 0,
                rawMatchCount: 0,
                sttDuplicatesCollapsed: 0,
                acousticHesitationCount: 0,
                fillerRatePercent: 0,
                vietnameseCount: 0,
                englishCount: 0,
                guidanceLevel: g.guidanceLevel,
                guidanceText: g.guidanceText,
                disclaimer: DEFAULT_DISCLAIMER,
                topFillers: [],
                matches: []
            };
        }

        const tokens = tokenize(normalizedText);
        if (tokens.length === 0) {
            const g = computeGuidance(0, 0);
            return {
                totalWords: 0,
                fillerCount: 0,
                rawMatchCount: 0,
                sttDuplicatesCollapsed: 0,
                acousticHesitationCount: 0,
                fillerRatePercent: 0,
                vietnameseCount: 0,
                englishCount: 0,
                guidanceLevel: g.guidanceLevel,
                guidanceText: g.guidanceText,
                disclaimer: DEFAULT_DISCLAIMER,
                topFillers: [],
                matches: []
            };
        }

        const rawMatches = [];
        let idx = 0;

        while (idx < tokens.length) {
            let matchedRule = null;
            for (const rule of MULTI_WORD_RULES) {
                if (idx + rule.tokens.length > tokens.length) continue;
                let ok = true;
                for (let k = 0; k < rule.tokens.length; k++) {
                    if (tokens[idx + k].rawLower !== rule.tokens[k]) {
                        ok = false;
                        break;
                    }
                }
                if (ok) {
                    matchedRule = rule;
                    break;
                }
            }

            if (matchedRule) {
                const startTok = idx;
                const endTok = idx + matchedRule.tokens.length - 1;
                const charStart = tokens[startTok].start;
                const charEnd = tokens[endTok].start + tokens[endTok].length;
                rawMatches.push({
                    startTok,
                    endTok,
                    match: {
                        start: charStart,
                        length: charEnd - charStart,
                        matchedText: normalizedText.slice(charStart, charEnd),
                        canonical: matchedRule.canonical,
                        language: matchedRule.language,
                        isSttDuplicate: false
                    }
                });
                idx = endTok + 1;
                continue;
            }

            const single = tryMatchSingleToken(normalizedText, tokens, idx);
            if (single) {
                const tok = tokens[idx];
                rawMatches.push({
                    startTok: idx,
                    endTok: idx,
                    match: {
                        start: tok.start,
                        length: tok.length,
                        matchedText: normalizedText.slice(tok.start, tok.start + tok.length),
                        canonical: single.canonical,
                        language: single.language,
                        isSttDuplicate: false
                    }
                });
            }
            idx++;
        }

        markSttDuplicates(tokens, rawMatches);
        enrichAcousticHesitations(tokens, rawMatches, wordTimings);

        const freqMap = new Map();
        const matches = [];
        let fillerCount = 0;
        let sttDuplicatesCollapsed = 0;
        let acousticHesitationCount = 0;
        let vietnameseCount = 0;
        let englishCount = 0;

        for (const entry of rawMatches) {
            matches.push(entry.match);
            if (entry.match.isSttDuplicate) {
                sttDuplicatesCollapsed++;
                continue;
            }
            fillerCount++;
            if (entry.match.isAcousticHesitation) acousticHesitationCount++;
            if (entry.match.language === 'en') englishCount++;
            else vietnameseCount++;

            const key = `${entry.match.canonical}\u0000${entry.match.language}`;
            const cur = freqMap.get(key) || { canonical: entry.match.canonical, language: entry.match.language, count: 0 };
            cur.count += 1;
            freqMap.set(key, cur);
        }

        const fillerRatePercent = tokens.length > 0
            ? Math.round((fillerCount * 1000) / tokens.length) / 10
            : 0;

        const topFillers = Array.from(freqMap.values()).sort((a, b) => {
            if (b.count !== a.count) return b.count - a.count;
            return a.canonical.localeCompare(b.canonical);
        });

        const g = computeGuidance(tokens.length, fillerRatePercent);
        return {
            totalWords: tokens.length,
            fillerCount,
            rawMatchCount: rawMatches.length,
            sttDuplicatesCollapsed,
            acousticHesitationCount,
            fillerRatePercent,
            vietnameseCount,
            englishCount,
            guidanceLevel: g.guidanceLevel,
            guidanceText: g.guidanceText,
            disclaimer: DEFAULT_DISCLAIMER,
            topFillers,
            matches
        };
    }

    function analyzeSession(answersList) {
        const items = Array.isArray(answersList) ? answersList : [];
        const freqMap = new Map();
        let totalAnswers = 0;
        let totalWords = 0;
        let totalFillerCount = 0;
        let rawMatchCount = 0;
        let sttDuplicatesCollapsed = 0;
        let vietnameseCount = 0;
        let englishCount = 0;
        const answers = [];

        for (let i = 0; i < items.length; i++) {
            const item = items[i];
            const content = typeof item === 'string' ? item : (item && typeof item.content === 'string' ? item.content : '');
            const messageId = item && typeof item.messageId === 'number' ? item.messageId : (i + 1);
            const questionIndex = item && typeof item.questionIndex === 'number' ? item.questionIndex : (i + 1);
            const res = analyzeText(content);

            totalAnswers++;
            totalWords += res.totalWords;
            totalFillerCount += res.fillerCount;
            rawMatchCount += res.rawMatchCount;
            sttDuplicatesCollapsed += res.sttDuplicatesCollapsed;
            vietnameseCount += res.vietnameseCount;
            englishCount += res.englishCount;

            for (const tf of res.topFillers) {
                const key = `${tf.canonical}\u0000${tf.language}`;
                const cur = freqMap.get(key) || { canonical: tf.canonical, language: tf.language, count: 0 };
                cur.count += tf.count;
                freqMap.set(key, cur);
            }

            answers.push({
                messageId,
                questionIndex,
                content,
                totalWords: res.totalWords,
                fillerCount: res.fillerCount,
                fillerRatePercent: res.fillerRatePercent,
                sttDuplicatesCollapsed: res.sttDuplicatesCollapsed,
                topFillers: res.topFillers
            });
        }

        const fillerRatePercent = totalWords > 0
            ? Math.round((totalFillerCount * 1000) / totalWords) / 10
            : 0;

        const topFillers = Array.from(freqMap.values()).sort((a, b) => {
            if (b.count !== a.count) return b.count - a.count;
            return a.canonical.localeCompare(b.canonical);
        });

        const g = computeGuidance(totalWords, fillerRatePercent);
        return {
            totalAnswers,
            totalWords,
            totalFillerCount,
            rawMatchCount,
            sttDuplicatesCollapsed,
            fillerRatePercent,
            vietnameseCount,
            englishCount,
            guidanceLevel: g.guidanceLevel,
            guidanceText: g.guidanceText,
            disclaimer: DEFAULT_DISCLAIMER,
            topFillers,
            answers
        };
    }

    function escapeHtml(str) {
        return String(str)
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/"/g, '&quot;')
            .replace(/'/g, '&#39;');
    }

    function highlightTranscriptHtml(transcript, existingAnalysis) {
        const normalizedText = typeof transcript === 'string' ? transcript.normalize('NFC') : '';
        if (!normalizedText) return '';

        const analysis = existingAnalysis || analyzeText(normalizedText);
        const matches = Array.isArray(analysis.matches) ? analysis.matches : [];
        if (matches.length === 0) {
            return escapeHtml(normalizedText).replace(/\r?\n/g, '<br>');
        }

        let html = '';
        let cursor = 0;

        for (const m of matches) {
            if (m.start < cursor) continue;
            if (m.start > cursor) {
                html += escapeHtml(normalizedText.slice(cursor, m.start)).replace(/\r?\n/g, '<br>');
            }
            const seg = normalizedText.slice(m.start, m.start + m.length);
            const acousticCls = !m.isSttDuplicate && m.isAcousticHesitation ? ' filler-mark-acoustic' : '';
            const cls = m.isSttDuplicate
                ? 'filler-mark filler-mark-stt-dup'
                : ((m.language === 'en' ? 'filler-mark filler-mark-en' : 'filler-mark filler-mark-vi') + acousticCls);
            const pauseNote = m.isAcousticHesitation
                ? ` • Ngập ngừng âm học${typeof m.pauseBeforeSeconds === 'number' && m.pauseBeforeSeconds > 0 ? ` (ngắt ${m.pauseBeforeSeconds.toFixed(2)}s)` : ''}`
                : '';
            const title = m.isSttDuplicate
                ? `Lặp do STT (đã gộp, chuẩn: ${escapeHtml(m.canonical)})`
                : `Từ đệm [${m.language.toUpperCase()}]: ${escapeHtml(m.canonical)}${pauseNote}`;
            html += `<mark class="${cls}" title="${title}">${escapeHtml(seg)}</mark>`;
            cursor = m.start + m.length;
        }

        if (cursor < normalizedText.length) {
            html += escapeHtml(normalizedText.slice(cursor)).replace(/\r?\n/g, '<br>');
        }

        return html;
    }

    return {
        DEFAULT_DISCLAIMER,
        applyRulesConfig,
        analyzeText,
        analyzeSession,
        highlightTranscriptHtml,
        escapeHtml
    };
});
