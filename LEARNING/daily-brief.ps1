<#
.SYNOPSIS
    生成每日简报，汇总里程碑、本段实验和验收条件。

.DESCRIPTION
    从 LEARNING/PROGRESS.md 的状态块与任务清单里解析出进度，渲染成人可读的简报，
    写到两个位置，供任意 AI 壳（DSH、ZCode 等）读取：

        .daily/TODAY.md      —— 始终是最新一期（稳定入口，壳只需读这一个）
        .daily/<日期>.md     —— 当天归档

    幂等：同一天重复运行不会覆盖已生成的 TODAY.md，只打印「已生成」。
    需要重新生成时加 -Force。

    退出码：0 = 已有简报或生成成功；1 = 解析失败。

.PARAMETER Force
    即使当天简报已存在也重新生成。

.PARAMETER Quiet
    不打印简报正文（供计划任务使用）。

.EXAMPLE
    pwsh -NoProfile -File LEARNING/daily-brief.ps1
    pwsh -NoProfile -File LEARNING/daily-brief.ps1 -Force
#>
[CmdletBinding()]
param(
    [switch]$Force,
    [switch]$Quiet,
    [string]$ProjectPath
)

$ErrorActionPreference = 'Stop'
$OutputEncoding = [System.Text.Encoding]::UTF8

if (-not $ProjectPath) { $ProjectPath = Split-Path -Parent $PSScriptRoot }

$progressPath = Join-Path $ProjectPath 'LEARNING\PROGRESS.md'
$roadmapPath  = Join-Path $ProjectPath 'LEARNING\ROADMAP.md'
$dailyDir     = Join-Path $ProjectPath '.daily'

if (-not (Test-Path $progressPath)) { throw "找不到 $progressPath" }
New-Item -ItemType Directory -Force -Path $dailyDir | Out-Null

$today     = (Get-Date).ToString('yyyy-MM-dd')
$todayFile = Join-Path $dailyDir "$today.md"
$liveFile  = Join-Path $dailyDir 'TODAY.md'

if ((Test-Path $todayFile) -and (Test-Path $liveFile) -and ((Get-Content $liveFile -Encoding utf8 -TotalCount 1) -like "*$today*") -and -not $Force) {
    if (-not $Quiet) {
        Write-Host "今日简报已存在：$todayFile" -ForegroundColor Yellow
        Write-Host (Get-Content $todayFile -Raw -Encoding UTF8)
    }
    exit 0
}

$raw = Get-Content $progressPath -Raw -Encoding UTF8

# ── 解析顶部状态块 ──
function Get-StateField {
    param([string]$Text, [string]$Field)
    $m = [regex]::Match($Text, '(?m)^\s*' + [regex]::Escape($Field) + ':\s*(.*?)\s*$')
    if (-not $m.Success) { return '' }
    return ($m.Groups[1].Value -replace '^\s*"|"\s*$', '').Trim()
}

$stage    = Get-StateField $raw '当前阶段'
$task     = Get-StateField $raw '当前任务'
$status   = Get-StateField $raw '任务状态'
$activeOn = Get-StateField $raw '激活主机'
$nextIn   = Get-StateField $raw '下一段入口'

# ── 统计里程碑完成度 ──
$allTasks = [regex]::Matches($raw, '(?m)^- \[( |x|~)\]\s+\*\*(T\d+\.\d+)\*\*\s+(.+?)\s*$')
$total = $allTasks.Count
$done  = 0; $doing = 0
$perStage = @{}
foreach ($m in $allTasks) {
    $mark = $m.Groups[1].Value
    $id   = $m.Groups[2].Value
    $st   = "stage" + ($id -replace '^T(\d+)\..*$', '$1')
    if (-not $perStage.ContainsKey($st)) { $perStage[$st] = @{ done = 0; total = 0 } }
    $perStage[$st].total++
    if ($mark -eq 'x') { $done++; $perStage[$st].done++ }
    elseif ($mark -eq '~') { $doing++ }
}

