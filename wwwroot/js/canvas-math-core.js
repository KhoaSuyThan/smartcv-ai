/**
 * SmartCV - Canvas Math Core (Pure Geometric & Interaction Algorithms)
 * Module dùng chung cho cả Browser (window.CanvasMathCore) và Test Runner Node.js (module.exports)
 */

(function (root, factory) {
  if (typeof module === 'object' && module.exports) {
    // Node.js CommonJS
    module.exports = factory();
  } else {
    // Browser Global
    root.CanvasMathCore = factory();
  }
})(typeof self !== 'undefined' ? self : this, function () {
  'use strict';

  const CanvasMathCore = {
    /**
     * Chiếu vector dịch chuyển chuột trên màn hình sang hệ tọa độ cục bộ của phần tử đã xoay
     * @param {number} dx - Độ dịch chuyển X trên màn hình
     * @param {number} dy - Độ dịch chuyển Y trên màn hình
     * @param {number} rotationDeg - Góc xoay của phần tử (độ)
     * @returns {{localDx: number, localDy: number}}
     */
    projectPointerToLocal: function (dx, dy, rotationDeg) {
      const rad = ((rotationDeg || 0) * Math.PI) / 180;
      const cosInv = Math.cos(-rad);
      const sinInv = Math.sin(-rad);
      const localDx = dx * cosInv - dy * sinInv;
      const localDy = dx * sinInv + dy * cosInv;
      return {
        localDx: Math.round(localDx * 1000) / 1000,
        localDy: Math.round(localDy * 1000) / 1000
      };
    },

    /**
     * Thuật toán Co giãn kích thước với Điểm neo Đối diện Cố định (Fixed Opposite Anchor Point)
     * Ngăn chặn hoàn toàn hiện tượng nhảy hoặc giật cạnh đối diện khi kéo ở các góc và cạnh.
     * @param {number} initialX - Tọa độ X ban đầu
     * @param {number} initialY - Tọa độ Y ban đầu
     * @param {number} initialW - Chiều rộng ban đầu
     * @param {number} initialH - Chiều cao ban đầu
     * @param {number} localDx - Biến thiên chuột trên trục X cục bộ
     * @param {number} localDy - Biến thiên chuột trên trục Y cục bộ
     * @param {string} handleType - Tên handle: 'nw', 'n', 'ne', 'e', 'se', 's', 'sw', 'w'
     * @param {boolean} lockAspect - Có khóa tỉ lệ khung hình (giữ phím Shift) hay không
     * @param {number} rotationDeg - Góc xoay hiện tại của phần tử (độ)
     * @returns {{x: number, y: number, width: number, height: number}}
     */
    computeResizeWithAnchor: function (initialX, initialY, initialW, initialH, localDx, localDy, handleType, lockAspect, rotationDeg = 0) {
      const aspectRatio = initialW / initialH;
      let deltaW = 0;
      let deltaH = 0;

      if (handleType.includes('e')) deltaW = localDx;
      if (handleType.includes('w')) deltaW = -localDx;
      if (handleType.includes('s')) deltaH = localDy;
      if (handleType.includes('n')) deltaH = -localDy;

      let newW = Math.max(24, Math.round(initialW + deltaW));
      let newH = Math.max(16, Math.round(initialH + deltaH));

      // Khóa tỉ lệ Aspect Ratio cố định điểm neo đối diện
      if (lockAspect) {
        if (handleType === 'e' || handleType === 'w') {
          newH = Math.max(16, Math.round(newW / aspectRatio));
        } else if (handleType === 'n' || handleType === 's') {
          newW = Math.max(24, Math.round(newH * aspectRatio));
        } else {
          // Khi kéo tại 4 góc
          const proposedW = Math.max(24, Math.round(newH * aspectRatio));
          const proposedH = Math.max(16, Math.round(newW / aspectRatio));
          if (Math.abs(newW - initialW) > Math.abs(newH - initialH)) {
            newH = proposedH;
          } else {
            newW = proposedW;
          }
        }
      }

      // Tính biến thiên tâm cục bộ
      let localCenterShiftX = 0;
      let localCenterShiftY = 0;
      if (handleType.includes('e')) localCenterShiftX = (newW - initialW) / 2;
      if (handleType.includes('w')) localCenterShiftX = -(newW - initialW) / 2;
      if (handleType.includes('s')) localCenterShiftY = (newH - initialH) / 2;
      if (handleType.includes('n')) localCenterShiftY = -(newH - initialH) / 2;

      // Xoay vector tâm về hệ tọa độ toàn cục
      const rad = ((rotationDeg || 0) * Math.PI) / 180;
      const cosRot = Math.cos(rad);
      const sinRot = Math.sin(rad);
      const globalCenterShiftX = localCenterShiftX * cosRot - localCenterShiftY * sinRot;
      const globalCenterShiftY = localCenterShiftX * sinRot + localCenterShiftY * cosRot;

      const initialCenterX = initialX + initialW / 2;
      const initialCenterY = initialY + initialH / 2;
      const newCenterX = initialCenterX + globalCenterShiftX;
      const newCenterY = initialCenterY + globalCenterShiftY;

      const newX = Math.round(newCenterX - newW / 2);
      const newY = Math.round(newCenterY - newH / 2);

      return {
        x: newX,
        y: newY,
        width: newW,
        height: newH
      };
    },

    /**
     * Thuật toán Căn dóng Bắt dính Thông minh (Smart Snapping)
     * @param {number} x - Tọa độ X hiện tại
     * @param {number} y - Tọa độ Y hiện tại
     * @param {number} w - Chiều rộng
     * @param {number} h - Chiều cao
     * @param {number[]} targetsX - Danh sách các mục tiêu snap trục X
     * @param {number[]} targetsY - Danh sách các mục tiêu snap trục Y
     * @param {number} threshold - Ngưỡng bắt dính (mặc định 5px)
     * @returns {{x: number, y: number, guideX: number|null, guideY: number|null}}
     */
    applySmartSnapping: function (x, y, w, h, targetsX, targetsY, threshold = 5) {
      let snappedX = x;
      let snappedY = y;
      let guideX = null;
      let guideY = null;

      const currentLeft = x;
      const currentCenterX = x + w / 2;
      const currentRight = x + w;

      const currentTop = y;
      const currentCenterY = y + h / 2;
      const currentBottom = y + h;

      targetsX.forEach(tx => {
        if (Math.abs(currentLeft - tx) <= threshold) { snappedX = tx; guideX = tx; }
        else if (Math.abs(currentCenterX - tx) <= threshold) { snappedX = tx - w / 2; guideX = tx; }
        else if (Math.abs(currentRight - tx) <= threshold) { snappedX = tx - w; guideX = tx; }
      });

      targetsY.forEach(ty => {
        if (Math.abs(currentTop - ty) <= threshold) { snappedY = ty; guideY = ty; }
        else if (Math.abs(currentCenterY - ty) <= threshold) { snappedY = ty - h / 2; guideY = ty; }
        else if (Math.abs(currentBottom - ty) <= threshold) { snappedY = ty - h; guideY = ty; }
      });

      return {
        x: snappedX,
        y: snappedY,
        guideX: guideX,
        guideY: guideY
      };
    },

    /**
     * Kiểm tra phím tắt toàn cục có được kích hoạt hay không (Bảo vệ IME Unikey & Input)
     * @param {boolean} isComposing - Bàn phím đang trong chu kỳ gõ tiếng Việt Telex/VNI
     * @param {boolean} isContentEditable - Đang soạn thảo văn bản trực tiếp
     * @param {string} tagName - Tên thẻ HTML của phần tử đang focus
     * @returns {boolean} True nếu an toàn để bắt phím tắt toàn cục
     */
    shouldInterceptGlobalHotkey: function (isComposing, isContentEditable, tagName) {
      const isInputActive = isContentEditable || ['INPUT', 'TEXTAREA', 'SELECT'].includes(tagName);
      if (isComposing || isInputActive) {
        return false;
      }
      return true;
    },

    /**
     * Chuẩn hóa tọa độ chuột theo tỉ lệ thu phóng của Viewport
     * @param {number} screenDelta - Độ dịch chuyển chuột trên màn hình (px)
     * @param {number} zoomScale - Tỉ lệ thu phóng (0.5 - 2.0)
     * @returns {number} Độ dịch chuyển trên hệ tọa độ logic A4 (px)
     */
    normalizeZoomDelta: function (screenDelta, zoomScale) {
      const zoom = zoomScale || 1.0;
      return screenDelta / zoom;
    },

    /**
     * Khởi tạo Bộ quản lý Lịch sử Hoàn tác / Làm lại (Undo/Redo State Machine)
     * Logic thuần dùng chung giữa runtime ứng dụng và test runner
     * @param {number} maxStack - Kích thước tối đa của ngăn xếp (mặc định 50)
     * @returns {Object} Interface điều khiển ngăn xếp
     */
    createUndoRedoManager: function (maxStack = 50) {
      let undoStack = [];
      let redoStack = [];

      return {
        pushSnapshot: function (snapshot) {
          if (!snapshot) return;
          if (undoStack.length >= maxStack) {
            undoStack.shift();
          }
          undoStack.push(snapshot);
          redoStack = []; // Xóa toàn bộ nhánh Redo khi có thao tác mới
        },
        undo: function (currentSnapshot) {
          if (undoStack.length === 0) return null;
          if (currentSnapshot) {
            redoStack.push(currentSnapshot);
          }
          return undoStack.pop();
        },
        redo: function (currentSnapshot) {
          if (redoStack.length === 0) return null;
          if (currentSnapshot) {
            undoStack.push(currentSnapshot);
          }
          return redoStack.pop();
        },
        canUndo: function () {
          return undoStack.length > 0;
        },
        canRedo: function () {
          return redoStack.length > 0;
        },
        clear: function () {
          undoStack = [];
          redoStack = [];
        },
        getUndoCount: function () {
          return undoStack.length;
        },
        getRedoCount: function () {
          return redoStack.length;
        }
      };
    },

    /**
     * Tính toán tọa độ thả (Drop) cho cả nhóm khối với Bounding Box Clamping
     * Bảo đảm không clamp riêng lẻ từng phần tử làm xô lệch cấu trúc nội bộ khối
     * @param {number} mouseX - Tọa độ chuột ClientX trên màn hình
     * @param {number} mouseY - Tọa độ chuột ClientY trên màn hình
     * @param {Object} pageRect - getBoundingClientRect() của trang A4
     * @param {number} zoomScale - Tỉ lệ thu phóng
     * @param {number} groupWidth - Chiều rộng toàn nhóm khối (px)
     * @param {number} groupHeight - Chiều cao toàn nhóm khối (px)
     * @param {number} pageWidth - Chiều rộng trang A4 logic (mặc định 794)
     * @param {number} pageHeight - Chiều cao trang A4 logic (mặc định 1123)
     * @param {number} margin - Lề an toàn tối thiểu (mặc định 20px)
     * @returns {{originX: number, originY: number}}
     */
    computeGroupDropCoordinates: function (mouseX, mouseY, pageRect, zoomScale, groupWidth, groupHeight, pageWidth = 794, pageHeight = 1123, margin = 20) {
      const zoom = zoomScale || 1.0;
      const targetX = (mouseX - (pageRect ? pageRect.left : 0)) / zoom;
      const targetY = (mouseY - (pageRect ? pageRect.top : 0)) / zoom;

      let originX = Math.round(targetX);
      let originY = Math.round(targetY);

      // Clamping trục X bảo đảm toàn bộ nhóm nằm trong trang
      const maxAvailableW = pageWidth - margin * 2;
      if (groupWidth <= maxAvailableW) {
        originX = Math.max(margin, Math.min(pageWidth - groupWidth - margin, originX));
      } else {
        originX = margin;
      }

      // Clamping trục Y bảo đảm toàn bộ nhóm nằm trong trang
      const maxAvailableH = pageHeight - margin * 2;
      if (groupHeight <= maxAvailableH) {
        originY = Math.max(margin, Math.min(pageHeight - groupHeight - margin, originY));
      } else {
        originY = margin;
      }

      return { originX, originY, x: originX, y: originY };
    },

    /**
     * Sinh các phần tử mới từ một Block Template tại gốc tọa độ thả (originX, originY)
     * Cấp phát ID duy nhất và giữ nguyên bố cục tương đối
     * @param {Array} templateElements - Mảng các phần tử mẫu của khối
     * @param {number} originX - Tọa độ gốc X của khối trên trang
     * @param {number} originY - Tọa độ gốc Y của khối trên trang
     * @param {number} startZIndex - zIndex bắt đầu cấp phát
     * @returns {Array} Mảng các phần tử mới đã tính toán tọa độ và ID
     */
    generateBlockElements: function (templateElements, originX, originY, startZIndex = 1) {
      if (!Array.isArray(templateElements) || templateElements.length === 0) return [];

      let minX = Infinity;
      let minY = Infinity;
      templateElements.forEach(el => {
        if (el.x < minX) minX = el.x;
        if (el.y < minY) minY = el.y;
      });

      const timestamp = Date.now().toString(36);

      return templateElements.map((el, idx) => {
        const uniqueId = `el-${timestamp}-${idx + 1}-${Math.random().toString(36).substring(2, 6)}`;
        const relX = el.x - minX;
        const relY = el.y - minY;

        return {
          ...el,
          id: uniqueId,
          x: originX + relX,
          y: originY + relY,
          zIndex: startZIndex + idx,
          isLocked: false,
          isHidden: false,
          rotation: el.rotation || 0
        };
      });
    },

    /**
     * Sắp xếp lại thứ tự lớp và chuẩn hóa zIndex tăng dần liên tục (1, 2, ..., N)
     * @param {Array} elements - Mảng phần tử của trang
     * @param {string} elementId - ID phần tử cần đổi thứ tự
     * @param {string} direction - 'up' | 'down' | 'top' | 'bottom'
     * @returns {Array} Mảng phần tử mới đã cập nhật zIndex
     */
    reorderLayers: function (elements, elementId, direction) {
      if (!Array.isArray(elements) || elements.length <= 1) return elements;

      // Sắp xếp bản sao mảng theo zIndex tăng dần
      const sorted = [...elements].sort((a, b) => (a.zIndex || 0) - (b.zIndex || 0));
      const currIndex = sorted.findIndex(el => el.id === elementId);
      if (currIndex === -1) return elements;

      const [targetEl] = sorted.splice(currIndex, 1);

      if (direction === 'up') {
        const newIdx = Math.min(sorted.length, currIndex + 1);
        sorted.splice(newIdx, 0, targetEl);
      } else if (direction === 'down') {
        const newIdx = Math.max(0, currIndex - 1);
        sorted.splice(newIdx, 0, targetEl);
      } else if (direction === 'top') {
        sorted.push(targetEl);
      } else if (direction === 'bottom') {
        sorted.unshift(targetEl);
      } else {
        sorted.splice(currIndex, 0, targetEl);
      }

      // Chuẩn hóa lại zIndex liên tục từ 1 đến N
      return sorted.map((el, idx) => ({
        ...el,
        zIndex: idx + 1
      }));
    },

    /**
     * Danh sách Icon cho phép (FontAwesome Allowlist an toàn - Khớp chính xác 100%)
     */
    SAFE_ICON_ALLOWLIST: [
      'fa-phone', 'fa-envelope', 'fa-location-dot', 'fa-globe', 'fa-cake-candles',
      'fa-brands fa-github', 'fa-brands fa-linkedin', 'fa-briefcase',
      'fa-graduation-cap', 'fa-award', 'fa-code', 'fa-user', 'fa-star',
      'fa-solid fa-phone', 'fa-solid fa-envelope', 'fa-solid fa-location-dot',
      'fa-solid fa-globe', 'fa-solid fa-briefcase', 'fa-solid fa-graduation-cap',
      'fa-solid fa-star', 'fa-solid fa-code', 'fa-solid fa-user', 'fa-solid fa-award',
      'fa-solid fa-cake-candles', 'fa-regular fa-star', 'fa-regular fa-envelope', 'fa-regular fa-user'
    ],

    /**
     * Kiểm tra class icon có nằm trong danh sách an toàn hay không (Exact Match Only)
     * Trả về iconClass hợp lệ hoặc fallback an toàn ('fa-solid fa-star')
     * @param {string} iconClass - Class FontAwesome
     * @param {string} fallback - Fallback icon an toàn
     * @returns {string} Icon class an toàn
     */
    validateIconClass: function (iconClass, fallback = 'fa-solid fa-star') {
      if (!iconClass || typeof iconClass !== 'string') return fallback;
      const clean = iconClass.trim();
      // Bắt buộc khớp chính xác 100% chuỗi class với allowlist, cấm tiền tố tùy ý
      return this.SAFE_ICON_ALLOWLIST.includes(clean) ? clean : fallback;
    },

    /**
     * Kiểm tra boolean xem iconClass có nằm trong allowlist an toàn hay không (Exact Match Only)
     * @param {string} iconClass
     * @returns {boolean}
     */
    isSafeIcon: function (iconClass) {
      if (!iconClass || typeof iconClass !== 'string') return false;
      const clean = iconClass.trim();
      return this.SAFE_ICON_ALLOWLIST.includes(clean);
    }
  };

  return CanvasMathCore;
});
