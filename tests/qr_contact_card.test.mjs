import assert from 'node:assert/strict'
import test from 'node:test'
import fs from 'node:fs'
import vm from 'node:vm'
import path from 'node:path'
import { createRequire } from 'node:module'

const require = createRequire(import.meta.url)

function loadQrModule() {
  const qrLibCode = fs.readFileSync(path.resolve('wwwroot/lib/qrcode/qrcode.js'), 'utf8')
  const appCode = fs.readFileSync(path.resolve('wwwroot/js/qr-contact-card.js'), 'utf8')

  const sandbox = {
    console,
    TextEncoder,
    TextDecoder,
    URL,
    Blob,
    Set,
    Array,
    Math,
    Number,
    String,
    Boolean,
    Object,
    setTimeout,
    clearTimeout,
    document: {
      getElementById: () => null,
      createElement: () => ({
        addEventListener: () => {},
        classList: { add: () => {}, remove: () => {}, toggle: () => {} }
      }),
      body: { appendChild: () => {}, removeChild: () => {} }
    },
    window: null
  }
  sandbox.window = sandbox
  sandbox.globalThis = sandbox

  vm.runInNewContext(qrLibCode, sandbox)
  vm.runInNewContext(appCode, sandbox)
  return sandbox.window.SmartCvQrContact
}

function loadJsQrIfAvailable() {
  const localPath = path.resolve('scratch/qr-tools/node_modules/jsqr/dist/jsQR.js')
  if (!fs.existsSync(localPath)) return null
  return require(localPath)
}

function matrixToRgbaBuffer(matrix, opts = {}) {
  const quietZone = opts.quietZone ?? matrix.quietZone ?? 4
  const scale = opts.scale ?? 8
  const bg = opts.bg ?? [255, 255, 255]
  const fg = opts.fg ?? [0, 0, 0]
  const totalModules = matrix.moduleCount + quietZone * 2
  const size = totalModules * scale
  const data = new Uint8ClampedArray(size * size * 4)

  for (let y = 0; y < size; y++) {
    const modR = Math.floor(y / scale) - quietZone
    for (let x = 0; x < size; x++) {
      const modC = Math.floor(x / scale) - quietZone
      const inBounds = modR >= 0 && modR < matrix.moduleCount && modC >= 0 && modC < matrix.moduleCount
      const isDark = inBounds && matrix.isDark(modR, modC)
      const color = isDark ? fg : bg
      const idx = (y * size + x) * 4
      data[idx] = color[0]
      data[idx + 1] = color[1]
      data[idx + 2] = color[2]
      data[idx + 3] = 255
    }
  }
  return { data, width: size, height: size }
}

function boxBlurRgba(buffer, width, height) {
  const out = new Uint8ClampedArray(buffer.length)
  for (let y = 0; y < height; y++) {
    for (let x = 0; x < width; x++) {
      let r = 0, g = 0, b = 0, count = 0
      for (let dy = -1; dy <= 1; dy++) {
        for (let dx = -1; dx <= 1; dx++) {
          const nx = Math.min(width - 1, Math.max(0, x + dx))
          const ny = Math.min(height - 1, Math.max(0, y + dy))
          const idx = (ny * width + nx) * 4
          r += buffer[idx]
          g += buffer[idx + 1]
          b += buffer[idx + 2]
          count++
        }
      }
      const oIdx = (y * width + x) * 4
      out[oIdx] = Math.round(r / count)
      out[oIdx + 1] = Math.round(g / count)
      out[oIdx + 2] = Math.round(b / count)
      out[oIdx + 3] = 255
    }
  }
  return out
}

const sampleContact = {
  fullName: 'Nguyễn Đức Huy',
  jobTitle: 'Kỹ sư Phần mềm .NET & AI',
  portfolioUrl: 'https://smartcv.local/p/nguyen-duc-huy',
  cvUrl: 'https://smartcv.local/cv/p/nguyen-duc-huy',
  location: 'TP. Hồ Chí Minh',
  summary: 'Xây dựng hệ thống web ASP.NET Core và AI tối ưu hiệu năng.',
  email: 'huy.nguyen@example.com',
  phone: '+84 909 123 456',
  socialLinks: [
    { title: 'GitHub', url: 'https://github.com/nguyenduchuy' },
    { title: 'XSS', url: 'javascript:alert(1)' }
  ],
  slug: 'nguyen-duc-huy',
  canSharePrivateContact: true,
  isOwner: true
}