# ── 尾注（区分「今天」与「昨天」）──
$notes = ($raw -split "`r?`n") | Where-Object { $_ -match '^- (\d{4}-\d{2}-\d{2}) \|' }
$yesterday = (Get-Date).AddDays(-1).ToString('yyyy-MM-dd')
$todayNotes     = $notes | Where-Object { $_ -match "^- $today \|" }
$yesterdayNotes = $notes | Where-Object { $_ -match "^- $yesterday \|" }

function Format-Notes {
    param($Items)
    if (-not $Items -or $Items.Count -eq 0) { return '（无记录）' }
    return (($Items | ForEach-Object { $_ -replace '^- ', '  - ' }) -join "`n")
}

# 保留多行任务说明，包括第八行之后的验收补充。展示上限为 40 行，冻结条件以卡为准。
$details=@()
$collect=$false
foreach($line in ($raw -split "\r?\n")){
    if($line -match '^- \[[ x~]\]\s+\*\*(T\d+\.\d+)\*\*'){
        if($collect){break}
        $collect=($Matches[1] -eq $task)
        continue
    }
    if($collect){
        if($line -match '^(#|---)' -or $details.Count -ge 40){break}
        if($line.Trim()){ $details+=$line.Trim() }
    }
}
$segment=Get-StateField $raw '当前小段'
if(!$segment){$segment="$task-01"}
if(!$segment.StartsWith("$task-")){throw "当前任务和小段不匹配，请检查 PROGRESS.md"}
$cardLines = & (Join-Path $PSScriptRoot 'segment.ps1') -Id $segment -ProjectPath $ProjectPath
$pct = if ($total -gt 0) { [math]::Round(100 * $done / $total, 0) } else { 0 }

# ── 渲染简报 ──
$nl = "`r`n"
$sb = New-Object System.Text.StringBuilder
[void]$sb.AppendLine("# 今日学习简报 · $today")
[void]$sb.AppendLine()
[void]$sb.AppendLine("> 本文件由 ``LEARNING/daily-brief.ps1`` 生成，供任意 AI 壳（DSH / ZCode / 其他）读取。")
[void]$sb.AppendLine("> 每日 09:00 简报。稳定入口始终是 ``.daily/TODAY.md``。")
[void]$sb.AppendLine()
[void]$sb.AppendLine('## 1. 进度总览')
[void]$sb.AppendLine()
[void]$sb.AppendLine('| 指标 | 值 |')
[void]$sb.AppendLine('|---|---|')
[void]$sb.AppendLine("| 当前阶段 | 阶段 $stage |")
[void]$sb.AppendLine("| 当前任务 | ``$task``（$status） |")
[void]$sb.AppendLine("| 里程碑完成度 | $done / $total（$pct%） |")
if ($activeOn) { [void]$sb.AppendLine("| 激活主机 | **$activeOn**（另一台正在用，先别动） |") }
[void]$sb.AppendLine()
[void]$sb.AppendLine('## 2. 昨天学了什么')
[void]$sb.AppendLine()
[void]$sb.AppendLine((Format-Notes $yesterdayNotes))
[void]$sb.AppendLine()
[void]$sb.AppendLine('## 3. 今天要学什么')
[void]$sb.AppendLine()
if ($nextIn) { [void]$sb.AppendLine("**入口**　$nextIn") }
[void]$sb.AppendLine()
foreach($line in $details){ [void]$sb.AppendLine($line) }
foreach($line in $cardLines){ [void]$sb.AppendLine($line) }
[void]$sb.AppendLine()
[void]$sb.AppendLine('[九段讲义](../LEARNING/lessons/start.md) · [方言词典](../LEARNING/lessons/dialect.md) · [学习路线](../LEARNING/ROADMAP.md)')
[void]$sb.AppendLine()
[void]$sb.AppendLine('开课先运行 `pwsh -File LEARNING/segment.ps1 -Start`。新概念先讲直观和前置，再演示几何。先听预测，再推导、手写和验证。')
[void]$sb.AppendLine()
# ── 课后补充：任务完成后的深入材料 + 小练习 ──
# 只在「已完成」时出现——正在进行时抛这些会变成同课压力，也会违背「主线优先」。
# 「深入」条目里的讲次编号来自 LEARNING/resources-index.json（真实抓取），不是凭记忆写的。
$supplPath = Join-Path $ProjectPath 'LEARNING\task-supplements.json'
if ((Test-Path $supplPath) -and $task -and $status -eq '已完成') {
    try {
        $sp = (Get-Content $supplPath -Raw -Encoding UTF8 | ConvertFrom-Json).supplements
        $sup = $sp.$task
        if ($sup) {
            [void]$sb.AppendLine('## 4a. 课后补充（上一课）')
            [void]$sb.AppendLine()
            if ($sup.deepen) {
                [void]$sb.AppendLine('**去哪里深入**')
                [void]$sb.AppendLine()
                foreach ($d in $sup.deepen) { [void]$sb.AppendLine("- $d") }
                [void]$sb.AppendLine()
            }
            if ($sup.practice) {
                [void]$sb.AppendLine('**小练习（可选，别当欠债）**')
                [void]$sb.AppendLine()
                foreach ($p in $sup.practice) { [void]$sb.AppendLine("- [ ] $p") }
                [void]$sb.AppendLine()
            }
            [void]$sb.AppendLine('> 资源链接总表：[`LEARNING/resources-index.json`](../LEARNING/resources-index.json)')
            [void]$sb.AppendLine('> （课程讲次取自课程主页真实抓取；视频时间戳刻意不写——无法核实宁缺毋滥。）')
            [void]$sb.AppendLine()
        }
    } catch {
        [void]$sb.AppendLine("> （task-supplements.json 解析失败：$($_.Exception.Message)）")
        [void]$sb.AppendLine()
    }
}

