import assert from 'node:assert/strict'
import test from 'node:test'
import fs from 'node:fs'
import vm from 'node:vm'
import path from 'node:path'

function createEl(id) {
  const listeners = {}
  const classes = new Set()
  const attrs = {}
  return {
    id,
    value: '',
    checked: false,
    disabled: false,
    textContent: '',
    innerHTML: '',
    style: {},
    className: '',
    attributes: attrs,
    classList: {
      add: (...c) => c.forEach(x => classes.add(x)),
      remove: (...c) => c.forEach(x => classes.delete(x)),
      toggle: (c, force) => {
        if (force === undefined) {
          classes.has(c) ? classes.delete(c) : classes.add(c)
        } else {
          force ? classes.add(c) : classes.delete(c)
        }
      },
      contains: c => classes.has(c)
    },
    setAttribute: (k, v) => { attrs[k] = v },
    getAttribute: k => attrs[k] ?? null,
    addEventListener: (evt, fn) => {
      listeners[evt] = listeners[evt] || []
      listeners[evt].push(fn)
    },
    trigger: async evt => {
      for (const fn of listeners[evt] || []) {
        await fn({ preventDefault: () => {} })
      }
    }
  }
}

function loadAnalyticsEnv(initialData) {
  const ids = [
    'anResumeSelect', 'anPeriodTotal', 'anLifetimeTotalSub', 'anPeriodUnique',
    'anUniqueRateSub', 'anRecruiterViews', 'anTopChannelLabel', 'anHistoricalHint',
    'anChannelsBody', 'anReferrersBody', 'anViewerTypesBody', 'anRegionsBody',
    'anRegionModeBadge', 'anSingleCvPrivacyPanel', 'anMultiCvPrivacyHint',
    'chkAllowViewAnalytics', 'chkAllowRegionAggregation', 'btnClearResumeAnalytics',
    'anPrivacyFeedback', 'cvAnalyticsChartWrap', 'cvAnalyticsChart'
  ]
  const els = Object.fromEntries(ids.map(id => [id, createEl(id)]))
  els.cvAnalyticsChartWrap.clientWidth = 720
  els.cvAnalyticsChartWrap.clientHeight = 270
  els.cvAnalyticsChart.getContext = () => ({})

  const docListeners = {}
  const fetchCalls = []
  let chartCalls = 0
  let confirmResult = true
  let serverPrivacy = {
    allowViewAnalytics: initialData ? Boolean(initialData.allowViewAnalytics) : true,
    allowRegionAggregation: initialData ? Boolean(initialData.allowRegionAggregation) : false
  }

  function ChartMock(ctx, cfg) {
    chartCalls += 1
    this.ctx = ctx
    this.config = cfg
    this.destroy = () => {}
  }

  const sandbox = {
    console,
    URLSearchParams,
    setTimeout,
    clearTimeout,
    document: {
      documentElement: { getAttribute: () => 'light' },
      getElementById: id => els[id] || null,
      querySelectorAll: () => [],
      querySelector: () => ({ content: 'csrf-analytics-token', value: 'csrf-analytics-token' }),
      addEventListener: (evt, fn) => {
        docListeners[evt] = docListeners[evt] || []
        docListeners[evt].push(fn)
      }
    },
    fetch: async (url, init) => {
      fetchCalls.push({ url, init })
      if (url === '/Resume/UpdateAnalyticsPrivacy' && init && init.body) {
        const body = JSON.parse(init.body)
        serverPrivacy.allowViewAnalytics = Boolean(body.allowViewAnalytics)
        serverPrivacy.allowRegionAggregation = Boolean(body.allowRegionAggregation)
      }
      return {
        ok: true,
        json: async () => ({
          success: true,
          message: 'OK',
          resumeId: 7,
          rangeDays: 30,
          periodTotalViews: 0,
          lifetimeTotalViews: 0,
          periodUniqueViews: 0,
          lifetimeUniqueViews: 0,
          recruiterViews: 0,
          uniqueRatePercent: 0,
          allowViewAnalytics: serverPrivacy.allowViewAnalytics,
          allowRegionAggregation: serverPrivacy.allowRegionAggregation,
          dailySeries: [],
          channels: [],
          referrers: [],
          viewerTypes: [],
          regions: [],
          resumes: []
        })
      }
    },
    window: null
  }

  sandbox.window = {
    INITIAL_CV_ANALYTICS: initialData,
    Chart: ChartMock,
    confirm: () => confirmResult,
    addEventListener: () => {},
    MutationObserver: function () { return { observe: () => {} } }
  }
  sandbox.window.window = sandbox.window
  sandbox.window.document = sandbox.document
  sandbox.window.fetch = sandbox.fetch

  const code = fs.readFileSync(path.resolve('wwwroot/js/resume-analytics.js'), 'utf8')
  vm.runInNewContext(code, sandbox)
  ;(docListeners.DOMContentLoaded || []).forEach(fn => fn())

  return {
    sandbox,
    els,
    fetchCalls,
    getChartCalls: () => chartCalls,
    setConfirmResult: v => { confirmResult = v }
  }
}

