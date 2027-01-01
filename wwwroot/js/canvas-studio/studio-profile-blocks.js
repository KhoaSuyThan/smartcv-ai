/**
 * SmartCV Canvas Studio - Module: studio-profile-blocks.js
 * Tab độc lập "Kho cá nhân" (cố định trên mọi CV, UI gọn theo phong cách tab "Thêm mục"):
 * - Tối đa 3 ảnh đại diện CV, chọn 1 ảnh ưu tiên dùng để tự động điền.
 * - 7 nút nhóm riêng (accordion) hiển thị đầy đủ dữ liệu ở cỡ gọn (không dùng dropdown).
 * - Khi cập nhật Profile hoặc 1 mục -> chọn "CV hiện tại" hoặc "Tất cả CV".
 */
(function (Studio) {
  'use strict';

  const CATEGORY_GROUPS = [
    {
      key: 'education', label: 'Học vấn', icon: 'fa-graduation-cap',
      titleLabel: 'Trường học', titlePh: 'VD: Trường Đại học Công nghệ TP.HCM (HUTECH)',
      showOrg: true, orgLabel: 'Chuyên ngành / Bằng cấp', orgPh: 'VD: Công nghệ Thông tin • Công nghệ Phần mềm',
      showTime: true, timeLabel: 'Thời gian', timePh: 'VD: 2022 - 2026',
      descLabel: 'GPA / Thành tích', descPh: 'VD: GPA: 3.38 / 4.0 • Tham gia HUTECH IT Open Day'
    },
    {
      key: 'experience', label: 'Kinh nghiệm', icon: 'fa-briefcase',
      titleLabel: 'Vị trí công việc', titlePh: 'VD: Thực tập sinh Backend .NET',
      showOrg: true, orgLabel: 'Công ty / Tổ chức', orgPh: 'VD: Công ty TNHH ABC',
      showTime: true, timeLabel: 'Thời gian', timePh: 'VD: 01/2025 - Hiện tại',
      descLabel: 'Mô tả công việc', descPh: '• Xây dựng REST API với ASP.NET Core...\n• Tối ưu truy vấn MariaDB...'
    },
    {
      key: 'project', label: 'Dự án', icon: 'fa-code-branch',
      titleLabel: 'Tên dự án', titlePh: 'VD: Smart AI-Powered CV Builder',
      showOrg: true, orgLabel: 'Vai trò / Công nghệ', orgPh: 'VD: Backend • ASP.NET Core, MariaDB',
      showTime: true, timeLabel: 'Thời gian', timePh: 'VD: 09/2025 - Hiện tại',
      descLabel: 'Mô tả & kết quả', descPh: '• Vai trò, số thành viên...\n• Kết quả đạt được...'
    },
    {
      key: 'certificate', label: 'Bằng cấp', icon: 'fa-certificate',
      titleLabel: 'Tên chứng chỉ / Bằng cấp', titlePh: 'VD: IELTS 6.5 / AWS Cloud Practitioner',
      showOrg: true, orgLabel: 'Tổ chức cấp', orgPh: 'VD: IDP / Amazon',
      showTime: true, timeLabel: 'Năm / Thời gian', timePh: 'VD: 2025',
      descLabel: 'Điểm số / Ghi chú', descPh: 'VD: Mã chứng chỉ hoặc điểm thành phần (tùy chọn)'
    },
    {
      key: 'award', label: 'Giải thưởng', icon: 'fa-trophy',
      titleLabel: 'Tên giải thưởng / Danh hiệu', titlePh: 'VD: Giải Nhì HUTECH IT Open Day',
      showOrg: true, orgLabel: 'Đơn vị trao', orgPh: 'VD: Khoa CNTT - HUTECH',
      showTime: true, timeLabel: 'Năm / Thời gian', timePh: 'VD: 2025',
      descLabel: 'Mô tả ngắn', descPh: 'VD: Top 5/80 đội thi (tùy chọn)'
    },
    {
      key: 'skill', label: 'Kỹ năng', icon: 'fa-bolt',
      titleLabel: 'Nhóm kỹ năng', titlePh: 'VD: Backend & Database',
      showOrg: false, orgLabel: '', orgPh: '',
      showTime: false, timeLabel: '', timePh: '',
      descLabel: 'Danh sách kỹ năng (mỗi ý 1 dòng)', descPh: '• C# / ASP.NET Core Web API\n• SQL Server / Entity Framework Core\n• Git / Docker'
    },
    {
      key: 'hobby', label: 'Sở thích', icon: 'fa-heart',
      titleLabel: 'Sở thích', titlePh: 'VD: Đọc sách công nghệ & Chạy bộ',
      showOrg: false, orgLabel: '', orgPh: '',
      showTime: false, timeLabel: '', timePh: '',
      descLabel: 'Mô tả ngắn (tùy chọn)', descPh: '• Tìm hiểu kiến trúc phần mềm mới\n• Tham gia CLB chạy bộ'
    }
  ];

  function getGroupSchema(key) {
    return CATEGORY_GROUPS.find(g => g.key === key) || CATEGORY_GROUPS[0];
  }

  // Chỉ auto-fill đè lên dữ liệu mẫu khi mở CV mới
  const SAMPLE_NAME_PATTERNS = [
    /^nguy[eễ]n v[aă]n a$/i,
    /^nguy[eễ]n v[oõ] l[eê] khoa$/i,
    /^tr[aầ]n th[iị] b$/i,
    /^h[oọ] v[aà] t[eê]n$/i,
    /^your name$/i,
    /^t[eê]n c[uủ]a b[aạ]n$/i
  ];
  const SAMPLE_EMAIL_PATTERNS = [/example\.com$/i, /email@domain/i, /your\.email@/i, /ten\.ban@/i, /nguyenvana@/i];
  const SAMPLE_PHONE_PATTERNS = [/^0?900\s*000\s*000$/, /^0?123\s*456\s*789$/, /^0?901\s*234\s*567$/, /^0?912\s*345\s*678$/, /^0?987\s*654\s*321$/];

  let cachedProfile = null;
  let cachedBlocks = [];
  // Mặc định đóng gọn tất cả các nhóm khi mới mở tab
  const openGroups = new Set();
  // Danh sách 7 thẻ ngành IT chuẩn đồng bộ hutech-it-open-day
  const DEFAULT_ROLE_TAGS = ['Backend', 'Frontend', 'Full-Stack', 'AI / Data', 'Mobile', 'QA / DevOps', 'Chung'];
  let activeRoleFilter = 'all';
  let saveModalInstance = null;
  let spbMode = 'single'; // single | batch

  function getAllRoleTagsOrdered() {
    return DEFAULT_ROLE_TAGS.slice();
  }

  function renderModalRoleTagsChips(selectedTags) {
    const listEl = document.getElementById('spbRoleTagsList');
    if (!listEl) return;
    const chosen = new Set(Array.isArray(selectedTags) ? selectedTags : getSelectedModalRoleTags());
    const chipTags = DEFAULT_ROLE_TAGS.filter(t => t !== 'Chung');
    listEl.innerHTML = chipTags.map(tag => {
      const checked = chosen.has(tag) ? 'checked' : '';
      return `<label class="spb-role-chip"><input type="checkbox" name="spbRoleTag" value="${escapeHtml(tag)}" ${checked} /><span>${escapeHtml(tag)}</span></label>`;
    }).join('');
  }

  function getBlockRoleTags(block) {
    if (!block) return [];
    if (Array.isArray(block.roleTags)) return block.roleTags.filter(Boolean);
    if (block.extraJson) {
      try {
        const parsed = JSON.parse(block.extraJson);
        if (Array.isArray(parsed?.roleTags)) return parsed.roleTags.filter(Boolean);
      } catch { /* ignore */ }
    }
    return [];
  }

  function matchesRoleFilter(block, filterKey) {
    if (!filterKey || filterKey === 'all') return true;
    const tags = getBlockRoleTags(block);
    if (filterKey === 'Chung') return tags.length === 0 || tags.includes('Chung');
    return tags.includes(filterKey);
  }

  function getSelectedModalRoleTags() {
    return Array.from(document.querySelectorAll('#spbRoleTagsWrap input[name="spbRoleTag"]:checked'))
      .map(cb => cb.value)
      .filter(Boolean);
  }

  function setSelectedModalRoleTags(tags) {
    renderModalRoleTagsChips(Array.isArray(tags) ? tags : []);
  }

  function getCsrfToken() {
    return document.querySelector('meta[name="csrf-token"]')?.getAttribute('content') || '';
  }

  function escapeHtml(raw) {
    return String(raw ?? '').replace(/[&<>"']/g, ch => ({
      '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
    }[ch]));
  }

  // Hệ thống thông báo Toast độc lập cho Kho cá nhân (fallback khi trang không có window.showScvToast)
  function ensureVaultToastHost() {
    let host = document.getElementById('pbVaultToastHost');
    if (!host) {
      host = document.createElement('div');
      host.id = 'pbVaultToastHost';
      host.className = 'pb-vault-toast-host';
      document.body.appendChild(host);
    }
    return host;
  }

  function showLocalVaultToast(msg, type) {
    const kind = type === 'error' || type === 'danger' ? 'error'
      : (type === 'warning' ? 'warning' : (type === 'success' ? 'success' : 'info'));
    const iconCls = kind === 'success' ? 'fa-circle-check'
      : (kind === 'warning' ? 'fa-triangle-exclamation'
        : (kind === 'error' ? 'fa-circle-xmark' : 'fa-circle-info'));

    const host = ensureVaultToastHost();
    const toast = document.createElement('div');
    toast.className = `pb-vault-toast is-${kind}`;
    toast.setAttribute('role', 'status');
    toast.innerHTML = `<i class="fa-solid ${iconCls}"></i><span>${escapeHtml(msg)}</span>`;
    host.appendChild(toast);

    requestAnimationFrame(() => toast.classList.add('show'));
    setTimeout(() => {
      toast.classList.remove('show');
      setTimeout(() => toast.remove(), 220);
    }, 3500);
  }

  function notify(msg, type) {
    if (typeof window.showScvToast === 'function') window.showScvToast(msg, type || 'info');
    else if (typeof window.scvShowToast === 'function') window.scvShowToast(msg, type === 'error' ? 'danger' : (type || 'info'));
    else if (typeof Studio.showToast === 'function') Studio.showToast(msg, type || 'info');
    else showLocalVaultToast(msg, type || 'info');
  }

  function normalizeText(raw) { return String(raw || '').replace(/\s+/g, ' ').trim(); }
  function isSampleName(txt) { const t = normalizeText(txt); return !t || SAMPLE_NAME_PATTERNS.some(re => re.test(t)); }
  function isSampleEmail(txt) { const t = normalizeText(txt).replace(/^[✉📧•·\s]+/, ''); return !t || SAMPLE_EMAIL_PATTERNS.some(re => re.test(t)); }
  function isSamplePhone(txt) { const t = normalizeText(txt).replace(/^[📞📱☎•·\s]+/, ''); return !t || SAMPLE_PHONE_PATTERNS.some(re => re.test(t)); }
  function looksLikeEmail(txt) { return /[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}/.test(String(txt || '')); }
  function looksLikePhone(txt) {
    const raw = normalizeText(txt).replace(/^[📞📱☎•·\s]+/, '');
    if (!raw || looksLikeEmail(raw)) return false;
    // Loại tuyệt đối chuỗi khoảng năm học / làm việc (VD: "2022 - 2026", "01/2025 - 06/2026")
    if (/\b(19|20)\d{2}\s*[-–—\/]\s*((19|20)\d{2}|hiện tại|nay|present)\b/i.test(raw)) return false;
    if (/^\d{1,2}\/\d{4}/.test(raw)) return false;
    if (!/^[+\d\s().\-]{9,18}$/.test(raw)) return false;
    const d = raw.replace(/\D/g, '');
    return d.length >= 9 && d.length <= 12;
  }

  function isLikelyAvatarElement(el) {
    if (!el || el.type !== 'image') return false;
    const id = String(el.id || '').toLowerCase();
    const grp = String(el.groupId || '').toLowerCase();
    const target = String(el.binding?.target || '').toLowerCase();
    const role = String(el.fieldKey || el.role || el.dataKey || '').toLowerCase();
    if (id.includes('avatar') || grp.includes('avatar') || target.includes('avatar') ||
        role.includes('avatar') || role.includes('photo') || role.includes('portrait')) return true;
    return Number(el.y || 0) < 340 && Math.abs(Number(el.width || 0) - Number(el.height || 0)) < 60 &&
      Number(el.width || 0) >= 60 && Number(el.width || 0) <= 240;
  }

  function isPlaceholderAvatarSrc(src) {
    const s = String(src || '').trim().toLowerCase();
    return !s || s.includes('placeholder') || s.includes('default-avatar') || s.includes('sample') || s.startsWith('data:image/svg');
  }

  function formatBlockBody(block) {
    const metaLine = [block.organization, block.timeRange].filter(Boolean).join('  •  ');
    return [metaLine, block.descriptionHtml].filter(Boolean).join('\n').trim();
  }

  function formatDisplayUrl(raw) {
    return String(raw || '').trim().replace(/^https?:\/\/(www\.)?/i, '').replace(/\/+$/, '');
  }

  function isSampleGithub(txt) {
    const t = normalizeText(txt).toLowerCase();
    return !t || /github\.com\/(nguyenvana|username|yourname|example)/i.test(t);
  }

  function isSampleAddress(txt) {
    const t = normalizeText(txt).toLowerCase();
    return !t || t === 'tp. hồ chí minh' || t === 'hà nội, việt nam' || t === 'quận 1, tp. hồ chí minh';
  }

  // Render tên/email/SĐT, các liên kết IT đã lưu và tối đa 3 ô ảnh đại diện tròn
  function renderBasicProfileCard() {
    const p = cachedProfile;
    const nameEl = document.getElementById('vaultProfileName');
    const emailEl = document.getElementById('vaultProfileEmail');
    const phoneEl = document.getElementById('vaultProfilePhone');
    const linksEl = document.getElementById('vaultProfileLinks');
    const slotsEl = document.getElementById('vaultAvatarSlots');

    if (nameEl) nameEl.textContent = p?.fullname || 'Chưa có họ tên';
    if (emailEl) emailEl.textContent = p?.email || '';
    if (phoneEl) phoneEl.textContent = p?.phone || '';
    if (linksEl) {
      const linkRows = [];
      if (p?.github) linkRows.push(`<div class="text-truncate text-dark"><i class="fa-brands fa-github fa-fw me-1"></i>${escapeHtml(formatDisplayUrl(p.github))}</div>`);
      if (p?.portfolio) linkRows.push(`<div class="text-truncate text-primary"><i class="fa-solid fa-globe fa-fw me-1"></i>${escapeHtml(formatDisplayUrl(p.portfolio))}</div>`);
      if (p?.linkedin) linkRows.push(`<div class="text-truncate text-primary"><i class="fa-brands fa-linkedin fa-fw me-1"></i>${escapeHtml(formatDisplayUrl(p.linkedin))}</div>`);
      if (p?.address) linkRows.push(`<div class="text-truncate text-secondary"><i class="fa-solid fa-location-dot fa-fw text-danger me-1"></i>${escapeHtml(p.address)}</div>`);
      linksEl.innerHTML = linkRows.length > 0
        ? linkRows.join('')
        : '<div class="text-muted fst-italic">Chưa gắn GitHub / Portfolio (bấm biểu tượng link để thêm)</div>';
    }
    if (!slotsEl) return;

    const avatars = Array.isArray(p?.avatars) ? p.avatars.slice(0, 3) : [];
    const htmlParts = avatars.map(a => `
      <div class="pb-avatar-slot has-img ${a.isDefault ? 'is-default' : ''}" data-avatar-id="${a.id}" title="${a.isDefault ? 'Ảnh ưu tiên' : 'Bấm để đặt ưu tiên'}">
        <img src="${escapeHtml(a.url)}" alt="Avatar" />
        ${a.isDefault ? '<span class="pb-avatar-star" title="Ảnh ưu tiên"><i class="fa-solid fa-star"></i></span>' : ''}
        <button type="button" class="pb-avatar-del" data-del-avatar-id="${a.id}" title="Xóa ảnh">&times;</button>
      </div>
    `);

    for (let i = avatars.length; i < 3; i++) {
      htmlParts.push(`
        <div class="pb-avatar-slot" data-upload-slot="1" title="Tải ảnh (${avatars.length}/3)">
          <i class="fa-solid fa-plus text-muted" style="font-size: 13px;"></i>
        </div>
      `);
    }
    slotsEl.innerHTML = htmlParts.join('');

    slotsEl.querySelectorAll('[data-upload-slot]').forEach(slot => {
      slot.addEventListener('click', () => document.getElementById('vaultAvatarFileInput')?.click());
    });

    slotsEl.querySelectorAll('[data-avatar-id]').forEach(slot => {
      slot.addEventListener('click', async (e) => {
        if (e.target.closest('[data-del-avatar-id]')) return;
        const id = Number(slot.dataset.avatarId);
        const resp = await fetch(`/api/profile-blocks/avatar/${id}/default`, {
          method: 'PUT',
          headers: { 'RequestVerificationToken': getCsrfToken() }
        });
        const data = await resp.json();
        if (resp.ok && data.success) {
          cachedProfile = { ...(cachedProfile || {}), avatarUrl: data.avatarUrl, avatars: data.avatars };
          renderBasicProfileCard();
          notify('Đã chọn ảnh ưu tiên.', 'success');
        }
      });
    });

    slotsEl.querySelectorAll('[data-del-avatar-id]').forEach(btn => {
      btn.addEventListener('click', async (e) => {
        e.stopPropagation();
        const id = Number(btn.dataset.delAvatarId);
        const resp = await fetch(`/api/profile-blocks/avatar/${id}`, {
          method: 'DELETE',
          headers: { 'RequestVerificationToken': getCsrfToken() }
        });
        const data = await resp.json();
        if (resp.ok && data.success) {
          cachedProfile = { ...(cachedProfile || {}), avatarUrl: data.avatarUrl, avatars: data.avatars };
          renderBasicProfileCard();
          notify('Đã xóa ảnh.', 'success');
        }
      });
    });
  }

  function applyBasicProfileToDocument(profile, forceOverwrite) {
    if (!profile || !Studio.appState?.documentData?.pages) return 0;

    const appState = Studio.appState;
    if (!appState.metadata) appState.metadata = {};
    // Nếu CV đã từng tự động điền thông tin cơ bản (và không phải thao tác bấm đồng bộ chủ động) -> giữ nguyên bố cục sinh viên đã sửa
    if (!forceOverwrite && appState.metadata.vaultContactAutoApplied) return 0;

    const pages = appState.documentData.pages;
    let changedCount = 0;

    // Nhận diện CV đã được sinh viên lưu dữ liệu thật trước đó (tránh mở lại CV cũ bị tự chèn lại link đã xóa)
    const alreadyCustomizedCv = !forceOverwrite &&
      !isSampleName(appState.generalData?.fullName || appState.generalData?.fullname) &&
      !isSampleEmail(appState.generalData?.email);

    if (!appState.generalData) appState.generalData = {};
    if (profile.fullname && (forceOverwrite || isSampleName(appState.generalData.fullName || appState.generalData.fullname))) {
      appState.generalData.fullName = profile.fullname; changedCount++;
    }
    if (profile.email && (forceOverwrite || isSampleEmail(appState.generalData.email))) {
      appState.generalData.email = profile.email; changedCount++;
    }
    if (profile.phone && (forceOverwrite || isSamplePhone(appState.generalData.phone))) {
      appState.generalData.phone = profile.phone; changedCount++;
    }
    if (profile.avatarUrl && (forceOverwrite || isPlaceholderAvatarSrc(appState.generalData.avatar))) {
      appState.generalData.avatar = profile.avatarUrl;
    }

    const firstPage = pages[0];
    if (!firstPage || !Array.isArray(firstPage.elements)) return changedCount;

    let nameCandidate = null, maxHeaderFontSize = 0;
    firstPage.elements.forEach(el => {
      if (el.type !== 'text') return;
      const target = String(el.binding?.target || '').toLowerCase();
      const key = String(el.fieldKey || el.role || '').toLowerCase();
      if (target === 'general.fullname' || key === 'fullname' || key === 'full_name' || key === 'name') nameCandidate = el;
      else if (!nameCandidate && Number(el.y || 0) < 280 && Number(el.fontSize || 0) >= 20 && Number(el.fontSize || 0) > maxHeaderFontSize) {
        maxHeaderFontSize = Number(el.fontSize || 0); nameCandidate = el;
      }
    });

    if (profile.fullname && nameCandidate && (forceOverwrite || isSampleName(nameCandidate.text)) && nameCandidate.text !== profile.fullname) {
      nameCandidate.text = profile.fullname; delete nameCandidate.runs; changedCount++;
    }

    let avatarUpdated = false;
    let githubFound = false, portfolioFound = false, linkedinFound = false;
    let lastContactEl = null;
    const cleanGh = formatDisplayUrl(profile.github);
    const cleanPf = formatDisplayUrl(profile.portfolio);
    const cleanLi = formatDisplayUrl(profile.linkedin);
    const cleanAddr = normalizeText(profile.address);

    firstPage.elements.forEach(el => {
      if (el.type === 'text') {
        const target = String(el.binding?.target || '').toLowerCase();
        // Bỏ qua hoàn toàn các ô thuộc phần nội dung (Học vấn/Kinh nghiệm/Dự án...) để không nhận nhầm mốc năm "2022 - 2026" thành SĐT
        if (target.startsWith('sections.') || el.sourceBlockId || el.sourceBlockRole) return;

        const key = String(el.fieldKey || el.role || '').toLowerCase();
        const rawText = String(el.text || '');
        const y = Number(el.y || 999);
        const isEmail = target === 'general.email' || key.includes('email') || (y < 360 && looksLikeEmail(rawText));
        const isPhone = !isEmail && (target === 'general.phone' || key.includes('phone') || key.includes('sdt') || (y < 360 && looksLikePhone(rawText)));
        const isAddr = target === 'general.address' || key.includes('address');
        const isGh = target === 'general.github' || key.includes('github') || (y < 420 && /(github|gitlab)\.com\//i.test(rawText));
        const isLi = target === 'general.linkedin' || key.includes('linkedin') || (y < 420 && /linkedin\.com\//i.test(rawText));
        const isPf = target === 'general.portfolio' || key.includes('portfolio');

        if (isEmail || isPhone || isAddr || isGh || isPf || isLi) {
          if (!lastContactEl || y >= Number(lastContactEl.y || 0)) lastContactEl = el;
        }

        if (profile.email && isEmail) {
          if ((forceOverwrite || isSampleEmail(rawText)) && el.text !== profile.email) { el.text = profile.email; delete el.runs; changedCount++; }
        } else if (profile.phone && isPhone) {
          if ((forceOverwrite || isSamplePhone(rawText)) && el.text !== profile.phone) { el.text = profile.phone; delete el.runs; changedCount++; }
        } else if (cleanAddr && isAddr) {
          if ((forceOverwrite || isSampleAddress(rawText)) && el.text !== cleanAddr) { el.text = cleanAddr; delete el.runs; changedCount++; }
        } else if (isGh) {
          githubFound = true;
          if (cleanGh && (forceOverwrite || isSampleGithub(rawText)) && el.text !== cleanGh) { el.text = cleanGh; delete el.runs; changedCount++; }
        } else if (isPf) {
          portfolioFound = true;
          if (cleanPf && (forceOverwrite || !normalizeText(rawText)) && el.text !== cleanPf) { el.text = cleanPf; delete el.runs; changedCount++; }
        } else if (isLi) {
          linkedinFound = true;
          if (cleanLi && (forceOverwrite || !normalizeText(rawText)) && el.text !== cleanLi) { el.text = cleanLi; delete el.runs; changedCount++; }
        }
      } else if (profile.avatarUrl && isLikelyAvatarElement(el)) {
        avatarUpdated = true;
        if ((forceOverwrite || isPlaceholderAvatarSrc(el.src)) && el.src !== profile.avatarUrl) {
          el.src = profile.avatarUrl; changedCount++;
        }
      }
    });

    // Thống nhất cả luồng tự động lẫn nút "CV hiện tại": CHỈ tự chèn mới GitHub (không tự chèn Portfolio/LinkedIn gây phình header).
    // Nếu mẫu CV đã có sẵn ô Portfolio/LinkedIn thì vòng lặp phía trên vẫn cập nhật bình thường.
    if (lastContactEl && !githubFound && cleanGh && (forceOverwrite || !alreadyCustomizedCv)) {
      const toInsert = [
        { id: 'el-contact-github', target: 'general.github', text: cleanGh, iconClass: 'fa-brands fa-github' }
      ];

      const baseX = Number(lastContactEl.x || 50);
      const baseY = Number(lastContactEl.y || 150);
      const baseW = Math.max(120, Math.min(Math.max(190, Number(lastContactEl.width || 220)), 760 - baseX));
      const stepY = 22;
      const newBottom = baseY + stepY * toInsert.length + 20;

      // Chỉ dịch phần tử bên dưới đúng phần thực sự bị chồng lấn (không cộng mù tạo lỗ trống thừa)
      const isHeaderContact = baseY <= 220;
      const belowCandidates = [];
      let minBelowY = Infinity;
      firstPage.elements.forEach(other => {
        if (other.isLocked || other.autoFlow === false) return;
        const oy = Number(other.y || 0);
        const ox = Number(other.x || 0);
        const ow = Number(other.width || 0);
        const oh = Number(other.height || 0);
        const idL = String(other.id || '').toLowerCase();
        const isFixedDecor = other.type === 'shape' && (
          oh > 400 || (oy + oh) >= 1105 || /(accent|decor|corner|footer|sidebar|bg)/i.test(idL)
        );
        if (isFixedDecor) return;
        const sameCol = isHeaderContact || (ox < baseX + baseW + 12 && (ox + ow) > baseX - 12);
        if (sameCol && oy > baseY + 6) {
          belowCandidates.push(other);
          if (oy < minBelowY) minBelowY = oy;
        }
      });

      const neededShift = minBelowY < Infinity ? Math.max(0, Math.ceil(newBottom + 12 - minBelowY)) : 0;
      if (neededShift > 0) {
        belowCandidates.forEach(other => {
          const oy = Number(other.y || 0);
          const oh = Number(other.height || 0);
          other.y = Math.min(1118 - Math.max(12, oh), oy + neededShift);
        });
      }

      const refIcon = firstPage.elements.find(e =>
        e.type === 'icon' && Math.abs(Number(e.y || 0) - baseY) <= 10 && Number(e.x || 0) < baseX && (baseX - Number(e.x || 0)) <= 40
      );

      toInsert.forEach((item, idx) => {
        const itemY = baseY + stepY * (idx + 1);
        if (refIcon) {
          firstPage.elements.push({
            id: `${item.id}-icon`,
            type: 'icon',
            x: refIcon.x,
            y: itemY + (Number(refIcon.y || 0) - baseY),
            width: refIcon.width || 14,
            height: refIcon.height || 14,
            zIndex: refIcon.zIndex || 3,
            iconClass: item.iconClass,
            color: refIcon.color || lastContactEl.color || '#2563eb',
            groupId: lastContactEl.groupId || 'grp-contact',
            autoFlow: true
          });
        }
        firstPage.elements.push({
          id: item.id,
          type: 'text',
          x: baseX,
          y: itemY,
          width: baseW,
          height: 20,
          zIndex: lastContactEl.zIndex || 3,
          rotation: 0,
          isLocked: false,
          isHidden: false,
          opacity: 100,
          groupId: lastContactEl.groupId || 'grp-contact',
          autoFlow: true,
          text: item.text,
          fontFamily: lastContactEl.fontFamily || 'Inter, sans-serif',
          fontSize: lastContactEl.fontSize || 11,
          fontWeight: 'normal',
          color: lastContactEl.color || '#334155',
          textAlign: lastContactEl.textAlign || 'left',
          binding: { target: item.target, mode: 'two-way' }
        });
      });
      changedCount += toInsert.length;
    }

    // Nếu CV chỉ còn khung el-avatar-ring (chưa có phần tử ảnh el-avatar) -> tự tạo ảnh lồng khít vào khung tròn
    if (profile.avatarUrl && !avatarUpdated) {
      const ring = firstPage.elements.find(el =>
        el.type === 'shape' &&
        (String(el.id || '').toLowerCase().includes('avatar') || String(el.groupId || '').toLowerCase().includes('avatar'))
      );
      if (ring) {
        const pad = 4;
        const ringW = Number(ring.width || 136);
        const ringH = Number(ring.height || 136);
        const ringRadius = Number(ring.style?.borderRadius ?? ring.borderRadius ?? Math.min(ringW, ringH) / 2);
        firstPage.elements.push({
          id: 'el-avatar',
          type: 'image',
          x: Number(ring.x || 0) + pad,
          y: Number(ring.y || 0) + pad,
          width: Math.max(40, ringW - pad * 2),
          height: Math.max(40, ringH - pad * 2),
          zIndex: Number(ring.zIndex || 2) + 2,
          rotation: 0,
          isLocked: false,
          isHidden: false,
          opacity: 100,
          groupId: ring.groupId || 'grp-avatar',
          autoFlow: true,
          src: profile.avatarUrl,
          objectFit: 'cover',
          borderRadius: Math.max(0, ringRadius - pad),
          binding: { target: 'general.avatar', mode: 'two-way' }
        });
        changedCount++;
      }
    }

    if (!forceOverwrite) {
      appState.metadata.vaultContactAutoApplied = true;
    }

    if (changedCount > 0) {
      if (typeof Studio.renderA4Pages === 'function') Studio.renderA4Pages();
      if (typeof Studio.markDocumentDirty === 'function') Studio.markDocumentDirty();
      else if (typeof Studio.scheduleAutoSave === 'function') Studio.scheduleAutoSave();
      if (typeof Studio.pushHistory === 'function') Studio.pushHistory();
    }
    return changedCount;
  }

  // Cập nhật các phần tử trên CV hiện tại theo sourceBlockId (phân biệt đúng vai trò title/time/org/desc)
  function updateBlockInCurrentDocument(block) {
    if (!block || !Studio.appState?.documentData?.pages) return 0;
    let updated = 0;

    Studio.appState.documentData.pages.forEach(page => {
      if (!Array.isArray(page.elements)) return;
      const matched = page.elements.filter(el => el.type === 'text' && Number(el.sourceBlockId || 0) === Number(block.id));
      if (!matched.length) return;

      const byRole = (r) => matched.find(el => el.sourceBlockRole === r);
      const titleEl = byRole('title') || matched[0];
      const timeEl = byRole('time');
      const orgEl = byRole('org');
      const descEl = byRole('desc');

      if (titleEl && titleEl.text !== block.title) { titleEl.text = block.title; delete titleEl.runs; updated++; }
      if (timeEl && timeEl.text !== (block.timeRange || '')) { timeEl.text = block.timeRange || ''; delete timeEl.runs; updated++; }
      if (orgEl && orgEl.text !== (block.organization || '')) { orgEl.text = block.organization || ''; delete orgEl.runs; updated++; }
      if (descEl && descEl.text !== (block.descriptionHtml || '')) { descEl.text = block.descriptionHtml || ''; delete descEl.runs; updated++; }
    });

    if (updated > 0) {
      if (typeof Studio.renderA4Pages === 'function') Studio.renderA4Pages();
      if (typeof Studio.measureAndReflowAllPages === 'function') Studio.measureAndReflowAllPages();
      if (typeof Studio.markDocumentDirty === 'function') Studio.markDocumentDirty();
      else if (typeof Studio.scheduleAutoSave === 'function') Studio.scheduleAutoSave();
      if (typeof Studio.pushHistory === 'function') Studio.pushHistory();
    }
    return updated;
  }

  async function syncToAllResumesApi(options) {
    try {
      const currentResumeId = Number(window.CANVAS_STUDIO_CONFIG?.resumeId || 0) || null;
      const payload = { ...(options || {}), currentResumeId };
      const resp = await fetch('/api/profile-blocks/sync-to-resumes', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': getCsrfToken() },
        body: JSON.stringify(payload)
      });
      const data = await resp.json();
      // Đồng bộ lại optimistic concurrency version của CV đang mở để tránh lỗi HTTP 409 ở lượt auto-save kế tiếp
      if (resp.ok && data.success && Number(data.currentResumeVersion) > 0 && Studio.appState) {
        Studio.appState.currentVersion = Number(data.currentResumeVersion);
        Studio.appState.activeSaveContext = null;
      }
      notify(data.message || (resp.ok ? 'Đã đồng bộ tất cả CV.' : 'Không đồng bộ được.'), resp.ok && data.success ? 'success' : 'error');
      return Boolean(resp.ok && data.success);
    } catch {
      notify('Lỗi kết nối.', 'error');
      return false;
    }
  }

  async function fetchBasicProfile(forceRefetch) {
    if (cachedProfile && !forceRefetch) return cachedProfile;
    try {
      const resp = await fetch('/api/profile-blocks/basic-profile', { cache: 'no-store' });
      if (!resp.ok) return null;
      const data = await resp.json();
      if (data && data.success) {
        cachedProfile = data;
        renderBasicProfileCard();
        return data;
      }
    } catch { /* ignore */ }
    return null;
  }

  async function fetchProfileBlocks() {
    try {
      const resp = await fetch('/api/profile-blocks', { cache: 'no-store' });
      if (!resp.ok) return;
      const data = await resp.json();
      if (data && data.success) {
        cachedBlocks = Array.isArray(data.items) ? data.items : [];
        renderProfileBlocksPanel();
      }
    } catch { /* ignore */ }
  }

  // Bảng nhận diện tiêu đề section tương ứng với từng nhóm trong Kho cá nhân (hỗ trợ cả section gộp)
  const SECTION_HEADING_PATTERNS = {
    education: [/học\s*vấn/i, /trình\s*độ/i, /\beducation\b/i],
    experience: [/kinh\s*nghiệm/i, /\bexperience\b/i, /\bwork\s*history\b/i],
    project: [/dự\s*án/i, /\bprojects?\b/i],
    certificate: [/chứng\s*chỉ/i, /bằng\s*cấp/i, /\bcertificat/i, /chứng\s*chỉ\s*[&và]+\s*giải\s*thưởng/i],
    award: [/giải\s*thưởng/i, /danh\s*hiệu/i, /thành\s*tích/i, /\bawards?\b/i, /chứng\s*chỉ\s*[&và]+\s*giải\s*thưởng/i],
    skill: [/kỹ\s*năng/i, /\bskills?\b/i],
    hobby: [/sở\s*thích/i, /\bhobb(y|ies)\b/i]
  };
  const ANY_SECTION_HEADING_RE = /^(mục\s*tiêu|tóm\s*tắt|giới\s*thiệu|summary|objective|học\s*vấn|trình\s*độ|education|kinh\s*nghiệm|experience|dự\s*án|projects?|kỹ\s*năng|skills?|chứng\s*chỉ|bằng\s*cấp|certifications?|giải\s*thưởng|awards?|sở\s*thích|hobbies|ngoại\s*ngữ|languages?|người\s*tham\s*chiếu|references?|hoạt\s*động|activities|liên\s*hệ|contact)\b/i;

  function isLikelyHeadingElement(el) {
    if (!el || el.type !== 'text') return false;
    const raw = String(el.text || '').trim();
    if (!raw || raw.length > 60 || raw.includes('\n')) return false;
    const isIdTitle = /sec-.*-title|section-title|left-.*-title|side-.*-title/i.test(String(el.id || ''));
    const isBold = String(el.fontWeight || '').toLowerCase() === 'bold' || Number(el.fontWeight) >= 700;
    const isUpper = raw === raw.toUpperCase() && raw.length >= 4;
    if (isIdTitle) return true;
    return (isBold || isUpper) && ANY_SECTION_HEADING_RE.test(raw);
  }

  function horizOverlapRatio(a, b) {
    const aL = a.x || 0, aR = aL + (a.width || 0);
    const bL = b.x || 0, bR = bL + (b.width || 0);
    const overlap = Math.max(0, Math.min(aR, bR) - Math.max(aL, bL));
    const minW = Math.max(1, Math.min(aR - aL, bR - bL));
    return overlap / minW;
  }

  // Tìm đúng vị trí section khớp trên trang A4 (tọa độ X, độ rộng cột, điểm Y chèn và các phần tử cần đẩy xuống cùng cột)
  function findSectionInsertPlan(page, categoryKey) {
    if (!page || !Array.isArray(page.elements)) return null;
    const patterns = SECTION_HEADING_PATTERNS[categoryKey] || [];
    if (!patterns.length) return null;

    const headingCandidates = page.elements.filter(isLikelyHeadingElement);
    const targetHeading = headingCandidates.find(el => {
      const txt = String(el.text || '').trim();
      return patterns.some(re => re.test(txt));
    });
    if (!targetHeading) return null;

    const colX = targetHeading.x || 48;
    const colW = Math.max(150, targetHeading.width || 240);
    const headBottom = (targetHeading.y || 0) + (targetHeading.height || 22);
    const colBox = { x: colX, width: colW };

    // Tìm heading tiếp theo nằm phía dưới trong cùng cột để khoanh vùng section
    const nextHeading = headingCandidates
      .filter(el => el.id !== targetHeading.id && (el.y || 0) > headBottom + 2 && horizOverlapRatio(el, colBox) >= 0.45)
      .sort((a, b) => (a.y || 0) - (b.y || 0))[0];
    const sectionEndY = nextHeading ? (nextHeading.y || 1123) : 1090;

    // Phần tử nội dung đang nằm trong section này (cùng cột, loại trừ hình/viền nền)
    const sectionContentEls = page.elements.filter(el => {
      if (el.id === targetHeading.id || el.locked) return false;
      const elY = el.y || 0;
      const elB = elY + (el.height || 0);
      if (el.type === 'shape' && elB >= 1095) return false;
      if (elY < headBottom - 2 || elY >= sectionEndY - 2) return false;
      return horizOverlapRatio(el, colBox) >= 0.35;
    });

    const maxSectionW = sectionContentEls.reduce((m, el) => Math.max(m, el.width || 0), colW);
    const effectiveW = Math.min(maxSectionW, 794 - colX - 36);
    const insertY = sectionContentEls.length > 0
      ? Math.max(...sectionContentEls.map(el => (el.y || 0) + (el.height || 0))) + 10
      : headBottom + 10;

    // Các phần tử nằm dưới ranh giới section trong cùng cột để tự đẩy xuống mượt mà
    const shiftTargets = nextHeading
      ? page.elements.filter(el => {
          if (el.locked) return false;
          if (el.type === 'shape' && ((el.y || 0) + (el.height || 0) >= 1095 || (el.height || 0) >= 500)) return false;
          return (el.y || 0) >= (nextHeading.y || 0) - 4 && horizOverlapRatio(el, colBox) >= 0.35;
        })
      : [];

    return { colX, colW: effectiveW, insertY, sectionEndY, shiftTargets, nextHeading };
  }

  // Chèn khối vào CV: kéo thả -> đúng vị trí chuột; bấm "+ Chèn" -> tự chèn đúng section & đẩy các mục dưới cùng cột xuống
  function insertSavedProfileBlock(block, mouseX = null, mouseY = null, pageId = null, explicitOrigin = null) {
    if (!block || typeof Studio.insertBlockIntoActivePage !== 'function') return;
    const theme = Studio.appState?.theme || {};
    const primaryColor = theme.primaryColor || '#2563eb';
    const fontFamily = theme.bodyFont || theme.headingFont || 'Inter, sans-serif';
    const schema = getGroupSchema(block.category);
    const targetPageId = pageId || Studio.appState?.activePageId;
    const isClickInsert = mouseX === null && mouseY === null && !explicitOrigin;
    const page = isClickInsert && Studio.appState?.documentData?.pages
      ? Studio.appState.documentData.pages.find(p => p.id === targetPageId)
      : null;
    const plan = page ? findSectionInsertPlan(page, block.category) : null;

    const totalW = plan ? Math.max(160, plan.colW) : 460;
    const isCompactCol = totalW < 300;
    const elements = [];

    // Thống nhất cấu trúc Kỹ năng: tách thành từng dòng phần tử riêng lẻ giống mẫu CV
    if (block.category === 'skill') {
      const descLines = String(block.descriptionHtml || '')
        .split(/\r?\n/)
        .map(s => s.trim())
        .filter(Boolean);
      const skillLines = descLines.length > 0
        ? descLines.map(ln => ln.startsWith('•') ? ln : `• ${ln}`)
        : [String(block.title || '').startsWith('•') ? block.title : `• ${block.title}`];

      let sy = 0;
      const lineEstW = totalW;
      skillLines.forEach((ln) => {
        const linesWrapped = Math.max(1, Math.ceil((ln.length * 6.2) / Math.max(120, lineEstW)));
        const h = linesWrapped * 18 + 4;
        elements.push({
          type: 'text', x: 0, y: sy, width: lineEstW, height: h,
          text: ln, fontSize: 11, fontWeight: 'normal',
          color: '#334155', fontFamily, textAlign: 'left', lineHeight: 1.4,
          sourceBlockId: block.id, sourceBlockRole: 'title'
        });
        sy += h + 4;
      });
    } else {
      const hasTime = schema.showTime && Boolean(block.timeRange);
      const timeW = isCompactCol ? 0 : (hasTime ? Math.min(120, Math.floor(totalW * 0.28)) : 0);
      const titleW = timeW > 0 ? totalW - timeW - 8 : totalW;

      // Dòng 1 trái: Tên trường / Vị trí / Tên dự án / Chứng chỉ / Giải thưởng
      elements.push({
        type: 'text', x: 0, y: 0, width: titleW, height: 21,
        text: `${block.title}`, fontSize: isCompactCol ? 11.5 : 12.5, fontWeight: 'bold',
        color: '#0f172a', fontFamily, textAlign: 'left', lineHeight: 1.3,
        sourceBlockId: block.id, sourceBlockRole: 'title'
      });

      let curY = 21;
      // Cột rộng -> thời gian căn phải cùng dòng; cột hẹp -> đặt dòng phụ ngay bên dưới cho không đè chữ
      if (hasTime && !isCompactCol) {
        elements.push({
          type: 'text', x: titleW + 8, y: 0, width: timeW, height: 20,
          text: `${block.timeRange}`, fontSize: 10.5, fontWeight: '600',
          color: '#64748b', fontFamily, textAlign: 'right', lineHeight: 1.3,
          sourceBlockId: block.id, sourceBlockRole: 'time'
        });
      } else if (hasTime && isCompactCol) {
        elements.push({
          type: 'text', x: 0, y: curY, width: totalW, height: 18,
          text: `${block.timeRange}`, fontSize: 10, fontWeight: '500',
          color: '#64748b', fontFamily, textAlign: 'left', lineHeight: 1.3,
          sourceBlockId: block.id, sourceBlockRole: 'time'
        });
        curY += 18;
      }

      // Dòng 2: Chuyên ngành / Công ty / Vai trò / Đơn vị cấp (màu chủ đề)
      if (schema.showOrg && block.organization) {
        elements.push({
          type: 'text', x: 0, y: curY, width: totalW, height: 20,
          text: `${block.organization}`, fontSize: isCompactCol ? 10.5 : 11.5, fontWeight: '600',
          color: primaryColor, fontFamily, textAlign: 'left', lineHeight: 1.35,
          themeRole: 'primary',
          sourceBlockId: block.id, sourceBlockRole: 'org'
        });
        curY += 20;
      }

      // Dòng 3: GPA / Thành tích / Mô tả bullets
      if (block.descriptionHtml) {
        const lines = block.descriptionHtml.split('\n');
        const estLines = lines.reduce((sum, ln) => sum + Math.max(1, Math.ceil((ln.length * 6.0) / Math.max(120, totalW))), 0);
        const estH = Math.max(22, Math.min(260, estLines * 17 + 6));
        elements.push({
          type: 'text', x: 0, y: curY, width: totalW, height: estH,
          text: `${block.descriptionHtml}`, fontSize: 10.8, fontWeight: 'normal',
          color: '#334155', fontFamily, textAlign: 'left', lineHeight: 1.48,
          sourceBlockId: block.id, sourceBlockRole: 'desc'
        });
      }
    }

    // Khi bấm "+ Chèn" và tìm thấy section tương ứng -> tự đẩy nội dung phía dưới cùng cột xuống rồi chèn đúng chỗ
    if (plan) {
      const groupHeight = Math.max(...elements.map(el => (el.y || 0) + (el.height || 0)));
      const gapBelow = 14;
      const neededBottom = plan.insertY + groupHeight + gapBelow;
      if (plan.nextHeading && neededBottom > (plan.nextHeading.y || 0)) {
        const deltaY = Math.ceil(neededBottom - (plan.nextHeading.y || 0));
        plan.shiftTargets.forEach(el => {
          el.y = Math.round((el.y || 0) + deltaY);
        });
      }
      Studio.insertBlockIntoActivePage({ elements }, null, null, targetPageId, { x: Math.round(plan.colX), y: Math.round(plan.insertY) });
      if (typeof Studio.renderA4Pages === 'function') Studio.renderA4Pages();
      if (typeof Studio.measureAndReflowAllPages === 'function') Studio.measureAndReflowAllPages();
      if (typeof Studio.markDocumentDirty === 'function') Studio.markDocumentDirty();
      if (typeof Studio.pushHistory === 'function') Studio.pushHistory();
      notify(`Đã chèn "${block.title}" đúng vào mục ${schema.label}.`, 'success');
      return;
    }

    Studio.insertBlockIntoActivePage({ elements }, mouseX, mouseY, targetPageId, explicitOrigin);
    notify(`Đã chèn "${block.title}".`, 'success');
  }

  // Cho phép handlePageDrop gọi lại khi kéo thả mục từ Kho cá nhân vào đúng tọa độ A4
  Studio.insertSavedProfileBlockById = function (blockId, mouseX, mouseY, pageId, explicitOrigin) {
    const found = cachedBlocks.find(x => x.id === Number(blockId));
    if (found) insertSavedProfileBlock(found, mouseX, mouseY, pageId, explicitOrigin);
  };

  // Cập nhật nhãn, placeholder và ẩn/hiện các ô nhập theo đúng cấu trúc của nhóm được chọn
  function applySchemaToModal(categoryKey) {
    const s = getGroupSchema(categoryKey);
    const lblTitle = document.getElementById('spbLabelTitle');
    const inpTitle = document.getElementById('spbTitle');
    const orgWrap = document.getElementById('spbOrgWrap');
    const lblOrg = document.getElementById('spbLabelOrg');
    const inpOrg = document.getElementById('spbOrg');
    const timeWrap = document.getElementById('spbTimeWrap');
    const lblTime = document.getElementById('spbLabelTime');
    const inpTime = document.getElementById('spbTime');
    const metaRow = document.getElementById('spbMetaRow');
    const lblDesc = document.getElementById('spbLabelDesc');
    const inpDesc = document.getElementById('spbDesc');

    if (lblTitle) lblTitle.textContent = s.titleLabel;
    if (inpTitle) inpTitle.placeholder = s.titlePh;
    if (orgWrap) orgWrap.classList.toggle('d-none', !s.showOrg);
    if (lblOrg) lblOrg.textContent = s.orgLabel;
    if (inpOrg) inpOrg.placeholder = s.orgPh;
    if (timeWrap) timeWrap.classList.toggle('d-none', !s.showTime);
    if (lblTime) lblTime.textContent = s.timeLabel;
    if (inpTime) inpTime.placeholder = s.timePh;
    if (metaRow) metaRow.classList.toggle('d-none', !s.showOrg && !s.showTime);
    if (lblDesc) lblDesc.textContent = s.descLabel;
    if (inpDesc) inpDesc.placeholder = s.descPh;

    // Cập nhật gợi ý nhập nhiều mục theo đúng nhóm
    const batchHint = document.getElementById('spbBatchHint');
    const batchText = document.getElementById('spbBatchText');
    if (batchHint) {
      if (categoryKey === 'skill' || categoryKey === 'hobby') {
        batchHint.textContent = 'Nhập mỗi dòng 1 ý (tự bỏ dấu • hoặc - đầu dòng).';
        if (batchText) batchText.placeholder = categoryKey === 'skill'
          ? '• HTML5, CSS3, Tailwind CSS\n• JavaScript (ES6+), React\n• ASP.NET Core Web API'
          : 'Đọc sách công nghệ\nChạy bộ mỗi sáng';
      } else if (categoryKey === 'certificate' || categoryKey === 'award') {
        batchHint.textContent = 'Cú pháp: Tên | Tổ chức | Năm  (hoặc  Tên | Năm  hoặc chỉ  Tên)';
        if (batchText) batchText.placeholder = 'IELTS 6.5 | IDP | 2025\nResponsive Web Design | freeCodeCamp | 2025\nGiải Nhì IT Open Day | 2024';
      } else {
        batchHint.textContent = 'Cú pháp: Tiêu đề | Đơn vị/Chuyên ngành | Thời gian | Mô tả';
        if (batchText) batchText.placeholder = 'Vị trí A | Công ty X | 2024 - 2025 | Mô tả ngắn\nVị trí B | Công ty Y | 2025 - nay | Mô tả ngắn';
      }
    }
    updateBatchPreviewCount();
  }

  function setSpbMode(nextMode) {
    spbMode = nextMode === 'batch' ? 'batch' : 'single';
    const singleEl = document.getElementById('spbSingleFields');
    const batchEl = document.getElementById('spbBatchFields');
    if (singleEl) singleEl.classList.toggle('d-none', spbMode === 'batch');
    if (batchEl) batchEl.classList.toggle('d-none', spbMode !== 'batch');

    document.querySelectorAll('#spbModeSwitch [data-spb-mode]').forEach(btn => {
      const active = btn.dataset.spbMode === spbMode;
      btn.classList.toggle('btn-primary', active);
      btn.classList.toggle('active', active);
      btn.classList.toggle('btn-outline-primary', !active);
    });
    updateBatchPreviewCount();
  }

  function parseBatchItems(categoryKey, rawText) {
    const lines = String(rawText || '').split('\n').map(l => l.replace(/^[\s•·▪\-*+]+/, '').trim()).filter(Boolean);
    return lines.map((line, idx) => {
      if (categoryKey === 'skill' || categoryKey === 'hobby') {
        return { category: categoryKey, title: line.slice(0, 180), organization: '', timeRange: '', descriptionHtml: '', sortOrder: idx };
      }
      const parts = line.split('|').map(p => p.trim());
      if (categoryKey === 'certificate' || categoryKey === 'award') {
        if (parts.length === 1) return { category: categoryKey, title: parts[0].slice(0, 180), organization: '', timeRange: '', descriptionHtml: '', sortOrder: idx };
        if (parts.length === 2) {
          const isYear = /^\d{4}|^\d{2}\/\d{4}/.test(parts[1]);
          return {
            category: categoryKey,
            title: parts[0].slice(0, 180),
            organization: isYear ? '' : parts[1].slice(0, 180),
            timeRange: isYear ? parts[1].slice(0, 80) : '',
            descriptionHtml: '',
            sortOrder: idx
          };
        }
        return {
          category: categoryKey,
          title: parts[0].slice(0, 180),
          organization: parts[1].slice(0, 180),
          timeRange: parts[2].slice(0, 80),
          descriptionHtml: parts.slice(3).join(' • '),
          sortOrder: idx
        };
      }
      return {
        category: categoryKey,
        title: (parts[0] || '').slice(0, 180),
        organization: (parts[1] || '').slice(0, 180),
        timeRange: (parts[2] || '').slice(0, 80),
        descriptionHtml: parts.slice(3).join('\n'),
        sortOrder: idx
      };
    }).filter(x => x.title.length > 0);
  }

  function updateBatchPreviewCount() {
    const el = document.getElementById('spbBatchPreviewCount');
    if (!el) return;
    const cat = document.getElementById('spbCategory')?.value || 'skill';
    const raw = document.getElementById('spbBatchText')?.value || '';
    const count = parseBatchItems(cat, raw).length;
    el.textContent = count > 50
      ? `Sẵn sàng lưu: ${count} mục (tối đa 50 mục/lần)`
      : `Sẵn sàng lưu: ${count} mục`;
  }

  function openBlockModal(mode, data, presetCategory) {
    const titleHeader = document.getElementById('spbModalTitle');
    const idInput = document.getElementById('spbEditId');
    const catInput = document.getElementById('spbCategory');
    const titleInput = document.getElementById('spbTitle');
    const orgInput = document.getElementById('spbOrg');
    const timeInput = document.getElementById('spbTime');
    const descInput = document.getElementById('spbDesc');
    const defInput = document.getElementById('spbDefault');
    const errEl = document.getElementById('spbError');
    const scopeWrap = document.getElementById('spbSyncScopeWrap');
    const modeSwitch = document.getElementById('spbModeSwitch');
    const batchText = document.getElementById('spbBatchText');

    if (errEl) errEl.classList.add('d-none');
    const chosenCat = (mode === 'edit' && data?.category) ? data.category : (presetCategory || 'education');
    if (catInput) catInput.value = chosenCat;
    applySchemaToModal(chosenCat);

    if (mode === 'edit' && data) {
      if (titleHeader) titleHeader.innerHTML = '<i class="fa-solid fa-pen-to-square text-primary me-2"></i>Sửa mục';
      if (idInput) idInput.value = String(data.id);
      if (titleInput) titleInput.value = data.title || '';
      if (orgInput) orgInput.value = data.organization || '';
      if (timeInput) timeInput.value = data.timeRange || '';
      if (descInput) descInput.value = data.descriptionHtml || '';
      if (defInput) defInput.checked = Boolean(data.isDefault);
      if (scopeWrap) scopeWrap.classList.remove('d-none');
      if (modeSwitch) modeSwitch.classList.add('d-none');
      setSelectedModalRoleTags(getBlockRoleTags(data));
      setSpbMode('single');
    } else {
      if (titleHeader) titleHeader.innerHTML = '<i class="fa-solid fa-layer-group text-primary me-2"></i>Thêm mục';
      if (idInput) idInput.value = '0';
      if (titleInput) titleInput.value = data?.title || '';
      if (orgInput) orgInput.value = data?.organization || '';
      if (timeInput) timeInput.value = data?.timeRange || '';
      if (descInput) descInput.value = data?.descriptionHtml || '';
      if (defInput) defInput.checked = false;
      if (scopeWrap) scopeWrap.classList.add('d-none');
      if (modeSwitch) modeSwitch.classList.remove('d-none');
      if (batchText) batchText.value = data?.batchText || '';
      // Nếu người dùng đang lọc theo 1 ngành cụ thể -> tự tích sẵn ngành đó cho tiện
      const presetTags = (activeRoleFilter && activeRoleFilter !== 'all' && activeRoleFilter !== 'Chung')
        ? [activeRoleFilter] : [];
      setSelectedModalRoleTags(presetTags);
      setSpbMode(data?.batchText ? 'batch' : 'single');
    }

    const noneRadio = document.querySelector('input[name="spbSyncScope"][value="none"]');
    if (noneRadio) noneRadio.checked = true;

    const modalEl = document.getElementById('modalSaveToProfileBlock');
    if (modalEl && window.bootstrap) {
      saveModalInstance = window.bootstrap.Modal.getOrCreateInstance(modalEl);
      saveModalInstance.show();
    }
  }

  // Cập nhật các mục đang bật "Ưu tiên" (hỗ trợ nhiều mục cùng nhóm vào items.0, items.1, items.2...)
  function applyPriorityBlocksToDocument(priorityBlocks, onlyIfUntouched) {
    if (!Array.isArray(priorityBlocks) || !priorityBlocks.length || !Studio.appState?.documentData?.pages) return 0;

    const appState = Studio.appState;
    if (!appState.metadata) appState.metadata = {};
    if (onlyIfUntouched && appState.metadata.vaultPriorityApplied) return 0;

    // Hỗ trợ alias sectionKey (vd: certificate khớp cả certifications lẫn certificates)
    const sectionAliasesMap = {
      education: ['education'],
      experience: ['experience'],
      project: ['projects'],
      certificate: ['certifications', 'certificates'],
      award: ['awards'],
      skill: ['skills'],
      hobby: ['hobbies']
    };

    const resolveFieldValue = (secKey, field, block) => {
      if (secKey === 'projects') {
        if (['name', 'title'].includes(field)) return { val: block.title || '', role: 'title' };
        if (['role', 'company', 'org', 'position', 'subtitle'].includes(field)) return { val: block.organization || '', role: 'org' };
        if (['time', 'date', 'year', 'period'].includes(field)) return { val: block.timeRange || '', role: 'time' };
        if (['desc', 'description', 'details', 'summary'].includes(field)) return { val: block.descriptionHtml || '', role: 'desc' };
        return null;
      }
      if (['school', 'role', 'name', 'title'].includes(field)) return { val: block.title || '', role: 'title' };
      if (['major', 'company', 'issuer', 'org', 'position'].includes(field)) return { val: block.organization || '', role: 'org' };
      if (['time', 'date', 'year', 'period'].includes(field)) return { val: block.timeRange || '', role: 'time' };
      if (['desc', 'description', 'details', 'summary'].includes(field)) return { val: block.descriptionHtml || '', role: 'desc' };
      return null;
    };

    const findSectionData = (secKey) => {
      if (!appState.sectionsData) return null;
      if (Array.isArray(appState.sectionsData)) {
        return appState.sectionsData.find(s => s && (
          String(s.id || '').toLowerCase() === secKey ||
          String(s.type || '').toLowerCase() === secKey
        )) || null;
      }
      return appState.sectionsData[secKey] || null;
    };

    // Gom các mục ưu tiên theo từng category để gán đúng thứ tự slot 0, 1, 2...
    const grouped = {};
    priorityBlocks.forEach(block => {
      if (!block || !block.isDefault) return;
      if (!grouped[block.category]) grouped[block.category] = [];
      grouped[block.category].push(block);
    });

    let updatedCount = 0;
    const pages = appState.documentData.pages;

    Object.entries(grouped).forEach(([category, blocks]) => {
      const aliases = sectionAliasesMap[category];
      if (!aliases || !blocks.length) return;

      // Tìm sectionKey thực tế đang tồn tại trên các phần tử của CV
      let activeSecKey = aliases[0];
      for (const alias of aliases) {
        const exists = pages.some(p => (p.elements || []).some(el =>
          el.type === 'text' && String(el.binding?.target || '').startsWith(`sections.${alias}.items.`)
        ));
        if (exists) { activeSecKey = alias; break; }
      }

      // Xử lý riêng cho Kỹ năng: hỗ trợ nhiều mục kỹ năng ưu tiên (rải lần lượt vào skills.items.0, 1, 2...)
      if (category === 'skill') {
        const lines = [];
        blocks.forEach(b => {
          const descLines = String(b.descriptionHtml || '').split(/\r?\n/).map(s => s.trim()).filter(Boolean);
          if (descLines.length > 1) {
            descLines.forEach(ln => lines.push({ block: b, text: ln }));
          } else if (descLines.length === 1) {
            const cleanLine = descLines[0].replace(/^[•\-*]\s*/, '');
            const combined = b.title ? `• ${b.title}: ${cleanLine}` : `• ${cleanLine}`;
            lines.push({ block: b, text: combined });
          } else if (b.title) {
            const cleanTitle = b.title.startsWith('•') ? b.title : `• ${b.title}`;
            lines.push({ block: b, text: cleanTitle });
          }
        });
        const secData = findSectionData(activeSecKey);
        lines.forEach((entry, idx) => {
          const prefix = `sections.${activeSecKey}.items.${idx}.`;
          pages.forEach(page => {
            const bound = (page.elements || []).filter(el => el.type === 'text' && String(el.binding?.target || '').startsWith(prefix));
            bound.forEach(el => {
              if (el.text !== entry.text) {
                el.text = entry.text;
                delete el.runs;
                el.sourceBlockId = entry.block.id;
                el.sourceBlockRole = 'title';
                updatedCount++;
              }
            });
          });
          if (secData && Array.isArray(secData.items)) {
            secData.items[idx] = { name: entry.text };
          }
        });
        return;
      }

      const secData = findSectionData(activeSecKey);
      blocks.forEach((block, slotIdx) => {
        const prefix = `sections.${activeSecKey}.items.${slotIdx}.`;
        let matchedBySlot = false;

        pages.forEach(page => {
          if (!Array.isArray(page.elements)) return;
          const bound = page.elements.filter(el => el.type === 'text' && String(el.binding?.target || '').startsWith(prefix));
          if (!bound.length) return;
          matchedBySlot = true;

          bound.forEach(el => {
            const field = String(el.binding.target).slice(prefix.length).toLowerCase();
            const resolved = resolveFieldValue(activeSecKey, field, block);
            if (!resolved) return;

            if (resolved.val !== '' && el.text !== resolved.val) {
              el.text = resolved.val;
              delete el.runs;
              el.sourceBlockId = block.id;
              el.sourceBlockRole = resolved.role;
              updatedCount++;
            }
          });
        });

        // Dự phòng: nếu mẫu CV không có slot binding tương ứng, cập nhật theo sourceBlockId đã chèn thủ công
        if (!matchedBySlot) {
          pages.forEach(page => {
            if (!Array.isArray(page.elements)) return;
            const els = page.elements.filter(el => el.type === 'text' && Number(el.sourceBlockId || 0) === Number(block.id));
            if (!els.length) return;
            const byRole = (r) => els.find(el => el.sourceBlockRole === r);
            const titleEl = byRole('title') || els[0];
            const timeEl = byRole('time');
            const orgEl = byRole('org');
            const descEl = byRole('desc');
            if (titleEl && titleEl.text !== block.title) { titleEl.text = block.title; delete titleEl.runs; updatedCount++; }
            if (timeEl && timeEl.text !== (block.timeRange || '')) { timeEl.text = block.timeRange || ''; delete timeEl.runs; updatedCount++; }
            if (orgEl && orgEl.text !== (block.organization || '')) { orgEl.text = block.organization || ''; delete orgEl.runs; updatedCount++; }
            if (descEl && descEl.text !== (block.descriptionHtml || '')) { descEl.text = block.descriptionHtml || ''; delete descEl.runs; updatedCount++; }
          });
        }

        // Đồng bộ thêm vào sectionsData cho chức năng Đổi mẫu CV
        if (secData && Array.isArray(secData.items)) {
          if (!secData.items[slotIdx]) secData.items[slotIdx] = {};
          const it = secData.items[slotIdx];
          if (activeSecKey === 'education') { it.school = block.title; it.major = block.organization || it.major; it.time = block.timeRange || it.time; it.desc = block.descriptionHtml || it.desc; }
          else if (activeSecKey === 'experience') { it.role = block.title; it.company = block.organization || it.company; it.time = block.timeRange || it.time; it.desc = block.descriptionHtml || it.desc; }
          else if (activeSecKey === 'projects') { it.name = block.title; it.role = block.organization || it.role; it.time = block.timeRange || it.time; it.desc = block.descriptionHtml || it.desc; }
          else if (activeSecKey === 'certifications' || activeSecKey === 'certificates') { it.name = block.title; it.time = block.timeRange || it.time; }
        }
      });
    });

    if (onlyIfUntouched) {
      appState.metadata.vaultPriorityApplied = true;
    }

    if (updatedCount > 0) {
      if (typeof Studio.renderA4Pages === 'function') Studio.renderA4Pages();
      // Đo lại chiều cao & chống chồng lấn sau khi điền dữ liệu ưu tiên dài hơn mẫu
      if (typeof Studio.measureAndReflowAllPages === 'function') Studio.measureAndReflowAllPages();
      if (typeof Studio.markDocumentDirty === 'function') Studio.markDocumentDirty();
      else if (typeof Studio.scheduleAutoSave === 'function') Studio.scheduleAutoSave();
      if (typeof Studio.pushHistory === 'function') Studio.pushHistory();
    }
    return updatedCount;
  }

  function renderVaultRoleFilterBar() {
    const selEl = document.getElementById('vaultRoleFilterSelect');
    if (!selEl) return;

    const allTags = getAllRoleTagsOrdered();
    const filterItems = [{ key: 'all', label: 'Tất cả' }].concat(allTags.map(t => ({ key: t, label: t })));
    if (activeRoleFilter !== 'all' && !filterItems.some(f => f.key === activeRoleFilter)) {
      activeRoleFilter = 'all';
    }

    selEl.innerHTML = filterItems.map(f => {
      const cnt = cachedBlocks.filter(b => matchesRoleFilter(b, f.key)).length;
      const text = f.key === 'all' ? `Tất cả ngành (${cnt})` : `${f.label} (${cnt})`;
      return `<option value="${escapeHtml(f.key)}" ${activeRoleFilter === f.key ? 'selected' : ''}>${escapeHtml(text)}</option>`;
    }).join('');

    if (!selEl.dataset.bound) {
      selEl.dataset.bound = '1';
      selEl.addEventListener('change', () => {
        const nextFilter = selEl.value || 'all';
        activeRoleFilter = nextFilter;
        // Khi chọn 1 thẻ ngành cụ thể -> tự mở các nhóm có dữ liệu khớp để sinh viên thấy ngay
        if (nextFilter !== 'all') {
          CATEGORY_GROUPS.forEach(g => {
            const hasAny = cachedBlocks.some(b => b.category === g.key && matchesRoleFilter(b, nextFilter));
            if (hasAny) openGroups.add(g.key);
            else openGroups.delete(g.key);
          });
        }
        renderProfileBlocksPanel();
      });
    }
  }

  function renderProfileBlocksPanel() {
    renderVaultRoleFilterBar();
    const listEl = document.getElementById('profileBlocksDrawerList');
    if (!listEl) return;

    const filteredBlocks = cachedBlocks.filter(b => matchesRoleFilter(b, activeRoleFilter));
    const totalBadge = document.getElementById('vaultTotalBlocksBadge');
    if (totalBadge) totalBadge.textContent = String(filteredBlocks.length);
    listEl.innerHTML = CATEGORY_GROUPS.map(g => {
      const items = filteredBlocks.filter(b => b.category === g.key);
      const isOpen = openGroups.has(g.key);
      const emptyHint = activeRoleFilter === 'all'
        ? 'Trống — bấm + để thêm'
        : `Chưa có mục gắn thẻ "${escapeHtml(activeRoleFilter)}"`;
      const bodyHtml = items.length
        ? items.map(b => {
            const tags = getBlockRoleTags(b);
            const tagsHtml = tags.length
              ? `<div class="pb-item-tags">${tags.map(t => `<span class="pb-item-tag">${escapeHtml(t)}</span>`).join('')}</div>`
              : '';
            return `
            <div class="pb-compact-item ${b.isDefault ? 'is-priority' : ''}" draggable="true" data-drag-block-id="${b.id}" title="Kéo thả trực tiếp vào CV hoặc bấm + Chèn" style="cursor:grab;">
              <div class="pb-compact-title"><i class="fa-solid fa-grip-vertical text-muted me-1" style="font-size:10px;opacity:0.55;"></i>${b.isDefault ? '<i class="fa-solid fa-star text-warning me-1" style="font-size:9.5px;"></i>' : ''}${escapeHtml(b.title)}</div>
              ${(b.organization || b.timeRange) ? `<div class="pb-compact-meta">${escapeHtml([b.organization, b.timeRange].filter(Boolean).join(' • '))}</div>` : ''}
              ${b.descriptionHtml ? `<div class="pb-compact-desc">${escapeHtml(b.descriptionHtml)}</div>` : ''}
              ${tagsHtml}
              <div class="pb-priority-row">
                <label class="pb-priority-toggle" title="Bật ưu tiên để tự động đẩy vào CV (có thể bật nhiều mục trong cùng nhóm)">
                  <input type="checkbox" data-toggle-default-id="${b.id}" ${b.isDefault ? 'checked' : ''} />
                  <span>${b.isDefault ? '<strong class="text-primary">Ưu tiên</strong>' : 'Ưu tiên'}</span>
                </label>
                <div class="pb-compact-tools">
                  <button type="button" class="pb-mini-btn insert" data-insert-block-id="${b.id}" title="Chèn vào CV"><i class="fa-solid fa-plus"></i><span>Chèn</span></button>
                  <button type="button" class="pb-mini-btn edit" data-edit-block-id="${b.id}" title="Sửa"><i class="fa-solid fa-pen"></i></button>
                  <button type="button" class="pb-mini-btn del" data-del-block-id="${b.id}" title="Xóa"><i class="fa-solid fa-trash-can"></i></button>
                </div>
              </div>
            </div>
          `;
          }).join('')
        : `<div class="text-muted text-center py-2" style="font-size:10.5px;">${emptyHint}</div>`;

      return `
        <div class="pb-cat-group ${isOpen ? 'open' : ''}" data-group-key="${g.key}">
          <div class="pb-cat-row" data-toggle-group="${g.key}">
            <span class="pb-cat-icon"><i class="fa-solid ${g.icon}"></i></span>
            <span class="pb-cat-name">${g.label}</span>
            <span class="pb-cat-count ${items.length > 0 ? 'has-items' : ''}">${items.length}</span>
            <i class="fa-solid fa-chevron-right pb-cat-chevron"></i>
            <button type="button" class="pb-cat-add" data-add-cat="${g.key}" title="Thêm ${g.label}"><i class="fa-solid fa-plus"></i></button>
          </div>
          <div class="pb-cat-body">${bodyHtml}</div>
        </div>
      `;
    }).join('');

    listEl.querySelectorAll('[data-toggle-group]').forEach(row => {
      row.addEventListener('click', (e) => {
        if (e.target.closest('[data-add-cat]')) return;
        const key = row.dataset.toggleGroup;
        if (openGroups.has(key)) openGroups.delete(key);
        else openGroups.add(key);
        row.closest('.pb-cat-group')?.classList.toggle('open', openGroups.has(key));
      });
    });

    listEl.querySelectorAll('[data-add-cat]').forEach(btn => {
      btn.addEventListener('click', (e) => {
        e.stopPropagation();
        const key = btn.dataset.addCat;
        openGroups.add(key);
        openBlockModal('create', null, key);
      });
    });

    listEl.querySelectorAll('[data-insert-block-id]').forEach(btn => {
      btn.addEventListener('click', () => {
        const found = cachedBlocks.find(x => x.id === Number(btn.dataset.insertBlockId));
        if (found) insertSavedProfileBlock(found);
      });
    });

    // Kéo thả trực tiếp từng mục trong Kho cá nhân lên đúng vị trí trên trang A4
    listEl.querySelectorAll('[data-drag-block-id]').forEach(card => {
      card.addEventListener('dragstart', (e) => {
        if (e.target.closest('button, input, label')) {
          e.preventDefault();
          return;
        }
        const blockId = Number(card.dataset.dragBlockId);
        const found = cachedBlocks.find(x => x.id === blockId);
        if (!found) {
          e.preventDefault();
          return;
        }
        const payload = { kind: 'profile-block', blockId };
        window.__SMARTCV_ACTIVE_DRAG = payload;
        if (e.dataTransfer) {
          e.dataTransfer.setData('application/json', JSON.stringify(payload));
          e.dataTransfer.setData('text/plain', found.title || '');
          e.dataTransfer.effectAllowed = 'copy';
        }
        card.style.opacity = '0.55';
      });
      card.addEventListener('dragend', () => {
        card.style.opacity = '';
        window.__SMARTCV_ACTIVE_DRAG = null;
      });
    });

    listEl.querySelectorAll('[data-edit-block-id]').forEach(btn => {
      btn.addEventListener('click', () => {
        const found = cachedBlocks.find(x => x.id === Number(btn.dataset.editBlockId));
        if (found) openBlockModal('edit', found);
      });
    });

    listEl.querySelectorAll('[data-toggle-default-id]').forEach(sw => {
      sw.addEventListener('change', async () => {
        const id = Number(sw.dataset.toggleDefaultId);
        sw.disabled = true;
        try {
          const resp = await fetch(`/api/profile-blocks/${id}/default`, {
            method: 'PUT',
            headers: { 'RequestVerificationToken': getCsrfToken() }
          });
          const data = await resp.json();
          if (resp.ok && data.success) {
            const target = cachedBlocks.find(x => x.id === id);
            if (target) {
              // Cho phép bật nhiều mục ưu tiên độc lập trong cùng một nhóm
              target.isDefault = Boolean(data.isDefault);
            }
            renderProfileBlocksPanel();
            notify(data.message || 'Đã cập nhật ưu tiên.', 'success');
          } else {
            sw.checked = !sw.checked;
            notify(data.message || 'Không cập nhật được.', 'error');
          }
        } catch {
          sw.checked = !sw.checked;
          notify('Lỗi kết nối.', 'error');
        } finally { sw.disabled = false; }
      });
    });

    listEl.querySelectorAll('[data-del-block-id]').forEach(btn => {
      btn.addEventListener('click', async () => {
        const id = Number(btn.dataset.delBlockId);
        if (!confirm('Xóa mục này khỏi Kho cá nhân?')) return;
        const resp = await fetch(`/api/profile-blocks/${id}`, {
          method: 'DELETE',
          headers: { 'RequestVerificationToken': getCsrfToken() }
        });
        const data = await resp.json();
        if (resp.ok && data.success) {
          cachedBlocks = cachedBlocks.filter(x => x.id !== id);
          renderProfileBlocksPanel();
          notify('Đã xóa.', 'success');
        }
      });
    });
  }

  function detectVaultCategoryFromNearestHeading(page, els) {
    if (!page || !Array.isArray(page.elements) || !els.length) return '';
    const ref = els[0];
    const refY = ref.y || 0;
    const aboveHeading = page.elements
      .filter(el => isLikelyHeadingElement(el) && (el.y || 0) < refY + 2 && horizOverlapRatio(el, ref) >= 0.35)
      .sort((a, b) => (b.y || 0) - (a.y || 0))[0];
    if (!aboveHeading) return '';

    const hText = String(aboveHeading.text || '').toLowerCase();
    if (/học\s*vấn|trình\s*độ|\beducation\b/.test(hText)) return 'education';
    if (/dự\s*án|\bprojects?\b/.test(hText)) return 'project';
    if (/kỹ\s*năng|\bskills?\b/.test(hText)) return 'skill';
    if (/sở\s*thích|\bhobb(y|ies)\b/.test(hText)) return 'hobby';
    if (/kinh\s*nghiệm|\bexperience\b|\bwork\b/.test(hText)) return 'experience';
    if (/giải\s*thưởng|thành\s*tích|\bawards?\b/.test(hText) && !/chứng\s*chỉ/.test(hText)) return 'award';
    if (/chứng\s*chỉ|bằng\s*cấp|\bcertif/.test(hText)) {
      const blob = els.map(e => String(e.text || '')).join(' ').toLowerCase();
      if (/giải|chung kết|finalist|hackathon|code war|got talent|open day|quán quân|á quân|học bổng|top \d/.test(blob)) {
        return 'award';
      }
      return 'certificate';
    }
    return '';
  }

  function detectVaultCategoryFromElements(els, activePage = null) {
    const blob = els.map(e => String(e.text || '')).join(' ').toLowerCase();

    for (const e of els) {
      const meta = `${e.binding?.target || ''} ${e.groupId || ''} ${e.id || ''}`.toLowerCase();
      if (meta.includes('education') || meta.includes('edu-')) return 'education';
      if (meta.includes('experience') || meta.includes('exp-') || meta.includes('work')) return 'experience';
      if (meta.includes('project') || meta.includes('proj-')) return 'project';
      if (meta.includes('award')) return 'award';
      if (meta.includes('certif') || meta.includes('cert-')) {
        // Section gộp "Chứng chỉ & Giải thưởng": phân biệt theo từ khóa nội dung
        if (/giải|chung kết|finalist|hackathon|code war|got talent|open day|quán quân|á quân|học bổng|top \d/.test(blob)) {
          return 'award';
        }
        return 'certificate';
      }
      if (meta.includes('skill')) return 'skill';
      if (meta.includes('hobb')) return 'hobby';
    }

    // Nhận diện theo tiêu đề section ngay phía trên trong cùng cột
    const byHeading = detectVaultCategoryFromNearestHeading(activePage, els);
    if (byHeading) return byHeading;

    if (/đại học|cao đẳng|hutech|gpa|chuyên ngành/.test(blob)) return 'education';
    if (/giải thưởng|giải nhất|giải nhì|giải ba|danh hiệu|học bổng|chung kết|finalist|hackathon|code war|got talent|open day/.test(blob)) return 'award';
    if (/chứng chỉ|chứng nhận|ielts|toeic|toefl|aws|coursera|tiếng anh|ngoại ngữ|\bb[12]\b|\bc[12]\b|jlpt|hsk/.test(blob)) return 'certificate';
    if (/dự án|github|website|ứng dụng|hệ thống/.test(blob)) return 'project';
    if (/kỹ năng|javascript|python|c#|sql|react/.test(blob)) return 'skill';
    if (/sở thích|chạy bộ|đọc sách|thể thao/.test(blob)) return 'hobby';
    return 'experience';
  }

  function openSaveSelectedToVaultModal() {
    const appState = Studio.appState;
    const selectedEl = typeof Studio.getSelectedElement === 'function' ? Studio.getSelectedElement() : null;
    if (!selectedEl) {
      notify('Hãy nhấp chọn 1 khung chữ trên trang CV A4 trước, rồi bấm "Lưu khung đang chọn" để trích vào Kho cá nhân.', 'warning');
      return;
    }

    const activePage = appState?.documentData?.pages?.find(p => p.id === (appState.selectedPageId || appState.activePageId));
    let groupEls = [selectedEl];

    if (activePage) {
      if (Array.isArray(appState.selectedElementIds) && appState.selectedElementIds.length > 1) {
        groupEls = activePage.elements.filter(e => appState.selectedElementIds.includes(e.id) && e.type === 'text');
      } else if (selectedEl.groupId) {
        groupEls = activePage.elements.filter(e => e.groupId === selectedEl.groupId && e.type === 'text');
      }
    }
    groupEls = groupEls.filter(e => String(e.text || '').trim()).sort((a, b) => (a.y - b.y) || (a.x - b.x));
    if (!groupEls.length) {
      notify('Khung đang chọn không có chữ để lưu.', 'warning');
      return;
    }

    const detectedCat = detectVaultCategoryFromElements(groupEls, activePage);
    let title = '', org = '', timeRange = '', desc = '';

    // Ưu tiên bóc tách chính xác từ binding.target có sẵn của template CV
    let usedBindings = false;
    groupEls.forEach(e => {
      const t = String(e.binding?.target || '').toLowerCase();
      const txt = String(e.text || '').trim();
      if (!t) return;
      if (/\.(school|role|name|title)$/.test(t)) { title = txt; usedBindings = true; }
      else if (/\.(major|company|issuer|org|position)$/.test(t)) { org = txt; usedBindings = true; }
      else if (/\.(time|date|year|period)$/.test(t)) { timeRange = txt; usedBindings = true; }
      else if (/\.(desc|description|details|summary)$/.test(t)) { desc = desc ? `${desc}\n${txt}` : txt; usedBindings = true; }
    });

    // Fallback thông minh theo vị trí (dòng 1 trái = tiêu đề, phải = thời gian, dòng 2 = chuyên ngành/công ty, còn lại = mô tả)
    if (!usedBindings) {
      const minY = Math.min(...groupEls.map(e => Number(e.y || 0)));
      const row1 = groupEls.filter(e => Math.abs(Number(e.y || 0) - minY) < 12).sort((a, b) => (a.x || 0) - (b.x || 0));
      const rest = groupEls.filter(e => Math.abs(Number(e.y || 0) - minY) >= 12);

      if (row1.length >= 2) {
        title = String(row1[0].text || '').trim();
        timeRange = String(row1[row1.length - 1].text || '').trim();
      } else {
        title = String(row1[0]?.text || '').trim();
      }

      if (rest.length >= 2) {
        org = String(rest[0].text || '').trim();
        desc = rest.slice(1).map(e => String(e.text || '').trim()).join('\n');
      } else if (rest.length === 1) {
        desc = String(rest[0].text || '').trim();
      }
    }

    // Nếu là Kỹ năng / Sở thích / Chứng chỉ / Giải thưởng có nhiều dòng -> tự bật chế độ "Nhiều mục cùng lúc"
    const allLines = groupEls
      .flatMap(e => String(e.text || '').split('\n'))
      .map(l => l.replace(/^[\s•·▪\-*+]+/, '').trim())
      .filter(Boolean);
    if ((detectedCat === 'skill' || detectedCat === 'hobby') && allLines.length >= 2) {
      openBlockModal('create', { batchText: allLines.join('\n') }, detectedCat);
      return;
    }
    if ((detectedCat === 'certificate' || detectedCat === 'award') && allLines.length >= 2) {
      // Tự gom cặp "Tên chứng chỉ" + "2025" thành "Tên chứng chỉ | 2025"
      const merged = [];
      for (let i = 0; i < allLines.length; i++) {
        if (i + 1 < allLines.length && /^\d{4}(\s*[-–]\s*\d{4})?$/.test(allLines[i + 1])) {
          merged.push(`${allLines[i]} | ${allLines[i + 1]}`);
          i++;
        } else {
          merged.push(allLines[i]);
        }
      }
      if (merged.length >= 2) {
        openBlockModal('create', { batchText: merged.join('\n') }, detectedCat);
        return;
      }
    }

    openBlockModal('create', {
      title: title.slice(0, 180),
      organization: org.slice(0, 180),
      timeRange: timeRange.slice(0, 80),
      descriptionHtml: desc
    }, detectedCat);
  }

  function bindProfileBlocksUi() {
    const btnMatchCurrent = document.getElementById('btnMatchBasicProfile');
    if (btnMatchCurrent && !btnMatchCurrent.dataset.bound) {
      btnMatchCurrent.dataset.bound = '1';
      btnMatchCurrent.addEventListener('click', async () => {
        btnMatchCurrent.disabled = true;
        try {
          const [profile] = await Promise.all([fetchBasicProfile(true), fetchProfileBlocks()]);
          let changed = 0;
          if (profile) changed += applyBasicProfileToDocument(profile, true);
          changed += applyPriorityBlocksToDocument(cachedBlocks.filter(b => b.isDefault), false);
          notify(changed > 0 ? `Đã cập nhật ${changed} vị trí (Profile + mục Ưu tiên).` : 'CV hiện tại đã khớp sẵn.', changed > 0 ? 'success' : 'info');
        } finally { btnMatchCurrent.disabled = false; }
      });
    }

    const btnMatchAll = document.getElementById('btnMatchAllResumes');
    if (btnMatchAll && !btnMatchAll.dataset.bound) {
      btnMatchAll.dataset.bound = '1';
      btnMatchAll.addEventListener('click', async () => {
        if (!confirm('Cập nhật Họ tên, Email, SĐT, ảnh ưu tiên và các mục đang bật Ưu tiên vào tất cả CV?')) return;
        btnMatchAll.disabled = true;
        try {
          const [profile] = await Promise.all([fetchBasicProfile(true), fetchProfileBlocks()]);
          if (profile) applyBasicProfileToDocument(profile, true);
          applyPriorityBlocksToDocument(cachedBlocks.filter(b => b.isDefault), false);
          await syncToAllResumesApi({ includeBasicProfile: true, includePriorityBlocks: true });
        } finally { btnMatchAll.disabled = false; }
      });
    }

    const avatarFileInput = document.getElementById('vaultAvatarFileInput');
    if (avatarFileInput && !avatarFileInput.dataset.bound) {
      avatarFileInput.dataset.bound = '1';
      avatarFileInput.addEventListener('change', async () => {
        const f = avatarFileInput.files?.[0];
        if (!f) return;
        try {
          const fd = new FormData();
          fd.append('file', f);
          const resp = await fetch('/api/profile-blocks/avatar', {
            method: 'POST',
            headers: { 'RequestVerificationToken': getCsrfToken() },
            body: fd
          });
          const data = await resp.json();
          if (resp.ok && data.success) {
            cachedProfile = { ...(cachedProfile || {}), avatarUrl: data.avatarUrl, avatars: data.avatars };
            renderBasicProfileCard();
            notify('Đã tải ảnh đại diện.', 'success');
          } else {
            notify(data.message || 'Không tải lên được ảnh.', 'error');
          }
        } catch {
          notify('Lỗi kết nối.', 'error');
        } finally { avatarFileInput.value = ''; }
      });
    }

    const btnSaveSelected = document.getElementById('btnSaveSelectedToVault');
    if (btnSaveSelected && !btnSaveSelected.dataset.bound) {
      btnSaveSelected.dataset.bound = '1';
      // Giữ nguyên phần tử đang chọn trên trang A4 khi bấm nút lưu khung
      btnSaveSelected.addEventListener('mousedown', (e) => e.preventDefault());
      btnSaveSelected.addEventListener('click', openSaveSelectedToVaultModal);
    }

    const btnRefresh = document.getElementById('btnRefreshProfileBlocks');
    if (btnRefresh && !btnRefresh.dataset.bound) {
      btnRefresh.dataset.bound = '1';
      btnRefresh.addEventListener('click', async () => {
        const icon = btnRefresh.querySelector('i');
        btnRefresh.disabled = true;
        if (icon) icon.classList.add('fa-spin');
        try {
          const [ok] = await Promise.all([
            refreshVaultTab(),
            new Promise(resolve => setTimeout(resolve, 350))
          ]);
          notify(ok ? 'Đã làm mới dữ liệu Kho cá nhân.' : 'Không thể làm mới một số dữ liệu.', ok ? 'success' : 'warning');
        } finally {
          btnRefresh.disabled = false;
          if (icon) icon.classList.remove('fa-spin');
        }
      });
    }

    const catSelectModal = document.getElementById('spbCategory');
    if (catSelectModal && !catSelectModal.dataset.bound) {
      catSelectModal.dataset.bound = '1';
      catSelectModal.addEventListener('change', () => applySchemaToModal(catSelectModal.value));
    }

    document.querySelectorAll('#spbModeSwitch [data-spb-mode]').forEach(btn => {
      if (btn.dataset.bound) return;
      btn.dataset.bound = '1';
      btn.addEventListener('click', () => setSpbMode(btn.dataset.spbMode));
    });

    const batchTextarea = document.getElementById('spbBatchText');
    if (batchTextarea && !batchTextarea.dataset.bound) {
      batchTextarea.dataset.bound = '1';
      batchTextarea.addEventListener('input', updateBatchPreviewCount);
    }

    const btnSubmitSave = document.getElementById('btnSubmitSaveToProfileBlock');
    if (btnSubmitSave && !btnSubmitSave.dataset.bound) {
      btnSubmitSave.dataset.bound = '1';
      btnSubmitSave.addEventListener('click', async () => {
        const editId = Number(document.getElementById('spbEditId')?.value || 0);
        const category = document.getElementById('spbCategory')?.value || 'experience';
        const errEl = document.getElementById('spbError');

        const selectedRoleTags = getSelectedModalRoleTags();

        // Chế độ thêm 1 lúc nhiều mục (POST /api/profile-blocks/batch)
        if (editId === 0 && spbMode === 'batch') {
          const items = parseBatchItems(category, document.getElementById('spbBatchText')?.value || '')
            .map(it => ({ ...it, roleTags: selectedRoleTags }));
          if (items.length === 0) {
            if (errEl) { errEl.textContent = 'Nhập ít nhất 1 dòng hợp lệ.'; errEl.classList.remove('d-none'); }
            return;
          }
          if (items.length > 50) {
            if (errEl) { errEl.textContent = 'Tối đa 50 mục mỗi lần.'; errEl.classList.remove('d-none'); }
            return;
          }
          if (errEl) errEl.classList.add('d-none');
          btnSubmitSave.disabled = true;
          try {
            const resp = await fetch('/api/profile-blocks/batch', {
              method: 'POST',
              headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': getCsrfToken() },
              body: JSON.stringify({ items })
            });
            const data = await resp.json();
            if (!resp.ok || !data.success) {
              if (errEl) { errEl.textContent = data.message || 'Không lưu được.'; errEl.classList.remove('d-none'); }
              return;
            }
            openGroups.add(category);
            saveModalInstance?.hide();
            await fetchProfileBlocks();
            notify(data.message || `Đã thêm ${data.createdCount} mục.`, 'success');
          } catch {
            if (errEl) { errEl.textContent = 'Lỗi kết nối.'; errEl.classList.remove('d-none'); }
          } finally { btnSubmitSave.disabled = false; }
          return;
        }

        const payload = {
          category,
          title: (document.getElementById('spbTitle')?.value || '').trim(),
          organization: (document.getElementById('spbOrg')?.value || '').trim(),
          timeRange: (document.getElementById('spbTime')?.value || '').trim(),
          descriptionHtml: (document.getElementById('spbDesc')?.value || '').trim(),
          roleTags: selectedRoleTags,
          isDefault: Boolean(document.getElementById('spbDefault')?.checked)
        };
        if (!payload.title) {
          if (errEl) { errEl.textContent = 'Vui lòng nhập tiêu đề.'; errEl.classList.remove('d-none'); }
          return;
        }
        if (errEl) errEl.classList.add('d-none');
        btnSubmitSave.disabled = true;

        try {
          const resp = await fetch(editId > 0 ? `/api/profile-blocks/${editId}` : '/api/profile-blocks', {
            method: editId > 0 ? 'PUT' : 'POST',
            headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': getCsrfToken() },
            body: JSON.stringify(payload)
          });
          const data = await resp.json();
          if (!resp.ok || !data.success) {
            if (errEl) { errEl.textContent = data.message || 'Không lưu được.'; errEl.classList.remove('d-none'); }
            return;
          }

          openGroups.add(payload.category);
          saveModalInstance?.hide();
          await fetchProfileBlocks();

          const syncScope = document.querySelector('input[name="spbSyncScope"]:checked')?.value || 'none';
          const savedItem = data.item;
          if (editId > 0 && savedItem) {
            if (syncScope === 'current') {
              const cnt = updateBlockInCurrentDocument(savedItem);
              notify(cnt > 0 ? 'Đã cập nhật CV hiện tại.' : 'Đã lưu Kho.', 'success');
            } else if (syncScope === 'all') {
              updateBlockInCurrentDocument(savedItem);
              await syncToAllResumesApi({ includeBasicProfile: false, blockId: savedItem.id });
            } else {
              notify('Đã lưu.', 'success');
            }
          } else {
            notify('Đã thêm vào Kho.', 'success');
          }
        } catch {
          if (errEl) { errEl.textContent = 'Lỗi kết nối.'; errEl.classList.remove('d-none'); }
        } finally { btnSubmitSave.disabled = false; }
      });
    }

    // Modal sửa nhanh 4 trường Liên kết IT + trích link ngược từ trang CV hiện tại
    const itModal = document.getElementById('modalEditItLinks');
    const inpGh = document.getElementById('itLinkGithub');
    const inpPf = document.getElementById('itLinkPortfolio');
    const inpLi = document.getElementById('itLinkLinkedin');
    const inpAddr = document.getElementById('itLinkAddress');

    function extractItLinksFromCurrentCanvas() {
      const found = { github: '', portfolio: '', linkedin: '', address: '' };
      const firstPage = Studio.appState?.documentData?.pages?.[0];
      if (!firstPage || !Array.isArray(firstPage.elements)) return found;
      firstPage.elements.forEach(el => {
        if (el.type !== 'text') return;
        const txt = String(el.text || '').trim();
        if (!txt) return;
        const target = String(el.binding?.target || '').toLowerCase();
        if (target === 'general.address' && !found.address) found.address = txt;
        if (target === 'general.github' && !isSampleGithub(txt) && !found.github) found.github = txt;
        if (target === 'general.portfolio' && !found.portfolio) found.portfolio = txt;
        if (target === 'general.linkedin' && !found.linkedin) found.linkedin = txt;

        const ghM = txt.match(/(?:https?:\/\/)?(?:www\.)?(?:github|gitlab)\.com\/[A-Za-z0-9_.-]+(?:\/[A-Za-z0-9_.-]+)?/i);
        if (ghM && !isSampleGithub(ghM[0]) && !found.github) found.github = ghM[0];
        const liM = txt.match(/(?:https?:\/\/)?(?:www\.)?linkedin\.com\/in\/[A-Za-z0-9_.-]+/i);
        if (liM && !found.linkedin) found.linkedin = liM[0];
        if (!found.portfolio && Number(el.y || 999) < 480) {
          const webM = txt.match(/(?:https?:\/\/)?(?:www\.)?[a-z0-9-]+\.(?:dev|io|me|app|site|tech|vn|com|net)(?:\/[^\s]*)?/i);
          if (webM && !/(github|gitlab|linkedin|gmail|outlook|hutech|example|itopenday)/i.test(webM[0]) && !looksLikeEmail(webM[0])) {
            found.portfolio = webM[0];
          }
        }
      });
      return found;
    }

    function openEditItLinksModal(prefillFromCanvas) {
      if (!itModal) return;
      const p = cachedProfile || {};
      const fromCv = prefillFromCanvas ? extractItLinksFromCurrentCanvas() : {};
      if (inpGh) inpGh.value = fromCv.github || p.github || '';
      if (inpPf) inpPf.value = fromCv.portfolio || p.portfolio || '';
      if (inpLi) inpLi.value = fromCv.linkedin || p.linkedin || '';
      if (inpAddr) inpAddr.value = fromCv.address || p.address || '';
      itModal.style.display = 'flex';
      if (prefillFromCanvas) {
        const hitCount = [fromCv.github, fromCv.portfolio, fromCv.linkedin, fromCv.address].filter(Boolean).length;
        notify(hitCount > 0 ? `Đã trích ${hitCount} thông tin liên kết từ CV — bấm Lưu để ghi vào Kho.` : 'Chưa thấy link GitHub/Portfolio trên trang 1 CV, bạn có thể nhập tay tại đây.', 'info');
      }
    }

    document.getElementById('btnEditItLinks')?.addEventListener('click', () => openEditItLinksModal(false));
    document.getElementById('btnExtractLinksFromCanvas')?.addEventListener('click', () => {
      const fromCv = extractItLinksFromCurrentCanvas();
      if (inpGh && fromCv.github) inpGh.value = fromCv.github;
      if (inpPf && fromCv.portfolio) inpPf.value = fromCv.portfolio;
      if (inpLi && fromCv.linkedin) inpLi.value = fromCv.linkedin;
      if (inpAddr && fromCv.address) inpAddr.value = fromCv.address;
      notify('Đã quét thông tin liên kết từ trang 1 CV.', 'info');
    });
    document.getElementById('btnCloseItLinksModal')?.addEventListener('click', () => { if (itModal) itModal.style.display = 'none'; });
    document.getElementById('btnCancelItLinksModal')?.addEventListener('click', () => { if (itModal) itModal.style.display = 'none'; });

    const btnSaveIt = document.getElementById('btnSaveItLinks');
    if (btnSaveIt && !btnSaveIt.dataset.bound) {
      btnSaveIt.dataset.bound = '1';
      btnSaveIt.addEventListener('click', async () => {
        btnSaveIt.disabled = true;
        try {
          const payload = {
            github: (inpGh?.value || '').trim(),
            portfolio: (inpPf?.value || '').trim(),
            linkedin: (inpLi?.value || '').trim(),
            address: (inpAddr?.value || '').trim()
          };
          const resp = await fetch('/api/profile-blocks/contact-links', {
            method: 'PUT',
            headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': getCsrfToken() },
            body: JSON.stringify(payload)
          });
          const data = await resp.json();
          if (!resp.ok || !data.success) {
            notify(data.message || 'Không lưu được liên kết IT.', 'error');
            return;
          }
          cachedProfile = {
            ...(cachedProfile || {}),
            github: data.github || '',
            portfolio: data.portfolio || '',
            linkedin: data.linkedin || '',
            address: data.address || ''
          };
          renderBasicProfileCard();
          if (itModal) itModal.style.display = 'none';

          const scope = document.querySelector('input[name="itLinksSyncScope"]:checked')?.value || 'current';
          if (scope === 'current') {
            applyBasicProfileToDocument(cachedProfile, true);
            notify('Đã lưu Kho & cập nhật lên CV hiện tại.', 'success');
          } else if (scope === 'all') {
            applyBasicProfileToDocument(cachedProfile, true);
            await syncToAllResumesApi({ includeBasicProfile: true, includePriorityBlocks: false });
          } else {
            notify('Đã lưu liên kết vào Kho cá nhân & Thông tin tài khoản.', 'success');
          }
        } catch {
          notify('Lỗi kết nối khi lưu liên kết IT.', 'error');
        } finally {
          btnSaveIt.disabled = false;
        }
      });
    }
  }

  async function refreshVaultTab() {
    try {
      const results = await Promise.allSettled([fetchBasicProfile(true), fetchProfileBlocks()]);
      return results.every(r => r.status === 'fulfilled');
    } catch {
      return false;
    }
  }

  async function onDocumentLoaded() {
    bindProfileBlocksUi();
    await fetchProfileBlocks();
    renderModalRoleTagsChips();
    const profile = await fetchBasicProfile(false);
    if (profile) applyBasicProfileToDocument(profile, false);
    // Tự động đẩy các mục đang bật "Ưu tiên" vào CV mới (chỉ 1 lần trên mỗi CV để không ghi đè chỉnh sửa riêng)
    const priorityItems = cachedBlocks.filter(b => b.isDefault);
    if (priorityItems.length > 0) {
      applyPriorityBlocksToDocument(priorityItems, true);
    }
  }

  Object.assign(Studio, {
    bindProfileBlocksUi,
    refreshVaultTab,
    onDocumentLoaded,
    fetchProfileBlocks,
    applyBasicProfileToDocument,
    openSaveSelectedToVaultModal
  });
})(window.CanvasStudio = window.CanvasStudio || {});