test('1. Privacy-by-Default: mặc định KHÔNG nhúng Email, SĐT, Địa điểm và Ghi chú', () => {
  const qr = loadQrModule()
  const contact = qr.sanitizeContactSource(sampleContact)
  const def = qr.createDefaultSelection(contact)

  assert.equal(def.includeEmail, false)
  assert.equal(def.includePhone, false)
  assert.equal(def.includeLocation, false)
  assert.equal(def.includeNote, false)
  assert.equal(def.includeCvUrl, false)
  assert.deepEqual(JSON.parse(JSON.stringify(def.includeSocialIndices)), [])

  const payload = qr.buildSharePayload(contact, def)
  assert.equal(payload.valid, true)
  assert.equal(payload.hasPrivatePii, false)
  assert.equal(payload.payloadText.includes('huy.nguyen@example.com'), false)
  assert.equal(payload.payloadText.includes('909123456'), false)
  assert.equal(payload.payloadText.includes('FN:Nguyễn Đức Huy'), true)
  assert.equal(payload.payloadText.includes('URL:https://smartcv.local/p/nguyen-duc-huy'), true)
})

test('2. Chặn rò rỉ PII khi canSharePrivateContact = false ngay cả khi ép bật Email/SĐT', () => {
  const qr = loadQrModule()
  const restricted = qr.sanitizeContactSource({
    ...sampleContact,
    canSharePrivateContact: false,
    isOwner: false
  })

  assert.equal(restricted.email, '')
  assert.equal(restricted.phone, '')

  const payload = qr.buildSharePayload(restricted, {
    includeEmail: true,
    includePhone: true
  })
  assert.equal(payload.valid, true)
  assert.equal(payload.hasPrivatePii, false)
  assert.equal(payload.payloadText.includes('EMAIL'), false)
  assert.equal(payload.payloadText.includes('TEL'), false)
})

test('3. Chủ động chọn chia sẻ Email/SĐT/Khu vực/Social cập nhật Preview & cảnh báo PII chính xác', () => {
  const qr = loadQrModule()
  const payload = qr.buildSharePayload(sampleContact, {
    includeEmail: true,
    includePhone: true,
    includeLocation: true,
    includeNote: true,
    includeSocialIndices: [0]
  })

  assert.equal(payload.valid, true)
  assert.equal(payload.hasPrivatePii, true)
  assert.deepEqual(JSON.parse(JSON.stringify(payload.privateFieldsIncluded)), ['Email', 'Số điện thoại'])
  assert.equal(payload.payloadText.includes('EMAIL;TYPE=INTERNET:huy.nguyen@example.com'), true)
  assert.equal(payload.payloadText.includes('TEL;TYPE=CELL:+84909123456'), true)
  assert.equal(payload.payloadText.includes('ADR;TYPE=WORK:;;;TP. Hồ Chí Minh;;;'), true)
  assert.equal(payload.payloadText.includes('URL:https://github.com/nguyenduchuy'), true)
  // XSS social link javascript: phải bị loại bỏ hoàn toàn
  assert.equal(payload.payloadText.includes('javascript:'), false)
})

test('4. Chuẩn vCard 3.0 cho iOS & Android: CRLF, tách họ tên N:, escape ký tự và chống CR/LF injection', () => {
  const qr = loadQrModule()
  assert.deepEqual(JSON.parse(JSON.stringify(qr.splitVietnameseName('Nguyễn Đức Huy'))), { family: 'Nguyễn', given: 'Huy', middle: 'Đức' })
  assert.deepEqual(JSON.parse(JSON.stringify(qr.splitVietnameseName('Trần An'))), { family: 'Trần', given: 'An', middle: '' })
  assert.deepEqual(JSON.parse(JSON.stringify(qr.splitVietnameseName('Huy'))), { family: '', given: 'Huy', middle: '' })

  const dirty = {
    ...sampleContact,
    fullName: 'Lê; Văn, Sơn\r\nTEL;TYPE=CELL:0999999999',
    jobTitle: 'Dev\\AI; Lead, 2026'
  }
  const payload = qr.buildSharePayload(dirty, qr.createDefaultSelection(dirty))
  assert.equal(payload.valid, true)
  assert.equal(payload.payloadText.startsWith('BEGIN:VCARD\r\nVERSION:3.0\r\n'), true)
  assert.equal(payload.payloadText.endsWith('\r\nEND:VCARD'), true)
  // Không xuất hiện dòng TEL tiêm nhiễm riêng lẻ
  assert.equal(payload.payloadText.includes('\r\nTEL;'), false)
  assert.equal(payload.payloadText.includes('TITLE:Dev\\\\AI\\; Lead\\, 2026'), true)
  assert.equal(qr.buildVCardFileName('Nguyễn Đức Huy', 'nguyen-duc-huy'), 'danh-thiep-nguyen-duc-huy.vcf')
})

test('5. Chế độ chỉ URL tạo mã gọn nhẹ, không mang PII và xác thực http/https', () => {
  const qr = loadQrModule()
  const payload = qr.buildSharePayload(sampleContact, {
    mode: 'url',
    includeEmail: true,
    includePhone: true
  })
  assert.equal(payload.valid, true)
  assert.equal(payload.hasPrivatePii, false)
  assert.equal(payload.payloadText, 'https://smartcv.local/p/nguyen-duc-huy')
})

