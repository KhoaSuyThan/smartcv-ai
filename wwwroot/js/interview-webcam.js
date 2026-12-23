/**
 * SmartCV Webcam Mock Interview (SMARTCV-26 — MediaPipe Face Landmarker 478 Mốc + Iris Eye Contact)
 * - Camera mặc định TẮT; chỉ bật sau khi người dùng chủ động đồng ý trong Modal Consent.
 * - Nạp mô hình MediaPipe 100% cục bộ từ /lib/mediapipe/ (chạy WebAssembly/WebGL offline, không gửi video).
 * - Đo góc xoay đầu (Yaw / Pitch) từ ma trận 4x4 & giao tiếp mắt từ mốc mống mắt Iris (468 / 473) + Blendshapes.
 * - Fallback an toàn xuống FaceDetector / YCbCr Framing Heuristic nếu trình duyệt không hỗ trợ WebGL/WASM.
 * - Chỉ là tín hiệu gần đúng phục vụ tự luyện tập, KHÔNG suy luận tính cách, cảm xúc hay sự trung thực.
 */
(function (window, document) {
    'use strict';

    const ANALYSIS_INTERVAL_MS = 220; // ~4.5 FPS mượt trên GPU/WebGL mà vẫn nhẹ CPU/pin
    const CANVAS_W = 160;
    const CANVAS_H = 120;

    // Đường dẫn tài nguyên MediaPipe nạp 100% cục bộ (không phụ thuộc CDN Internet)
    const MEDIAPIPE_BUNDLE_URL = '/lib/mediapipe/vision_bundle.mjs';
    const MEDIAPIPE_WASM_DIR = '/lib/mediapipe/wasm';
    const MEDIAPIPE_MODEL_URL = '/lib/mediapipe/models/face_landmarker.task';

    // Tập chỉ số mốc vẽ lớp phủ gọn mắt (viền khuôn mặt, 2 mắt, 2 chân mày, 2 mống mắt Iris)
    const FACE_OVAL_INDICES = [10, 338, 297, 332, 284, 251, 389, 356, 454, 323, 361, 288, 397, 365, 379, 378, 400, 377, 152, 148, 176, 149, 150, 136, 172, 58, 132, 93, 234, 127, 162, 21, 54, 103, 67, 109, 10];
    const LEFT_EYE_INDICES = [33, 246, 161, 160, 159, 158, 157, 173, 133, 155, 154, 153, 145, 144, 163, 7, 33];
    const RIGHT_EYE_INDICES = [362, 398, 384, 385, 386, 387, 388, 466, 263, 249, 390, 373, 374, 380, 381, 382, 362];
    const LEFT_BROW_INDICES = [70, 63, 105, 66, 107];
    const RIGHT_BROW_INDICES = [300, 293, 334, 296, 336];

    const state = {
        status: 'off', // 'off' | 'requesting' | 'active' | 'declined' | 'error'
        consentChecked: false,
        stream: null,
        timerId: null,
        engineMode: 'none', // 'mediapipe_gpu' | 'mediapipe_cpu' | 'facedetector' | 'heuristic' | 'none'
        faceLandmarker: null,
        faceDetector: null,
        lastVideoTime: -1,
        previewHidden: false,
        overlayEnabled: false,
        expandedSize: false,
        wasExpandedSize: false,
        sessionId: null,
        emotionCoach: null,
        emotionTrackingEnabled: false,
        // Dữ liệu phiên chỉ lưu tạm trong RAM (in-memory), xóa sạch khi bấm Dừng & Xóa
        sessionStats: {
            totalSamples: 0,
            centeredSamples: 0,
            faceDetectedSamples: 0,
            lastYawDeg: 0,
            lastPitchDeg: 0,
            lastGazeLabel: 'Chưa bật',
            lastLightingLabel: 'Chưa đo',
            lastPresenceLabel: 'Chưa bật',
            startedAt: null
        }
    };

    const els = {};

    function cacheElements() {
        els.toggleBtn = document.getElementById('webcamToggleBtn');
        els.toggleBtnText = document.getElementById('webcamToggleBtnText');
        els.statusBadge = document.getElementById('webcamStatusBadge');
        els.engineBadge = document.getElementById('webcamEngineBadge');
        els.consentModal = document.getElementById('webcamConsentModal');
        els.consentCheckbox = document.getElementById('webcamConsentCheckbox');
        els.consentAcceptBtn = document.getElementById('webcamConsentAcceptBtn');
        els.consentDeclineBtn = document.getElementById('webcamConsentDeclineBtn');

        els.panel = document.getElementById('webcamMonitorPanel');
        els.panelBody = document.getElementById('webcamMonitorBody');
        els.videoCol = document.getElementById('webcamVideoCol');
        els.infoCol = document.getElementById('webcamInfoCol');
        els.videoBox = document.getElementById('webcamVideoBox');
        els.video = document.getElementById('webcamPreviewVideo');
        els.overlayCanvas = document.getElementById('webcamOverlayCanvas');
        els.overlayCtx = els.overlayCanvas && typeof els.overlayCanvas.getContext === 'function'
            ? els.overlayCanvas.getContext('2d')
            : null;
        els.videoPlaceholder = document.getElementById('webcamVideoPlaceholder');
        els.toggleOverlayBtn = document.getElementById('webcamToggleOverlayBtn');
        els.expandSizeBtn = document.getElementById('webcamExpandSizeBtn');
        els.togglePreviewBtn = document.getElementById('webcamTogglePreviewBtn');
        els.stopOnlyBtn = document.getElementById('webcamStopOnlyBtn');
        els.clearSessionBtn = document.getElementById('webcamClearSessionBtn');
        els.closePanelBtn = document.getElementById('webcamClosePanelBtn');

        els.presenceText = document.getElementById('webcamSignalPresence');
        els.gazeText = document.getElementById('webcamSignalGaze');
        els.lightingText = document.getElementById('webcamSignalLighting');
        els.ratioText = document.getElementById('webcamSignalCenterRatio');
        els.noticeBox = document.getElementById('webcamSessionNotice');
        els.noticeText = document.getElementById('webcamSessionNoticeText');
        els.emotionBar = document.getElementById('webcamEmotionBar');
        els.emotionLabel = document.getElementById('webcamEmotionLabel');
        els.emotionScore = document.getElementById('webcamEmotionScore');

        els.canvas = document.createElement('canvas');
        els.canvas.width = CANVAS_W;
        els.canvas.height = CANVAS_H;
        els.ctx = typeof els.canvas.getContext === 'function'
            ? els.canvas.getContext('2d', { willReadFrequently: true })
            : null;
    }

    function showNotice(message, variant) {
        if (!els.noticeBox || !els.noticeText) return;
        els.noticeBox.className = 'alert py-2 px-3 mb-2 small rounded-3 d-flex align-items-center gap-2 alert-' + (variant || 'info');
        els.noticeText.textContent = message;
        els.noticeBox.classList.remove('d-none');
    }

    function hideNotice() {
        if (els.noticeBox) {
            els.noticeBox.classList.add('d-none');
        }
    }

    function clearOverlayCanvas() {
        if (els.overlayCtx && els.overlayCanvas) {
            els.overlayCtx.clearRect(0, 0, els.overlayCanvas.width || 0, els.overlayCanvas.height || 0);
        }
    }

    function getOptOutKey() {
        return state.sessionId ? ('scv_webcam_optout_' + state.sessionId) : null;
    }

    function setSessionOptOut(flag) {
        const key = getOptOutKey();
        if (!key) return;
        try {
            if (flag) sessionStorage.setItem(key, '1');
            else sessionStorage.removeItem(key);
        } catch (e) { /* ignore storage restrictions */ }
    }

    function isSessionOptedOut() {
        const key = getOptOutKey();
        if (!key) return false;
        try {
            return sessionStorage.getItem(key) === '1';
        } catch (e) {
            return false;
        }
    }

    function updateEmotionBarUi(info) {
        if (!els.emotionBar || !els.emotionLabel || !els.emotionScore) return;
        if (!state.emotionTrackingEnabled || state.status !== 'active') {
            els.emotionBar.classList.add('d-none');
            return;
        }
        els.emotionBar.classList.remove('d-none');
        if (!info) return;
        const iconCls = info.tone === 'success'
            ? 'fa-face-smile-beam text-success'
            : (info.tone === 'warning' ? 'fa-face-meh text-warning' : 'fa-face-smile text-info');
        const speakPrefix = info.isSpeaking ? '<span class="text-danger fw-bold me-1">●</span>' : '';
        const safeLabel = String(info.label || '')
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;');
        els.emotionLabel.innerHTML = speakPrefix + '<i class="far ' + iconCls + ' me-1"></i>' + safeLabel;
        if (info.faceDetected) {
            els.emotionScore.textContent = info.confidence + 'đ';
            els.emotionScore.className = 'badge flex-shrink-0 ' + (info.confidence >= 75 ? 'bg-success text-white' : (info.confidence >= 55 ? 'bg-primary text-white' : 'bg-warning text-dark'));
        } else {
            els.emotionScore.textContent = '--';
            els.emotionScore.className = 'badge bg-secondary flex-shrink-0';
        }
    }

    function ensureEmotionCoachInstance() {
        if (state.emotionCoach) return state.emotionCoach;
        if (typeof window === 'undefined' || !window.SmartCvEmotionCoach || !window.SmartCvEmotionCoach.InterviewEmotionCoach) {
            return null;
        }
        // Dùng chung instance FaceLandmarker từ interview-webcam.js để không nạp lặp WASM 3.6MB
        state.emotionCoach = new window.SmartCvEmotionCoach.InterviewEmotionCoach({
            videoEl: els.video,
            externalDriver: true,
            onUpdate: updateEmotionBarUi
        });
        return state.emotionCoach;
    }

    function getEngineLabel(mode) {
        if (mode === 'mediapipe_gpu') return 'MediaPipe 478-Mesh + FACS 52 (GPU)';
        if (mode === 'mediapipe_cpu') return 'MediaPipe 478-Mesh + FACS 52 (CPU)';
        if (mode === 'facedetector') return 'Browser FaceDetector';
        if (mode === 'heuristic') return 'Framing Fallback';
        return '';
    }

    function updateUi() {
        if (!els.toggleBtn) return;

        const isActive = state.status === 'active';
        const isDeclined = state.status === 'declined';

        if (isActive) {
            els.toggleBtn.classList.remove('btn-outline-secondary', 'btn-light');
            els.toggleBtn.classList.add('btn-success');
            if (els.toggleBtnText) els.toggleBtnText.textContent = 'Webcam: Đang bật';
            if (els.statusBadge) {
                els.statusBadge.className = 'badge bg-success-subtle text-success border border-success-subtle rounded-pill px-2 py-1';
                els.statusBadge.textContent = 'On-device • Không lưu video';
            }
            if (els.panel) els.panel.classList.remove('d-none');
        } else {
            els.toggleBtn.classList.remove('btn-success');
            els.toggleBtn.classList.add('btn-outline-secondary');
            if (els.toggleBtnText) {
                els.toggleBtnText.textContent = isDeclined ? 'Webcam: Đã từ chối (Có thể bật lại)' : 'Bật Webcam (Tùy chọn)';
            }
            if (els.statusBadge) {
                els.statusBadge.className = 'badge bg-secondary-subtle text-secondary border rounded-pill px-2 py-1';
                els.statusBadge.textContent = isDeclined ? 'Chế độ không Camera' : 'Camera đang tắt';
            }
        }

        if (els.engineBadge) {
            const label = getEngineLabel(state.engineMode);
            if (isActive && label) {
                els.engineBadge.textContent = label;
                els.engineBadge.classList.remove('d-none');
            } else {
                els.engineBadge.classList.add('d-none');
            }
        }

        if (els.video && els.videoPlaceholder) {
            if (!isActive || state.previewHidden) {
                els.video.classList.add('d-none');
                if (els.overlayCanvas) els.overlayCanvas.classList.add('d-none');
                els.videoPlaceholder.classList.remove('d-none');
            } else {
                els.video.classList.remove('d-none');
                if (els.overlayCanvas) {
                    if (state.overlayEnabled) els.overlayCanvas.classList.remove('d-none');
                    else els.overlayCanvas.classList.add('d-none');
                }
                els.videoPlaceholder.classList.add('d-none');
            }
        }

        if (els.toggleOverlayBtn) {
            els.toggleOverlayBtn.innerHTML = state.overlayEnabled
                ? '<i class="fas fa-project-diagram me-1"></i>Lưới AI: Bật'
                : '<i class="fas fa-project-diagram me-1"></i>Lưới AI: Tắt';
            els.toggleOverlayBtn.disabled = !isActive;
            if (!state.overlayEnabled) clearOverlayCanvas();
        }

        if (els.togglePreviewBtn) {
            els.togglePreviewBtn.innerHTML = state.previewHidden
                ? '<i class="fas fa-eye me-1"></i>Hiện hình'
                : '<i class="fas fa-eye-slash me-1"></i>Ẩn hình';
            els.togglePreviewBtn.disabled = !isActive;
        }

        if (els.stopOnlyBtn) {
            els.stopOnlyBtn.disabled = !isActive;
        }

        if (els.panel && els.panelBody && els.videoCol && els.infoCol && els.videoBox) {
            if (state.expandedSize && isActive) {
                // Tạm gỡ chế độ mini-cam để chế độ Phóng to 860px hiển thị đầy đủ 2 cột
                els.panel.classList.remove('wc-compact');
                if (typeof window !== 'undefined' && typeof window.syncWebcamToggleDetailsButton === 'function') {
                    window.syncWebcamToggleDetailsButton();
                }
                els.panel.style.position = 'fixed';
                els.panel.style.top = '50%';
                els.panel.style.left = '50%';
                els.panel.style.right = 'auto';
                els.panel.style.bottom = 'auto';
                els.panel.style.transform = 'translate(-50%, -50%)';
                els.panel.style.width = 'min(860px, 94vw)';
                els.panel.style.maxHeight = '90vh';
                els.panel.style.zIndex = '1065';
                els.panel.style.boxShadow = '0 1rem 3rem rgba(0, 0, 0, 0.35)';

                els.panelBody.style.maxHeight = 'calc(90vh - 52px)';
                els.videoCol.className = 'col-md-7';
                els.infoCol.className = 'col-md-5';
                els.videoBox.style.height = '360px';
                els.videoBox.style.maxWidth = '100%';
                state.wasExpandedSize = true;
            } else {
                // Chỉ xóa tọa độ khi vừa thoát chế độ Phóng to, tránh ghi đè vị trí mini-cam người dùng đã kéo thả
                if (state.wasExpandedSize) {
                    els.panel.style.position = '';
                    els.panel.style.top = '';
                    els.panel.style.left = '';
                    els.panel.style.right = '20px';
                    els.panel.style.bottom = '90px';
                    els.panel.style.transform = '';
                    els.panel.style.width = '';
                    els.panel.style.maxHeight = '';
                    els.panel.style.zIndex = '';
                    els.panel.style.boxShadow = '';
                    state.wasExpandedSize = false;
                }

                els.panelBody.style.maxHeight = '';
                els.videoCol.className = 'col-12';
                els.infoCol.className = 'col-12';
                els.videoBox.style.height = 'auto';
                els.videoBox.style.maxWidth = '100%';
            }
        }

        if (els.expandSizeBtn) {
            els.expandSizeBtn.innerHTML = state.expandedSize
                ? '<i class="fas fa-compress-alt me-1"></i>Thu gọn'
                : '<i class="fas fa-expand-alt me-1"></i>Phóng to';
        }

        if (els.emotionBar && (!isActive || !state.emotionTrackingEnabled)) {
            els.emotionBar.classList.add('d-none');
        }

        if (typeof window !== 'undefined' && typeof window.syncWebcamSideLayout === 'function') {
            window.syncWebcamSideLayout();
        }

        renderSignals();
    }

    function renderSignals() {
        const s = state.sessionStats;
        if (els.presenceText) els.presenceText.textContent = s.lastPresenceLabel;
        if (els.gazeText) els.gazeText.textContent = s.lastGazeLabel;
        if (els.lightingText) els.lightingText.textContent = s.lastLightingLabel;

        if (els.ratioText) {
            if (s.totalSamples > 0) {
                const pct = Math.round((s.centeredSamples / s.totalSamples) * 100);
                els.ratioText.textContent = pct + '% (' + s.totalSamples + ' khung hình)';
            } else {
                els.ratioText.textContent = 'Chưa có dữ liệu';
            }
        }
    }

    function openConsentModal() {
        if (!els.consentModal) return;
        if (els.consentCheckbox) {
            els.consentCheckbox.checked = false;
        }
        if (els.consentAcceptBtn) {
            els.consentAcceptBtn.disabled = true;
        }
        if (window.bootstrap && window.bootstrap.Modal) {
            const modal = window.bootstrap.Modal.getOrCreateInstance(els.consentModal);
            modal.show();
        }
    }

    function closeConsentModal() {
        if (!els.consentModal || !window.bootstrap || !window.bootstrap.Modal) return;
        const modal = window.bootstrap.Modal.getInstance(els.consentModal);
        if (modal) modal.hide();
    }

    function handleDeclineCamera(reasonMessage) {
        stopCameraTracksOnly();
        state.status = 'declined';
        state.consentChecked = false;
        setSessionOptOut(true);
        closeConsentModal();
        if (els.panel) els.panel.classList.remove('d-none');
        showNotice(
            reasonMessage || 'Bạn đã chọn luyện tập không dùng Camera. Toàn bộ chức năng chat AI, Voice STT/TTS và chấm điểm STAR vẫn hoạt động đầy đủ.',
            'secondary'
        );
        updateUi();
    }

    /**
     * Khởi tạo MediaPipe Face Landmarker 100% cục bộ (ưu tiên GPU WebGL -> fallback CPU WASM -> FaceDetector/Heuristic).
     * Chỉ được gọi SAU KHI người dùng đã đồng ý Consent.
     */
    async function ensureVisionEngineReady() {
        if (state.faceLandmarker) return;

        // Tránh gọi dynamic import trình duyệt khi chạy unit test Node không có origin HTTP
        const canLoadBrowserEsm = typeof window !== 'undefined'
            && window.location
            && (window.location.protocol === 'http:' || window.location.protocol === 'https:');

        if (canLoadBrowserEsm) {
            try {
                // Sử dụng Function wrapper để giữ an toàn cú pháp ở cả môi trường test CommonJS/vm
                const dynamicImport = new Function('u', 'return import(u);');
                const visionMod = await dynamicImport(MEDIAPIPE_BUNDLE_URL);
                if (visionMod && visionMod.FilesetResolver && visionMod.FaceLandmarker) {
                    const fileset = await visionMod.FilesetResolver.forVisionTasks(MEDIAPIPE_WASM_DIR);
                    try {
                        state.faceLandmarker = await visionMod.FaceLandmarker.createFromOptions(fileset, {
                            baseOptions: {
                                modelAssetPath: MEDIAPIPE_MODEL_URL,
                                delegate: 'GPU'
                            },
                            runningMode: 'VIDEO',
                            numFaces: 1,
                            outputFaceBlendshapes: true,
                            outputFacialTransformationMatrixes: true
                        });
                        state.engineMode = 'mediapipe_gpu';
                        return;
                    } catch (gpuErr) {
                        // Fallback sang CPU WASM nếu GPU WebGL không khả dụng
                        state.faceLandmarker = await visionMod.FaceLandmarker.createFromOptions(fileset, {
                            baseOptions: {
                                modelAssetPath: MEDIAPIPE_MODEL_URL,
                                delegate: 'CPU'
                            },
                            runningMode: 'VIDEO',
                            numFaces: 1,
                            outputFaceBlendshapes: true,
                            outputFacialTransformationMatrixes: true
                        });
                        state.engineMode = 'mediapipe_cpu';
                        return;
                    }
                }
            } catch (mpErr) {
                state.faceLandmarker = null;
            }
        }

        // Fallback tầng 2: Browser FaceDetector API
        if ('FaceDetector' in window && !state.faceDetector) {
            try {
                state.faceDetector = new window.FaceDetector({ fastMode: true, maxDetectedFaces: 1 });
                state.engineMode = 'facedetector';
                return;
            } catch (e) {
                state.faceDetector = null;
            }
        }

        // Fallback tầng 3: Framing Heuristic nhẹ
        state.engineMode = 'heuristic';
    }

    async function startCameraAfterConsent(isAuto) {
        if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia) {
            const msg = isAuto
                ? 'Thiết bị hoặc trình duyệt không hỗ trợ WebCam — bạn vẫn có thể phỏng vấn bằng Micro hoặc gõ phím bình thường.'
                : 'Trình duyệt hiện tại không hỗ trợ API Webcam (getUserMedia). Bạn vẫn có thể luyện tập đầy đủ bằng văn bản và giọng nói.';
            handleDeclineCamera(msg);
            return false;
        }

        state.status = 'requesting';
        hideNotice();

        try {
            const stream = await navigator.mediaDevices.getUserMedia({
                video: {
                    width: { ideal: 640 },
                    height: { ideal: 480 },
                    facingMode: 'user'
                },
                audio: false
            });

            setSessionOptOut(false);
            state.stream = stream;
            state.status = 'active';
            state.consentChecked = true;
            state.lastVideoTime = -1;
            if (!state.sessionStats.startedAt) {
                state.sessionStats.startedAt = new Date().toISOString();
            }

            if (els.video) {
                els.video.srcObject = stream;
                await els.video.play().catch(function () { /* ignore autoplay restriction */ });
            }

            closeConsentModal();
            showNotice('Đang khởi tạo Webcam...', 'info');
            updateUi();

            await ensureVisionEngineReady();

            if (state.emotionTrackingEnabled) {
                const coach = ensureEmotionCoachInstance();
                if (coach) {
                    coach.start();
                    updateEmotionBarUi({ ready: true, label: 'Sẵn sàng theo dõi phong thái', tone: 'info' });
                }
            }

            startAnalysisLoop();
            const engineDesc = 'Camera đã bật và sẵn sàng theo dõi phong thái.';
            showNotice(engineDesc, 'success');
            updateUi();
            return true;
        } catch (err) {
            let msg = isAuto
                ? 'Không thể tự bật WebCam (thiết bị chưa có camera hoặc bạn chưa cấp quyền). Bạn vẫn có thể phỏng vấn bình thường và bật lại nút Webcam bất cứ lúc nào.'
                : 'Không thể truy cập Camera. Bạn vẫn có thể tiếp tục luyện tập đầy đủ bằng văn bản và giọng nói.';
            if (!isAuto && err && (err.name === 'NotAllowedError' || err.name === 'PermissionDeniedError')) {
                msg = 'Bạn đã từ chối quyền Camera trên trình duyệt. Luồng luyện tập không camera vẫn hoạt động đầy đủ.';
            } else if (!isAuto && err && (err.name === 'NotFoundError' || err.name === 'DevicesNotFoundError')) {
                msg = 'Không tìm thấy thiết bị Camera. Bạn có thể tiếp tục luyện tập bình thường bằng văn bản và giọng nói.';
            }
            handleDeclineCamera(msg);
            return false;
        }
    }

    /**
     * Tự động kích hoạt Webcam Coach khi vào bài Tự luận AI (tôn trọng công tắc Admin EnableEmotionTracking
     * và ghi nhớ nếu người dùng đã từ chối/tắt camera trong cùng phiên).
     */
    async function startAutoWebcam(options) {
        const opts = options || {};
        if (opts.sessionId != null) {
            state.sessionId = opts.sessionId;
        }
        state.emotionTrackingEnabled = Boolean(opts.enableEmotionTracking);
        if (!state.emotionTrackingEnabled) return false;
        if (state.status === 'active' || state.status === 'requesting') return true;
        if (isSessionOptedOut()) return false;
        return await startCameraAfterConsent(true);
    }

    function stopAnalysisLoop() {
        if (state.timerId !== null) {
            clearInterval(state.timerId);
            state.timerId = null;
        }
    }

    function stopCameraTracksOnly() {
        stopAnalysisLoop();
        clearOverlayCanvas();
        if (state.emotionCoach) {
            state.emotionCoach.stop();
        }
        if (state.stream) {
            state.stream.getTracks().forEach(function (track) {
                try { track.stop(); } catch (e) { /* noop */ }
            });
            state.stream = null;
        }
        if (els.video) {
            els.video.srcObject = null;
        }
    }

    function stopCameraOnly() {
        stopCameraTracksOnly();
        state.status = 'off';
        setSessionOptOut(true);
        state.sessionStats.lastPresenceLabel = 'Camera đã tạm tắt';
        state.sessionStats.lastGazeLabel = 'Tạm dừng đo';
        showNotice('Camera đã tắt (đèn thiết bị đã ngắt). Dữ liệu tín hiệu phiên tạm giữ trong bộ nhớ cho đến khi bạn xóa.', 'info');
        updateUi();
    }

    function stopAndClearSessionData() {
        stopCameraTracksOnly();
        state.status = 'off';
        state.consentChecked = false;
        state.previewHidden = false;
        setSessionOptOut(true);
        if (state.emotionCoach && typeof state.emotionCoach.clearSamples === 'function') {
            state.emotionCoach.clearSamples();
        }
        state.sessionStats = {
            totalSamples: 0,
            centeredSamples: 0,
            faceDetectedSamples: 0,
            lastYawDeg: 0,
            lastPitchDeg: 0,
            lastGazeLabel: 'Đã xóa dữ liệu',
            lastLightingLabel: 'Đã xóa dữ liệu',
            lastPresenceLabel: 'Camera đang tắt',
            startedAt: null
        };
        showNotice('Đã dừng camera và xóa toàn bộ dữ liệu tín hiệu webcam của phiên hiện tại.', 'warning');
        updateUi();
    }

    function startAnalysisLoop() {
        stopAnalysisLoop();
        state.timerId = setInterval(analyzeCurrentFrame, ANALYSIS_INTERVAL_MS);
    }

    /**
     * Trích xuất góc xoay đầu (Yaw / Pitch theo độ) từ ma trận biến đổi 4x4 column-major của MediaPipe.
     * Trục Z của khuôn mặt là (m[8], m[9], m[10]).
     */
    function extractPoseFromMatrix(matrixData) {
        if (!matrixData || matrixData.length < 11) {
            return { yawDeg: 0, pitchDeg: 0, valid: false };
        }
        const zx = Number(matrixData[8]) || 0;
        const zy = Number(matrixData[9]) || 0;
        const zz = Number(matrixData[10]) || 1;
        const yawDeg = Math.round((Math.atan2(zx, zz) * 180) / Math.PI) || 0;
        const pitchDeg = Math.round((Math.atan2(-zy, Math.hypot(zx, zz)) * 180) / Math.PI) || 0;
        return { yawDeg: yawDeg, pitchDeg: pitchDeg, valid: true };
    }

    /**
     * Ước lượng hướng nhìn mống mắt (Eye Contact) từ 478 landmarks MediaPipe (mốc Iris 468, 473) và Blendshapes.
     */
    function evaluateMediaPipeEyeContact(landmarks, matrixData, blendshapeCategories) {
        const pose = extractPoseFromMatrix(matrixData);
        let irisCentered = true;
        let horizontalGazeBias = 0; // < 0: liếc trái, > 0: liếc phải

        if (landmarks && landmarks.length >= 474) {
            const leftOuter = landmarks[33];
            const leftInner = landmarks[133];
            const leftIris = landmarks[468];
            const rightInner = landmarks[362];
            const rightOuter = landmarks[263];
            const rightIris = landmarks[473];

            const lSpan = Math.abs(leftInner.x - leftOuter.x);
            const rSpan = Math.abs(rightOuter.x - rightInner.x);
            if (lSpan > 0.005 && rSpan > 0.005) {
                const lRatio = (leftIris.x - Math.min(leftOuter.x, leftInner.x)) / lSpan;
                const rRatio = (rightIris.x - Math.min(rightInner.x, rightOuter.x)) / rSpan;
                const avgRatio = (lRatio + rRatio) / 2;
                horizontalGazeBias = avgRatio - 0.5;
                irisCentered = Math.abs(horizontalGazeBias) <= 0.16;
            }
        }

        // Kiểm tra thêm cường độ liếc mắt từ Blendshapes (nếu mô hình trả về)
        let maxLookAway = 0;
        if (Array.isArray(blendshapeCategories)) {
            for (let i = 0; i < blendshapeCategories.length; i++) {
                const cat = blendshapeCategories[i];
                const name = cat && cat.categoryName ? cat.categoryName : '';
                if (name.indexOf('eyeLookOut') === 0 || name.indexOf('eyeLookIn') === 0 ||
                    name.indexOf('eyeLookDown') === 0 || name.indexOf('eyeLookUp') === 0) {
                    if (cat.score > maxLookAway) maxLookAway = cat.score;
                }
            }
        }

        const headAligned = Math.abs(pose.yawDeg) <= 16 && Math.abs(pose.pitchDeg) <= 15;
        const eyeAligned = irisCentered && maxLookAway < 0.48;
        const isEyeContact = headAligned && eyeAligned;

        let poseLabel = 'Nhìn thẳng (Yaw ' + (pose.yawDeg >= 0 ? '+' : '') + pose.yawDeg + '°, Pitch ' + (pose.pitchDeg >= 0 ? '+' : '') + pose.pitchDeg + '°)';
        if (pose.yawDeg < -16) {
            poseLabel = 'Quay lệch trái (Yaw ' + pose.yawDeg + '°)';
        } else if (pose.yawDeg > 16) {
            poseLabel = 'Quay lệch phải (Yaw +' + pose.yawDeg + '°)';
        } else if (pose.pitchDeg > 15) {
            poseLabel = 'Hơi cúi xuống (Pitch +' + pose.pitchDeg + '°)';
        } else if (pose.pitchDeg < -15) {
            poseLabel = 'Hơi ngẩng cao (Pitch ' + pose.pitchDeg + '°)';
        }

        let gazeLabel = 'Giao tiếp mắt tốt (Iris Eye Contact)';
        if (!isEyeContact) {
            if (pose.yawDeg < -16 || horizontalGazeBias < -0.16) {
                gazeLabel = 'Ánh mắt đang lệch sang trái (gần đúng)';
            } else if (pose.yawDeg > 16 || horizontalGazeBias > 0.16) {
                gazeLabel = 'Ánh mắt đang lệch sang phải (gần đúng)';
            } else if (pose.pitchDeg > 15) {
                gazeLabel = 'Đang nhìn xuống dưới màn hình (gần đúng)';
            } else {
                gazeLabel = 'Chưa hướng thẳng vào camera (gần đúng)';
            }
        }

        return {
            yawDeg: pose.yawDeg,
            pitchDeg: pose.pitchDeg,
            isEyeContact: isEyeContact,
            poseLabel: poseLabel,
            gazeLabel: gazeLabel
        };
    }

    /**
     * Chiếu tọa độ chuẩn hóa (0..1) của MediaPipe sang pixel hiển thị khớp chính xác
     * với video dùng `object-fit: cover` (không bị nén/kéo dãn khi khung khác tỉ lệ gốc webcam).
     */
    function projectLandmarkForCover(pt, videoWidth, videoHeight, boxWidth, boxHeight) {
        const vw = Math.max(1, Number(videoWidth) || 640);
        const vh = Math.max(1, Number(videoHeight) || 480);
        const bw = Math.max(1, Number(boxWidth) || vw);
        const bh = Math.max(1, Number(boxHeight) || vh);
        const scale = Math.max(bw / vw, bh / vh);
        const drawW = vw * scale;
        const drawH = vh * scale;
        const offsetX = (bw - drawW) / 2;
        const offsetY = (bh - drawH) / 2;
        return {
            x: offsetX + pt.x * drawW,
            y: offsetY + pt.y * drawH
        };
    }

    /**
     * Vẽ lưới mốc khuôn mặt & tâm mống mắt MediaPipe trực tiếp lên #webcamOverlayCanvas (chỉ khi bật Lưới AI).
     */
    function drawMediaPipeOverlay(landmarks, isEyeContact) {
        if (!els.overlayCanvas || !els.overlayCtx || !els.video) return;
        if (!state.overlayEnabled || state.previewHidden) {
            clearOverlayCanvas();
            return;
        }

        const vw = els.video.videoWidth || 640;
        const vh = els.video.videoHeight || 480;
        const boxW = els.video.clientWidth || vw;
        const boxH = els.video.clientHeight || vh;
        const dpr = Math.min(2, Math.max(1, window.devicePixelRatio || 1));
        const targetW = Math.max(1, Math.round(boxW * dpr));
        const targetH = Math.max(1, Math.round(boxH * dpr));

        if (els.overlayCanvas.width !== targetW || els.overlayCanvas.height !== targetH) {
            els.overlayCanvas.width = targetW;
            els.overlayCanvas.height = targetH;
        }

        const ctx = els.overlayCtx;
        if (typeof ctx.setTransform === 'function') {
            ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
        }
        ctx.clearRect(0, 0, boxW, boxH);
        if (!landmarks || landmarks.length === 0) return;

        const accentColor = isEyeContact ? '#10b981' : '#f59e0b';

        function drawPath(indices, strokeStyle, lineWidth) {
            ctx.beginPath();
            for (let i = 0; i < indices.length; i++) {
                const pt = landmarks[indices[i]];
                if (!pt) continue;
                const mapped = projectLandmarkForCover(pt, vw, vh, boxW, boxH);
                if (i === 0) ctx.moveTo(mapped.x, mapped.y);
                else ctx.lineTo(mapped.x, mapped.y);
            }
            ctx.strokeStyle = strokeStyle;
            ctx.lineWidth = lineWidth;
            ctx.stroke();
        }

        // Vẽ viền khuôn mặt, chân mày, 2 mắt
        drawPath(FACE_OVAL_INDICES, 'rgba(99, 102, 241, 0.55)', 1.5);
        drawPath(LEFT_BROW_INDICES, 'rgba(56, 189, 248, 0.65)', 1.4);
        drawPath(RIGHT_BROW_INDICES, 'rgba(56, 189, 248, 0.65)', 1.4);
        drawPath(LEFT_EYE_INDICES, accentColor, 1.8);
        drawPath(RIGHT_EYE_INDICES, accentColor, 1.8);

        // Chấm nổi bật 2 tâm mống mắt Iris (468, 473)
        [468, 473].forEach(function (idx) {
            const iris = landmarks[idx];
            if (!iris) return;
            const mapped = projectLandmarkForCover(iris, vw, vh, boxW, boxH);
            ctx.beginPath();
            ctx.arc(mapped.x, mapped.y, 4, 0, Math.PI * 2);
            ctx.fillStyle = accentColor;
            ctx.fill();
            ctx.strokeStyle = '#ffffff';
            ctx.lineWidth = 1.2;
            ctx.stroke();
        });
    }

    /**
     * Phân tích khung hình cục bộ. Ưu tiên MediaPipe Face Landmarker; fallback xuống FaceDetector / Framing Heuristic.
     */
    async function analyzeCurrentFrame() {
        if (state.status !== 'active' || !els.video || els.video.readyState < 2 || !els.ctx) {
            return;
        }

        try {
            // 1. Tính độ sáng trung bình trên canvas nhỏ 160x120
            els.ctx.drawImage(els.video, 0, 0, CANVAS_W, CANVAS_H);
            const frame = els.ctx.getImageData(0, 0, CANVAS_W, CANVAS_H);
            const data = frame.data;

            let lumSum = 0;
            const pixelCount = CANVAS_W * CANVAS_H;
            for (let i = 0; i < data.length; i += 4) {
                lumSum += 0.299 * data[i] + 0.587 * data[i + 1] + 0.114 * data[i + 2];
            }
            const avgLum = lumSum / pixelCount;
            if (avgLum < 45) {
                state.sessionStats.lastLightingLabel = 'Hơi tối (nên tăng ánh sáng)';
            } else if (avgLum > 215) {
                state.sessionStats.lastLightingLabel = 'Hơi chói sáng';
            } else {
                state.sessionStats.lastLightingLabel = 'Ánh sáng ổn định';
            }

            // 2. Đường chạy chính: MediaPipe Face Landmarker 478 mốc + Iris
            if (state.faceLandmarker && typeof state.faceLandmarker.detectForVideo === 'function') {
                const nowMs = performance.now();
                const currentTime = els.video.currentTime;
                if (currentTime !== state.lastVideoTime) {
                    state.lastVideoTime = currentTime;
                    const mpResult = state.faceLandmarker.detectForVideo(els.video, nowMs);
                    const landmarks = mpResult && mpResult.faceLandmarks && mpResult.faceLandmarks[0];
                    const matrixData = mpResult && mpResult.facialTransformationMatrixes && mpResult.facialTransformationMatrixes[0]
                        ? mpResult.facialTransformationMatrixes[0].data
                        : null;
                    const blendshapes = mpResult && mpResult.faceBlendshapes && mpResult.faceBlendshapes[0]
                        ? mpResult.faceBlendshapes[0].categories
                        : null;

                    // Đẩy khung hình vào Multimodal Delivery Coach (tự tiết chế ~800ms & tự dừng khi ẩn tab)
                    if (state.emotionTrackingEnabled && state.emotionCoach && typeof state.emotionCoach.ingestResult === 'function') {
                        state.emotionCoach.ingestResult(mpResult);
                    }

                    state.sessionStats.totalSamples += 1;
                    if (landmarks && landmarks.length > 0) {
                        state.sessionStats.faceDetectedSamples += 1;
                        const evalRes = evaluateMediaPipeEyeContact(landmarks, matrixData, blendshapes);
                        state.sessionStats.lastYawDeg = evalRes.yawDeg;
                        state.sessionStats.lastPitchDeg = evalRes.pitchDeg;
                        state.sessionStats.lastPresenceLabel = evalRes.poseLabel;
                        state.sessionStats.lastGazeLabel = evalRes.gazeLabel;
                        if (evalRes.isEyeContact) {
                            state.sessionStats.centeredSamples += 1;
                        }
                        drawMediaPipeOverlay(landmarks, evalRes.isEyeContact);
                    } else {
                        state.sessionStats.lastPresenceLabel = 'Không thấy khuôn mặt trong khung hình';
                        state.sessionStats.lastGazeLabel = 'Chưa nhận diện mống mắt';
                        clearOverlayCanvas();
                    }
                    renderSignals();
                    return;
                }
            }

            // 3. Fallback: Browser FaceDetector hoặc Framing Heuristic (phân biệt rõ trái / phải)
            let detected = false;
            let centerOffsetRatio = 0;

            if (state.faceDetector) {
                try {
                    const faces = await state.faceDetector.detect(els.canvas);
                    if (faces && faces.length > 0) {
                        detected = true;
                        const box = faces[0].boundingBox;
                        const faceCenterX = box.x + box.width / 2;
                        centerOffsetRatio = (faceCenterX - CANVAS_W / 2) / (CANVAS_W / 2);
                    }
                } catch (e) {
                    state.faceDetector = null;
                    state.engineMode = 'heuristic';
                }
            }

            if (!detected && !state.faceDetector) {
                const heuristic = detectSkinRegionHeuristic(data, CANVAS_W, CANVAS_H);
                detected = heuristic.detected;
                centerOffsetRatio = heuristic.offsetX;
            }

            state.sessionStats.totalSamples += 1;
            if (detected) {
                state.sessionStats.faceDetectedSamples += 1;
                if (Math.abs(centerOffsetRatio) <= 0.24) {
                    state.sessionStats.centeredSamples += 1;
                    state.sessionStats.lastPresenceLabel = 'Khuôn mặt ở trung tâm khung hình';
                    state.sessionStats.lastGazeLabel = 'Hướng về phía màn hình (ước lượng)';
                } else if (centerOffsetRatio < -0.24) {
                    state.sessionStats.lastPresenceLabel = 'Khuôn mặt hơi lệch phải khung hình';
                    state.sessionStats.lastGazeLabel = 'Lệch sang phải (ước lượng framing)';
                } else {
                    state.sessionStats.lastPresenceLabel = 'Khuôn mặt hơi lệch trái khung hình';
                    state.sessionStats.lastGazeLabel = 'Lệch sang trái (ước lượng framing)';
                }
            } else {
                state.sessionStats.lastPresenceLabel = 'Chưa nhận diện rõ khuôn mặt';
                state.sessionStats.lastGazeLabel = 'Không rõ hướng khung hình';
            }

            renderSignals();
        } catch (err) {
            // Bỏ qua lỗi frame đơn lẻ để không ảnh hưởng phiên phỏng vấn
        }
    }

    function detectSkinRegionHeuristic(data, w, h) {
        let count = 0;
        let sumX = 0;
        const xStart = Math.floor(w * 0.1);
        const xEnd = Math.floor(w * 0.9);
        const yStart = Math.floor(h * 0.08);
        const yEnd = Math.floor(h * 0.92);

        for (let y = yStart; y < yEnd; y += 2) {
            for (let x = xStart; x < xEnd; x += 2) {
                const idx = (y * w + x) * 4;
                const r = data[idx];
                const g = data[idx + 1];
                const b = data[idx + 2];

                const cb = 128 - 0.168736 * r - 0.331264 * g + 0.5 * b;
                const cr = 128 + 0.5 * r - 0.418688 * g - 0.081312 * b;
                if (cb >= 77 && cb <= 127 && cr >= 133 && cr <= 173) {
                    count++;
                    sumX += x;
                }
            }
        }

        const sampledPixels = ((yEnd - yStart) / 2) * ((xEnd - xStart) / 2);
        const ratio = count / Math.max(1, sampledPixels);
        if (ratio < 0.04) {
            return { detected: false, offsetX: 0 };
        }
        const avgX = sumX / count;
        const offsetX = (avgX - w / 2) / (w / 2);
        return { detected: true, offsetX: offsetX };
    }

    function bindEvents() {
        if (els.toggleBtn) {
            els.toggleBtn.addEventListener('click', function () {
                if (state.status === 'active') {
                    if (els.panel) els.panel.classList.toggle('d-none');
                    if (typeof window !== 'undefined' && typeof window.syncWebcamSideLayout === 'function') {
                        window.syncWebcamSideLayout();
                    }
                } else {
                    openConsentModal();
                }
            });
        }

        if (els.consentCheckbox && els.consentAcceptBtn) {
            els.consentCheckbox.addEventListener('change', function () {
                els.consentAcceptBtn.disabled = !els.consentCheckbox.checked;
            });
        }

        if (els.consentAcceptBtn) {
            els.consentAcceptBtn.addEventListener('click', function () {
                if (!els.consentCheckbox || !els.consentCheckbox.checked) return;
                startCameraAfterConsent();
            });
        }

        if (els.consentDeclineBtn) {
            els.consentDeclineBtn.addEventListener('click', function () {
                handleDeclineCamera();
            });
        }

        if (els.toggleOverlayBtn) {
            els.toggleOverlayBtn.addEventListener('click', function () {
                state.overlayEnabled = !state.overlayEnabled;
                updateUi();
            });
        }

        if (els.expandSizeBtn) {
            els.expandSizeBtn.addEventListener('click', function () {
                state.expandedSize = !state.expandedSize;
                updateUi();
            });
        }

        if (els.togglePreviewBtn) {
            els.togglePreviewBtn.addEventListener('click', function () {
                state.previewHidden = !state.previewHidden;
                updateUi();
            });
        }

        if (els.stopOnlyBtn) {
            els.stopOnlyBtn.addEventListener('click', function () {
                stopCameraOnly();
            });
        }

        if (els.clearSessionBtn) {
            els.clearSessionBtn.addEventListener('click', function () {
                stopAndClearSessionData();
            });
        }

        if (els.closePanelBtn) {
            els.closePanelBtn.addEventListener('click', function () {
                if (els.panel) els.panel.classList.add('d-none');
                if (typeof window !== 'undefined' && typeof window.syncWebcamSideLayout === 'function') {
                    window.syncWebcamSideLayout();
                }
            });
        }

        window.addEventListener('pagehide', function () {
            stopCameraTracksOnly();
        });
    }

    function init() {
        cacheElements();
        if (!els.toggleBtn) return;
        if (els.consentModal && document.body && els.consentModal.parentElement !== document.body) {
            document.body.appendChild(els.consentModal);
        }
        bindEvents();
        updateUi();
    }

    window.InterviewWebcamManager = {
        init: init,
        startAutoWebcam: startAutoWebcam,
        setSpeaking: function (speaking) {
            if (state.emotionCoach && typeof state.emotionCoach.setSpeaking === 'function') {
                state.emotionCoach.setSpeaking(speaking);
            }
        },
        consumeQuestionSummary: function (voiceMetrics, questionIndex) {
            if (!state.emotionCoach || typeof state.emotionCoach.consumeQuestionSummary !== 'function') {
                return null;
            }
            return state.emotionCoach.consumeQuestionSummary(voiceMetrics, questionIndex);
        },
        stopCameraOnly: stopCameraOnly,
        stopAndClearSessionData: stopAndClearSessionData,
        extractPoseFromMatrix: extractPoseFromMatrix,
        evaluateMediaPipeEyeContact: evaluateMediaPipeEyeContact,
        projectLandmarkForCover: projectLandmarkForCover,
        getState: function () {
            return {
                status: state.status,
                engineMode: state.engineMode,
                overlayEnabled: state.overlayEnabled,
                emotionTrackingEnabled: state.emotionTrackingEnabled,
                totalSamples: state.sessionStats.totalSamples,
                centeredSamples: state.sessionStats.centeredSamples,
                lastYawDeg: state.sessionStats.lastYawDeg,
                lastPitchDeg: state.sessionStats.lastPitchDeg
            };
        }
    };

    document.addEventListener('DOMContentLoaded', init);
})(window, document);
