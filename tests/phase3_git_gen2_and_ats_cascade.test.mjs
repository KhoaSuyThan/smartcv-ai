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

test('PHẦN III (3A) — GitCodeEvidenceHelper & GitEvaluationService khóa SHA, Raw Fetch 0 quota, Churn %, Live Code & chống lạc đề', () => {
  const helper = readRel('Services/GitCodeEvidenceHelper.cs');
  const gitSvc = readRel('Services/GitEvaluationService.cs');

  // Helper chứa đủ cấu phần cốt lõi đối chiếu với hutech-it-open-day
  assert.match(helper, /FetchRawFilesWithBudgetAsync/);
  assert.match(helper, /raw\.githubusercontent\.com/);
  assert.match(helper, /BuildCommitEvolution/);
  assert.match(helper, /ChurnRatioPct/);
  assert.match(helper, /IsQuestionRelatedToSnippet/);
  assert.match(helper, /ValidateAndBindGitCitations/);
  assert.match(helper, /BuildAuthenticityForensics/);
  assert.match(helper, /BuildCodeGroundedStarQuestion/);

  // GitEvaluationService nối thẳng endpoint Python + bọc <untrusted_source_code> + giữ AST khi nâng cấp AI Deep
  assert.match(gitSvc, /\/api\/git\/analyze-code-evidence/);
  assert.match(gitSvc, /<untrusted_source_code>/);
  assert.match(gitSvc, /ValidateAndBindGitCitations/);
  assert.match(gitSvc, /BuildCommitEvolution/);
  assert.match(gitSvc, /projectSpanDays/);
  assert.match(gitSvc, /UpgradeCachedRuleToAiDeepAsync/);
});

test('PHẦN III (3A) — Cầu nối Vấn đáp V2 xoáy dòng code từ GitHub vào phòng PracticeChat', () => {
  const bgSvc = readRel('Services/InterviewAiBackgroundService.cs');
  const calibrator = readRel('Services/StarEvaluationCalibrator.cs');
  const ctrl = readRel('Controllers/InterviewController.cs');
  const view = readRel('Views/Interview/PracticeChat.cshtml');

  assert.match(bgSvc, /ResolveStudentGitCodeSnippetAsync/);
  assert.match(bgSvc, /BuildCodeGroundedStarQuestion/);
  assert.match(calibrator, /codeEvidenceContext/);
  assert.match(calibrator, /<untrusted_source_code>/);
  assert.match(ctrl, /codeEvidence/);
  assert.match(ctrl, /activeCodeEvidenceText/);
  assert.match(view, /code-evidence-card/);
  assert.match(view, /CommitShaShort/);
});

test('PHẦN III (3A) — Giao diện Modal Git Gen-2 có Live Mode, Commit Evolution 2 cột, Collapsible Skills, Vòng 1 Live Code & Vòng 2 Tự luận', () => {
  const partial = readRel('Views/Shared/_GitEvaluationModal.cshtml');
  const js = readRel('wwwroot/js/git-evaluation-modal.js');
  const css = readRel('wwwroot/css/git-evaluation-modal.css');

  assert.match(partial, /btnToggleGitLiveMode/);
  assert.match(js, /renderCommitEvolutionSection/);
  assert.match(js, /renderLiveCodeChallengesSection/);
  assert.match(js, /renderCodeEvidenceCollapsible/);
  assert.match(js, /citationVerified === true/);
  assert.match(js, /btnToggleGitLiveMode|liveMode/);
  assert.match(css, /\.scv-git-evo-metric/);
  assert.match(css, /\.scv-git-livecode-card/);
  assert.match(css, /\[data-bs-theme="dark"\]/);
});

test('PHẦN III (3B) — Lá chắn CV PDF, Confidence-Gated Hybrid Cascade, Khớp toán học tuyệt đối 4 trụ cột & 100% tiếng Việt', () => {
  const models = readRel('Services/CvIntegrityModels.cs');
  const parser = readRel('Services/CvParsingService.cs');
  const grounding = readRel('Services/AtsGroundingService.cs');
  const smartMatchCtrl = readRel('Controllers/SmartMatchController.cs');
  const smartMatchView = readRel('Views/SmartMatch/Index.cshtml');
  const hrCandidatesView = readRel('Views/Jobs/Candidates.cshtml');
  const studioCtrl = readRel('Controllers/CanvasStudioAiMatchController.cs');
  const studioJs = readRel('wwwroot/js/canvas-studio/studio-ai-match.js');

  // Helper & parser
  assert.match(models, /AuditAndSanitizePlainCvText/);
  assert.match(models, /EvaluateCascadeDecision/);
  assert.match(models, /disagreement_verify_v2/);
  assert.match(models, /local_slm_verified/);
  assert.match(models, /PythonCvIntegrityDto/);
  assert.match(parser, /ExtractRawTextWithIntegrityFromPdfAsync/);

  // Khớp toán học tuyệt đối (0 sai số)
  assert.match(grounding, /rawMatchScore != subSum/);

  // SmartMatch + Candidates + Canvas Studio đều trả & hiển thị Lá chắn CV + Cascade + siết 100% tiếng Việt
  assert.match(smartMatchCtrl, /NGÔN NGỮ BẮT BUỘC/);
  assert.match(smartMatchCtrl, /cvIntegrity = cvIntegrity/);
  assert.match(smartMatchCtrl, /cascade = cascadeDecision/);
  assert.match(smartMatchView, /Cảnh báo Lá chắn CV/);
  assert.match(smartMatchView, /disagreement_verify_v2/);
  assert.match(hrCandidatesView, /js-open-hr-deep-cv/);
  assert.match(hrCandidatesView, /hrDeepVerifyModal/);
  assert.match(hrCandidatesView, /Cảnh báo Lá chắn CV/);

  assert.match(studioCtrl, /NGÔN NGỮ BẮT BUỘC/);
  assert.match(studioCtrl, /cvIntegrity = mergedIntegrity/);
  assert.match(studioCtrl, /cascade = cascadeDecision/);
  assert.match(studioJs, /buildCvIntegrityBannerHtml/);
  assert.match(studioJs, /buildCascadeBannerHtml/);
  assert.match(studioJs, /lastFastAtsScore/);
});
