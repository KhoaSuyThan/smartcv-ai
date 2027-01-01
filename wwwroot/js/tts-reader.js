/**
 * SmartCV Text-to-Voice Reader (Song ngữ Việt - Anh 2 tầng + Preload 0ms):
 * - Tầng 1 (Ưu tiên): Neural TTS phía máy chủ (Edge Neural IPv4 -> Google TTS fallback < 0.6s) trả MP3 tự nhiên.
 * - Tầng 2 (Fallback Offline 0ms): Chỉ dùng window.speechSynthesis khi trình duyệt CÓ đúng gói giọng (vi-* cho tiếng Việt);
 *   tuyệt đối KHÔNG ép giọng tiếng Anh đọc chữ tiếng Việt trên Windows thiếu gói giọng vi-*.
 * - Preload ngầm 2 luồng song song + audioBlobCache (40 mục) + inflightCache khử trùng -> bấm Nghe phát tức thì 0ms.
 */
(function (global) {
  'use strict';

  const VI_ACCENT_RE = /[àáảãạăằắẳẵặâầấẩẫậèéẻẽẹêềếểễệìíỉĩịòóỏõọôồốổỗộơờớởỡợùúủũụưừứửữựỳýỷỹỵđ]/i;

  let currentAudio = null;
  let activeAbort = null;
  const audioBlobCache = new Map();
  const inflightCache = new Map();
  const MAX_CACHE_ITEMS = 40;

  function cleanText(raw) {
    return String(raw || '')
      .replace(/```[\s\S]*?```/g, ' ')
      .replace(/\(@[0-9a-f]{5,40}\)/gi, '')
      .replace(/[`*_#]/g, ' ')
      .replace(/https?:\/\/\S+/g, ' ')
      .replace(/\s+/g, ' ')
      .trim()
      .slice(0, 950);
  }

  function makeCacheKey(text, gender) {
    // Tốc độ phát áp dụng qua audio.playbackRate nên chỉ cần cache theo (gender|text)
    return `${(gender || 'female').toLowerCase()}|${text}`;
  }

  function resolvePlaybackRate(rate) {
    if (rate === '+15%' || rate === '1.15' || rate === 1.15) return 1.15;
    if (rate === '-10%' || rate === '0.9' || rate === 0.9) return 0.9;
    return 1.0;
  }

  function storeCacheUrl(key, url) {
    if (audioBlobCache.size >= MAX_CACHE_ITEMS) {
      const oldestKey = audioBlobCache.keys().next().value;
      if (oldestKey) {
        try { URL.revokeObjectURL(audioBlobCache.get(oldestKey)); } catch {}
        audioBlobCache.delete(oldestKey);
      }
    }
    audioBlobCache.set(key, url);
  }

  function stop() {
    try {
      if (activeAbort) {
        activeAbort.abort();
        activeAbort = null;
      }
    } catch {}
    try {
      if (currentAudio) {
        currentAudio.pause();
        currentAudio.currentTime = 0;
        currentAudio = null;
      }
    } catch {}
    try {
      if (global.speechSynthesis) {
        global.speechSynthesis.cancel();
      }
    } catch {}
  }

  async function fetchAudioUrl(text, opts) {
    const endpoint = opts.endpoint || '/Interview/SpeakQuestion';
    const csrfToken = opts.csrfToken || '';
    const gender = opts.gender || 'female';
    const key = makeCacheKey(text, gender);

    if (audioBlobCache.has(key)) {
      return audioBlobCache.get(key);
    }
    if (inflightCache.has(key)) {
      return inflightCache.get(key);
    }

    const promise = (async () => {
      const controller = new AbortController();
      const timeoutId = setTimeout(() => controller.abort(), 18500);
      try {
        const headers = { 'Content-Type': 'application/json' };
        if (csrfToken) headers['RequestVerificationToken'] = csrfToken;

        const resp = await fetch(endpoint, {
          method: 'POST',
          headers,
          body: JSON.stringify({ text, gender, rate: '+0%' }),
          signal: controller.signal
        });
        clearTimeout(timeoutId);
        if (!resp.ok) return null;

        const blob = await resp.blob();
        if (!blob || blob.size < 200) return null;

        const objUrl = URL.createObjectURL(blob);
        storeCacheUrl(key, objUrl);
        return objUrl;
      } catch {
        clearTimeout(timeoutId);
        return null;
      } finally {
        inflightCache.delete(key);
      }
    })();

    inflightCache.set(key, promise);
    return promise;
  }

  // Tự động tải ngầm 2 luồng song song để bấm Nghe phát tức thì 0ms
  async function preload(rawTexts, options) {
    const opts = options || {};
    const list = (Array.isArray(rawTexts) ? rawTexts : [rawTexts])
      .map(cleanText)
      .filter(t => t.length >= 2);
    if (!list.length) return;

    const concurrency = 2;
    let cursor = 0;
    const worker = async () => {
      while (cursor < list.length) {
        const item = list[cursor++];
        const key = makeCacheKey(item, opts.gender || 'female');
        if (!audioBlobCache.has(key) && !inflightCache.has(key)) {
          await fetchAudioUrl(item, opts);
        }
      }
    };
    await Promise.all(Array.from({ length: Math.min(concurrency, list.length) }, worker));
  }

  function speakBrowserFallback(text, opts) {
    if (!global.speechSynthesis) {
      if (opts.onUnavailable) opts.onUnavailable('no_synthesis');
      if (opts.onEnd) opts.onEnd();
      return false;
    }
    const isVi = VI_ACCENT_RE.test(text);
    const voices = global.speechSynthesis.getVoices() || [];
    const targetPrefix = isVi ? 'vi' : 'en';
    const matchedVoice = voices.find(v => (v.lang || '').toLowerCase().startsWith(targetPrefix));

    // Cấm tuyệt đối ép giọng tiếng Anh đọc chữ tiếng Việt trên Windows thiếu gói giọng vi-*
    if (isVi && !matchedVoice) {
      if (opts.onUnavailable) opts.onUnavailable('no_vi_voice');
      if (opts.onEnd) opts.onEnd();
      return false;
    }

    const utter = new SpeechSynthesisUtterance(text);
    utter.lang = isVi ? 'vi-VN' : 'en-US';
    utter.rate = resolvePlaybackRate(opts.rate);
    if (matchedVoice) utter.voice = matchedVoice;

    utter.onstart = () => { if (opts.onStart) opts.onStart('browser'); };
    utter.onend = () => { if (opts.onEnd) opts.onEnd(); };
    utter.onerror = () => { if (opts.onEnd) opts.onEnd(); };
    global.speechSynthesis.cancel();
    global.speechSynthesis.speak(utter);
    return true;
  }

  async function speak(rawText, options) {
    const opts = options || {};
    const text = cleanText(rawText);
    stop();
    if (!text) {
      if (opts.onEnd) opts.onEnd();
      return;
    }

    const gender = opts.gender || 'female';
    const rate = opts.rate || '+0%';
    const key = makeCacheKey(text, gender);
    const hasCached = audioBlobCache.has(key);

    if (!hasCached && opts.onLoading) {
      try { opts.onLoading(); } catch {}
    }

    const token = {};
    activeAbort = { abort: () => { token.cancelled = true; } };

    try {
      const objUrl = await fetchAudioUrl(text, opts);
      if (token.cancelled) return;

      if (!objUrl) {
        speakBrowserFallback(text, opts);
        return;
      }

      const audio = new Audio(objUrl);
      audio.playbackRate = resolvePlaybackRate(rate);
      currentAudio = audio;
      audio.onplay = () => { if (opts.onStart) opts.onStart('neural'); };
      audio.onended = () => {
        if (currentAudio === audio) currentAudio = null;
        if (opts.onEnd) opts.onEnd();
      };
      audio.onerror = () => {
        if (currentAudio === audio) currentAudio = null;
        speakBrowserFallback(text, opts);
      };
      await audio.play();
    } catch {
      if (!token.cancelled) {
        speakBrowserFallback(text, opts);
      }
    }
  }

  function hasCached(rawText, gender) {
    const text = cleanText(rawText);
    return audioBlobCache.has(makeCacheKey(text, gender || 'female'));
  }

  function clearCache() {
    audioBlobCache.forEach(url => {
      try { URL.revokeObjectURL(url); } catch {}
    });
    audioBlobCache.clear();
    inflightCache.clear();
  }

  global.SmartCvTts = { speak, stop, preload, cleanText, hasCached, clearCache };
})(typeof window !== 'undefined' ? window : globalThis);
