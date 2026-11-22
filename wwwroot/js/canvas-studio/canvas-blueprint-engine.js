/**
 * SmartCV - Canvas Studio Blueprint & Templates Engine (SMARTCV-51 Giai đoạn 7)
 * Đăng ký 3 mẫu Canvas chuẩn ban đầu: Modern Minimalist, Professional Two-Column, Creative Timeline.
 * Hỗ trợ tạo layout hình học A4 (794 x 1123 px), nhúng SVG thumbnails vector độc lập,
 * và thuật toán phân trang tự động (Multi-page Pagination) khi số lượng mục vượt quá dung lượng trang.
 */

(function (root, factory) {
  if (typeof module === 'object' && module.exports) {
    module.exports = factory();
  } else {
    root.CanvasTemplatesRegistry = factory();
  }
})(typeof self !== 'undefined' ? self : this, function () {
  'use strict';

  // Hằng số kích thước chuẩn ISO A4 ở tỉ lệ 96 DPI
  const A4_WIDTH = 794;
  const A4_HEIGHT = 1123;

  // Lấy danh sách items an toàn từ section theo type/id, kiểm tra chặt chẽ isVisible (SMARTCV-51)
  function getSectionItems(sections, secKey) {
    if (!Array.isArray(sections)) return [];
    const sec = sections.find(s => s && (
      (s.id && s.id.toLowerCase() === secKey.toLowerCase()) ||
      (s.type && s.type.toLowerCase() === secKey.toLowerCase())
    ));
    if (!sec || sec.isVisible === false || !Array.isArray(sec.items)) return [];
    return sec.items;
  }

  // Thu thập toàn bộ các mục còn dư (chưa được vẽ lên canvas) từ tất cả các section hiển thị (SMARTCV-51)
  function collectRemainingUnplacedItems(sections, placedExpCount, placedEduCount, placedSkillCount) {
    const unplaced = [];
    if (!Array.isArray(sections)) return unplaced;

    // 1. Kỹ năng còn dư
    const skillSec = sections.find(s => s && s.isVisible !== false && (
      (s.id && s.id.toLowerCase() === 'skills') ||
      (s.type && s.type.toLowerCase() === 'skills')
    ));
    if (skillSec && Array.isArray(skillSec.items)) {
      for (let s = placedSkillCount; s < skillSec.items.length; s++) {
        unplaced.push({
          section: 'skills',
          index: s,
          item: skillSec.items[s],
          title: skillSec.title || 'Kỹ năng chuyên môn'
        });
      }
    }

    // 2. Kinh nghiệm còn dư
    const expSec = sections.find(s => s && s.isVisible !== false && (
      (s.id && s.id.toLowerCase() === 'experience') ||
      (s.type && s.type.toLowerCase() === 'experience')
    ));
    if (expSec && Array.isArray(expSec.items)) {
      for (let e = placedExpCount; e < expSec.items.length; e++) {
        unplaced.push({
          section: 'experience',
          index: e,
          item: expSec.items[e],
          title: expSec.title || 'Kinh nghiệm làm việc'
        });
      }
    }

    // 3. Học vấn còn dư
    const eduSec = sections.find(s => s && s.isVisible !== false && (
      (s.id && s.id.toLowerCase() === 'education') ||
      (s.type && s.type.toLowerCase() === 'education')
    ));
    if (eduSec && Array.isArray(eduSec.items)) {
      for (let ed = placedEduCount; ed < eduSec.items.length; ed++) {
        unplaced.push({
          section: 'education',
          index: ed,
          item: eduSec.items[ed],
          title: eduSec.title || 'Học vấn & Bằng cấp'
        });
      }
    }

    // 4. Toàn bộ các section hiển thị khác (projects, certificates, languages, v.v.)
    const standardKeys = ['experience', 'education', 'skills'];
    sections.forEach(s => {
      if (!s || s.isVisible === false) return; // Tuyệt đối bỏ qua section bị ẩn
      const secKey = (s.type || s.id || '').toLowerCase();
      if (!standardKeys.includes(secKey)) {
        if (Array.isArray(s.items)) {
          s.items.forEach((item, idx) => {
            unplaced.push({
              section: s.type || s.id || 'custom',
              index: idx,
              item: item,
              title: s.title || s.type || s.id
            });
          });
        }
      }
    });

    return unplaced;
  }

  // =========================================================================
  // 1. TEMPLATE: MODERN MINIMALIST (Đơn cột - Tối giản thanh lịch ATS-friendly)
  // =========================================================================
  const templateModernMinimalist = {
    key: 'modern-minimalist',
    name: 'Modern Minimalist',
    category: 'Minimalist',
    description: 'Bố cục 1 cột thoáng đãng, phân cấp typography font Inter sắc nét, tối ưu cho bộ quét ATS.',
    thumbnailSvg: `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 120 170" width="120" height="170" style="background:#ffffff;border:1px solid #e2e8f0;border-radius:4px;">
      <rect x="10" y="12" width="65" height="7" rx="1.5" fill="#0f172a"/>
      <rect x="10" y="22" width="45" height="4" rx="1" fill="#2563eb"/>
      <rect x="10" y="29" width="100" height="3" rx="0.5" fill="#94a3b8"/>
      <line x1="10" y1="36" x2="110" y2="36" stroke="#e2e8f0" stroke-width="1"/>
      <rect x="10" y="42" width="40" height="4" rx="1" fill="#0f172a"/>
      <rect x="10" y="49" width="100" height="10" rx="1" fill="#f1f5f9"/>
      <line x1="10" y1="64" x2="110" y2="64" stroke="#e2e8f0" stroke-width="1"/>
      <rect x="10" y="70" width="45" height="4" rx="1" fill="#0f172a"/>
      <rect x="10" y="77" width="55" height="3" rx="0.5" fill="#334155"/>
      <rect x="80" y="77" width="30" height="3" rx="0.5" fill="#94a3b8"/>
      <rect x="10" y="83" width="100" height="14" rx="1" fill="#f8fafc"/>
      <rect x="10" y="103" width="50" height="3" rx="0.5" fill="#334155"/>
      <rect x="80" y="103" width="30" height="3" rx="0.5" fill="#94a3b8"/>
      <rect x="10" y="109" width="100" height="14" rx="1" fill="#f8fafc"/>
      <line x1="10" y1="129" x2="110" y2="129" stroke="#e2e8f0" stroke-width="1"/>
      <rect x="10" y="135" width="35" height="4" rx="1" fill="#0f172a"/>
      <rect x="10" y="142" width="22" height="6" rx="2" fill="#eff6ff"/>
      <rect x="36" y="142" width="26" height="6" rx="2" fill="#eff6ff"/>
      <rect x="66" y="142" width="20" height="6" rx="2" fill="#eff6ff"/>
    </svg>`,

    generateLayout: function (general, sections, maxPages = 3) {
      general = general || {};
      sections = sections || [];
      const expItems = getSectionItems(sections, 'experience');
      const eduItems = getSectionItems(sections, 'education');
      const skillItems = getSectionItems(sections, 'skills');

      const pages = [];

      // --- TRANG 1 ---
      const p1Elements = [
        // Header Họ tên & Chức danh
        {
          id: 'el-fullname', type: 'text', x: 50, y: 45, width: 694, height: 40,
          fontFamily: 'Inter, sans-serif', fontSize: 24, fontWeight: 'bold', color: '#0f172a',
          binding: { target: 'general.fullName', mode: 'two-way' }
        },
        {
          id: 'el-jobtitle', type: 'text', x: 50, y: 88, width: 694, height: 26,
          fontFamily: 'Inter, sans-serif', fontSize: 14, fontWeight: '600', color: '#2563eb',
          binding: { target: 'general.jobTitle', mode: 'two-way' }
        },
        // Thông tin liên hệ
        {
          id: 'el-contact-line', type: 'text', x: 50, y: 118, width: 694, height: 20,
          fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: 'normal', color: '#64748b',
          binding: { target: 'general.email', mode: 'two-way' }
        },
        {
          id: 'el-divider-header', type: 'shape', shapeType: 'line', x: 50, y: 148, width: 694, height: 1,
          stroke: '#e2e8f0', strokeWidth: 1, zIndex: 1
        },
        // Tóm tắt mục tiêu
        {
          id: 'el-sec-summary-title', type: 'text', x: 50, y: 165, width: 694, height: 22,
          fontFamily: 'Inter, sans-serif', fontSize: 13, fontWeight: 'bold', color: '#0f172a',
          text: 'TÓM TẮT MỤC TIÊU NGHỀ NGHIỆP'
        },
        {
          id: 'el-summary-body', type: 'text', x: 50, y: 192, width: 694, height: 50,
          fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: 'normal', color: '#334155', lineHeight: 1.6,
          binding: { target: 'general.summary', mode: 'two-way' }
        }
      ];

      let currY = 255;
      const p1ExpCount = Math.min(expItems.length, 2);
      if (expItems.length > 0) {
        p1Elements.push({
          id: 'el-divider-exp', type: 'shape', shapeType: 'line', x: 50, y: currY, width: 694, height: 1,
          stroke: '#e2e8f0', strokeWidth: 1, zIndex: 1
        });
        currY += 15;
        p1Elements.push({
          id: 'el-sec-exp-title', type: 'text', x: 50, y: currY, width: 694, height: 22,
          fontFamily: 'Inter, sans-serif', fontSize: 13, fontWeight: 'bold', color: '#0f172a',
          text: 'KINH NGHIỆM LÀM VIỆC'
        });
        currY += 30;

        for (let i = 0; i < p1ExpCount; i++) {
          p1Elements.push({
            id: `el-exp-${i}-role`, type: 'text', x: 50, y: currY, width: 480, height: 22,
            fontFamily: 'Inter, sans-serif', fontSize: 12, fontWeight: 'bold', color: '#1e293b',
            binding: { target: `sections.experience.items.${i}.role`, mode: 'two-way' }
          });
          p1Elements.push({
            id: `el-exp-${i}-time`, type: 'text', x: 540, y: currY, width: 204, height: 22,
            fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: '600', color: '#64748b', textAlign: 'right',
            binding: { target: `sections.experience.items.${i}.time`, mode: 'two-way' }
          });
          p1Elements.push({
            id: `el-exp-${i}-company`, type: 'text', x: 50, y: currY + 22, width: 694, height: 18,
            fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: '600', color: '#2563eb',
            binding: { target: `sections.experience.items.${i}.company`, mode: 'two-way' }
          });
          p1Elements.push({
            id: `el-exp-${i}-desc`, type: 'text', x: 50, y: currY + 42, width: 694, height: 60,
            fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: 'normal', color: '#334155', lineHeight: 1.5,
            binding: { target: `sections.experience.items.${i}.desc`, mode: 'two-way' }
          });
          currY += 115;
        }
      }

      // Kỹ năng chuyên môn trên Trang 1 (dạng badge bo tròn)
      const p1SkillCount = Math.min(skillItems.length, 6);
      if (skillItems.length > 0) {
        currY += 10;
        p1Elements.push({
          id: 'el-divider-skills', type: 'shape', shapeType: 'line', x: 50, y: currY, width: 694, height: 1,
          stroke: '#e2e8f0', strokeWidth: 1, zIndex: 1
        });
        currY += 15;
        p1Elements.push({
          id: 'el-sec-skills-title', type: 'text', x: 50, y: currY, width: 694, height: 22,
          fontFamily: 'Inter, sans-serif', fontSize: 13, fontWeight: 'bold', color: '#0f172a',
          text: 'KỸ NĂNG CHUYÊN MÔN'
        });
        currY += 30;

        let skillX = 50;
        for (let s = 0; s < p1SkillCount; s++) {
          p1Elements.push({
            id: `el-skill-badge-${s}`, type: 'shape', shapeType: 'rectangle', x: skillX, y: currY, width: 105, height: 28,
            fill: '#eff6ff', stroke: '#bfdbfe', strokeWidth: 1, borderRadius: 5, zIndex: 2
          });
          p1Elements.push({
            id: `el-skill-text-${s}`, type: 'text', x: skillX + 6, y: currY + 6, width: 93, height: 18,
            fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: '600', color: '#1d4ed8', textAlign: 'center', zIndex: 3,
            binding: { target: `sections.skills.items.${s}.name`, mode: 'two-way' }
          });
          skillX += 115;
          if (skillX > 630 && s < p1SkillCount - 1) {
            skillX = 50;
            currY += 34;
          }
        }
      }

      pages.push({
        id: 'page-1', pageIndex: 1, background: '#ffffff', isLocked: false, elements: p1Elements
      });

      // --- TỰ ĐỘNG PHÂN TRANG (TRANG 2 & TIẾP THEO) NẾU CÒN ITEMS ---
      let remainingExpIdx = p1ExpCount;
      let remainingEduIdx = 0;
      let pageNum = 2;

      while ((remainingExpIdx < expItems.length || remainingEduIdx < eduItems.length) && pageNum <= maxPages) {
        const pElements = [];
        let pY = 50;

        if (remainingExpIdx < expItems.length) {
          pElements.push({
            id: `el-p${pageNum}-sec-exp-title`, type: 'text', x: 50, y: pY, width: 694, height: 22,
            fontFamily: 'Inter, sans-serif', fontSize: 13, fontWeight: 'bold', color: '#0f172a',
            text: 'KINH NGHIỆM LÀM VIỆC (TIẾP THEO)'
          });
          pY += 30;

          // Trang sau chứa tối đa 3 kinh nghiệm
          const takeCount = Math.min(expItems.length - remainingExpIdx, 3);
          for (let k = 0; k < takeCount; k++) {
            const idx = remainingExpIdx + k;
            pElements.push({
              id: `el-exp-${idx}-role`, type: 'text', x: 50, y: pY, width: 480, height: 22,
              fontFamily: 'Inter, sans-serif', fontSize: 12, fontWeight: 'bold', color: '#1e293b',
              binding: { target: `sections.experience.items.${idx}.role`, mode: 'two-way' }
            });
            pElements.push({
              id: `el-exp-${idx}-time`, type: 'text', x: 540, y: pY, width: 204, height: 22,
              fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: '600', color: '#64748b', textAlign: 'right',
              binding: { target: `sections.experience.items.${idx}.time`, mode: 'two-way' }
            });
            pElements.push({
              id: `el-exp-${idx}-company`, type: 'text', x: 50, y: pY + 22, width: 694, height: 18,
              fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: '600', color: '#2563eb',
              binding: { target: `sections.experience.items.${idx}.company`, mode: 'two-way' }
            });
            pElements.push({
              id: `el-exp-${idx}-desc`, type: 'text', x: 50, y: pY + 42, width: 694, height: 60,
              fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: 'normal', color: '#334155', lineHeight: 1.5,
              binding: { target: `sections.experience.items.${idx}.desc`, mode: 'two-way' }
            });
            pY += 115;
          }
          remainingExpIdx += takeCount;
        }

        // Bố trí Học vấn
        if (remainingEduIdx < eduItems.length && pY < 850) {
          pElements.push({
            id: `el-p${pageNum}-divider-edu`, type: 'shape', shapeType: 'line', x: 50, y: pY, width: 694, height: 1,
            stroke: '#e2e8f0', strokeWidth: 1, zIndex: 1
          });
          pY += 15;
          pElements.push({
            id: `el-p${pageNum}-sec-edu-title`, type: 'text', x: 50, y: pY, width: 694, height: 22,
            fontFamily: 'Inter, sans-serif', fontSize: 13, fontWeight: 'bold', color: '#0f172a',
            text: 'HỌC VẤN & BẰNG CẤP'
          });
          pY += 30;

          const takeEdu = Math.min(eduItems.length - remainingEduIdx, 2);
          for (let m = 0; m < takeEdu; m++) {
            const edIdx = remainingEduIdx + m;
            pElements.push({
              id: `el-edu-${edIdx}-school`, type: 'text', x: 50, y: pY, width: 480, height: 22,
              fontFamily: 'Inter, sans-serif', fontSize: 12, fontWeight: 'bold', color: '#1e293b',
              binding: { target: `sections.education.items.${edIdx}.school`, mode: 'two-way' }
            });
            pElements.push({
              id: `el-edu-${edIdx}-time`, type: 'text', x: 540, y: pY, width: 204, height: 22,
              fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: '600', color: '#64748b', textAlign: 'right',
              binding: { target: `sections.education.items.${edIdx}.time`, mode: 'two-way' }
            });
            pElements.push({
              id: `el-edu-${edIdx}-degree`, type: 'text', x: 50, y: pY + 22, width: 694, height: 35,
              fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: 'normal', color: '#334155',
              binding: { target: `sections.education.items.${edIdx}.major`, mode: 'two-way' }
            });
            pY += 65;
          }
          remainingEduIdx += takeEdu;
        }

        pages.push({
          id: `page-${pageNum}`, pageIndex: pageNum, background: '#ffffff', isLocked: false, elements: pElements
        });
        pageNum++;
      }

      // Thu thập toàn bộ các mục còn dư (chưa được vẽ lên canvas) từ tất cả các section hiển thị (SMARTCV-51)
      const unplacedItems = collectRemainingUnplacedItems(sections, remainingExpIdx, remainingEduIdx, p1SkillCount);
      return { pages: pages, unplacedItems: unplacedItems };
    }
  };

  // =========================================================================
  // 2. TEMPLATE: PROFESSIONAL TWO-COLUMN (Sidebar Trái 240px + Cột Phải 554px)
  // =========================================================================
  const templateProfessionalTwoColumn = {
    key: 'professional-two-column',
    name: 'Professional Two-Column',
    category: 'Corporate',
    description: 'Bố cục hai cột cân đối: Sidebar trái thanh lịch chứa ảnh, liên hệ và kỹ năng; Cột phải rộng rãi cho kinh nghiệm và học vấn.',
    thumbnailSvg: `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 120 170" width="120" height="170" style="background:#ffffff;border:1px solid #e2e8f0;border-radius:4px;">
      <rect x="0" y="0" width="38" height="170" fill="#f8fafc"/>
      <line x1="38" y1="0" x2="38" y2="170" stroke="#e2e8f0" stroke-width="1"/>
      <circle cx="19" cy="22" r="11" fill="#e2e8f0"/>
      <rect x="6" y="40" width="26" height="3" rx="1" fill="#0f172a"/>
      <rect x="6" y="46" width="26" height="2" rx="0.5" fill="#64748b"/>
      <rect x="6" y="50" width="26" height="2" rx="0.5" fill="#64748b"/>
      <line x1="6" y1="58" x2="32" y2="58" stroke="#cbd5e1" stroke-width="0.8"/>
      <rect x="6" y="63" width="20" height="3" rx="1" fill="#0f172a"/>
      <rect x="6" y="69" width="26" height="4" rx="1" fill="#eff6ff"/>
      <rect x="6" y="75" width="26" height="4" rx="1" fill="#eff6ff"/>
      <rect x="46" y="15" width="60" height="7" rx="1.5" fill="#0f172a"/>
      <rect x="46" y="25" width="40" height="4" rx="1" fill="#2563eb"/>
      <line x1="46" y1="34" x2="114" y2="34" stroke="#2563eb" stroke-width="1"/>
      <rect x="46" y="40" width="68" height="14" rx="1" fill="#f1f5f9"/>
      <rect x="46" y="60" width="40" height="4" rx="1" fill="#0f172a"/>
      <rect x="46" y="67" width="68" height="25" rx="1" fill="#f8fafc"/>
      <rect x="46" y="98" width="40" height="4" rx="1" fill="#0f172a"/>
      <rect x="46" y="105" width="68" height="25" rx="1" fill="#f8fafc"/>
    </svg>`,

    generateLayout: function (general, sections, maxPages = 3) {
      general = general || {};
      sections = sections || [];
      const expItems = getSectionItems(sections, 'experience');
      const eduItems = getSectionItems(sections, 'education');
      const skillItems = getSectionItems(sections, 'skills');

      const pages = [];

      // --- TRANG 1 ---
      const p1Elements = [
        // Dải nền Sidebar Trái
        {
          id: 'el-sidebar-bg', type: 'shape', shapeType: 'rectangle', x: 0, y: 0, width: 240, height: A4_HEIGHT,
          fill: '#f8fafc', stroke: '#e2e8f0', strokeWidth: 1, zIndex: 1, isLocked: true
        },
        // Avatar tròn giữ chỗ
        {
          id: 'el-avatar', type: 'shape', shapeType: 'rectangle', x: 60, y: 40, width: 120, height: 120,
          fill: '#e2e8f0', stroke: '#cbd5e1', strokeWidth: 2, borderRadius: 60, zIndex: 2
        },
        // Tiêu đề Sidebar: LIÊN HỆ
        {
          id: 'el-side-contact-title', type: 'text', x: 25, y: 180, width: 190, height: 22,
          fontFamily: 'Inter, sans-serif', fontSize: 12, fontWeight: 'bold', color: '#0f172a',
          text: 'THÔNG TIN LIÊN HỆ', zIndex: 2
        },
        {
          id: 'el-side-divider-1', type: 'shape', shapeType: 'line', x: 25, y: 205, width: 190, height: 1,
          stroke: '#cbd5e1', strokeWidth: 1, zIndex: 2
        },
        {
          id: 'el-contact-email', type: 'text', x: 25, y: 215, width: 190, height: 24,
          fontFamily: 'Inter, sans-serif', fontSize: 10, fontWeight: 'normal', color: '#334155', zIndex: 2,
          binding: { target: 'general.email', mode: 'two-way' }
        },
        {
          id: 'el-contact-phone', type: 'text', x: 25, y: 245, width: 190, height: 24,
          fontFamily: 'Inter, sans-serif', fontSize: 10, fontWeight: 'normal', color: '#334155', zIndex: 2,
          binding: { target: 'general.phone', mode: 'two-way' }
        },
        {
          id: 'el-contact-address', type: 'text', x: 25, y: 275, width: 190, height: 35,
          fontFamily: 'Inter, sans-serif', fontSize: 10, fontWeight: 'normal', color: '#334155', zIndex: 2,
          binding: { target: 'general.address', mode: 'two-way' }
        }
      ];

      // Kỹ năng trong Sidebar
      const p1SkillCount = Math.min(skillItems.length, 7);
      if (skillItems.length > 0) {
        p1Elements.push(
          {
            id: 'el-side-skills-title', type: 'text', x: 25, y: 330, width: 190, height: 22,
            fontFamily: 'Inter, sans-serif', fontSize: 12, fontWeight: 'bold', color: '#0f172a',
            text: 'KỸ NĂNG CHUYÊN MÔN', zIndex: 2
          },
          {
            id: 'el-side-divider-2', type: 'shape', shapeType: 'line', x: 25, y: 355, width: 190, height: 1,
            stroke: '#cbd5e1', strokeWidth: 1, zIndex: 2
          }
        );
        let sY = 370;
        for (let s = 0; s < p1SkillCount; s++) {
          p1Elements.push({
            id: `el-side-skill-${s}`, type: 'text', x: 25, y: sY, width: 190, height: 20,
            fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: '600', color: '#1e293b', zIndex: 2,
            binding: { target: `sections.skills.items.${s}.name`, mode: 'two-way' }
          });
          sY += 26;
        }
      }

      // --- CỘT PHẢI TRANG 1 ---
      p1Elements.push(
        {
          id: 'el-fullname', type: 'text', x: 275, y: 40, width: 470, height: 38,
          fontFamily: 'Inter, sans-serif', fontSize: 26, fontWeight: 'bold', color: '#0f172a',
          binding: { target: 'general.fullName', mode: 'two-way' }
        },
        {
          id: 'el-jobtitle', type: 'text', x: 275, y: 82, width: 470, height: 26,
          fontFamily: 'Inter, sans-serif', fontSize: 14, fontWeight: '600', color: '#2563eb',
          binding: { target: 'general.jobTitle', mode: 'two-way' }
        },
        {
          id: 'el-main-divider-top', type: 'shape', shapeType: 'line', x: 275, y: 115, width: 470, height: 2,
          stroke: '#2563eb', strokeWidth: 2, zIndex: 1
        },
        // Tóm tắt mục tiêu
        {
          id: 'el-sec-summary-title', type: 'text', x: 275, y: 130, width: 470, height: 22,
          fontFamily: 'Inter, sans-serif', fontSize: 13, fontWeight: 'bold', color: '#0f172a',
          text: 'MỤC TIÊU NGHỀ NGHIỆP'
        },
        {
          id: 'el-summary-body', type: 'text', x: 275, y: 155, width: 470, height: 60,
          fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: 'normal', color: '#334155', lineHeight: 1.6,
          binding: { target: 'general.summary', mode: 'two-way' }
        }
      );

      // Kinh nghiệm làm việc cột phải
      let mainY = 230;
      const p1ExpCount = Math.min(expItems.length, 3);
      if (expItems.length > 0) {
        p1Elements.push(
          {
            id: 'el-sec-exp-title', type: 'text', x: 275, y: mainY, width: 470, height: 22,
            fontFamily: 'Inter, sans-serif', fontSize: 13, fontWeight: 'bold', color: '#0f172a',
            text: 'KINH NGHIỆM LÀM VIỆC'
          },
          {
            id: 'el-exp-divider', type: 'shape', shapeType: 'line', x: 275, y: mainY + 25, width: 470, height: 1,
            stroke: '#e2e8f0', strokeWidth: 1, zIndex: 1
          }
        );
        mainY += 40;
        for (let i = 0; i < p1ExpCount; i++) {
          p1Elements.push({
            id: `el-exp-${i}-role`, type: 'text', x: 275, y: mainY, width: 330, height: 22,
            fontFamily: 'Inter, sans-serif', fontSize: 12, fontWeight: 'bold', color: '#1e293b',
            binding: { target: `sections.experience.items.${i}.role`, mode: 'two-way' }
          });
          p1Elements.push({
            id: `el-exp-${i}-time`, type: 'text', x: 610, y: mainY, width: 135, height: 22,
            fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: '600', color: '#64748b', textAlign: 'right',
            binding: { target: `sections.experience.items.${i}.time`, mode: 'two-way' }
          });
          p1Elements.push({
            id: `el-exp-${i}-company`, type: 'text', x: 275, y: mainY + 22, width: 470, height: 18,
            fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: '600', color: '#2563eb',
            binding: { target: `sections.experience.items.${i}.company`, mode: 'two-way' }
          });
          p1Elements.push({
            id: `el-exp-${i}-desc`, type: 'text', x: 275, y: mainY + 42, width: 470, height: 65,
            fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: 'normal', color: '#334155', lineHeight: 1.5,
            binding: { target: `sections.experience.items.${i}.desc`, mode: 'two-way' }
          });
          mainY += 120;
        }
      }

      pages.push({
        id: 'page-1', pageIndex: 1, background: '#ffffff', isLocked: false, elements: p1Elements
      });

      // --- TRANG 2 NẾU CÒN ITEMS ---
      let remExpIdx = p1ExpCount;
      let remEduIdx = 0;
      let pNum = 2;

      while ((remExpIdx < expItems.length || remEduIdx < eduItems.length) && pNum <= maxPages) {
        const pElements = [
          // Giữ dải Sidebar Trái nhất quán phong cách
          {
            id: `el-p${pNum}-sidebar-bg`, type: 'shape', shapeType: 'rectangle', x: 0, y: 0, width: 240, height: A4_HEIGHT,
            fill: '#f8fafc', stroke: '#e2e8f0', strokeWidth: 1, zIndex: 1, isLocked: true
          }
        ];
        let colY = 40;

        if (remExpIdx < expItems.length) {
          pElements.push({
            id: `el-p${pNum}-sec-exp-title`, type: 'text', x: 275, y: colY, width: 470, height: 22,
            fontFamily: 'Inter, sans-serif', fontSize: 13, fontWeight: 'bold', color: '#0f172a',
            text: 'KINH NGHIỆM LÀM VIỆC (TIẾP THEO)'
          });
          colY += 30;

          const take = Math.min(expItems.length - remExpIdx, 3);
          for (let k = 0; k < take; k++) {
            const idx = remExpIdx + k;
            pElements.push({
              id: `el-exp-${idx}-role`, type: 'text', x: 275, y: colY, width: 330, height: 22,
              fontFamily: 'Inter, sans-serif', fontSize: 12, fontWeight: 'bold', color: '#1e293b',
              binding: { target: `sections.experience.items.${idx}.role`, mode: 'two-way' }
            });
            pElements.push({
              id: `el-exp-${idx}-time`, type: 'text', x: 610, y: colY, width: 135, height: 22,
              fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: '600', color: '#64748b', textAlign: 'right',
              binding: { target: `sections.experience.items.${idx}.time`, mode: 'two-way' }
            });
            pElements.push({
              id: `el-exp-${idx}-company`, type: 'text', x: 275, y: colY + 22, width: 470, height: 18,
              fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: '600', color: '#2563eb',
              binding: { target: `sections.experience.items.${idx}.company`, mode: 'two-way' }
            });
            pElements.push({
              id: `el-exp-${idx}-desc`, type: 'text', x: 275, y: colY + 42, width: 470, height: 65,
              fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: 'normal', color: '#334155', lineHeight: 1.5,
              binding: { target: `sections.experience.items.${idx}.desc`, mode: 'two-way' }
            });
            colY += 120;
          }
          remExpIdx += take;
        }

        // Học vấn cột phải
        if (remEduIdx < eduItems.length && colY < 850) {
          pElements.push({
            id: `el-p${pNum}-divider-edu`, type: 'shape', shapeType: 'line', x: 275, y: colY, width: 470, height: 1,
            stroke: '#e2e8f0', strokeWidth: 1, zIndex: 1
          });
          colY += 15;
          pElements.push({
            id: `el-p${pNum}-sec-edu-title`, type: 'text', x: 275, y: colY, width: 470, height: 22,
            fontFamily: 'Inter, sans-serif', fontSize: 13, fontWeight: 'bold', color: '#0f172a',
            text: 'QUÁ TRÌNH HỌC VẤN'
          });
          colY += 30;

          const takeEdu = Math.min(eduItems.length - remEduIdx, 2);
          for (let m = 0; m < takeEdu; m++) {
            const edIdx = remEduIdx + m;
            pElements.push({
              id: `el-edu-${edIdx}-school`, type: 'text', x: 275, y: colY, width: 330, height: 22,
              fontFamily: 'Inter, sans-serif', fontSize: 12, fontWeight: 'bold', color: '#1e293b',
              binding: { target: `sections.education.items.${edIdx}.school`, mode: 'two-way' }
            });
            pElements.push({
              id: `el-edu-${edIdx}-time`, type: 'text', x: 610, y: colY, width: 135, height: 22,
              fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: '600', color: '#64748b', textAlign: 'right',
              binding: { target: `sections.education.items.${edIdx}.time`, mode: 'two-way' }
            });
            pElements.push({
              id: `el-edu-${edIdx}-degree`, type: 'text', x: 275, y: colY + 22, width: 470, height: 35,
              fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: 'normal', color: '#334155',
              binding: { target: `sections.education.items.${edIdx}.major`, mode: 'two-way' }
            });
            colY += 65;
          }
          remEduIdx += takeEdu;
        }

        pages.push({
          id: `page-${pNum}`, pageIndex: pNum, background: '#ffffff', isLocked: false, elements: pElements
        });
        pNum++;
      }

      // Thu thập toàn bộ các mục còn dư (chưa được vẽ lên canvas) từ tất cả các section hiển thị (SMARTCV-51)
      const unplacedItems = collectRemainingUnplacedItems(sections, remExpIdx, remEduIdx, p1SkillCount);
      return { pages: pages, unplacedItems: unplacedItems };
    }
  };

  // =========================================================================
  // 3. TEMPLATE: CREATIVE TIMELINE (Trục Dọc Sáng Tạo Cho Tech / Design)
  // =========================================================================
  const templateCreativeTimeline = {
    key: 'creative-timeline',
    name: 'Creative Timeline',
    category: 'Creative',
    description: 'Phong cách sáng tạo hiện đại với dải banner trên cùng và trục dọc timeline kết nối các mốc dự án, kinh nghiệm.',
    thumbnailSvg: `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 120 170" width="120" height="170" style="background:#ffffff;border:1px solid #e2e8f0;border-radius:4px;">
      <rect x="0" y="0" width="120" height="42" fill="#1e293b"/>
      <circle cx="24" cy="21" r="12" fill="#3b82f6"/>
      <rect x="42" y="14" width="65" height="6" rx="1.5" fill="#ffffff"/>
      <rect x="42" y="23" width="45" height="3" rx="1" fill="#93c5fd"/>
      <line x1="24" y1="52" x2="24" y2="160" stroke="#3b82f6" stroke-width="1.5"/>
      <circle cx="24" cy="62" r="3" fill="#3b82f6"/>
      <rect x="34" y="58" width="75" height="4" rx="1" fill="#0f172a"/>
      <rect x="34" y="65" width="75" height="16" rx="1" fill="#f8fafc"/>
      <circle cx="24" cy="98" r="3" fill="#3b82f6"/>
      <rect x="34" y="94" width="75" height="4" rx="1" fill="#0f172a"/>
      <rect x="34" y="101" width="75" height="16" rx="1" fill="#f8fafc"/>
      <circle cx="24" cy="134" r="3" fill="#3b82f6"/>
      <rect x="34" y="130" width="75" height="4" rx="1" fill="#0f172a"/>
      <rect x="34" y="137" width="22" height="6" rx="2" fill="#eff6ff"/>
      <rect x="60" y="137" width="22" height="6" rx="2" fill="#eff6ff"/>
    </svg>`,

    generateLayout: function (general, sections, maxPages = 3) {
      general = general || {};
      sections = sections || [];
      const expItems = getSectionItems(sections, 'experience');
      const eduItems = getSectionItems(sections, 'education');
      const skillItems = getSectionItems(sections, 'skills');

      const pages = [];

      // Banner Header màu xanh navy #1e293b
      const p1Elements = [
        {
          id: 'el-banner-bg', type: 'shape', shapeType: 'rectangle', x: 0, y: 0, width: A4_WIDTH, height: 140,
          fill: '#1e293b', stroke: '#0f172a', strokeWidth: 1, zIndex: 1, isLocked: true
        },
        {
          id: 'el-avatar', type: 'shape', shapeType: 'rectangle', x: 50, y: 25, width: 90, height: 90,
          fill: '#3b82f6', stroke: '#ffffff', strokeWidth: 3, borderRadius: 45, zIndex: 2
        },
        {
          id: 'el-fullname', type: 'text', x: 165, y: 35, width: 570, height: 38,
          fontFamily: 'Inter, sans-serif', fontSize: 26, fontWeight: 'bold', color: '#ffffff', zIndex: 2,
          binding: { target: 'general.fullName', mode: 'two-way' }
        },
        {
          id: 'el-jobtitle', type: 'text', x: 165, y: 75, width: 570, height: 24,
          fontFamily: 'Inter, sans-serif', fontSize: 14, fontWeight: '600', color: '#93c5fd', zIndex: 2,
          binding: { target: 'general.jobTitle', mode: 'two-way' }
        },
        {
          id: 'el-contact-line', type: 'text', x: 165, y: 102, width: 570, height: 20,
          fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: 'normal', color: '#cbd5e1', zIndex: 2,
          binding: { target: 'general.email', mode: 'two-way' }
        },
        // Tóm tắt mục tiêu
        {
          id: 'el-sec-summary-title', type: 'text', x: 50, y: 160, width: 694, height: 22,
          fontFamily: 'Inter, sans-serif', fontSize: 13, fontWeight: 'bold', color: '#0f172a',
          text: 'TỔNG QUAN HỒ SƠ'
        },
        {
          id: 'el-summary-body', type: 'text', x: 50, y: 185, width: 694, height: 50,
          fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: 'normal', color: '#334155', lineHeight: 1.6,
          binding: { target: 'general.summary', mode: 'two-way' }
        },
        // Trục dọc Timeline (Line + Title)
        {
          id: 'el-sec-exp-title', type: 'text', x: 50, y: 250, width: 694, height: 22,
          fontFamily: 'Inter, sans-serif', fontSize: 13, fontWeight: 'bold', color: '#0f172a',
          text: 'HÀNH TRÌNH SỰ NGHIỆP'
        },
        // Đường trục dọc màu xanh
        {
          id: 'el-timeline-axis', type: 'shape', shapeType: 'line', x: 75, y: 285, width: 1, height: 520,
          stroke: '#3b82f6', strokeWidth: 2, zIndex: 1, isLocked: true
        }
      ];

      let tY = 250;
      const p1ExpCount = Math.min(expItems.length, 3);
      if (expItems.length > 0) {
        p1Elements.push(
          // Trục dọc Timeline (Line + Title)
          {
            id: 'el-sec-exp-title', type: 'text', x: 50, y: tY, width: 694, height: 22,
            fontFamily: 'Inter, sans-serif', fontSize: 13, fontWeight: 'bold', color: '#0f172a',
            text: 'HÀNH TRÌNH SỰ NGHIỆP'
          },
          // Đường trục dọc màu xanh
          {
            id: 'el-timeline-axis', type: 'shape', shapeType: 'line', x: 75, y: tY + 35, width: 1, height: p1ExpCount * 125,
            stroke: '#3b82f6', strokeWidth: 2, zIndex: 1, isLocked: true
          }
        );
        tY += 35;

        for (let i = 0; i < p1ExpCount; i++) {
          // Điểm neo tròn trên trục timeline
          p1Elements.push({
            id: `el-dot-${i}`, type: 'shape', shapeType: 'rectangle', x: 69, y: tY + 4, width: 13, height: 13,
            fill: '#3b82f6', stroke: '#ffffff', strokeWidth: 2, borderRadius: 7, zIndex: 3
          });
          p1Elements.push({
            id: `el-exp-${i}-role`, type: 'text', x: 95, y: tY, width: 440, height: 22,
            fontFamily: 'Inter, sans-serif', fontSize: 12, fontWeight: 'bold', color: '#1e293b',
            binding: { target: `sections.experience.items.${i}.role`, mode: 'two-way' }
          });
          p1Elements.push({
            id: `el-exp-${i}-time`, type: 'text', x: 545, y: tY, width: 195, height: 22,
            fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: '600', color: '#3b82f6', textAlign: 'right',
            binding: { target: `sections.experience.items.${i}.time`, mode: 'two-way' }
          });
          p1Elements.push({
            id: `el-exp-${i}-company`, type: 'text', x: 95, y: tY + 22, width: 645, height: 18,
            fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: '600', color: '#64748b',
            binding: { target: `sections.experience.items.${i}.company`, mode: 'two-way' }
          });
          p1Elements.push({
            id: `el-exp-${i}-desc`, type: 'text', x: 95, y: tY + 42, width: 645, height: 60,
            fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: 'normal', color: '#334155', lineHeight: 1.5,
            binding: { target: `sections.experience.items.${i}.desc`, mode: 'two-way' }
          });
          tY += 125;
        }
      }

      // Kỹ năng chuyên môn
      const p1SkillCount = Math.min(skillItems.length, 6);
      if (skillItems.length > 0) {
        p1Elements.push({
          id: 'el-sec-skills-title', type: 'text', x: 50, y: tY + 10, width: 694, height: 22,
          fontFamily: 'Inter, sans-serif', fontSize: 13, fontWeight: 'bold', color: '#0f172a',
          text: 'CÔNG NGHỆ & KỸ NĂNG CHỦ ĐẠO'
        });
        tY += 38;
        let sX = 50;
        for (let s = 0; s < p1SkillCount; s++) {
          p1Elements.push({
            id: `el-skill-badge-${s}`, type: 'shape', shapeType: 'rectangle', x: sX, y: tY, width: 105, height: 28,
            fill: '#f0fdf4', stroke: '#bbf7d0', strokeWidth: 1, borderRadius: 5, zIndex: 2
          });
          p1Elements.push({
            id: `el-skill-text-${s}`, type: 'text', x: sX + 6, y: tY + 6, width: 93, height: 18,
            fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: '600', color: '#166534', textAlign: 'center', zIndex: 3,
            binding: { target: `sections.skills.items.${s}.name`, mode: 'two-way' }
          });
          sX += 115;
        }
      }

      pages.push({
        id: 'page-1', pageIndex: 1, background: '#ffffff', isLocked: false, elements: p1Elements
      });

      // Phân trang tự động nếu còn mục
      let remExpIdx = p1ExpCount;
      let remEduIdx = 0;
      let pNum = 2;

      while ((remExpIdx < expItems.length || remEduIdx < eduItems.length) && pNum <= maxPages) {
        const pElements = [
          {
            id: `el-p${pNum}-timeline-axis`, type: 'shape', shapeType: 'line', x: 75, y: 50, width: 1, height: 750,
            stroke: '#3b82f6', strokeWidth: 2, zIndex: 1, isLocked: true
          }
        ];
        let pY = 50;

        if (remExpIdx < expItems.length) {
          pElements.push({
            id: `el-p${pNum}-sec-exp-title`, type: 'text', x: 95, y: pY, width: 645, height: 22,
            fontFamily: 'Inter, sans-serif', fontSize: 13, fontWeight: 'bold', color: '#0f172a',
            text: 'HÀNH TRÌNH SỰ NGHIỆP (TIẾP THEO)'
          });
          pY += 30;

          const take = Math.min(expItems.length - remExpIdx, 3);
          for (let k = 0; k < take; k++) {
            const idx = remExpIdx + k;
            pElements.push({
              id: `el-dot-${idx}`, type: 'shape', shapeType: 'rectangle', x: 69, y: pY + 4, width: 13, height: 13,
              fill: '#3b82f6', stroke: '#ffffff', strokeWidth: 2, borderRadius: 7, zIndex: 3
            });
            pElements.push({
              id: `el-exp-${idx}-role`, type: 'text', x: 95, y: pY, width: 440, height: 22,
              fontFamily: 'Inter, sans-serif', fontSize: 12, fontWeight: 'bold', color: '#1e293b',
              binding: { target: `sections.experience.items.${idx}.role`, mode: 'two-way' }
            });
            pElements.push({
              id: `el-exp-${idx}-time`, type: 'text', x: 545, y: pY, width: 195, height: 22,
              fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: '600', color: '#3b82f6', textAlign: 'right',
              binding: { target: `sections.experience.items.${idx}.time`, mode: 'two-way' }
            });
            pElements.push({
              id: `el-exp-${idx}-company`, type: 'text', x: 95, y: pY + 22, width: 645, height: 18,
              fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: '600', color: '#64748b',
              binding: { target: `sections.experience.items.${idx}.company`, mode: 'two-way' }
            });
            pElements.push({
              id: `el-exp-${idx}-desc`, type: 'text', x: 95, y: pY + 42, width: 645, height: 60,
              fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: 'normal', color: '#334155', lineHeight: 1.5,
              binding: { target: `sections.experience.items.${idx}.desc`, mode: 'two-way' }
            });
            pY += 125;
          }
          remExpIdx += take;
        }

        if (remEduIdx < eduItems.length && pY < 850) {
          pElements.push({
            id: `el-p${pNum}-sec-edu-title`, type: 'text', x: 95, y: pY, width: 645, height: 22,
            fontFamily: 'Inter, sans-serif', fontSize: 13, fontWeight: 'bold', color: '#0f172a',
            text: 'HỌC VẤN & BẰNG CẤP'
          });
          pY += 30;
          const takeEdu = Math.min(eduItems.length - remEduIdx, 2);
          for (let m = 0; m < takeEdu; m++) {
            const edIdx = remEduIdx + m;
            pElements.push({
              id: `el-edu-dot-${edIdx}`, type: 'shape', shapeType: 'rectangle', x: 69, y: pY + 4, width: 13, height: 13,
              fill: '#10b981', stroke: '#ffffff', strokeWidth: 2, borderRadius: 7, zIndex: 3
            });
            pElements.push({
              id: `el-edu-${edIdx}-school`, type: 'text', x: 95, y: pY, width: 440, height: 22,
              fontFamily: 'Inter, sans-serif', fontSize: 12, fontWeight: 'bold', color: '#1e293b',
              binding: { target: `sections.education.items.${edIdx}.school`, mode: 'two-way' }
            });
            pElements.push({
              id: `el-edu-${edIdx}-time`, type: 'text', x: 545, y: pY, width: 195, height: 22,
              fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: '600', color: '#64748b', textAlign: 'right',
              binding: { target: `sections.education.items.${edIdx}.time`, mode: 'two-way' }
            });
            pElements.push({
              id: `el-edu-${edIdx}-degree`, type: 'text', x: 95, y: pY + 22, width: 645, height: 35,
              fontFamily: 'Inter, sans-serif', fontSize: 11, fontWeight: 'normal', color: '#334155',
              binding: { target: `sections.education.items.${edIdx}.major`, mode: 'two-way' }
            });
            pY += 65;
          }
          remEduIdx += takeEdu;
        }

        pages.push({
          id: `page-${pNum}`, pageIndex: pNum, background: '#ffffff', isLocked: false, elements: pElements
        });
        pNum++;
      }

      // Thu thập toàn bộ các mục còn dư (chưa được vẽ lên canvas) từ tất cả các section hiển thị (SMARTCV-51)
      const unplacedItems = collectRemainingUnplacedItems(sections, remExpIdx, remEduIdx, p1SkillCount);
      return { pages: pages, unplacedItems: unplacedItems };
    }
  };

  // Danh mục toàn bộ các mẫu chuẩn
  const TEMPLATES = [
    templateModernMinimalist,
    templateProfessionalTwoColumn,
    templateCreativeTimeline
  ];

  function getTemplate(key) {
    return TEMPLATES.find(t => t.key === key) || templateModernMinimalist;
  }

  function getAllTemplates() {
    return TEMPLATES;
  }

  return {
    A4_WIDTH: A4_WIDTH,
    A4_HEIGHT: A4_HEIGHT,
    getAllTemplates: getAllTemplates,
    getTemplate: getTemplate,
    getSectionItems: getSectionItems,
    collectRemainingUnplacedItems: collectRemainingUnplacedItems
  };
});
