/**
 * SmartCV Webcam Mock Interview (On-Device, Privacy-First)
 * - Camera mặc định TẮT; chỉ bật sau khi người dùng chủ động đồng ý (Consent).
 * - Xử lý 100% trên thiết bị (client-side), KHÔNG lưu và KHÔNG gửi video/hình ảnh lên máy chủ.
 * - Phân tích hướng nhìn/hiện diện chỉ là tín hiệu gần đúng phục vụ tự luyện tập,
 *   KHÔNG suy luận tính cách, cảm xúc hay sự trung thực.
 */
(function (window, document) {
    'use strict';

    const ANALYSIS_INTERVAL_MS = 400; // ~2.5 FPS để tiết kiệm CPU/pin
    const CANVAS_W = 160;
    const CANVAS_H = 120;

    const state = {
        status: 'off', // 'off' | 'requesting' | 'active' | 'declined' | 'error'
        consentChecked: false,
        stream: null,
        timerId: null,
        faceDetector: null,
        previewHidden: false,
        expandedSize: false,
        // Dữ liệu phiên chỉ lưu tạm trong RAM (in-memory), xóa sạch khi bấm Dừng & Xóa
        sessionStats: {
            totalSamples: 0,
            centeredSamples: 0,
            faceDetectedSamples: 0,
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
        els.videoPlaceholder = document.getElementById('webcamVideoPlaceholder');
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

        els.canvas = document.createElement('canvas');
        els.canvas.width = CANVAS_W;
        els.canvas.height = CANVAS_H;
        els.ctx = els.canvas.getContext('2d', { willReadFrequently: true });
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

        // Cập nhật trạng thái ẩn/hiện video preview (vẫn giữ hoặc tắt tùy người dùng)
        if (els.video && els.videoPlaceholder) {
            if (!isActive || state.previewHidden) {
                els.video.classList.add('d-none');
                els.videoPlaceholder.classList.remove('d-none');
            } else {
                els.video.classList.remove('d-none');
                els.videoPlaceholder.classList.add('d-none');
            }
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
                // Chế độ Phóng to: nổi giữa màn hình, không làm bóp nghẹt khung chat hay tràn chân card
                els.panel.style.position = 'fixed';
                els.panel.style.top = '50%';
                els.panel.style.left = '50%';
                els.panel.style.transform = 'translate(-50%, -50%)';
                els.panel.style.width = 'min(820px, 94vw)';
                els.panel.style.maxHeight = '90vh';
                els.panel.style.zIndex = '1045';
                els.panel.style.boxShadow = '0 1rem 3rem rgba(0, 0, 0, 0.28)';

                els.panelBody.style.maxHeight = 'calc(90vh - 52px)';
                els.videoCol.className = 'col-md-7';
                els.infoCol.className = 'col-md-5';
                els.videoBox.style.height = '340px';
                els.videoBox.style.maxWidth = '100%';
            } else {
                els.panel.style.position = '';
                els.panel.style.top = '';
                els.panel.style.left = '';
                els.panel.style.transform = '';
                els.panel.style.width = '';
                els.panel.style.maxHeight = '';
                els.panel.style.zIndex = '9';
                els.panel.style.boxShadow = '';

                els.panelBody.style.maxHeight = '44vh';
                els.videoCol.className = 'col-md-5';
                els.infoCol.className = 'col-md-7';
                els.videoBox.style.height = '220px';
                els.videoBox.style.maxWidth = '100%';
            }
        }

        if (els.expandSizeBtn) {
            els.expandSizeBtn.innerHTML = state.expandedSize
                ? '<i class="fas fa-compress-alt me-1"></i>Thu gọn'
                : '<i class="fas fa-expand-alt me-1"></i>Phóng to';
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
                els.ratioText.textContent = '~' + pct + '% (' + s.totalSamples + ' mẫu gần đúng)';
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
        closeConsentModal();
        if (els.panel) els.panel.classList.remove('d-none');
        showNotice(
            reasonMessage || 'Bạn đã chọn luyện tập không dùng Camera. Toàn bộ chức năng chat AI, Voice STT/TTS và chấm điểm STAR vẫn hoạt động đầy đủ.',
            'secondary'
        );
        updateUi();
    }

    async function startCameraAfterConsent() {
        if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia) {
            handleDeclineCamera('Trình duyệt hiện tại không hỗ trợ API Webcam (getUserMedia). Bạn vẫn có thể luyện tập đầy đủ bằng văn bản và giọng nói.');
            return;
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
                audio: false // Voice STT đã xử lý riêng khi người dùng bấm nút Mic
            });

            state.stream = stream;
            state.status = 'active';
            state.consentChecked = true;
            if (!state.sessionStats.startedAt) {
                state.sessionStats.startedAt = new Date().toISOString();
            }

            if (els.video) {
                els.video.srcObject = stream;
                await els.video.play().catch(function () { /* ignore autoplay restriction */ });
            }

            // Khởi tạo FaceDetector API nếu trình duyệt có sẵn (hoạt động hoàn toàn on-device)
            if ('FaceDetector' in window && !state.faceDetector) {
                try {
                    state.faceDetector = new window.FaceDetector({ fastMode: true, maxDetectedFaces: 1 });
                } catch (e) {
                    state.faceDetector = null;
                }
            }

            closeConsentModal();
            startAnalysisLoop();
            showNotice('Camera đã bật ở chế độ xử lý trên thiết bị. Không có video nào được lưu hoặc gửi đi.', 'success');
            updateUi();
        } catch (err) {
            let msg = 'Không thể truy cập Camera. Bạn vẫn có thể tiếp tục luyện tập đầy đủ bằng văn bản và giọng nói.';
            if (err && (err.name === 'NotAllowedError' || err.name === 'PermissionDeniedError')) {
                msg = 'Bạn đã từ chối quyền Camera trên trình duyệt. Luồng luyện tập không camera vẫn hoạt động đầy đủ.';
            } else if (err && (err.name === 'NotFoundError' || err.name === 'DevicesNotFoundError')) {
                msg = 'Không tìm thấy thiết bị Camera. Bạn có thể tiếp tục luyện tập bình thường bằng văn bản và giọng nói.';
            }
            handleDeclineCamera(msg);
        }
    }

    function stopAnalysisLoop() {
        if (state.timerId !== null) {
            clearInterval(state.timerId);
            state.timerId = null;
        }
    }

    function stopCameraTracksOnly() {
        stopAnalysisLoop();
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
        state.sessionStats = {
            totalSamples: 0,
            centeredSamples: 0,
            faceDetectedSamples: 0,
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
     * Phân tích khung hình cục bộ trên canvas ẩn (160x120).
     * Trả về tín hiệu gần đúng (không suy luận tính cách/trung thực).
     */
    async function analyzeCurrentFrame() {
        if (state.status !== 'active' || !els.video || els.video.readyState < 2 || !els.ctx) {
            return;
        }

        try {
            els.ctx.drawImage(els.video, 0, 0, CANVAS_W, CANVAS_H);
            const frame = els.ctx.getImageData(0, 0, CANVAS_W, CANVAS_H);
            const data = frame.data;

            // 1. Tính độ sáng trung bình (Luminance)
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

            // 2. Phát hiện khuôn mặt & ước lượng hướng nhìn gần đúng
            let detected = false;
            let centerOffsetRatio = 0; // < 0: lệch trái, > 0: lệch phải (theo góc nhìn gương)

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
                    // Fallback xuống heuristic nếu FaceDetector lỗi runtime
                    state.faceDetector = null;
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
                state.sessionStats.lastPresenceLabel = 'Có khuôn mặt trong khung hình (gần đúng)';

                if (Math.abs(centerOffsetRatio) <= 0.24) {
                    state.sessionStats.centeredSamples += 1;
                    state.sessionStats.lastGazeLabel = 'Hướng về phía màn hình (tín hiệu gần đúng)';
                } else if (centerOffsetRatio < -0.24) {
                    state.sessionStats.lastGazeLabel = 'Có thể đang nhìn lệch sang một bên (gần đúng)';
                } else {
                    state.sessionStats.lastGazeLabel = 'Có thể đang nhìn lệch sang một bên (gần đúng)';
                }
            } else {
                state.sessionStats.lastPresenceLabel = 'Chưa nhận diện rõ khuôn mặt trong vùng trung tâm';
                state.sessionStats.lastGazeLabel = 'Không rõ hướng nhìn (gần đúng)';
            }

            renderSignals();
        } catch (err) {
            // Bỏ qua lỗi frame đơn lẻ để không ảnh hưởng phiên phỏng vấn
        }
    }

    /**
     * Heuristic nhẹ trên thiết bị (YCbCr skin-tone + trọng tâm vùng trung tâm).
     * Chỉ mang tính ước lượng gần đúng khi trình duyệt không có FaceDetector.
     */
    function detectSkinRegionHeuristic(data, w, h) {
        let count = 0;
        let sumX = 0;
        // Chỉ quét vùng trung tâm (bỏ 10% rìa) để giảm nhiễu nền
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

                // Quy đổi sang Cb, Cr để nhận diện vùng da tương đối ổn định dưới ánh sáng phòng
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
                    // Nếu đang bật, mở panel nếu đang ẩn hoặc cho người dùng tắt
                    if (els.panel) els.panel.classList.toggle('d-none');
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
            });
        }

        // Giải phóng camera phần cứng khi người dùng rời trang
        window.addEventListener('pagehide', function () {
            stopCameraTracksOnly();
        });
    }

    function init() {
        cacheElements();
        if (!els.toggleBtn) return;
        // Đưa Modal ra trực tiếp dưới <body> để tránh bị stacking context (z-index) của card cha làm kẹt dưới .modal-backdrop
        if (els.consentModal && document.body && els.consentModal.parentElement !== document.body) {
            document.body.appendChild(els.consentModal);
        }
        bindEvents();
        updateUi();
    }

    window.InterviewWebcamManager = {
        init: init,
        stopCameraOnly: stopCameraOnly,
        stopAndClearSessionData: stopAndClearSessionData,
        getState: function () {
            return {
                status: state.status,
                totalSamples: state.sessionStats.totalSamples,
                centeredSamples: state.sessionStats.centeredSamples
            };
        }
    };

    document.addEventListener('DOMContentLoaded', init);
})(window, document);