function loadPrivacyConsentEnv() {
  const btnEssential = createEl('btnEssential')
  btnEssential.setAttribute('data-consent', 'essential')
  const btnRegion = createEl('btnRegion')
  btnRegion.setAttribute('data-consent', 'analytics_region')
  const btnOptOut = createEl('btnOptOut')
  btnOptOut.setAttribute('data-consent', 'opt_out')

  const banner = createEl('scvPrivacyConsentBanner')
  const statusEl = createEl('privacyPageCurrentStatus')
  const feedbackEl = createEl('privacyPageFeedback')
  const docListeners = {}
  const fetchCalls = []

  const sandbox = {
    console,
    document: {
      getElementById: id => {
        if (id === 'scvPrivacyConsentBanner') return banner
        if (id === 'privacyPageCurrentStatus') return statusEl
        if (id === 'privacyPageFeedback') return feedbackEl
        return null
      },
      querySelectorAll: selector => selector === '.js-privacy-consent-btn' ? [btnEssential, btnRegion, btnOptOut] : [],
      querySelector: () => ({ content: 'csrf-consent-token', value: 'csrf-consent-token' }),
      addEventListener: (evt, fn) => {
        docListeners[evt] = docListeners[evt] || []
        docListeners[evt].push(fn)
      }
    },
    fetch: async (url, init) => {
      fetchCalls.push({ url, init })
      const body = JSON.parse(init.body)
      return {
        ok: true,
        json: async () => ({
          success: true,
          consentLevel: body.consentLevel,
          message: 'Đã lưu'
        })
      }
    },
    window: null
  }

  sandbox.window = { window: null, document: sandbox.document, fetch: sandbox.fetch }
  sandbox.window.window = sandbox.window

  const code = fs.readFileSync(path.resolve('wwwroot/js/privacy-consent.js'), 'utf8')
  vm.runInNewContext(code, sandbox)
  ;(docListeners.DOMContentLoaded || []).forEach(fn => fn())

  return { sandbox, btnRegion, btnOptOut, banner, statusEl, fetchCalls }
}

test('1. Hiển thị KPI Unique vs Total Views và trạng thái tắt vùng địa lý mặc định', () => {
  const { els, getChartCalls } = loadAnalyticsEnv({
    success: true,
    resumeId: 7,
    rangeDays: 30,
    periodTotalViews: 24,
    lifetimeTotalViews: 40,
    periodUniqueViews: 15,
    lifetimeUniqueViews: 18,
    uniqueRatePercent: 62.5,
    recruiterViews: 6,
    historicalUntrackedViews: 16,
    topChannelLabel: 'Trang Portfolio (/p/...)',
    allowViewAnalytics: true,
    allowRegionAggregation: false,
    kAnonymityThreshold: 3,
    dailySeries: [
      { date: '2026-12-07', label: '07/12', totalViews: 10, uniqueViews: 7 },
      { date: '2026-12-08', label: '08/12', totalViews: 14, uniqueViews: 8 }
    ],
    channels: [{ key: 'portfolio', label: 'Trang Portfolio (/p/...)', totalViews: 24, uniqueViews: 15, percent: 100 }],
    referrers: [{ key: 'direct', label: 'Truy cập trực tiếp / QR', totalViews: 24, uniqueViews: 15, percent: 100 }],
    viewerTypes: [{ key: 'recruiter', label: 'Nhà tuyển dụng', totalViews: 6, uniqueViews: 4, percent: 25 }],
    regions: []
  })

  assert.equal(els.anPeriodTotal.textContent, '24')
  assert.equal(els.anPeriodUnique.textContent, '15')
  assert.equal(els.anRecruiterViews.textContent, '6')
  assert.match(els.anUniqueRateSub.textContent, /62\.5%/)
  assert.match(els.anRegionsBody.innerHTML, /TẮT mặc định/)
  assert.equal(els.anRegionModeBadge.textContent, 'Đang tắt mặc định')
  assert.equal(els.chkAllowViewAnalytics.checked, true)
  assert.equal(els.chkAllowRegionAggregation.checked, false)
  assert.equal(getChartCalls(), 1)
})

