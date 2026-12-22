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

test('6. MediaPipe Head Pose (4x4 matrix) và Iris Eye Contact hoạt động chính xác cho hướng thẳng vs lệch trái/phải', () => {
  const { sandbox } = setupWebcamSandbox()
  const mgr = sandbox.window.InterviewWebcamManager

  // Ma trận đơn vị 4x4 -> nhìn thẳng (yaw = 0, pitch = 0)
  const identityMat = [1, 0, 0, 0,  0, 1, 0, 0,  0, 0, 1, 0,  0, 0, 0, 1]
  const straightPose = mgr.extractPoseFromMatrix(identityMat)
  assert.equal(Math.round(straightPose.yawDeg), 0)
  assert.equal(Math.round(straightPose.pitchDeg), 0)

  // Tạo bộ 478 điểm mốc tối giản với mống mắt (468, 473) ở chính giữa 2 khóe mắt
  const mkLandmarks = (irisShiftX) => {
    const arr = new Array(478).fill(null).map(() => ({ x: 0.5, y: 0.5, z: 0 }))
    arr[33] = { x: 0.35, y: 0.45, z: 0 }
    arr[133] = { x: 0.45, y: 0.45, z: 0 }
    arr[468] = { x: 0.40 + irisShiftX, y: 0.45, z: 0 }
    arr[362] = { x: 0.55, y: 0.45, z: 0 }
    arr[263] = { x: 0.65, y: 0.45, z: 0 }
    arr[473] = { x: 0.60 + irisShiftX, y: 0.45, z: 0 }
    return arr
  }

  const eyeOk = mgr.evaluateMediaPipeEyeContact(mkLandmarks(0), identityMat, [])
  assert.equal(eyeOk.isEyeContact, true)
  assert.match(eyeOk.gazeLabel, /Giao tiếp mắt/i)

  const eyeOffRight = mgr.evaluateMediaPipeEyeContact(mkLandmarks(0.035), identityMat, [])
  assert.equal(eyeOffRight.isEyeContact, false)
  assert.match(eyeOffRight.gazeLabel, /phải/i)

  const eyeOffLeft = mgr.evaluateMediaPipeEyeContact(mkLandmarks(-0.035), identityMat, [])
  assert.equal(eyeOffLeft.isEyeContact, false)
  assert.match(eyeOffLeft.gazeLabel, /trái/i)
})

test('7. Widget Webcam hỗ trợ Dark Mode và có đầy đủ tài sản MediaPipe cục bộ offline', () => {
  const widgetHtml = fs.readFileSync(path.resolve('Views/Interview/_WebcamInterviewWidget.cshtml'), 'utf8')
  assert.match(widgetHtml, /\[data-bs-theme="dark"\]/)
  assert.match(widgetHtml, /webcamOverlayCanvas/)
  assert.match(widgetHtml, /webcamToggleOverlayBtn/)
  assert.doesNotMatch(widgetHtml, /class="[^"]*\bbg-white\b/)
  assert.doesNotMatch(widgetHtml, /class="[^"]*\btext-dark\b/)

  assert.equal(fs.existsSync(path.resolve('wwwroot/lib/mediapipe/vision_bundle.mjs')), true)
  assert.equal(fs.existsSync(path.resolve('wwwroot/lib/mediapipe/models/face_landmarker.task')), true)
  assert.equal(fs.existsSync(path.resolve('wwwroot/lib/mediapipe/wasm/vision_wasm_internal.wasm')), true)
})

test('8. projectLandmarkForCover ánh xạ chuẩn xác lưới MediaPipe khớp video object-fit: cover', () => {
  const { sandbox } = setupWebcamSandbox()
  const mgr = sandbox.window.InterviewWebcamManager

  // Khung rộng 500x230 hiển thị video 640x480 -> scale=500/640, drawW=500, drawH=375, offsetY=-72.5
  const wideTop = mgr.projectLandmarkForCover({ x: 0.5, y: 0.2 }, 640, 480, 500, 230)
  assert.equal(wideTop.x, 250)
  assert.equal(wideTop.y, 2.5) // -72.5 + 0.2 * 375 = 2.5

  // Khung dọc 200x300 hiển thị video 640x480 -> scale=300/480, drawW=400, drawH=300, offsetX=-100
  const tallCenter = mgr.projectLandmarkForCover({ x: 0.5, y: 0.5 }, 640, 480, 200, 300)
  assert.equal(tallCenter.x, 100)
  assert.equal(tallCenter.y, 150)

  const tallLeft = mgr.projectLandmarkForCover({ x: 0.25, y: 0.5 }, 640, 480, 200, 300)
  assert.equal(tallLeft.x, 0) // -100 + 0.25 * 400 = 0
})
