/**
 * SmartCV - Beta Vue Adapter Spike (SMARTCV-51 Giai đoạn 7)
 * Thử nghiệm chuyển đổi (Adapter Spike) duy nhất cho 01 mẫu Vue cụ thể: ModernBlueSidebar.
 * Khẳng định ranh giới: KHÔNG chuyển đổi tổng quát cho cả 34 mẫu Vue.
 * Chỉ hoạt động khi overrideTemplate/sourceVueTemplate khớp chính xác "ModernBlueSidebar".
 */

(function (root, factory) {
  if (typeof module === 'object' && module.exports) {
    const registry = require('./canvas-blueprint-engine.js');
    module.exports = factory(registry);
  } else {
    root.VueToCanvasConverter = factory(root.CanvasTemplatesRegistry);
  }
})(typeof self !== 'undefined' ? self : this, function (templatesRegistry) {
  'use strict';

  // Hằng số định danh mẫu Vue mục tiêu duy nhất của Spike
  const SUPPORTED_VUE_TEMPLATE = 'ModernBlueSidebar';

  /**
   * Kiểm tra xem một CV Vue có thuộc diện hỗ trợ của Spike Adapter này không.
   * Chỉ chấp nhận khi giá trị khớp chính xác tuyệt đối (Exact Match).
   */
  function isSupportedVueTemplate(sourceVueTemplate) {
    return sourceVueTemplate === SUPPORTED_VUE_TEMPLATE;
  }

  /**
   * Chuyển đổi dữ liệu và sinh bố cục Canvas A4 cho mẫu ModernBlueSidebar
   * Ánh xạ sang template Canvas "professional-two-column" có tinh chỉnh màu sắc.
   */
  function adaptModernBlueSidebar(general, sections, maxPages = 3) {
    const registry = templatesRegistry || (typeof window !== 'undefined' ? window.CanvasTemplatesRegistry : null);
    if (!registry) {
      throw new Error('[VueToCanvasConverter] Không tìm thấy CanvasTemplatesRegistry module.');
    }

    // ModernBlueSidebar ánh xạ sang template professional-two-column
    const twoColTemplate = registry.getTemplate('professional-two-column');
    const result = twoColTemplate.generateLayout(general, sections, maxPages);

    // Tinh chỉnh màu sắc theo nhận diện thương hiệu ModernBlueSidebar (#1e3a8a - Xanh Navy đậm)
    (result.pages || []).forEach(page => {
      (page.elements || []).forEach(el => {
        // Đổi màu điểm nhấn từ #2563eb sang #1e3a8a chuẩn ModernBlueSidebar
        if (el.color === '#2563eb') {
          el.color = '#1e3a8a';
        }
        if (el.stroke === '#2563eb') {
          el.stroke = '#1e3a8a';
        }
        // Nền sidebar xám xanh nhạt dịu mắt
        if (el.id && el.id.includes('sidebar-bg')) {
          el.fill = '#f0f4f8';
          el.stroke = '#cbd5e1';
        }
      });
    });

    return {
      templateKey: 'professional-two-column',
      sourceVueTemplate: SUPPORTED_VUE_TEMPLATE,
      pages: result.pages,
      unplacedItems: result.unplacedItems || []
    };
  }

  return {
    SUPPORTED_VUE_TEMPLATE: SUPPORTED_VUE_TEMPLATE,
    isSupportedVueTemplate: isSupportedVueTemplate,
    adaptModernBlueSidebar: adaptModernBlueSidebar
  };
});
