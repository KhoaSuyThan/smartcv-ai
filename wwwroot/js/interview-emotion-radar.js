/**
 * SmartCV — Module Biểu đồ Radar 5 trục Phong thái & Biểu cảm (Chart.js 4.4.3 Self-Hosted)
 * - Hoạt động 100% offline từ /lib/chartjs/chart.umd.min.js.
 * - Sửa triệt để lệch tọa độ hover/tooltip dưới CSS `html { zoom: 80% }` bằng chuẩn hóa
 *   `((clientX - rect.left) / rect.width) * chartWidth` và cập nhật lại `args.inChartArea`.
 * - Hỗ trợ chuyển đổi màu sắc động giữa Light Mode và Dark Mode (`[data-bs-theme="dark"]`).
 */
(function (global) {
  'use strict';

  const chartInstances = typeof WeakMap !== 'undefined' ? new WeakMap() : new Map();
  let themeObserverAttached = false;
  const activeRegistry = new Set();

  function isDarkTheme() {
    if (typeof document === 'undefined' || !document.documentElement) return false;
    return document.documentElement.getAttribute('data-bs-theme') === 'dark';
  }

  /**
   * Chuẩn hóa tọa độ con trỏ chuột/cảm ứng về hệ tọa độ logic của Chart.js,
   * tránh lệch 25% khi trang đặt CSS `html { zoom: 80% }`.
   */
  function normalizePointerForZoom(nativeEvent, canvas, chartWidth, chartHeight) {
    if (!nativeEvent || !canvas || typeof canvas.getBoundingClientRect !== 'function') {
      return null;
    }
    const point = (nativeEvent.touches && nativeEvent.touches.length > 0)
      ? nativeEvent.touches[0]
      : ((nativeEvent.changedTouches && nativeEvent.changedTouches.length > 0)
        ? nativeEvent.changedTouches[0]
        : nativeEvent);

    const clientX = Number(point.clientX);
    const clientY = Number(point.clientY);
    if (!Number.isFinite(clientX) || !Number.isFinite(clientY)) return null;

    const rect = canvas.getBoundingClientRect();
    if (!rect || rect.width <= 0 || rect.height <= 0) return null;

    const w = Number(chartWidth) > 0 ? Number(chartWidth) : rect.width;
    const h = Number(chartHeight) > 0 ? Number(chartHeight) : rect.height;

    return {
      x: ((clientX - rect.left) / rect.width) * w,
      y: ((clientY - rect.top) / rect.height) * h
    };
  }

  /**
   * Plugin Chart.js sửa lệch tọa độ hover/tooltip dưới `html { zoom: 80% }`.
   * Bắt buộc cập nhật đồng thời `args.event.x/y` VÀ `args.inChartArea` vì Chart.js 4.4.3
   * tính `inChartArea` trước khi gọi hook `beforeEvent`.
   */
  const smartcvZoomCoordFixPlugin = {
    id: 'smartcvZoomCoordFix',
    beforeEvent(chart, args) {
      const ev = args && args.event;
      if (!ev || !ev.native || ev.type === 'mouseout') return;
      const pos = normalizePointerForZoom(ev.native, chart.canvas, chart.width, chart.height);
      if (!pos) return;
      ev.x = pos.x;
      ev.y = pos.y;
      if (typeof chart.isPointInArea === 'function') {
        args.inChartArea = chart.isPointInArea(ev);
      }
    }
  };

  /**
   * Bảng màu Radar tối ưu độ tương phản cho Light Mode và Dark Mode.
   */
  function buildRadarTheme(isDark) {
    if (isDark) {
      return {
        pointLabels: '#e2e8f0',
        ticks: '#94a3b8',
        grid: 'rgba(148, 163, 184, 0.28)',
        angleLines: 'rgba(148, 163, 184, 0.28)',
        legendColor: '#cbd5e1',
        actualFill: 'rgba(96, 165, 250, 0.26)',
        actualBorder: '#60a5fa',
        pointBorder: '#0f172a',
        targetBorder: '#cbd5e1',
        tooltipBg: 'rgba(15, 23, 42, 0.96)',
        tooltipTitle: '#f8fafc',
        tooltipBody: '#e2e8f0',
        tooltipBorder: 'rgba(148, 163, 184, 0.35)'
      };
    }
    return {
      pointLabels: '#1e293b',
      ticks: '#64748b',
      grid: 'rgba(148, 163, 184, 0.30)',
      angleLines: 'rgba(148, 163, 184, 0.30)',
      legendColor: '#334155',
      actualFill: 'rgba(37, 99, 235, 0.22)',
      actualBorder: '#2563eb',
      pointBorder: '#ffffff',
      targetBorder: '#94a3b8',
      tooltipBg: 'rgba(15, 23, 42, 0.92)',
      tooltipTitle: '#f8fafc',
      tooltipBody: '#e2e8f0',
      tooltipBorder: 'rgba(255, 255, 255, 0.12)'
    };
  }

  function applyThemeToChart(chart, isDark) {
    if (!chart || !chart.data || !chart.options) return;
    const t = buildRadarTheme(isDark);
    const dsActual = chart.data.datasets?.[0];
    const dsTarget = chart.data.datasets?.[1];
    if (dsActual) {
      dsActual.backgroundColor = t.actualFill;
      dsActual.borderColor = t.actualBorder;
      dsActual.pointBackgroundColor = t.actualBorder;
      dsActual.pointBorderColor = t.pointBorder;
    }
    if (dsTarget) {
      dsTarget.borderColor = t.targetBorder;
    }
    if (chart.options.plugins?.legend?.labels) {
      chart.options.plugins.legend.labels.color = t.legendColor;
    }
    if (chart.options.plugins?.tooltip) {
      chart.options.plugins.tooltip.backgroundColor = t.tooltipBg;
      chart.options.plugins.tooltip.titleColor = t.tooltipTitle;
      chart.options.plugins.tooltip.bodyColor = t.tooltipBody;
      chart.options.plugins.tooltip.borderColor = t.tooltipBorder;
    }
    if (chart.options.scales?.r) {
      chart.options.scales.r.ticks.color = t.ticks;
      chart.options.scales.r.grid.color = t.grid;
      chart.options.scales.r.angleLines.color = t.angleLines;
      chart.options.scales.r.pointLabels.color = t.pointLabels;
    }
    chart.update('none');
  }

  function ensureThemeObserver() {
    if (themeObserverAttached) return;
    if (typeof MutationObserver === 'undefined' || typeof document === 'undefined' || !document.documentElement) return;
    themeObserverAttached = true;
    const observer = new MutationObserver(() => {
      const dark = isDarkTheme();
      activeRegistry.forEach((chart) => {
        if (chart && chart.canvas && chart.canvas.isConnected) {
          applyThemeToChart(chart, dark);
        } else {
          activeRegistry.delete(chart);
        }
      });
    });
    observer.observe(document.documentElement, { attributes: true, attributeFilter: ['data-bs-theme'] });
  }

  function createEmotionRadarChart(canvasEl, cfg) {
    const ChartCtor = global.Chart;
    if (!canvasEl || !cfg || typeof ChartCtor !== 'function') return null;
    if (!Array.isArray(cfg.labels) || !Array.isArray(cfg.actual)) return null;

    const prev = chartInstances.get(canvasEl);
    if (prev) {
      activeRegistry.delete(prev);
      prev.destroy();
    }

    const t = buildRadarTheme(isDarkTheme());
    const hasVoicePace = cfg.hasVoicePace !== false;
    const targetData = Array.isArray(cfg.target) && cfg.target.length === cfg.labels.length
      ? cfg.target
      : cfg.labels.map(() => 80);

    const chart = new ChartCtor(canvasEl, {
      type: 'radar',
      plugins: [smartcvZoomCoordFixPlugin],
      data: {
        labels: cfg.labels,
        datasets: [
          {
            label: 'Của bạn',
            data: cfg.actual,
            fill: true,
            backgroundColor: t.actualFill,
            borderColor: t.actualBorder,
            borderWidth: 2.5,
            pointBackgroundColor: t.actualBorder,
            pointBorderColor: t.pointBorder,
            pointBorderWidth: 2,
            pointRadius: 5,
            pointHoverRadius: 7
          },
          {
            label: 'Mốc chuẩn (80đ)',
            data: targetData,
            fill: false,
            borderColor: t.targetBorder,
            borderWidth: 1.6,
            borderDash: [5, 4],
            pointRadius: 0,
            pointHoverRadius: 0
          }
        ]
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        interaction: {
          mode: 'nearest',
          intersect: false
        },
        layout: { padding: { top: 6, bottom: 4, left: 8, right: 8 } },
        plugins: {
          legend: {
            position: 'bottom',
            labels: {
              color: t.legendColor,
              usePointStyle: true,
              boxWidth: 10,
              padding: 12,
              font: { size: 11.5, weight: '600' }
            }
          },
          tooltip: {
            backgroundColor: t.tooltipBg,
            titleColor: t.tooltipTitle,
            bodyColor: t.tooltipBody,
            borderColor: t.tooltipBorder,
            borderWidth: 1,
            padding: 10,
            callbacks: {
              label(ctx) {
                const labelText = ctx.label || '';
                if (ctx.datasetIndex === 0 && labelText === 'Nhịp nói' && !hasVoicePace) {
                  return 'Của bạn: Chưa bật Micro';
                }
                return `${ctx.dataset.label}: ${ctx.parsed.r}/100đ`;
              }
            }
          }
        },
        scales: {
          r: {
            min: 0,
            max: 100,
            ticks: {
              stepSize: 20,
              backdropColor: 'transparent',
              color: t.ticks,
              font: { size: 10 }
            },
            grid: { color: t.grid },
            angleLines: { color: t.angleLines },
            pointLabels: {
              color: t.pointLabels,
              font: { size: 12.5, weight: '600' },
              padding: 8
            }
          }
        }
      }
    });

    chartInstances.set(canvasEl, chart);
    activeRegistry.add(chart);
    ensureThemeObserver();
    return chart;
  }

  function initEmotionRadarContainer(rootEl) {
    const scope = rootEl || (typeof document !== 'undefined' ? document : null);
    if (!scope || typeof scope.querySelectorAll !== 'function') return [];
    const created = [];
    const canvases = scope.querySelectorAll('canvas[data-emotion-radar]');
    canvases.forEach((canvas) => {
      // Bỏ qua canvas đang nằm trong vùng ẩn (ví dụ modal chưa mở) để tránh kích thước 0x0
      if (canvas.offsetParent === null) return;
      const dataId = canvas.getAttribute('data-chart-data-id') || (canvas.id ? `${canvas.id}Data` : '');
      const rawEl = dataId ? document.getElementById(dataId) : null;
      if (!rawEl) return;
      let cfg = null;
      try {
        cfg = JSON.parse(rawEl.textContent || 'null');
      } catch {
        return;
      }
      const existing = chartInstances.get(canvas);
      if (existing) {
        existing.resize();
        applyThemeToChart(existing, isDarkTheme());
        created.push(existing);
        return;
      }
      const chart = createEmotionRadarChart(canvas, cfg);
      if (chart) created.push(chart);
    });
    return created;
  }

  if (typeof document !== 'undefined') {
    document.addEventListener('DOMContentLoaded', () => {
      initEmotionRadarContainer(document);
    });
    // Tự động vẽ / resize lại Radar khi bất kỳ Modal Bootstrap nào (vd #starReportFullModal) được mở
    document.addEventListener('shown.bs.modal', (ev) => {
      const target = ev && ev.target ? ev.target : document;
      initEmotionRadarContainer(target);
    });
  }

  const exported = {
    normalizePointerForZoom,
    smartcvZoomCoordFixPlugin,
    buildRadarTheme,
    createEmotionRadarChart,
    initEmotionRadarContainer
  };

  if (typeof module !== 'undefined' && module.exports) {
    module.exports = exported;
  } else {
    global.SmartCvEmotionRadar = exported;
  }
})(typeof window !== 'undefined' ? window : globalThis);
