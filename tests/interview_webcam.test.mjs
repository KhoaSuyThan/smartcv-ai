import assert from 'node:assert/strict'
import test from 'node:test'
import fs from 'node:fs'
import vm from 'node:vm'
import path from 'node:path'

function createMockElement(id) {
  const listeners = {}
  const classes = new Set()
  return {
    id,
    disabled: false,
    checked: false,
    textContent: '',
    innerHTML: '',
    className: '',
    readyState: 4,
    srcObject: null,
    classList: {
      add: (...cls) => cls.forEach(c => classes.add(c)),
      remove: (...cls) => cls.forEach(c => classes.delete(c)),
      toggle: (c) => (classes.has(c) ? classes.delete(c) : classes.add(c)),
      contains: (c) => classes.has(c)
    },
    addEventListener: (evt, fn) => {
      listeners[evt] = listeners[evt] || []
      listeners[evt].push(fn)
    },
    trigger: async (evt) => {
      const fns = listeners[evt] || []
      for (const fn of fns) {
        await fn({ preventDefault: () => {} })
      }
      await new Promise(resolve => setImmediate(resolve))
    },
    play: async () => {},
    getContext: () => ({
      drawImage: () => {},
      getImageData: () => ({ data: new Uint8ClampedArray(160 * 120 * 4) })
    })
  }
}

function setupWebcamSandbox(options = {}) {
  const elements = {}
  const ids = [
    'webcamToggleBtn',
    'webcamToggleBtnText',
    'webcamStatusBadge',
    'webcamConsentModal',
    'webcamConsentCheckbox',
    'webcamConsentAcceptBtn',
    'webcamConsentDeclineBtn',
    'webcamMonitorPanel',
    'webcamPreviewVideo',
    'webcamVideoPlaceholder',
    'webcamTogglePreviewBtn',
    'webcamStopOnlyBtn',
    'webcamClearSessionBtn',
    'webcamClosePanelBtn',
    'webcamSignalPresence',
    'webcamSignalGaze',
    'webcamSignalLighting',
    'webcamSignalCenterRatio',
    'webcamSessionNotice',
    'webcamSessionNoticeText'
  ]
  ids.forEach(id => {
    elements[id] = createMockElement(id)
  })
  elements.webcamMonitorPanel.classList.add('d-none')

  let getUserMediaCalls = 0
  let trackStoppedCount = 0
  const docListeners = {}
  const winListeners = {}

  const sandbox = {
    console,
    setInterval: () => 123,
    clearInterval: () => {},
    navigator: {
      mediaDevices: {
        getUserMedia: async () => {
          getUserMediaCalls += 1
          if (options.rejectCamera) {
            const err = new Error('Permission denied')
            err.name = 'NotAllowedError'
            throw err
          }
          return {
            getTracks: () => [
              {
                stop: () => {
                  trackStoppedCount += 1
                }
              }
            ]
          }
        }
      }
    },
    document: {
      getElementById: (id) => elements[id] || null,
      createElement: () => createMockElement('canvas'),
      addEventListener: (evt, fn) => {
        docListeners[evt] = docListeners[evt] || []
        docListeners[evt].push(fn)
      }
    },
    window: null
  }

  sandbox.window = {
    addEventListener: (evt, fn) => {
      winListeners[evt] = winListeners[evt] || []
      winListeners[evt].push(fn)
    },
    bootstrap: {
      Modal: {
        getOrCreateInstance: () => ({ show: () => {}, hide: () => {} }),
        getInstance: () => ({ hide: () => {} })
      }
    }
  }
  sandbox.window.window = sandbox.window
  sandbox.window.document = sandbox.document
  sandbox.window.navigator = sandbox.navigator

  const code = fs.readFileSync(path.resolve('wwwroot/js/interview-webcam.js'), 'utf8')
  vm.runInNewContext(code, sandbox)

  // Kích hoạt DOMContentLoaded
  ;(docListeners.DOMContentLoaded || []).forEach(fn => fn())

  return {
    sandbox,
    elements,
    getGetUserMediaCalls: () => getUserMediaCalls,
    getTrackStoppedCount: () => trackStoppedCount
  }
}

test('1. Camera mặc định TẮT và không tự gọi getUserMedia khi tải trang', () => {
  const { sandbox, getGetUserMediaCalls } = setupWebcamSandbox()
  const state = sandbox.window.InterviewWebcamManager.getState()
  assert.equal(state.status, 'off')
  assert.equal(getGetUserMediaCalls(), 0)
})

test('2. Không bật camera nếu chưa tích checkbox đồng ý (Consent)', async () => {
  const { sandbox, elements, getGetUserMediaCalls } = setupWebcamSandbox()
  elements.webcamConsentCheckbox.checked = false
  await elements.webcamConsentAcceptBtn.trigger('click')
  assert.equal(getGetUserMediaCalls(), 0)
  assert.equal(sandbox.window.InterviewWebcamManager.getState().status, 'off')
})

test('3. Bật camera thành công sau khi người dùng chủ động đồng ý và dừng/xóa dữ liệu sạch sẽ', async () => {
  const { sandbox, elements, getGetUserMediaCalls, getTrackStoppedCount } = setupWebcamSandbox()

  // Bấm nút mở modal -> tick checkbox -> bấm đồng ý
  await elements.webcamToggleBtn.trigger('click')
  elements.webcamConsentCheckbox.checked = true
  await elements.webcamConsentCheckbox.trigger('change')
  assert.equal(elements.webcamConsentAcceptBtn.disabled, false)

  await elements.webcamConsentAcceptBtn.trigger('click')
  assert.equal(getGetUserMediaCalls(), 1)
  assert.equal(sandbox.window.InterviewWebcamManager.getState().status, 'active')

  // Bấm Dừng & Xóa dữ liệu phiên
  await elements.webcamClearSessionBtn.trigger('click')
  assert.equal(getTrackStoppedCount(), 1)
  const finalState = sandbox.window.InterviewWebcamManager.getState()
  assert.equal(finalState.status, 'off')
  assert.equal(finalState.totalSamples, 0)
  assert.equal(finalState.centeredSamples, 0)
})

test('4. Luồng từ chối camera hoạt động bình thường không lỗi', async () => {
  const { sandbox, elements, getGetUserMediaCalls } = setupWebcamSandbox()
  await elements.webcamConsentDeclineBtn.trigger('click')
  assert.equal(getGetUserMediaCalls(), 0)
  assert.equal(sandbox.window.InterviewWebcamManager.getState().status, 'declined')
  assert.equal(elements.webcamMonitorPanel.classList.contains('d-none'), false)
  assert.match(elements.webcamSessionNoticeText.textContent, /không dùng Camera/i)
})

test('5. Nếu trình duyệt từ chối quyền Camera (NotAllowedError), chuyển sang trạng thái không camera an toàn', async () => {
  const { sandbox, elements, getGetUserMediaCalls } = setupWebcamSandbox({ rejectCamera: true })
  elements.webcamConsentCheckbox.checked = true
  await elements.webcamConsentAcceptBtn.trigger('click')
  assert.equal(getGetUserMediaCalls(), 1)
  assert.equal(sandbox.window.InterviewWebcamManager.getState().status, 'declined')
  assert.match(elements.webcamSessionNoticeText.textContent, /từ chối quyền Camera/i)
})
