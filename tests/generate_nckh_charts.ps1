<#
.SYNOPSIS
    Sinh bộ 3 biểu đồ thực nghiệm NCKH (SMARTCV-23) trực tiếp từ raw JSON.
    Đầu vào:
      - tests/ranking_metrics_report.json
      - tests/benchmark_results.json
    Đầu ra:
      - docs/reports/charts/chart_1_ranking_comparison.png
      - docs/reports/charts/chart_2_latency_profiling.png
      - docs/reports/charts/chart_3_concurrency_scaling.png
#>

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing

$repoRoot = Split-Path -Parent $PSScriptRoot
$rankingPath = Join-Path $repoRoot "tests\ranking_metrics_report.json"
$benchPath   = Join-Path $repoRoot "tests\benchmark_results.json"
$outDir      = Join-Path $repoRoot "docs\reports\charts"

if (-not (Test-Path $outDir)) {
    New-Item -ItemType Directory -Path $outDir -Force | Out-Null
}

$ranking = Get-Content -Path $rankingPath -Raw -Encoding UTF8 | ConvertFrom-Json
$bench   = Get-Content -Path $benchPath   -Raw -Encoding UTF8 | ConvertFrom-Json

function New-Canvas {
    param([int]$W = 1280, [int]$H = 720)
    $bmp = New-Object System.Drawing.Bitmap($W, $H)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::ClearTypeGridFit
    $g.Clear([System.Drawing.Color]::White)
    return @($bmp, $g)
}

function Draw-CenteredText {
    param($g, [string]$text, $font, $brush, [float]$cx, [float]$y)
    $sz = $g.MeasureString($text, $font)
    $g.DrawString($text, $font, $brush, ($cx - $sz.Width / 2.0), $y)
}

function Draw-RightText {
    param($g, [string]$text, $font, $brush, [float]$rx, [float]$y)
    $sz = $g.MeasureString($text, $font)
    $g.DrawString($text, $font, $brush, ($rx - $sz.Width), $y)
}