if ($todayNotes.Count -gt 0) {
    [void]$sb.AppendLine('## 4. 今天的记录（含工具维护）')
    [void]$sb.AppendLine()
    [void]$sb.AppendLine((Format-Notes $todayNotes))
}
[void]$sb.AppendLine('## 阶段分布')
[void]$sb.AppendLine()
[void]$sb.AppendLine('| 阶段 | 完成 | 总数 |')
[void]$sb.AppendLine('|---|---|---|')
foreach ($k in ($perStage.Keys | Sort-Object)) {
    $v = $perStage[$k]
    [void]$sb.AppendLine("| $k | $($v.done) | $($v.total) |")
}
[void]$sb.AppendLine()

# ── 附上数学待验证清单（来自 notes/shader-math.md 的「待验证」小节）──
# 下次坐下时最需要的是「上段没验证完的东西」，公式全文留在笔记里按需查。
$mathNote = Join-Path $ProjectPath 'LEARNING\notes\shader-math.md'
if (Test-Path $mathNote) {
    $mathRaw = Get-Content $mathNote -Raw -Encoding UTF8
    $m = [regex]::Match($mathRaw, '(?ms)^## 待验证.*?(?=^## |\z)')
    if ($m.Success) {
        [void]$sb.AppendLine('## 上次留下的待验证清单')
        [void]$sb.AppendLine()
        # 去掉标题行本身，只留正文
        $body2 = ($m.Value -split "`r?`n" | Select-Object -Skip 1) -join "`r`n"
        [void]$sb.AppendLine($body2.Trim())
        [void]$sb.AppendLine()
        [void]$sb.AppendLine('> 公式与几何意义见 [`LEARNING/notes/shader-math.md`](../LEARNING/notes/shader-math.md)。')
        [void]$sb.AppendLine()
    }
}

[void]$sb.AppendLine('---')
[void]$sb.AppendLine()

[void]$sb.AppendLine('用 segment.ps1 -Result 通过/继续/待验证/作废 -Evidence "读数或证据路径" 记录结果。同步时用 -NextSegment 指定下一张卡。')
$content = $sb.ToString()

[System.IO.File]::WriteAllText($todayFile, $content, (New-Object System.Text.UTF8Encoding($false)))
[System.IO.File]::WriteAllText($liveFile,  $content, (New-Object System.Text.UTF8Encoding($false)))

if (-not $Quiet) {
    Write-Host "已生成: $todayFile" -ForegroundColor Green
    Write-Host "稳定入口: $liveFile" -ForegroundColor Green
    Write-Host ''
    Write-Host $content
} else {
    Write-Host "简报已刷新 -> $liveFile"
}
