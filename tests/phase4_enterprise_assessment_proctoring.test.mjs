import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);
const rootDir = path.resolve(__dirname, '..');

function readRel(relPath) {
  return fs.readFileSync(path.join(rootDir, relPath), 'utf8');
}

test('PHẦN IV (4A) — Schema SQL Server, Models, Initializer & Quy chế Proctoring tập trung của Admin', () => {
  const sqlSchema = readRel('DtbDoAnCS/SMARTCV_Enterprise_Assessment_Schema.sql');
  const createTables = readRel('DtbDoAnCS/CreateTables.sql');
  const initSvc = readRel('Services/EnterpriseAssessmentDatabaseInitializer.cs');
  const program = readRel('Program.cs');
  const adminView = readRel('Views/Admin/GeminiConfig.cshtml');
  const ivCfgSvc = readRel('Services/InterviewConfigService.cs');

  assert.match(sqlSchema, /CREATE TABLE \[EnterpriseAssessments\]/);
  assert.match(sqlSchema, /CREATE TABLE \[EnterpriseAssessmentQuestions\]/);
  assert.match(sqlSchema, /ON DELETE NO ACTION/);
  assert.match(sqlSchema, /EnterpriseMaxOutCount/);
  assert.match(sqlSchema, /EnterpriseMaxOutSeconds/);
  assert.match(createTables, /CREATE TABLE \[EnterpriseAssessments\]/);
  assert.match(initSvc, /EnsureSchemaAsync/);
  assert.match(program, /EnterpriseAssessmentDatabaseInitializer\.EnsureSchemaAsync/);
  assert.match(program, /IEnterpriseAssessmentService, EnterpriseAssessmentService/);
  assert.match(adminView, /ivEnterpriseMaxOutCount/);
  assert.match(adminView, /ivEnterpriseMaxOutSeconds/);
  assert.match(ivCfgSvc, /GetEnterpriseProctorPolicyAsync/);
});

test('PHẦN IV (4B/4C) — Phòng PV Online 2 Vòng & MediaPipe Proctoring 7 lớp tự host offline', () => {
  const proctorJs = readRel('wwwroot/js/enterprise-proctor.js');
  const takeView = readRel('Views/EnterpriseAssessment/Take.cshtml');
  const ctrl = readRel('Controllers/EnterpriseAssessmentController.cs');

  // Đường dẫn MediaPipe offline trong DoAnWeb phải tồn tại thật trên ổ đĩa
  assert.ok(fs.existsSync(path.join(rootDir, 'wwwroot/lib/mediapipe/vision_bundle.mjs')));
  assert.ok(fs.existsSync(path.join(rootDir, 'wwwroot/lib/mediapipe/models/face_landmarker.task')));
  assert.match(proctorJs, /\/lib\/mediapipe\/models\/face_landmarker\.task/);

  // 5 hành vi khách quan + cooldown 12s + probePreviewFace + setVideoElement + isFrameDarkOrBlocked
  assert.match(proctorJs, /multi_face/);
  assert.match(proctorJs, /face_absent/);
  assert.match(proctorJs, /gaze_offscreen/);
  assert.match(proctorJs, /looking_down/);
  assert.match(proctorJs, /COOLDOWN_MS\s*=\s*12000/);
  assert.match(proctorJs, /probePreviewFace/);
  assert.match(proctorJs, /isFrameDarkOrBlocked/);
  assert.match(proctorJs, /setVideoElement/);

  // Take.cshtml: Consent Gate, Fallback no_camera_device, Mic AudioContext, TTS preload, Date.now(), Keystroke Burst, Dark Mode
  assert.match(takeView, /no_camera_device/);
  assert.match(takeView, /createAnalyser/);
  assert.match(takeView, /SmartCvTts\.preload/);
  assert.match(takeView, /keystroke_burst/);
  assert.match(takeView, /Date\.now\(\)\s*-\s*awayStartMs/);
  assert.match(takeView, /\[data-bs-theme="dark"\]/);

  // Controller dùng System.Text.Json.JsonSerializer.Serialize cho AssessmentJson tránh {"ValueKind":1}
  assert.match(ctrl, /System\.Text\.Json\.JsonSerializer\.Serialize/);
  assert.match(ctrl, /\/api\/tts\/speak/);
});

test('PHẦN IV (4D) — Giao diện HR gom đề 4 nguồn (3 nút gom nhanh), Modal 2 cột & Thông báo 2 kênh', () => {
  const modalPartial = readRel('Views/Shared/_EnterpriseAssessmentModal.cshtml');
  const hrJs = readRel('wwwroot/js/enterprise-assessment-hr.js');
  const gitJs = readRel('wwwroot/js/git-evaluation-modal.js');
  const candidatesView = readRel('Views/Jobs/Candidates.cshtml');
  const smartMatchView = readRel('Views/SmartMatch/Index.cshtml');
  const svc = readRel('Services/EnterpriseAssessmentService.cs');

  // Modal 2 cột + Tab báo cáo chống gian lận
  assert.match(modalPartial, /enterpriseAssessmentModal/);
  assert.match(modalPartial, /max-height:\s*62vh/);
  assert.match(modalPartial, /btnEaHrSendAssessment/);
  assert.match(modalPartial, /eaHrTabReport/);
  assert.match(hrJs, /addBatchQuestions/);
  assert.match(hrJs, /addSingleQuestion/);

  // 3 nút gom nhanh 1 chạm: Lưu tất cả V1, Lưu tất cả V2 (Git) & Lưu tất cả vào PV (CV sâu)
  assert.match(gitJs, /scv-btn-queue-all-v1/);
  assert.match(gitJs, /scv-btn-queue-all-v2/);
  assert.match(candidatesView, /js-open-ea-modal/);
  assert.match(candidatesView, /js-hr-cv-queue-all/);
  assert.match(smartMatchView, /js-sm-cv-queue-all/);

  // Phát hành gửi đồng thời Notification (chuông) + Email
  assert.match(svc, /NotificationController\.CreateNotification/);
  assert.match(svc, /SendEmailAsync/);
});