test('6. Giải mã QR cấp độ pixel bằng jsQR (UTF-8, iOS/Android vCard, ECC M/Q/H, mô phỏng bản in 2.5cm mờ & vết bẩn)', () => {
  const qr = loadQrModule()
  const jsQR = loadJsQrIfAvailable()

  const cases = [
    {
      name: 'vCard mặc định (tiếng Việt UTF-8, không PII)',
      payload: qr.buildSharePayload(sampleContact, qr.createDefaultSelection(sampleContact)).payloadText,
      ec: 'M'
    },
    {
      name: 'vCard đầy đủ có Email & SĐT opt-in',
      payload: qr.buildSharePayload(sampleContact, {
        includeEmail: true,
        includePhone: true,
        includeLocation: true,
        includeSocialIndices: [0]
      }).payloadText,
      ec: 'Q'
    },
    {
      name: 'URL-only công khai',
      payload: qr.buildSharePayload(sampleContact, { mode: 'url' }).payloadText,
      ec: 'H'
    }
  ]

  for (const c of cases) {
    const matrix = qr.generateQrMatrix(c.payload, c.ec)
    if (jsQR) {
      const img = matrixToRgbaBuffer(matrix, { quietZone: 4, scale: 8 })
      const decoded = jsQR(img.data, img.width, img.height, { inversionAttempts: 'dontInvert' })
      assert.ok(decoded, `jsQR phải giải mã thành công: ${c.name}`)
      const decodedText = Buffer.from(decoded.binaryData).toString('utf8')
      assert.equal(decodedText, c.payload, `Nội dung giải mã phải khớp 100% từng ký tự UTF-8: ${c.name}`)
    }

    // Kiểm tra SVG có Quiet Zone >= 4 và tương phản #FFFFFF / #000000
    const svg = qr.renderQrSvg(matrix)
    assert.equal(svg.includes('shape-rendering="crispEdges"'), true)
    assert.equal(svg.includes('fill="#FFFFFF"'), true)
    assert.equal(svg.includes('fill="#000000"'), true)
    const expectedTotal = matrix.moduleCount + 8
    assert.equal(svg.includes(`viewBox="0 0 ${expectedTotal} ${expectedTotal}"`), true)
  }

  const printPayload = qr.buildSharePayload(sampleContact, qr.createDefaultSelection(sampleContact)).payloadText
  const printMatrix = qr.generateQrMatrix(printPayload, 'Q')

  if (jsQR) {
    // Mô phỏng bản in thực tế: kích thước nhỏ 2.5cm @ 150dpi (~148px), giấy ngà #F5F4EE, mực #222222, lem mực nhẹ 3x3 blur
    const printScale = Math.max(4, Math.floor(168 / (printMatrix.moduleCount + 8)))
    const rawPrint = matrixToRgbaBuffer(printMatrix, {
      quietZone: 4,
      scale: printScale,
      bg: [245, 244, 238],
      fg: [34, 34, 34]
    })
    const blurredPrint = boxBlurRgba(rawPrint.data, rawPrint.width, rawPrint.height)
    const decodedPrint = jsQR(blurredPrint, rawPrint.width, rawPrint.height, { inversionAttempts: 'dontInvert' })
    assert.ok(decodedPrint, 'Bản in 2.5cm trên giấy ngà hơi lem mực phải giải mã được')
    assert.equal(Buffer.from(decodedPrint.binaryData).toString('utf8'), printPayload)

    // Mô phỏng vết bẩn/mất nét ~6% vùng trung tâm trên bản in mức ECC H (30%)
    const dirtyImg = matrixToRgbaBuffer(qr.generateQrMatrix(printPayload, 'H'), { quietZone: 4, scale: 6 })
    const cxStart = Math.floor(dirtyImg.width * 0.45)
    const cxEnd = Math.floor(dirtyImg.width * 0.55)
    for (let y = cxStart; y < cxEnd; y++) {
      for (let x = cxStart; x < cxEnd; x++) {
        const idx = (y * dirtyImg.width + x) * 4
        dirtyImg.data[idx] = 255
        dirtyImg.data[idx + 1] = 255
        dirtyImg.data[idx + 2] = 255
      }
    }
    const decodedDamaged = jsQR(dirtyImg.data, dirtyImg.width, dirtyImg.height, { inversionAttempts: 'dontInvert' })
    assert.ok(decodedDamaged, 'Mã QR mức ECC H bị che mờ cục bộ giữa mã vẫn phải giải mã được')
    assert.equal(Buffer.from(decodedDamaged.binaryData).toString('utf8'), printPayload)
  }

  // Kiểm tra HTML bản in nền sáng tuyệt đối và kích thước vật lý cm
  const printHtml = qr.buildPrintSheetHtml(printMatrix, sampleContact, { mode: 'vcard', includedFields: [{ label: 'Họ và tên', value: 'Nguyễn Đức Huy' }] }, 3.5)
  assert.equal(printHtml.includes('color-scheme: light;'), true)
  assert.equal(printHtml.includes('width: 3.5cm;'), true)
})
