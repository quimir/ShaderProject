# 只读。按 ID 回看，省略 ID 时按记录时间找最近收尾的小段。
[CmdletBinding()]
param(
    [ValidatePattern('^T\d+\.\d+-\d\d$')][string]$Id,
    [string]$ProjectPath=(Split-Path -Parent $PSScriptRoot)
)
$ErrorActionPreference='Stop'
$dir=Join-Path $ProjectPath LEARNING
try {
    if (!$Id) {
        $sessions=Join-Path $dir sessions
        if (!(Test-Path $sessions)) { return }
        $latest=$null
        foreach ($file in Get-ChildItem -LiteralPath $sessions -Filter 'T*.json' -File) {
            $card=Get-Content -LiteralPath $file.FullName -Raw -Encoding utf8 | ConvertFrom-Json
            if (!$card.attempts.Count -or $card.attempts[-1].result -eq '作废') { continue }
            $date=[DateTimeOffset]::Parse($card.attempts[-1].date)
            if (!$latest -or $date -gt $latest) {
                $latest=$date
                $Id=$card.id
            }
        }
        if (!$Id) { return }
    }
    $index=Get-Content (Join-Path $dir resources-index.json) -Raw -Encoding utf8 | ConvertFrom-Json
    $items=$index.afterClass.$Id
    if (!$items) {
        Write-Verbose "$Id 暂无已核验资料，备课时按 AI-HANDOFF 补录。"
        return
    }
    "## $Id · 课后选读 / 选看"
    ''
    '任选一份或直接跳过。可以随时带着截图或原句提问，不计验收，不影响下一段。'
    ''
    foreach ($item in ($items | Select-Object -First 2)) {
        "- [$($item.title)]($($item.url))（$($item.format)）　$($item.focus)"
    }
    ''
} catch {
    Write-Warning "课后资料暂不可读，学习记录不受影响。$($_.Exception.Message)"
}
