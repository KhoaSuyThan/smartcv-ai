/**
 * Dashboard Analytics Lượt Xem CV (Privacy-by-Design)
 * Xử lý lọc CV/Kỳ, biểu đồ Chart.js an toàn dưới zoom: 80%, k-anonymity và cài đặt quyền riêng tư.
 */
(function (window, document) {
    'use strict';

    let chartInstance = null;
    let currentState = {
        resumeId: null,
        days: 30,
        data: null
    };

    function getCsrfToken() {
        if (typeof window.getSmartCvCsrfToken === 'function') {
            return window.getSmartCvCsrfToken();
        }
        const meta = document.querySelector('meta[name="csrf-token"]');
        if (meta && meta.content) return meta.content;
        const inp = document.querySelector('input[name="__RequestVerificationToken"]');
        return inp ? inp.value : '';
    }

    function escapeHtml(str) {
        return String(str == null ? '' : str)
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/"/g, '&quot;')
            .replace(/'/g, '&#39;');
    }

    function applySafeCanvasSize(canvas, wrapId, fallbackHeight) {
        const wrap = document.getElementById(wrapId);
        if (!canvas || !wrap) return { width: 320, height: fallbackHeight };
        const w = Math.max(260, Math.floor(wrap.clientWidth));
        const h = Math.max(180, Math.floor(wrap.clientHeight) || fallbackHeight);
        const dpr = Math.max(1, window.devicePixelRatio || 1);
        canvas.style.width = w + 'px';
        canvas.style.height = h + 'px';
        canvas.width = Math.round(w * dpr);
        canvas.height = Math.round(h * dpr);
        return { width: w, height: h };
    }

    function normalizeChartPointerEvent(chart, evt) {
        if (!chart || !chart.canvas || !evt || !evt.native) return false;
        const nativeEvt = evt.native;
        const point = (nativeEvt.touches && nativeEvt.touches[0])
            || (nativeEvt.changedTouches && nativeEvt.changedTouches[0])
            || nativeEvt;
        if (typeof point.clientX !== 'number' || typeof point.clientY !== 'number') {
            return false;
        }
        const rect = chart.canvas.getBoundingClientRect();
        if (!rect || !rect.width || !rect.height) {
            return false;
        }
        const logicalWidth = chart.width || parseFloat(chart.canvas.style.width) || rect.width;
        const logicalHeight = chart.height || parseFloat(chart.canvas.style.height) || rect.height;
        evt.x = ((point.clientX - rect.left) / rect.width) * logicalWidth;
        evt.y = ((point.clientY - rect.top) / rect.height) * logicalHeight;
        return true;
    }

    const zoomPointerFixPlugin = {
        id: 'smartCvZoomPointerFix',
        beforeEvent: function (chart, args) {
            if (!args || !args.event) return;
            normalizeChartPointerEvent(chart, args.event);
        }
    };

    function setText(id, val) {
        const el = document.getElementById(id);
        if (el) el.textContent = val;
    }

    function renderBreakdownList(containerId, items, emptyMessage, fillModifier) {
        const container = document.getElementById(containerId);
        if (!container) return;

        if (!items || items.length === 0) {
            container.innerHTML = '<div class="scv-an-empty-muted">' + escapeHtml(emptyMessage) + '</div>';
            return;
        }

        const fillClass = fillModifier ? 'scv-an-bar-fill ' + fillModifier : 'scv-an-bar-fill';
        container.innerHTML = '<div class="scv-an-bar-list">' + items.map(function (item) {
            const pct = Math.max(0, Math.min(100, Number(item.percent) || 0));
            const total = Number(item.totalViews) || 0;
            const unique = Number(item.uniqueViews) || 0;
            return '<div>' +
                '<div class="scv-an-bar-meta">' +
                    '<span class="scv-an-bar-name">' + escapeHtml(item.label || item.key) + '</span>' +
                    '<span class="scv-an-bar-nums">' + total + ' total · ' + unique + ' unique (' + pct + '%)</span>' +
                '</div>' +
                '<div class="scv-an-bar-track">' +
                    '<div class="' + fillClass + '" style="width:' + pct + '%"></div>' +
                '</div>' +
            '</div>';
        }).join('') + '</div>';
    }

    function renderRegionSection(data) {
        const container = document.getElementById('anRegionsBody');
        const badge = document.getElementById('anRegionModeBadge');
        if (!container) return;

        const hasRegions = Array.isArray(data.regions) && data.regions.length > 0;
        if (badge) {
            if (data.allowRegionAggregation) {
                badge.className = 'badge bg-success-subtle text-success border border-success-subtle rounded-pill px-2 py-1';
                badge.textContent = 'Đang bật (k ≥ ' + (data.kAnonymityThreshold || 3) + ')';
            } else {
                badge.className = 'badge bg-secondary-subtle text-secondary rounded-pill px-2 py-1';
                badge.textContent = 'Đang tắt mặc định';
            }
        }

        if (!data.allowRegionAggregation && !hasRegions) {
            container.innerHTML = '<div class="scv-an-empty-muted">' +
                '<i class="bi bi-shield-lock me-1"></i>' +
                'Thống kê vùng địa lý đang <strong>TẮT mặc định</strong>. SmartCV không thu thập vị trí chính xác (GPS/IP thô). ' +
                'Nếu cần xem thống kê vùng tổng hợp, bạn có thể bật cho từng CV ở bảng Kiểm soát quyền riêng tư bên dưới (chỉ ghi nhận khi người xem đồng ý Consent).' +
                '</div>';
            return;
        }

        renderBreakdownList(
            'anRegionsBody',
            data.regions,
            'Chưa có lượt xem đồng ý thống kê vùng tổng hợp trong kỳ này.',
            'scv-an-bar-fill--indigo'
        );
    }

    function renderPrivacyPanel(data) {
        const panel = document.getElementById('anSingleCvPrivacyPanel');
        const multiHint = document.getElementById('anMultiCvPrivacyHint');
        const chkAnalytics = document.getElementById('chkAllowViewAnalytics');
        const chkRegion = document.getElementById('chkAllowRegionAggregation');
        const btnClear = document.getElementById('btnClearResumeAnalytics');

        const isSingle = Boolean(data.resumeId);
        if (panel) panel.classList.toggle('d-none', !isSingle);
        if (multiHint) multiHint.classList.toggle('d-none', isSingle);

        if (isSingle) {
            if (chkAnalytics) chkAnalytics.checked = Boolean(data.allowViewAnalytics);
            if (chkRegion) {
                chkRegion.checked = Boolean(data.allowViewAnalytics && data.allowRegionAggregation);
                chkRegion.disabled = !data.allowViewAnalytics;
            }
            if (btnClear) btnClear.disabled = false;
        }
    }

    function renderDailyChart(series) {
        const canvas = document.getElementById('cvAnalyticsChart');
        if (!canvas || typeof window.Chart !== 'function') return;

        if (chartInstance) {
            chartInstance.destroy();
            chartInstance = null;
        }

        applySafeCanvasSize(canvas, 'cvAnalyticsChartWrap', 270);
        const ctx = canvas.getContext('2d');
        const isDark = document.documentElement.getAttribute('data-bs-theme') === 'dark';
        const textCol = isDark ? '#94a3b8' : '#64748b';
        const gridCol = isDark ? 'rgba(255, 255, 255, 0.08)' : '#e2e8f0';
        const totalCol = isDark ? '#3b82f6' : '#2563eb';
        const uniqueCol = isDark ? '#4ade80' : '#15803d';

        const labels = (series || []).map(function (p) { return p.label; });
        const totals = (series || []).map(function (p) { return p.totalViews; });
        const uniques = (series || []).map(function (p) { return p.uniqueViews; });

        chartInstance = new window.Chart(ctx, {
            type: 'line',
            plugins: [zoomPointerFixPlugin],
            data: {
                labels: labels,
                datasets: [
                    {
                        label: 'Total Views',
                        data: totals,
                        borderColor: totalCol,
                        backgroundColor: isDark ? 'rgba(59, 130, 246, 0.16)' : 'rgba(37, 99, 235, 0.12)',
                        borderWidth: 2.2,
                        fill: true,
                        tension: 0.25,
                        pointRadius: series && series.length > 35 ? 1.5 : 3,
                        pointHoverRadius: 5
                    },
                    {
                        label: 'Unique Views',
                        data: uniques,
                        borderColor: uniqueCol,
                        backgroundColor: 'transparent',
                        borderWidth: 2.2,
                        borderDash: [4, 3],
                        fill: false,
                        tension: 0.25,
                        pointRadius: series && series.length > 35 ? 1.5 : 3,
                        pointHoverRadius: 5
                    }
                ]
            },
            options: {
                responsive: false,
                maintainAspectRatio: false,
                interaction: { mode: 'index', axis: 'x', intersect: false },
                plugins: {
                    legend: {
                        display: true,
                        position: 'top',
                        align: 'end',
                        labels: { color: textCol, boxWidth: 14, font: { size: 12, weight: '600' } }
                    },
                    tooltip: {
                        enabled: true,
                        mode: 'index',
                        axis: 'x',
                        intersect: false,
                        backgroundColor: '#0f172a',
                        titleColor: '#ffffff',
                        bodyColor: '#ffffff',
                        padding: 9,
                        cornerRadius: 6
                    }
                },
                scales: {
                    x: {
                        grid: { display: false },
                        ticks: { color: textCol, font: { size: 11 }, maxTicksLimit: 10 }
                    },
                    y: {
                        beginAtZero: true,
                        grid: { color: gridCol, borderDash: [4, 4] },
                        ticks: { precision: 0, color: textCol, font: { size: 11 } }
                    }
                }
            }
        });
    }

    function renderSummary(data) {
        if (!data) return;
        currentState.data = data;
        currentState.resumeId = data.resumeId || null;
        currentState.days = data.rangeDays || 30;

        setText('anPeriodTotal', String(data.periodTotalViews ?? 0));
        setText('anLifetimeTotalSub', 'Tích lũy toàn thời gian: ' + (data.lifetimeTotalViews ?? 0) + ' lượt');

        setText('anPeriodUnique', String(data.periodUniqueViews ?? 0));
        setText('anUniqueRateSub', 'Tỷ lệ Unique / Total: ' + (data.uniqueRatePercent ?? 0) + '% · Tích lũy: ' + (data.lifetimeUniqueViews ?? 0));

        setText('anRecruiterViews', String(data.recruiterViews ?? 0));
        setText('anTopChannelLabel', data.topChannelLabel || 'Chưa có dữ liệu');

        const legacyHint = document.getElementById('anHistoricalHint');
        if (legacyHint) {
            if ((data.historicalUntrackedViews || 0) > 0) {
                legacyHint.classList.remove('d-none');
                legacyHint.textContent = 'Bao gồm ' + data.historicalUntrackedViews + ' lượt xem cũ trước khi bật chi tiết theo ngày (vẫn được cộng vào bộ đếm tích lũy).';
            } else {
                legacyHint.classList.add('d-none');
            }
        }

        renderDailyChart(data.dailySeries || []);
        renderBreakdownList('anChannelsBody', data.channels, 'Chưa có lượt xem trong kỳ này.');
        renderBreakdownList('anReferrersBody', data.referrers, 'Chưa có dữ liệu nguồn giới thiệu trong kỳ này.', 'scv-an-bar-fill--success');
        renderBreakdownList('anViewerTypesBody', data.viewerTypes, 'Chưa có phân loại người xem trong kỳ này.');
        renderRegionSection(data);
        renderPrivacyPanel(data);
    }

    function showActionFeedback(message, type) {
        const el = document.getElementById('anPrivacyFeedback');
        if (!el) return;
        if (!message) {
            el.className = 'alert d-none small rounded-3 py-2 px-3 mt-3 mb-0';
            el.textContent = '';
            return;
        }
        el.className = 'alert alert-' + (type || 'info') + ' small rounded-3 py-2 px-3 mt-3 mb-0';
        el.textContent = message;
    }

    async function loadAnalytics(resumeId, days) {
        const params = new URLSearchParams();
        if (resumeId) params.set('resumeId', String(resumeId));
        params.set('days', String(days || 30));

        const res = await fetch('/Resume/GetAnalyticsData?' + params.toString(), {
            method: 'GET',
            headers: { 'Accept': 'application/json' }
        });
        const data = await res.json();
        if (!res.ok || !data || !data.success) {
            throw new Error((data && data.message) || 'Không thể tải dữ liệu thống kê.');
        }
        renderSummary(data);
        return data;
    }

    async function savePrivacySettings() {
        const resumeId = currentState.resumeId;
        if (!resumeId) return;

        const chkAnalytics = document.getElementById('chkAllowViewAnalytics');
        const chkRegion = document.getElementById('chkAllowRegionAggregation');
        const allowViewAnalytics = Boolean(chkAnalytics && chkAnalytics.checked);
        const allowRegionAggregation = allowViewAnalytics && Boolean(chkRegion && chkRegion.checked);

        if (chkRegion) {
            chkRegion.disabled = !allowViewAnalytics;
            if (!allowViewAnalytics) chkRegion.checked = false;
        }

        const res = await fetch('/Resume/UpdateAnalyticsPrivacy', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
                'RequestVerificationToken': getCsrfToken()
            },
            body: JSON.stringify({
                resumeId: resumeId,
                allowViewAnalytics: allowViewAnalytics,
                allowRegionAggregation: allowRegionAggregation
            })
        });
        const data = await res.json();
        if (!res.ok || !data || !data.success) {
            showActionFeedback((data && data.message) || 'Không thể lưu tùy chọn quyền riêng tư.', 'danger');
            return;
        }

        showActionFeedback(data.message || 'Đã lưu cài đặt quyền riêng tư.', 'success');
        await loadAnalytics(resumeId, currentState.days);
    }

    async function clearResumeAnalytics() {
        const resumeId = currentState.resumeId;
        if (!resumeId) return;

        const confirmed = window.confirm('Xóa toàn bộ lịch sử thống kê theo ngày và đặt lại bộ đếm lượt xem của CV này về 0?');
        if (!confirmed) return;

        const res = await fetch('/Resume/ClearAnalytics', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
                'RequestVerificationToken': getCsrfToken()
            },
            body: JSON.stringify({ resumeId: resumeId })
        });
        const data = await res.json();
        if (!res.ok || !data || !data.success) {
            showActionFeedback((data && data.message) || 'Không thể xóa dữ liệu thống kê.', 'danger');
            return;
        }

        showActionFeedback(data.message || 'Đã xóa dữ liệu thống kê.', 'warning');
        await loadAnalytics(resumeId, currentState.days);
    }

    function bindEvents() {
        const selectEl = document.getElementById('anResumeSelect');
        if (selectEl) {
            selectEl.addEventListener('change', function () {
                const val = selectEl.value ? parseInt(selectEl.value, 10) : null;
                showActionFeedback('', 'info');
                loadAnalytics(val || null, currentState.days).catch(function (err) {
                    showActionFeedback(err.message, 'danger');
                });
            });
        }

        document.querySelectorAll('.scv-an-range-btn').forEach(function (btn) {
            btn.addEventListener('click', function () {
                document.querySelectorAll('.scv-an-range-btn').forEach(function (b) { b.classList.remove('active'); });
                btn.classList.add('active');
                const days = parseInt(btn.getAttribute('data-days') || '30', 10);
                loadAnalytics(currentState.resumeId, days).catch(function (err) {
                    showActionFeedback(err.message, 'danger');
                });
            });
        });

        const chkAnalytics = document.getElementById('chkAllowViewAnalytics');
        const chkRegion = document.getElementById('chkAllowRegionAggregation');
        if (chkAnalytics) chkAnalytics.addEventListener('change', savePrivacySettings);
        if (chkRegion) chkRegion.addEventListener('change', savePrivacySettings);

        const btnClear = document.getElementById('btnClearResumeAnalytics');
        if (btnClear) btnClear.addEventListener('click', clearResumeAnalytics);

        let resizeTimer = null;
        window.addEventListener('resize', function () {
            clearTimeout(resizeTimer);
            resizeTimer = setTimeout(function () {
                if (currentState.data) {
                    renderDailyChart(currentState.data.dailySeries || []);
                }
            }, 150);
        });

        if (typeof window.MutationObserver === 'function' && document.documentElement) {
            const observer = new window.MutationObserver(function (mutations) {
                for (let i = 0; i < mutations.length; i++) {
                    if (mutations[i].attributeName === 'data-bs-theme' && currentState.data) {
                        renderDailyChart(currentState.data.dailySeries || []);
                        break;
                    }
                }
            });
            observer.observe(document.documentElement, { attributes: true, attributeFilter: ['data-bs-theme'] });
        }

        if (window.INITIAL_CV_ANALYTICS) {
            renderSummary(window.INITIAL_CV_ANALYTICS);
        }
    }

    window.SmartCvAnalytics = {
        renderSummary: renderSummary,
        renderRegionSection: renderRegionSection,
        loadAnalytics: loadAnalytics,
        savePrivacySettings: savePrivacySettings,
        clearResumeAnalytics: clearResumeAnalytics,
        normalizeChartPointerEvent: normalizeChartPointerEvent
    };

    document.addEventListener('DOMContentLoaded', bindEvents);
})(window, document);
