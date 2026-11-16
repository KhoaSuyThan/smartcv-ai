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
    }
  };

  return CanvasMathCore;
});
