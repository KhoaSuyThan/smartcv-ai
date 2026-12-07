import assert from 'node:assert/strict'
import test from 'node:test'
import fs from 'node:fs'
import vm from 'node:vm'
import path from 'node:path'

function createElement(id) {
  const listeners = {}
  const classes = new Set()
  return {
    id,
    value: '',
    checked: false,
    disabled: false,
    textContent: '',
    innerHTML: '',
    type: 'password',
    href: '',
    className: '',
    parentElement: null,
    classList: {
      add: (...c) => c.forEach(x => classes.add(x)),
      remove: (...c) => c.forEach(x => classes.delete(x)),
      contains: (c) => classes.has(c)
    },
    addEventListener: (evt, fn) => {
      listeners[evt] = listeners[evt] || []
      listeners[evt].push(fn)
    },
    trigger: async (evt) => {
      for (const fn of listeners[evt] || []) {
        await fn({ preventDefault: () => {} })
      }
    }
  }
}

function loadShareManager() {
  const ids = [
    'resumeShareSettingsModal', 'shareResumeId', 'shareModalCvTitle', 'shareModalFeedback',
    'shareIsPublicSwitch', 'shareSlugInput', 'shareSlugValidationMsg', 'shareLinksPreviewBox',
    'sharePortfolioPreviewUrl', 'shareCvPreviewUrl', 'btnCopyPortfolioShareUrl', 'btnOpenPortfolioShareUrl',
    'btnCopyCvShareUrl', 'btnOpenCvShareUrl', 'sharePasscodeStatusBadge', 'passcodeActionKeep',
    'passcodeActionSet', 'passcodeActionRemove', 'sharePasscodeInputWrap', 'sharePasscodeNewInput',
    'btnToggleNewPasscode', 'shareAllowIndexingSwitch', 'shareIndexingHint', 'btnRevokeRotateSlug',
    'btnRevokeDisablePublic', 'btnSaveShareSettings'
  ]
  const els = Object.fromEntries(ids.map(id => [id, createElement(id)]))
  const docListeners = {}
  let lastFetch = null
  let confirmCalls = 0

  const sandbox = {
    console,
    encodeURIComponent,
    document: {
      body: { appendChild: (el) => { el.parentElement = sandbox.document.body } },
      getElementById: (id) => els[id] || null,
      querySelector: () => ({ content: 'test-csrf-token', value: 'test-csrf-token' }),
      addEventListener: (evt, fn) => {
        docListeners[evt] = docListeners[evt] || []
        docListeners[evt].push(fn)
      }
    },
    fetch: async (url, init) => {
      lastFetch = { url, init }
      return {
        ok: true,
        json: async () => ({
          success: true,
          resumeId: 42,
          title: 'CV Backend .NET',
          isPublic: true,
          slug: 'nguyen-van-a-backend',
          hasPasscode: true,
          allowSearchIndexing: false
        })
      }
    },
    window: null
  }

  sandbox.window = {
    location: { origin: 'https://smartcv.local', reload: () => {} },
    confirm: () => { confirmCalls += 1; return true },
    prompt: () => {},
    bootstrap: { Modal: { getOrCreateInstance: () => ({ show: () => {}, hide: () => {} }) } }
  }
  sandbox.window.window = sandbox.window
  sandbox.window.document = sandbox.document
  sandbox.window.fetch = sandbox.fetch

  const code = fs.readFileSync(path.resolve('wwwroot/js/resume-share-settings.js'), 'utf8')
  vm.runInNewContext(code, sandbox)
  ;(docListeners.DOMContentLoaded || []).forEach(fn => fn())

  return { sandbox, els, getLastFetch: () => lastFetch, getConfirmCalls: () => confirmCalls }
}

test('1. Chuẩn hóa slug tiếng Việt và chặn slug toàn số / từ khóa hệ thống', () => {
  const { sandbox } = loadShareManager()
  const mgr = sandbox.window.SmartCvShareManager

  assert.equal(mgr.normalizeSlugClient('  Nguyễn Văn Đạt - .NET Dev! '), 'nguyen-van-dat-net-dev')
  assert.equal(mgr.validateSlugClient('12345').valid, false)
  assert.equal(mgr.validateSlugClient('admin').valid, false)
  assert.equal(mgr.validateSlugClient('abc').valid, false)
  assert.equal(mgr.validateSlugClient('nguyen-van-dat-cv').valid, true)
  assert.equal(mgr.validateSlugClient('').valid, true)
})

test('2. Tự động vô hiệu lập chỉ mục (noindex) khi đặt hoặc giữ passcode', async () => {
  const { sandbox, els } = loadShareManager()
  await sandbox.window.SmartCvShareManager.openModal(42)

  // Server trả về hasPasscode = true -> switch indexing phải bị tắt và khóa
  assert.equal(els.shareAllowIndexingSwitch.checked, false)
  assert.equal(els.shareAllowIndexingSwitch.disabled, true)

  // Khi chuyển sang Gỡ mật khẩu -> mở khóa switch indexing
  els.passcodeActionKeep.checked = false
  els.passcodeActionRemove.checked = true
  await els.passcodeActionRemove.trigger('change')
  assert.equal(els.shareAllowIndexingSwitch.disabled, false)

  // Khi chuyển sang Đặt mật khẩu mới -> ép khóa lại switch indexing
  els.passcodeActionRemove.checked = false
  els.passcodeActionSet.checked = true
  await els.passcodeActionSet.trigger('change')
  assert.equal(els.shareAllowIndexingSwitch.disabled, true)
  assert.equal(els.shareAllowIndexingSwitch.checked, false)
})

test('3. Thu hồi link yêu cầu xác nhận người dùng và gửi CSRF token', async () => {
  const { sandbox, els, getLastFetch, getConfirmCalls } = loadShareManager()
  await sandbox.window.SmartCvShareManager.openModal(42)
  await els.btnRevokeRotateSlug.trigger('click')

  assert.equal(getConfirmCalls(), 1)
  const req = getLastFetch()
  assert.equal(req.url, '/Resume/RevokeShareLink')
  assert.equal(req.init.method, 'POST')
  assert.equal(req.init.headers.RequestVerificationToken, 'test-csrf-token')
  assert.deepEqual(JSON.parse(req.init.body), { resumeId: 42, mode: 'rotate' })
})
