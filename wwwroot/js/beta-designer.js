/**
 * SmartCV - Beta Designer App Shell Controller (Stage 2 Prototype)
 * Quản lý Ribbon Tabs, Zoom 50-200%, Mock Document 2 trang A4, và Demo UI Save States
 */

(function () {
  'use strict';

  // State cục bộ của phiên làm việc (Prototype in-memory)
  const appState = {
    documentId: window.BETADESIGNER_CONFIG?.resumeId || 0,
    title: window.BETADESIGNER_CONFIG?.resumeTitle || "CV Bản Thử Nghiệm",
    zoom: 1.0, // 50% - 200%
    activeRibbonTab: 'home',
    saveStatus: 'prototype', // prototype | dirty | saving | error
    documentData: null
  };

  // Mock Document 2 trang A4 chuẩn (kế thừa từ fixture đã kiểm định ở Giai đoạn 1)
  const defaultMockDocument = {
    pageSize: { widthMm: 210, heightMm: 297, widthPx: 794, heightPx: 1123 },
    pages: [
      {
        id: "page-1",
        pageIndex: 1,
        background: "#ffffff",
        elements: [
          { id: "el-bg-header", type: "shape", shapeType: "rectangle", x: 0, y: 0, width: 794, height: 130, fill: "#f8fafc", stroke: "#e2e8f0", strokeWidth: 1, zIndex: 1 },
          { id: "el-avatar-placeholder", type: "shape", shapeType: "rectangle", x: 48, y: 20, width: 90, height: 90, fill: "#e2e8f0", stroke: "#cbd5e1", strokeWidth: 2, borderRadius: 45, zIndex: 2 },
          { id: "el-fullname", type: "text", x: 160, y: 28, width: 580, height: 40, text: "NGUYỄN VĂN AN", fontSize: 26, fontWeight: "bold", fontFamily: "Inter, sans-serif", color: "#0f172a", zIndex: 3 },
          { id: "el-jobtitle", type: "text", x: 160, y: 70, width: 580, height: 26, text: "Kỹ Sư Phần Mềm Cao Cấp (Full-Stack Engineer)", fontSize: 15, fontWeight: "600", fontFamily: "Inter, sans-serif", color: "#2563eb", zIndex: 3 },
          { id: "el-contact", type: "text", x: 160, y: 98, width: 580, height: 20, text: "an.nguyen@example.com • 0912 345 678 • Hà Nội, Việt Nam", fontSize: 12, fontWeight: "normal", fontFamily: "Inter, sans-serif", color: "#64748b", zIndex: 3 },
          { id: "el-divider-1", type: "shape", shapeType: "line", x: 48, y: 150, width: 698, height: 2, stroke: "#2563eb", strokeWidth: 2, zIndex: 2 },
          { id: "el-summary-heading", type: "text", x: 48, y: 165, width: 698, height: 24, text: "TÓM TẮT MỤC TIÊU NGHỀ NGHIỆP", fontSize: 14, fontWeight: "bold", fontFamily: "Inter, sans-serif", color: "#0f172a", zIndex: 3 },
          { id: "el-summary-content", type: "text", x: 48, y: 195, width: 698, height: 70, text: "Hơn 5 năm kinh nghiệm chuyên sâu trong việc phát triển hệ thống web quy mô lớn với kiến trúc microservices trên nền tảng .NET Core và Vue 3. Am hiểu quy trình CI/CD và tối ưu hóa hiệu năng đa nền tảng.", fontSize: 12, fontWeight: "normal", fontFamily: "Inter, sans-serif", color: "#334155", lineHeight: 1.6, zIndex: 3 },
          { id: "el-exp-heading", type: "text", x: 48, y: 285, width: 698, height: 24, text: "KINH NGHIỆM LÀM VIỆC", fontSize: 14, fontWeight: "bold", fontFamily: "Inter, sans-serif", color: "#0f172a", zIndex: 3 },
          { id: "el-divider-2", type: "shape", shapeType: "line", x: 48, y: 312, width: 698, height: 1, stroke: "#e2e8f0", strokeWidth: 1, zIndex: 2 },
          { id: "el-exp-item-1-title", type: "text", x: 48, y: 325, width: 480, height: 22, text: "Trưởng Nhóm Lập Trình Backend — Tập đoàn Công nghệ VinaTech", fontSize: 13, fontWeight: "bold", fontFamily: "Inter, sans-serif", color: "#1e293b", zIndex: 3 },
          { id: "el-exp-item-1-date", type: "text", x: 540, y: 325, width: 206, height: 22, text: "03/2022 - Hiện tại", fontSize: 12, fontWeight: "600", fontFamily: "Inter, sans-serif", color: "#64748b", textAlign: "right", zIndex: 3 },
          { id: "el-exp-item-1-desc", type: "text", x: 48, y: 352, width: 698, height: 80, text: "• Chỉ đạo kiến trúc hệ thống xử lý phân tán phục vụ 250.000 người dùng hoạt động mỗi ngày.\n• Tái cấu trúc cơ sở dữ liệu SQL Server, giảm độ trễ truy vấn trung bình 45%.\n• Đào tạo và hướng dẫn trực tiếp cho đội ngũ 8 kỹ sư phần mềm trẻ.", fontSize: 12, fontWeight: "normal", fontFamily: "Inter, sans-serif", color: "#334155", lineHeight: 1.6, zIndex: 3 }
        ]
      },
      {
        id: "page-2",
        pageIndex: 2,
        background: "#ffffff",
        elements: [
          { id: "el-skills-heading", type: "text", x: 48, y: 48, width: 698, height: 24, text: "KỸ NĂNG CHUYÊN MÔN & CHỨNG CHỈ", fontSize: 14, fontWeight: "bold", fontFamily: "Inter, sans-serif", color: "#0f172a", zIndex: 3 },
          { id: "el-divider-p2-1", type: "shape", shapeType: "line", x: 48, y: 75, width: 698, height: 1, stroke: "#e2e8f0", strokeWidth: 1, zIndex: 2 },
          { id: "el-skills-badge-1", type: "shape", shapeType: "rectangle", x: 48, y: 90, width: 140, height: 32, fill: "#eff6ff", stroke: "#bfdbfe", strokeWidth: 1, borderRadius: 6, zIndex: 2 },
          { id: "el-skills-text-1", type: "text", x: 58, y: 97, width: 120, height: 20, text: "C# / ASP.NET Core", fontSize: 11, fontWeight: "600", fontFamily: "Inter, sans-serif", color: "#1d4ed8", zIndex: 3 },
          { id: "el-skills-badge-2", type: "shape", shapeType: "rectangle", x: 200, y: 90, width: 140, height: 32, fill: "#f0fdf4", stroke: "#bbf7d0", strokeWidth: 1, borderRadius: 6, zIndex: 2 },
          { id: "el-skills-text-2", type: "text", x: 210, y: 97, width: 120, height: 20, text: "Vue 3 / TypeScript", fontSize: 11, fontWeight: "600", fontFamily: "Inter, sans-serif", color: "#15803d", zIndex: 3 },
          { id: "el-edu-heading", type: "text", x: 48, y: 150, width: 698, height: 24, text: "HỌC VẤN & BẰNG CẤP", fontSize: 14, fontWeight: "bold", fontFamily: "Inter, sans-serif", color: "#0f172a", zIndex: 3 },
          { id: "el-divider-p2-2", type: "shape", shapeType: "line", x: 48, y: 178, width: 698, height: 1, stroke: "#e2e8f0", strokeWidth: 1, zIndex: 2 },
          { id: "el-edu-item-1", type: "text", x: 48, y: 195, width: 698, height: 45, text: "Cử nhân Kỹ thuật Phần mềm — Đại học Bách Khoa Hà Nội (2017 - 2021)\nTốt nghiệp loại Giỏi, GPA: 3.56 / 4.0", fontSize: 12, fontWeight: "normal", fontFamily: "Inter, sans-serif", color: "#334155", lineHeight: 1.6, zIndex: 3 }
        ]
      }
    ]
  };

  // Khởi tạo ứng dụng
  function initApp() {
    appState.documentData = defaultMockDocument;
    bindHeaderEvents();
    bindRibbonTabs();
    bindZoomControls();
    renderA4Pages();
    updatePageCounter();
  }

  // 1. Quản lý Top Header (Tiêu đề, Status, In ấn)
  function bindHeaderEvents() {
    const titleInput = document.getElementById('docTitleInput');
    if (titleInput) {
      titleInput.value = appState.title;
      titleInput.addEventListener('input', (e) => {
        appState.title = e.target.value;
      });
    }

    const printBtn = document.getElementById('btnPrintDoc');
    if (printBtn) {
      printBtn.addEventListener('click', () => {
        window.print();
      });
    }
  }

  // 2. Quản lý chuyển đổi Tab Ribbon
  function bindRibbonTabs() {
    const tabButtons = document.querySelectorAll('.ribbon-tab-btn');
    tabButtons.forEach(btn => {
      btn.addEventListener('click', () => {
        const tabTarget = btn.dataset.tab;
        if (!tabTarget) return;

        tabButtons.forEach(b => b.classList.remove('active'));
        btn.classList.add('active');

        document.querySelectorAll('.ribbon-panel-content').forEach(p => {
          p.classList.remove('active');
        });

        const activePanel = document.getElementById(`ribbonPanel_${tabTarget}`);
        if (activePanel) {
          activePanel.classList.add('active');
        }
        appState.activeRibbonTab = tabTarget;
      });
    });

    // Demo nút Ribbon thông báo phạm vi
    document.querySelectorAll('.ribbon-btn, .btn-demo-action').forEach(btn => {
      btn.addEventListener('click', (e) => {
        const actionName = btn.dataset.actionName || btn.innerText.trim().replace(/\n/g, ' ');
        if (actionName && !btn.classList.contains('no-alert')) {
          console.log(`[Ribbon Demo] Thao tác: ${actionName} (Tính năng cốt lõi sẽ kích hoạt ở Giai đoạn 3 & 4)`);
        }
      });
    });
  }

  // 3. Quản lý Zoom dải 50% - 200%
  function bindZoomControls() {
    const zoomSlider = document.getElementById('zoomSlider');
    const zoomText = document.getElementById('zoomTextVal');
    const btnResetZoom = document.getElementById('btnResetZoom');
    const btnFitWidth = document.getElementById('btnFitWidth');

    function applyZoom(val) {
      const zoomNum = parseInt(val, 10);
      appState.zoom = zoomNum / 100;
      if (zoomText) zoomText.textContent = `${zoomNum}%`;
      if (zoomSlider) zoomSlider.value = zoomNum;

      document.querySelectorAll('.a4-page-card').forEach(card => {
        card.style.transform = `scale(${appState.zoom})`;
      });
    }

    if (zoomSlider) {
      zoomSlider.addEventListener('input', (e) => {
        applyZoom(e.target.value);
      });
    }

    if (btnResetZoom) {
      btnResetZoom.addEventListener('click', () => {
        applyZoom(100);
      });
    }

    if (btnFitWidth) {
      btnFitWidth.addEventListener('click', () => {
        const viewport = document.getElementById('canvasViewport');
        if (!viewport) return;
        const availableW = viewport.clientWidth - 80;
        const fitRatio = Math.min(2.0, Math.max(0.5, availableW / 794));
        applyZoom(Math.round(fitRatio * 100));
      });
    }
  }

  // 4. Render các trang A4 bằng Absolute DOM per Page
  function renderA4Pages() {
    const viewport = document.getElementById('canvasViewport');
    if (!viewport || !appState.documentData) return;

    viewport.innerHTML = '';

    appState.documentData.pages.forEach((page) => {
      const pageWrapper = document.createElement('div');
      pageWrapper.className = 'a4-page-card';
      pageWrapper.id = `a4Card_${page.id}`;
      pageWrapper.style.transform = `scale(${appState.zoom})`;

      const tag = document.createElement('div');
      tag.className = 'a4-page-header-tag';
      tag.textContent = `TRANG A4 #${page.pageIndex} (${appState.documentData.pageSize.widthMm} x ${appState.documentData.pageSize.heightMm} mm)`;
      pageWrapper.appendChild(tag);

      // Sắp xếp zIndex tăng dần trước khi render
      const sorted = [...page.elements].sort((a, b) => (a.zIndex || 1) - (b.zIndex || 1));

      sorted.forEach(el => {
        const node = document.createElement('div');
        node.className = 'cv-bound-node';
        node.id = `node_${el.id}`;
        node.style.left = `${el.x}px`;
        node.style.top = `${el.y}px`;
        node.style.width = `${el.width}px`;
        node.style.height = `${el.height}px`;
        node.style.zIndex = el.zIndex || 1;

        if (el.type === 'shape') {
          if (el.shapeType === 'rectangle') {
            node.style.backgroundColor = el.fill || 'transparent';
            if (el.stroke) node.style.border = `${el.strokeWidth || 1}px solid ${el.stroke}`;
            if (el.borderRadius) node.style.borderRadius = `${el.borderRadius}px`;
          } else if (el.shapeType === 'line') {
            node.style.backgroundColor = el.stroke || '#000000';
            node.style.height = `${el.strokeWidth || 1}px`;
          }
        } else if (el.type === 'text') {
          node.textContent = el.text;
          node.style.fontSize = `${el.fontSize}px`;
          node.style.fontWeight = el.fontWeight || 'normal';
          node.style.fontFamily = el.fontFamily || 'Inter, sans-serif';
          node.style.color = el.color || '#000000';
          if (el.lineHeight) node.style.lineHeight = el.lineHeight;
          if (el.textAlign) node.style.textAlign = el.textAlign;
          node.style.whiteSpace = 'pre-wrap';
          node.style.wordBreak = 'break-word';
        }

        // Tương tác Chọn & Kéo thả Di chuyển (Drag & Drop)
        node.addEventListener('mousedown', (e) => {
          if (e.button !== 0) return; // Chỉ nhận chuột trái
          e.stopPropagation();

          // 1. Đánh dấu phần tử được chọn
          document.querySelectorAll('.cv-bound-node').forEach(n => n.classList.remove('selected'));
          node.classList.add('selected');

          // 2. Chuẩn bị tọa độ kéo (có tính tỉ lệ zoom hiện tại)
          const zoom = appState.zoom || 1.0;
          const startMouseX = e.clientX;
          const startMouseY = e.clientY;
          const initialLeft = parseFloat(node.style.left) || el.x || 0;
          const initialTop = parseFloat(node.style.top) || el.y || 0;
          let isDragging = false;

          function onMouseMove(moveEvent) {
            const dx = (moveEvent.clientX - startMouseX) / zoom;
            const dy = (moveEvent.clientY - startMouseY) / zoom;

            if (!isDragging && (Math.abs(dx) > 2 || Math.abs(dy) > 2)) {
              isDragging = true;
              node.style.opacity = '0.85';
              node.style.cursor = 'grabbing';
            }

            if (isDragging) {
              const newLeft = Math.round(initialLeft + dx);
              const newTop = Math.round(initialTop + dy);
              node.style.left = `${newLeft}px`;
              node.style.top = `${newTop}px`;
              el.x = newLeft;
              el.y = newTop;
            }
          }

          function onMouseUp() {
            window.removeEventListener('mousemove', onMouseMove);
            window.removeEventListener('mouseup', onMouseUp);

            if (isDragging) {
              node.style.opacity = '1.0';
              node.style.cursor = 'move';
              // Cập nhật trạng thái dirty mô phỏng
              window.cycleMockSaveState('dirty');
            }
          }

          window.addEventListener('mousemove', onMouseMove);
          window.addEventListener('mouseup', onMouseUp);
        });

        pageWrapper.appendChild(node);
      });

      // Click ra khoảng trống trang để bỏ chọn
      pageWrapper.addEventListener('click', (e) => {
        if (e.target === pageWrapper) {
          document.querySelectorAll('.cv-bound-node').forEach(n => n.classList.remove('selected'));
        }
      });

      viewport.appendChild(pageWrapper);
    });
  }

  // 5. Cập nhật số trang
  function updatePageCounter() {
    const counter = document.getElementById('statusPageCounter');
    if (counter && appState.documentData) {
      counter.textContent = `Trang 1 / ${appState.documentData.pages.length}`;
    }
  }

  // 6. Demo Mock UI Save States (Phục vụ kiểm thử trực quan giao diện)
  window.cycleMockSaveState = function (state) {
    const badge = document.getElementById('statusSaveBadge');
    if (!badge) return;

    badge.className = 'status-badge';
    if (state === 'dirty') {
      badge.classList.add('status-dirty');
      badge.innerHTML = `⚠️ Bản thử nghiệm — Có thay đổi chưa lưu (Demo)`;
    } else if (state === 'error') {
      badge.classList.add('status-error');
      badge.innerHTML = `❌ Lỗi mạng (Thử lại ngay - Demo)`;
    } else {
      badge.classList.add('status-prototype');
      badge.innerHTML = `🛡️ Bản thử nghiệm — Chưa lưu vào tài khoản`;
    }
  };

  // Khởi chạy khi DOM sẵn sàng
  window.addEventListener('DOMContentLoaded', initApp);
})();