test('2. Tắt thống kê tổng sẽ tự động khóa và tắt thống kê vùng tổng hợp, gửi CSRF token', async () => {
  const { els, fetchCalls } = loadAnalyticsEnv({
    success: true,
    resumeId: 7,
    rangeDays: 30,
    allowViewAnalytics: true,
    allowRegionAggregation: true,
    dailySeries: [],
    channels: [],
    referrers: [],
    viewerTypes: [],
    regions: [{ key: 'VN', label: 'Việt Nam', totalViews: 5, uniqueViews: 4, percent: 100 }]
  })

  assert.match(els.anRegionsBody.innerHTML, /Việt Nam/)
  els.chkAllowViewAnalytics.checked = false
  await els.chkAllowViewAnalytics.trigger('change')

  assert.equal(els.chkAllowRegionAggregation.checked, false)
  assert.equal(els.chkAllowRegionAggregation.disabled, true)
  const postCall = fetchCalls[0]
  assert.equal(postCall.url, '/Resume/UpdateAnalyticsPrivacy')
  assert.equal(postCall.init.headers.RequestVerificationToken, 'csrf-analytics-token')
  assert.deepEqual(JSON.parse(postCall.init.body), {
    resumeId: 7,
    allowViewAnalytics: false,
    allowRegionAggregation: false
  })
})

test('3. Xóa dữ liệu thống kê yêu cầu xác nhận và gọi POST /Resume/ClearAnalytics', async () => {
  const { els, fetchCalls, setConfirmResult } = loadAnalyticsEnv({
    success: true,
    resumeId: 7,
    rangeDays: 30,
    allowViewAnalytics: true,
    allowRegionAggregation: false,
    dailySeries: [],
    channels: [],
    referrers: [],
    viewerTypes: [],
    regions: []
  })

  setConfirmResult(false)
  await els.btnClearResumeAnalytics.trigger('click')
  assert.equal(fetchCalls.length, 0)

  setConfirmResult(true)
  await els.btnClearResumeAnalytics.trigger('click')
  assert.equal(fetchCalls[0].url, '/Resume/ClearAnalytics')
  assert.deepEqual(JSON.parse(fetchCalls[0].init.body), { resumeId: 7 })
})

test('4. Banner Consent gửi CSRF token và ẩn banner khi chọn đồng ý hoặc từ chối', async () => {
  const { btnOptOut, banner, statusEl, fetchCalls } = loadPrivacyConsentEnv()

  await btnOptOut.trigger('click')
  assert.equal(fetchCalls.length, 1)
  assert.equal(fetchCalls[0].url, '/Privacy/Consent')
  assert.equal(fetchCalls[0].init.headers.RequestVerificationToken, 'csrf-consent-token')
  assert.deepEqual(JSON.parse(fetchCalls[0].init.body), { consentLevel: 'opt_out' })
  assert.equal(banner.style.display, 'none')
  assert.equal(statusEl.textContent, 'Từ chối ghi nhận thống kê')
})

test('5. Quy đổi tọa độ hover Chart.js chính xác dưới CSS html { zoom: 80% }', () => {
  const { sandbox } = loadAnalyticsEnv(null)
  const norm = sandbox.window.SmartCvAnalytics.normalizeChartPointerEvent

  const fakeChart = {
    width: 1000,
    height: 270,
    canvas: {
      style: { width: '1000px', height: '270px' },
      getBoundingClientRect: () => ({ left: 100, top: 200, width: 800, height: 216 })
    }
  }

  const evtLeft = { x: 0, y: 0, native: { clientX: 100, clientY: 200 } }
  assert.equal(norm(fakeChart, evtLeft), true)
  assert.equal(evtLeft.x, 0)
  assert.equal(evtLeft.y, 0)

  const evtMid = { x: 0, y: 0, native: { clientX: 500, clientY: 308 } }
  assert.equal(norm(fakeChart, evtMid), true)
  assert.equal(evtMid.x, 500)
  assert.equal(evtMid.y, 135)

  const evtRight = { x: 0, y: 0, native: { clientX: 900, clientY: 416 } }
  assert.equal(norm(fakeChart, evtRight), true)
  assert.equal(evtRight.x, 1000)
  assert.equal(evtRight.y, 270)
})
