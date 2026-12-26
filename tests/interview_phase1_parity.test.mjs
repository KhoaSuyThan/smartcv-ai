import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';

const repoRoot = process.cwd();
const readText = (relPath) => fs.readFileSync(path.join(repoRoot, relPath), 'utf8');

test('SMARTCV-79. Chấm STAR & sinh câu hỏi chạy ngầm + Hiệu chuẩn chống chấm ảo + Voice STT Web Speech ưu tiên 0ms', () => {
    const calib = readText('Services/StarEvaluationCalibrator.cs');
    const bgSvc = readText('Services/InterviewAiBackgroundService.cs');
    const ivCtrl = readText('Controllers/InterviewController.cs');
    const chatHtml = readText('Views/Interview/PracticeChat.cshtml');
    const prog = readText('Program.cs');

    assert.match(calib, /Calibrate\(/);
    assert.match(calib, /hardCap = 24/);
    assert.match(calib, /hardCap = 38/);
    assert.match(calib, /BuildStarEvaluationPrompt/);
    assert.match(calib, /BuildQuestionBatchPrompt/);

    assert.match(bgSvc, /Channel\.CreateUnbounded/);
    assert.match(bgSvc, /EnqueuePrefetchRound2Questions/);
    assert.match(bgSvc, /EnqueuePrefetchSessionQuestions/);
    assert.match(bgSvc, /EnqueueGradeStarAnswer/);

    assert.match(ivCtrl, /\[HttpGet\("\/Interview\/ChatStatus\/\{sessionId:int\}"\)\]/);
    assert.match(ivCtrl, /EnqueuePrefetchRound2Questions/);
    assert.match(ivCtrl, /EnqueueGradeStarAnswer/);
    assert.match(ivCtrl, /gradingInBackground = true/);

    assert.match(chatHtml, /scv-pending-grade-card/);
    assert.match(chatHtml, /\/Interview\/ChatStatus\//);
    assert.match(chatHtml, /finalizingInBackground/);

    assert.match(prog, /AddSingleton<InterviewAiBackgroundService>/);
    assert.match(prog, /AddHostedService\(sp => sp\.GetRequiredService<InterviewAiBackgroundService>\(\)\)/);
});

test('SMARTCV-81. Schema SQL Server + Phân bậc 3 cấp (70/30/0 · 20/60/20 · 0/35/65) + Ôn nhanh 5 câu + Lộ trình 7 ngày hợp nhất', () => {
    const sql = readText('DtbDoAnCS/SMARTCV_81_82_QuestionBank_AdaptiveLevel_Schema.sql');
    const createSql = readText('DtbDoAnCS/CreateTables.sql');
    const adaptive = readText('Services/AdaptiveLevelService.cs');
    const bankSvc = readText('Services/InterviewQuestionBankService.cs');
    const ivCtrl = readText('Controllers/InterviewController.cs');
    const practiceHtml = readText('Views/Interview/Practice.cshtml');
    const runHtml = readText('Views/Interview/RunDashboard.cshtml');
    const quizHtml = readText('Views/Interview/PracticeQuiz.cshtml');

    assert.match(sql, /CREATE TABLE \[StudentTrackLevels\]/);
    assert.match(sql, /TargetTrackKey/);
    assert.match(sql, /DifficultyLevel/);
    assert.match(sql, /LevelOutcomeJson/);
    assert.match(createSql, /CREATE TABLE \[StudentTrackLevels\]/);

    assert.match(adaptive, /totalCount \* 0\.70/);
    assert.match(adaptive, /totalCount \* 0\.20/);
    assert.match(adaptive, /totalCount \* 0\.65/);
    assert.match(adaptive, /action = "practice_lower"/);
    assert.match(adaptive, /row\.LastRunId == run\.Id/);
    assert.match(adaptive, /Math\.Clamp\(requestedLevel\.Value, LevelBasic, current\)/);

    assert.match(bankSvc, /SelectWeakTopicDrillQuestions/);
    assert.match(bankSvc, /BuildSevenDayRoadmap/);
    assert.match(bankSvc, /GetStudyResourcesForTopics/);

    assert.match(ivCtrl, /\[HttpPost\("\/Interview\/StartWeakTopicDrill"\)\]/);
    assert.match(ivCtrl, /\[HttpPost\("\/Interview\/GenerateStudyPlanAi\/\{runId:int\}"\)\]/);
    assert.match(ivCtrl, /BuildUnifiedStudentRoadmapAsync/);
    assert.match(ivCtrl, /ExtractWeakStudyNotesFromSessions/);

    assert.match(practiceHtml, /id="todayRoadmapBar"/);
    assert.match(practiceHtml, /id="unifiedRoadmapModal"/);
    assert.match(practiceHtml, /id="studentProgressChart"/);
    assert.match(practiceHtml, /id="adaptiveTrackSelect"/);
    assert.match(practiceHtml, /id="btnExportRoadmapIcs"/);
    assert.match(practiceHtml, /BEGIN:VCALENDAR/);

    assert.match(runHtml, /Model\.LevelOutcome != null/);
    assert.match(runHtml, /id="weakStudyNotesModal"/);
    assert.match(runHtml, /openRoadmap = 1|openRoadmap=1/);

    assert.match(quizHtml, /scv_roadmap_done_u_/);
    assert.match(quizHtml, /scorePct >= 60/);
});

test('SMARTCV-82. Kho 680+ đề phủ đủ 12 chuyên ngành 3 bậc + Cổng duyệt 2 bước /QuestionBank + Báo lỗi >= 3 tự tạm rút', () => {
    const bankDir = path.join(repoRoot, 'Data', 'InterviewBanks');
    const baseFiles = [
        'mcq_it_bank.json',
        'code_js_bank.json',
        'code_python_bank.json',
        'code_sql_bank.json',
        'bughunt_bank.json',
        'casestudy_bank.json'
    ];
    let baseTotal = 0;
    for (const f of baseFiles) {
        const arr = JSON.parse(fs.readFileSync(path.join(bankDir, f), 'utf8'));
        assert.ok(Array.isArray(arr) && arr.length > 0, `Kho đề ${f} rỗng`);
        baseTotal += arr.length;
    }

    const expPath = path.join(bankDir, 'seed_expansion_p2.json');
    assert.ok(fs.existsSync(expPath), 'Thiếu seed_expansion_p2.json');
    const exp = JSON.parse(fs.readFileSync(expPath, 'utf8'));
    assert.ok(baseTotal + exp.length >= 680, `Tổng kho cần >= 680 câu, hiện có ${baseTotal + exp.length}`);

    const mcqByTrackDiff = {};
    const origMcq = JSON.parse(fs.readFileSync(path.join(bankDir, 'mcq_it_bank.json'), 'utf8'));
    for (const q of origMcq) {
        const d = q.difficulty === 'easy' ? 1 : (q.difficulty === 'hard' ? 3 : 2);
        mcqByTrackDiff[q.track] ??= { 1: 0, 2: 0, 3: 0 };
        mcqByTrackDiff[q.track][d]++;
    }
    const validBlooms = new Set(['Remember', 'Understand', 'Apply', 'Analyze']);
    for (const item of exp) {
        assert.match(String(item.sourceUrl || ''), /^https:\/\//, `sourceUrl phải là HTTPS ở ${item.externalKey}`);
        assert.ok(validBlooms.has(item.bloomLevel), `bloomLevel không hợp lệ ở ${item.externalKey}`);
        if (item.bankType === 'mcq') {
            mcqByTrackDiff[item.trackKey] ??= { 1: 0, 2: 0, 3: 0 };
            mcqByTrackDiff[item.trackKey][item.difficulty]++;
        }
    }

    for (const tk of ['dotnet', 'java', 'frontend', 'js-ts', 'nodejs', 'python', 'sql-db', 'dsa', 'oop-solid', 'devops-git', 'network-sec', 'ai-qa-mobile']) {
        const st = mcqByTrackDiff[tk];
        assert.ok(st && st[1] >= 6 && st[2] >= 6 && st[3] >= 6, `Ngành ${tk} chưa phủ đủ 3 bậc MCQ`);
    }

    const sql = readText('DtbDoAnCS/SMARTCV_81_82_QuestionBank_AdaptiveLevel_Schema.sql');
    const bankSvc = readText('Services/InterviewQuestionBankService.cs');
    const qbCtrl = readText('Controllers/QuestionBankController.cs');
    const ivCtrl = readText('Controllers/InterviewController.cs');
    const layoutHtml = readText('Views/Shared/_Layout.cshtml');

    assert.match(sql, /CREATE TABLE \[QuestionBankItems\]/);
    assert.match(sql, /CREATE TABLE \[QuestionReports\]/);
    assert.match(bankSvc, /Where\(x => x\.Status == QuestionBankItem\.StatusApproved\)/);
    assert.match(qbCtrl, /Status = QuestionBankItem\.StatusDraft/);
    assert.match(qbCtrl, /ParentSeedId = seed\.Id/);
    assert.match(ivCtrl, /\[HttpPost\("\/Interview\/ReportQuestion"\)\]/);
    assert.match(ivCtrl, /distinctOpenReporters >= 3 && item\.Status == QuestionBankItem\.StatusApproved/);
    assert.match(ivCtrl, /StatusNeedsReview/);
    assert.match(layoutHtml, /href="\/QuestionBank"/);

    for (const v of ['PracticeQuiz.cshtml', 'PracticeCode.cshtml', 'PracticeCaseStudy.cshtml']) {
        const html = readText(`Views/Interview/${v}`);
        assert.match(html, /_QuestionReportModal/, `${v} thiếu _QuestionReportModal`);
        assert.match(html, /scv-btn-report-q/, `${v} thiếu nút báo lỗi câu hỏi`);
    }
});