# ==============================================================================
# CHART 1: SO SANH 4 THUAT TOAN XEP HANG (RANKING METRICS)
# ==============================================================================
function Generate-Chart1 {
    $W = 1280; $H = 720
    $pair = New-Canvas -W $W -H $H
    $bmp = $pair[0]; $g = $pair[1]

    $fTitle    = New-Object System.Drawing.Font("Segoe UI", 18, [System.Drawing.FontStyle]::Bold)
    $fSub      = New-Object System.Drawing.Font("Segoe UI", 11, [System.Drawing.FontStyle]::Regular)
    $fAxis     = New-Object System.Drawing.Font("Segoe UI", 11, [System.Drawing.FontStyle]::Bold)
    $fTick     = New-Object System.Drawing.Font("Segoe UI", 10, [System.Drawing.FontStyle]::Regular)
    $fVal      = New-Object System.Drawing.Font("Segoe UI", 9,  [System.Drawing.FontStyle]::Bold)
    $fFoot     = New-Object System.Drawing.Font("Segoe UI", 9,  [System.Drawing.FontStyle]::Italic)

    $bDark  = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(30, 41, 59))
    $bMuted = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(100, 116, 139))
    $pGrid  = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(226, 232, 240), 1)
    $pAxis  = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(148, 163, 184), 1.5)

    # Tieu de
    Draw-CenteredText $g "SO SÁNH HIỆU QUẢ XẾP HẠNG GIỮA 4 THUẬT TOÁN (SMARTCV-17)" $fTitle $bDark ($W/2) 24
    Draw-CenteredText $g "Tập Pilot 1.0 (N = 6 truy vấn, 36 cặp CV-JD) | Mô hình nhúng: paraphrase-multilingual-MiniLM-L12-v2" $fSub $bMuted ($W/2) 60

    # Du lieu tu JSON
    $s = $ranking.macro_average_summary
    $metrics = @(
        @{ Label = "NDCG@3";       Vals = @([double]$s.ndcg3.exact_keyword, [double]$s.ndcg3.synonym_keyword, [double]$s.ndcg3.pure_embedding, [double]$s.ndcg3.semantic_hybrid) },
        @{ Label = "NDCG@5";       Vals = @([double]$s.ndcg5.exact_keyword, [double]$s.ndcg5.synonym_keyword, [double]$s.ndcg5.pure_embedding, [double]$s.ndcg5.semantic_hybrid) },
        @{ Label = "MAP";          Vals = @([double]$s.map.exact_keyword,   [double]$s.map.synonym_keyword,   [double]$s.map.pure_embedding,   [double]$s.map.semantic_hybrid) },
        @{ Label = "Precision@3";  Vals = @([double]$s.p3.exact_keyword,    [double]$s.p3.synonym_keyword,    [double]$s.p3.pure_embedding,    [double]$s.p3.semantic_hybrid) },
        @{ Label = "Recall@3";     Vals = @([double]$s.r3.exact_keyword,    [double]$s.r3.synonym_keyword,    [double]$s.r3.pure_embedding,    [double]$s.r3.semantic_hybrid) }
    )

    $seriesNames = @(
        "Exact Keyword (BL1)",
        "Synonym Keyword (BL2)",
        "Pure Dense Embedding (BL3)",
        "SmartCV Semantic Hybrid (Đề xuất)"
    )
    $colors = @(
        [System.Drawing.Color]::FromArgb(148, 163, 184), # Slate 400
        [System.Drawing.Color]::FromArgb(100, 116, 139), # Slate 500
        [System.Drawing.Color]::FromArgb(59, 130, 246),  # Blue 500
        [System.Drawing.Color]::FromArgb(16, 185, 129)   # Emerald 500
    )

    # Legend
    $legendY = 102
    $legendX = 150
    for ($i = 0; $i -lt 4; $i++) {
        $br = New-Object System.Drawing.SolidBrush($colors[$i])
        $g.FillRectangle($br, $legendX, $legendY + 2, 18, 14)
        $g.DrawString($seriesNames[$i], $fTick, $bDark, $legendX + 24, $legendY)
        $sz = $g.MeasureString($seriesNames[$i], $fTick)
        $legendX += [int]$sz.Width + 52
    }

    # Plot area (Zoom tu 0.65 den 1.02 de thay ro chenh lech)
    $plotL = 110; $plotR = 1210; $plotT = 148; $plotB = 620
    $plotW = $plotR - $plotL; $plotH = $plotB - $plotT
    $yMin = 0.65; $yMax = 1.02

    # Grid Y
    foreach ($yv in @(0.65, 0.70, 0.75, 0.80, 0.85, 0.90, 0.95, 1.00)) {
        $py = $plotB - (($yv - $yMin) / ($yMax - $yMin)) * $plotH
        $g.DrawLine($pGrid, $plotL, $py, $plotR, $py)
        Draw-RightText $g ("{0:0.00}" -f $yv) $fTick $bMuted ($plotL - 10) ($py - 8)
    }
    $g.DrawLine($pAxis, $plotL, $plotT, $plotL, $plotB)
    $g.DrawLine($pAxis, $plotL, $plotB, $plotR, $plotB)

    # Ve nhom cot
    $groupW = $plotW / $metrics.Count
    $barW = 38
    $gap = 8
    $totalBarsW = 4 * $barW + 3 * $gap

    for ($m = 0; $m -lt $metrics.Count; $m++) {
        $gx = $plotL + $m * $groupW + ($groupW - $totalBarsW) / 2.0
        for ($k = 0; $k -lt 4; $k++) {
            $val = $metrics[$m].Vals[$k]
            $bx = $gx + $k * ($barW + $gap)
            $bh = (($val - $yMin) / ($yMax - $yMin)) * $plotH
            if ($bh -lt 2) { $bh = 2 }
            $by = $plotB - $bh
            $br = New-Object System.Drawing.SolidBrush($colors[$k])
            $g.FillRectangle($br, [float]$bx, [float]$by, [float]$barW, [float]$bh)

            $lbl = "{0:0.000}" -f $val
            Draw-CenteredText $g $lbl $fVal $bDark ($bx + $barW / 2.0) ($by - 18)
        }
        Draw-CenteredText $g $metrics[$m].Label $fAxis $bDark ($plotL + ($m + 0.5) * $groupW) ($plotB + 14)
    }

    # Chu thich chan anh
    Draw-CenteredText $g "Lưu ý: Trục tung bắt đầu từ 0.65 để làm rõ chênh lệch giữa các phương pháp. MRR = 1.0000 cho cả 4 phương pháp. Nguồn: tests/ranking_metrics_report.json" $fFoot $bMuted ($W/2) 675

    $outPath = Join-Path $outDir "chart_1_ranking_comparison.png"
    $bmp.Save($outPath, [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
    Write-Host "Saved: $outPath"
}

# ==============================================================================
# CHART 2: LATENCY PROFILING (MINILM BREAKDOWN + OLLAMA QWEN2.5:3B)
# ==============================================================================
function Generate-Chart2 {
    $W = 1280; $H = 720
    $pair = New-Canvas -W $W -H $H
    $bmp = $pair[0]; $g = $pair[1]

    $fTitle = New-Object System.Drawing.Font("Segoe UI", 17, [System.Drawing.FontStyle]::Bold)
    $fSub   = New-Object System.Drawing.Font("Segoe UI", 10.5, [System.Drawing.FontStyle]::Regular)
    $fPanel = New-Object System.Drawing.Font("Segoe UI", 13, [System.Drawing.FontStyle]::Bold)
    $fAxis  = New-Object System.Drawing.Font("Segoe UI", 10.5, [System.Drawing.FontStyle]::Bold)
    $fTick  = New-Object System.Drawing.Font("Segoe UI", 9.5, [System.Drawing.FontStyle]::Regular)
    $fVal   = New-Object System.Drawing.Font("Segoe UI", 9.5, [System.Drawing.FontStyle]::Bold)
    $fFoot  = New-Object System.Drawing.Font("Segoe UI", 9, [System.Drawing.FontStyle]::Italic)

    $bDark  = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(30, 41, 59))
    $bMuted = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(100, 116, 139))
    $pGrid  = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(226, 232, 240), 1)
    $pAxis  = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(148, 163, 184), 1.5)
    $pBox   = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(226, 232, 240), 1.5)

    Draw-CenteredText $g "PHÂN TÍCH ĐỘ TRỄ PIPELINE AI CỤC BỘ (SMARTCV-18)" $fTitle $bDark ($W/2) 22
    Draw-CenteredText $g "Phần cứng: AMD Ryzen 8C/16T (CPU Inference), 15.42 GB RAM, Windows 11 | Không dùng GPU rời" $fSub $bMuted ($W/2) 56

    # --- PANEL TRAI: Semantic Matcher Warm Latency & Breakdown ---
    $g.DrawRectangle($pBox, 35, 95, 585, 560)
    Draw-CenteredText $g "A. Semantic Matcher MiniLM (1 CV × 10 JDs)" $fPanel $bDark 327 112

    $sm = $bench.semantic_matcher_benchmark
    $barsA = @(
        @{ Label = "Vector`nEmbedding"; Val = [double]$sm.latency_breakdown_ms.dense_vector_embedding; Col = [System.Drawing.Color]::FromArgb(59, 130, 246) },
        @{ Label = "Scoring &`nKnockout"; Val = [double]$sm.latency_breakdown_ms.scoring_and_knockout_rules; Col = [System.Drawing.Color]::FromArgb(16, 185, 129) },
        @{ Label = "Warm`nP50";          Val = [double]$sm.warm_latency_ms.p50;  Col = [System.Drawing.Color]::FromArgb(99, 102, 241) },
        @{ Label = "Warm`nMean";         Val = [double]$sm.warm_latency_ms.mean; Col = [System.Drawing.Color]::FromArgb(139, 92, 246) },
        @{ Label = "Warm`nP95";          Val = [double]$sm.warm_latency_ms.p95;  Col = [System.Drawing.Color]::FromArgb(245, 158, 11) }
    )

    $aL = 105; $aR = 595; $aT = 165; $aB = 560
    $aW = $aR - $aL; $aH = $aB - $aT; $aMax = 500.0

    foreach ($yv in @(0, 100, 200, 300, 400, 500)) {
        $py = $aB - ($yv / $aMax) * $aH
        $g.DrawLine($pGrid, $aL, $py, $aR, $py)
        Draw-RightText $g ("{0} ms" -f $yv) $fTick $bMuted ($aL - 8) ($py - 8)
    }
    $g.DrawLine($pAxis, $aL, $aT, $aL, $aB)
    $g.DrawLine($pAxis, $aL, $aB, $aR, $aB)

    $slotA = $aW / $barsA.Count
    $bwA = 56
    for ($i = 0; $i -lt $barsA.Count; $i++) {
        $v = $barsA[$i].Val
        $barHeight = ($v / $aMax) * $aH
        $bx = $aL + $i * $slotA + ($slotA - $bwA) / 2.0
        $by = $aB - $barHeight
        $br = New-Object System.Drawing.SolidBrush($barsA[$i].Col)
        $g.FillRectangle($br, [float]$bx, [float]$by, [float]$bwA, [float]$barHeight)
        Draw-CenteredText $g ("{0:F1} ms" -f $v) $fVal $bDark ($bx + $bwA / 2.0) ($by - 20)
        $lines = $barsA[$i].Label -split "`n"
        Draw-CenteredText $g $lines[0] $fTick $bDark ($bx + $bwA / 2.0) ($aB + 10)
        if ($lines.Count -gt 1) { Draw-CenteredText $g $lines[1] $fTick $bDark ($bx + $bwA / 2.0) ($aB + 26) }
    }
    Draw-CenteredText $g ("Cold Start: {0:N1} ms | Peak RSS RAM: {1:N1} MB (~1.17 GB)" -f $sm.cold_start_ms, $sm.ram_peak_mb) $fTick $bMuted 327 624

    # --- PANEL PHAI: Ollama Local qwen2.5:3b theo do dai input ---
    $g.DrawRectangle($pBox, 660, 95, 585, 560)
    Draw-CenteredText $g "B. Ollama Local qwen2.5:3b (Q4_K_M) — Rewrite STAR" $fPanel $bDark 952 112

    $ol = $bench.ollama_local_rewrite_benchmark.benchmarks_by_length
    $groupsB = @(
        @{ Label = "Ngắn (85 kt)`n~45 tokens";      Mean = [double]$ol.short.latency_mean_ms;  P50 = [double]$ol.short.latency_p50_ms;  P90 = [double]$ol.short.latency_p90_ms;  TPS = [double]$ol.short.tokens_per_second_mean },
        @{ Label = "Trung bình (178 kt)`n~59 tokens"; Mean = [double]$ol.medium.latency_mean_ms; P50 = [double]$ol.medium.latency_p50_ms; P90 = [double]$ol.medium.latency_p90_ms; TPS = [double]$ol.medium.tokens_per_second_mean },
        @{ Label = "Dài (287 kt)`n~95 tokens";      Mean = [double]$ol.long.latency_mean_ms;   P50 = [double]$ol.long.latency_p50_ms;   P90 = [double]$ol.long.latency_p90_ms;   TPS = [double]$ol.long.tokens_per_second_mean }
    )

    # Legend nho cho Panel B
    $bCols = @(
        [System.Drawing.Color]::FromArgb(59, 130, 246),
        [System.Drawing.Color]::FromArgb(16, 185, 129),
        [System.Drawing.Color]::FromArgb(245, 158, 11)
    )
    $bNames = @("Mean (ms)", "P50 (ms)", "P90 (ms)")
    $lx = 775
    for ($i = 0; $i -lt 3; $i++) {
        $br = New-Object System.Drawing.SolidBrush($bCols[$i])
        $g.FillRectangle($br, $lx, 144, 14, 12)
        $g.DrawString($bNames[$i], $fTick, $bDark, $lx + 20, 141)
        $lx += 115
    }

    $bL = 740; $bR = 1220; $bT = 175; $bB = 560
    $bW = $bR - $bL; $bH = $bB - $bT; $bMax = 11000.0

    foreach ($yv in @(0, 2000, 4000, 6000, 8000, 10000)) {
        $py = $bB - ($yv / $bMax) * $bH
        $g.DrawLine($pGrid, $bL, $py, $bR, $py)
        Draw-RightText $g ("{0:0} s" -f ($yv / 1000.0)) $fTick $bMuted ($bL - 8) ($py - 8)
    }
    $g.DrawLine($pAxis, $bL, $bT, $bL, $bB)
    $g.DrawLine($pAxis, $bL, $bB, $bR, $bB)

    $slotB = $bW / $groupsB.Count
    $bwB = 34; $gapB = 8; $totB = 3 * $bwB + 2 * $gapB
    for ($i = 0; $i -lt $groupsB.Count; $i++) {
        $gx = $bL + $i * $slotB + ($slotB - $totB) / 2.0
        $vals = @($groupsB[$i].Mean, $groupsB[$i].P50, $groupsB[$i].P90)
        for ($k = 0; $k -lt 3; $k++) {
            $v = $vals[$k]
            $barHeight = ($v / $bMax) * $bH
            $bx = $gx + $k * ($bwB + $gapB)
            $by = $bB - $barHeight
            $br = New-Object System.Drawing.SolidBrush($bCols[$k])
            $g.FillRectangle($br, [float]$bx, [float]$by, [float]$bwB, [float]$barHeight)
            Draw-CenteredText $g ("{0:F1}s" -f ($v / 1000.0)) $fVal $bDark ($bx + $bwB / 2.0) ($by - 18)
        }
        $lines = $groupsB[$i].Label -split "`n"
        Draw-CenteredText $g $lines[0] $fTick $bDark ($bL + ($i + 0.5) * $slotB) ($bB + 10)
        Draw-CenteredText $g ($lines[1] + (" | {0:F1} tok/s" -f $groupsB[$i].TPS)) $fTick $bMuted ($bL + ($i + 0.5) * $slotB) ($bB + 26)
    }
    Draw-CenteredText $g "Tốc độ sinh ổn định: 10.53 – 11.86 tokens/s trên CPU | Dung lượng GGUF: 1.80 GiB" $fTick $bMuted 952 624

    Draw-CenteredText $g "Nguồn dữ liệu thô: tests/benchmark_results.json (SMARTCV-18, ngày đo 20/11/2026)" $fFoot $bMuted ($W/2) 678

    $outPath = Join-Path $outDir "chart_2_latency_profiling.png"
    $bmp.Save($outPath, [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
    Write-Host "Saved: $outPath"
}

# ==============================================================================
# CHART 3: CONCURRENCY STRESS TEST (THROUGHPUT vs LATENCY)
# ==============================================================================
function Generate-Chart3 {
    $W = 1280; $H = 720
    $pair = New-Canvas -W $W -H $H
    $bmp = $pair[0]; $g = $pair[1]

    $fTitle = New-Object System.Drawing.Font("Segoe UI", 18, [System.Drawing.FontStyle]::Bold)
    $fSub   = New-Object System.Drawing.Font("Segoe UI", 11, [System.Drawing.FontStyle]::Regular)
    $fAxis  = New-Object System.Drawing.Font("Segoe UI", 11, [System.Drawing.FontStyle]::Bold)
    $fTick  = New-Object System.Drawing.Font("Segoe UI", 10, [System.Drawing.FontStyle]::Regular)
    $fVal   = New-Object System.Drawing.Font("Segoe UI", 10, [System.Drawing.FontStyle]::Bold)
    $fFoot  = New-Object System.Drawing.Font("Segoe UI", 9, [System.Drawing.FontStyle]::Italic)

    $bDark   = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(30, 41, 59))
    $bMuted  = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(100, 116, 139))
    $bBlue   = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(37, 99, 235))
    $bOrange = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(217, 119, 6))
    $bRed    = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(220, 38, 38))
    $pGrid   = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(226, 232, 240), 1)
    $pAxis   = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(148, 163, 184), 1.5)

    Draw-CenteredText $g "KIỂM THỬ ĐA LUỒNG IN-PROCESS: THÔNG LƯỢNG VÀ ĐỘ TRỄ (SMARTCV-18)" $fTitle $bDark ($W/2) 24
    Draw-CenteredText $g "Tổng 72 yêu cầu (ThreadPoolExecutor, hot JD vector cache) | 0 lỗi (100% thành công)" $fSub $bMuted ($W/2) 60

    $c = $bench.concurrency_stress_benchmark
    $pts = @(
        @{ Label = "N = 1`n(2 reqs)";   RPS = [double]$c.concurrency_1.throughput_rps;  Mean = [double]$c.concurrency_1.latency_ms.mean;  P95 = [double]$c.concurrency_1.latency_ms.p95 },
        @{ Label = "N = 5`n(10 reqs)";  RPS = [double]$c.concurrency_5.throughput_rps;  Mean = [double]$c.concurrency_5.latency_ms.mean;  P95 = [double]$c.concurrency_5.latency_ms.p95 },
        @{ Label = "N = 10`n(20 reqs)"; RPS = [double]$c.concurrency_10.throughput_rps; Mean = [double]$c.concurrency_10.latency_ms.mean; P95 = [double]$c.concurrency_10.latency_ms.p95 },
        @{ Label = "N = 20`n(40 reqs)"; RPS = [double]$c.concurrency_20.throughput_rps; Mean = [double]$c.concurrency_20.latency_ms.mean; P95 = [double]$c.concurrency_20.latency_ms.p95 }
    )

    # Legend
    $brBar = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(147, 197, 253))
    $pMean = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(245, 158, 11), 3)
    $pP95  = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(220, 38, 38), 3)

    $g.FillRectangle($brBar, 320, 102, 22, 14)
    $g.DrawString("Thông lượng — Throughput (RPS, trục trái)", $fTick, $bDark, 348, 99)
    $g.DrawLine($pMean, 640, 109, 670, 109)
    $g.DrawString("Độ trễ Mean (ms, trục phải)", $fTick, $bDark, 678, 99)
    $g.DrawLine($pP95, 895, 109, 925, 109)
    $g.DrawString("Độ trễ P95 (ms, trục phải)", $fTick, $bDark, 933, 99)

    $plotL = 120; $plotR = 1150; $plotT = 150; $plotB = 600
    $plotW = $plotR - $plotL; $plotH = $plotB - $plotT
    $rpsMax = 25.0; $latMax = 1400.0

    # Grid & 2 truc Y
    for ($i = 0; $i -le 5; $i++) {
        $frac = $i / 5.0
        $py = $plotB - $frac * $plotH
        $g.DrawLine($pGrid, $plotL, $py, $plotR, $py)
        Draw-RightText $g ("{0:0} RPS" -f ($frac * $rpsMax)) $fTick $bBlue ($plotL - 10) ($py - 8)
        $g.DrawString(("{0:0} ms" -f ($frac * $latMax)), $fTick, $bRed, ($plotR + 10), ($py - 8))
    }
    $g.DrawLine($pAxis, $plotL, $plotT, $plotL, $plotB)
    $g.DrawLine($pAxis, $plotR, $plotT, $plotR, $plotB)
    $g.DrawLine($pAxis, $plotL, $plotB, $plotR, $plotB)

    $slot = $plotW / $pts.Count
    $bw = 86
    $meanCoords = @()
    $p95Coords  = @()

    for ($i = 0; $i -lt $pts.Count; $i++) {
        $cx = $plotL + ($i + 0.5) * $slot
        # Bar RPS
        $barHeight = ($pts[$i].RPS / $rpsMax) * $plotH
        $bx = $cx - $bw / 2.0
        $by = $plotB - $barHeight
        $g.FillRectangle($brBar, [float]$bx, [float]$by, [float]$bw, [float]$barHeight)
        if ($i -eq 3) {
            Draw-CenteredText $g ("{0:F2} RPS" -f $pts[$i].RPS) $fVal $bBlue $cx ($by + 12)
        } else {
            Draw-CenteredText $g ("{0:F2} RPS" -f $pts[$i].RPS) $fVal $bBlue $cx ($by - 22)
        }

        # Line coords
        $my = $plotB - ($pts[$i].Mean / $latMax) * $plotH
        $py95 = $plotB - ($pts[$i].P95 / $latMax) * $plotH
        $meanCoords += (New-Object System.Drawing.PointF([float]$cx, [float]$my))
        $p95Coords  += (New-Object System.Drawing.PointF([float]$cx, [float]$py95))

        $lines = $pts[$i].Label -split "`n"
        Draw-CenteredText $g $lines[0] $fAxis $bDark $cx ($plotB + 10)
        Draw-CenteredText $g $lines[1] $fTick $bMuted $cx ($plotB + 30)
    }

    # Ve duong
    for ($i = 0; $i -lt ($pts.Count - 1); $i++) {
        $g.DrawLine($pMean, $meanCoords[$i], $meanCoords[$i + 1])
        $g.DrawLine($pP95,  $p95Coords[$i],  $p95Coords[$i + 1])
    }

    # Ve diem & nhan
    for ($i = 0; $i -lt $pts.Count; $i++) {
        $mc = $meanCoords[$i]; $pc = $p95Coords[$i]
        $g.FillEllipse($bOrange, $mc.X - 5, $mc.Y - 5, 10, 10)
        $g.FillEllipse($bRed,    $pc.X - 5, $pc.Y - 5, 10, 10)

        $offP95X = 52; $offP95Y = -22
        $offMeanX = -56; $offMeanY = 8
        if ($i -eq 0) { $offP95X = 48; $offP95Y = -20; $offMeanX = -52; $offMeanY = 4 }
        if ($i -eq 3) { $offP95X = 56; $offP95Y = -20; $offMeanX = -62; $offMeanY = -8 }
        Draw-CenteredText $g ("{0:F1} ms" -f $pts[$i].P95)  $fVal $bRed    ($pc.X + $offP95X)  ($pc.Y + $offP95Y)
        Draw-CenteredText $g ("{0:F1} ms" -f $pts[$i].Mean) $fVal $bOrange ($mc.X + $offMeanX) ($mc.Y + $offMeanY)
    }

    Draw-CenteredText $g "Điểm bão hòa thông lượng: N = 10 workers (19.62 RPS). Khi N = 20, thông lượng giảm còn 17.38 RPS và P95 tăng lên 1,211.4 ms. Nguồn: tests/benchmark_results.json" $fFoot $bMuted ($W/2) 675

    $outPath = Join-Path $outDir "chart_3_concurrency_scaling.png"
    $bmp.Save($outPath, [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
    Write-Host "Saved: $outPath"
}

Generate-Chart1
Generate-Chart2
Generate-Chart3
Write-Host "All 3 NCKH charts generated successfully."
