# 无参数时只读。冻结后的同一小段跨机器沿用原题。
[CmdletBinding()]
param([string]$Id, [switch]$Start, [ValidateSet('通过','继续','待验证','作废')][string]$Result,
      [string]$Evidence, [string]$ProjectPath=(Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference='Stop'
$dir=Join-Path $ProjectPath LEARNING
$progress=Get-Content (Join-Path $dir PROGRESS.md) -Encoding utf8 -Raw
if (!$Id) { $Id=[regex]::Match($progress,'(?m)^当前小段: *(\S+)').Groups[1].Value }
if ($Id -notmatch '^(T\d+\.\d+)-\d\d$') {throw '指定 -Id T0.3-01 或检查当前小段'}
$key=$Matches[1]
$db=Get-Content (Join-Path $dir task-knowledge.json) -Raw -Encoding utf8 | ConvertFrom-Json
$t=$db.tasks.$key
$s=$t.segments | Where-Object id -eq $Id
if(@($s).Count -gt 1){throw "小段 ID 重复：$Id"}
if (!$s -and !(Test-Path (Join-Path $dir "sessions/$Id.json"))) {throw "未知小段 $Id"}
$folder=Join-Path $dir 'sessions'
$path=Join-Path $folder "$Id.json"
$record=[ordered]@{version=$db.version; id=$Id; topic=$t.math; requires=$(if($t.requires.Count){$t.requires}else{'无'}); rule=$db.defaults; segment=$s; attempts=@()}
$locked=Test-Path $path
if($locked) {
    $record=Get-Content $path -Raw -Encoding utf8 | ConvertFrom-Json -AsHashtable
    if($record.id -ne $Id) {throw '冻结卡 ID 不匹配'}
    if($record.attempts.Count -and $record.attempts[-1].result -eq '作废' -and $Start){
        if(!$s -or $record.version -ge $db.version){throw '请先订正题卡并提升索引版本'}
        if(Test-Path "$path.v$($record.version)"){throw "该版本已归档，请核实历史记录"}
        Copy-Item -LiteralPath $path -Destination "$path.v$($record.version)"
        $record=[ordered]@{version=$db.version; id=$Id; topic=$t.math; requires=$(if($t.requires.Count){$t.requires}else{'无'}); rule=$db.defaults; segment=$s; attempts=@()}
        $locked=$false
    }
}
if ($Result) {
    if(!$locked -or [string]::IsNullOrWhiteSpace($Evidence)){throw '先 -Start 并用 -Evidence 提供实际读数或证据路径'}
    if($record.attempts.Count -and $record.attempts[-1].result -eq '作废'){throw '旧题已作废'}
    $record.attempts+=@([ordered]@{date=(Get-Date -Format "yyyy-MM-dd HH:mm:ss zzz"); result=$Result; evidence=$Evidence})
}
if(($Start -and !$locked) -or $Result){
    [void][IO.Directory]::CreateDirectory($folder)
    [IO.File]::WriteAllText("$path.tmp",($record|ConvertTo-Json -Depth 15)+[Environment]::NewLine,[Text.UTF8Encoding]::new($false))
    [IO.File]::Move("$path.tmp",$path,$true)
    $locked=$true
}
$s=$record.segment
$mode=if($locked){'已冻结'}else{'预览'}
"### $Id · $($s.title) · v$($record.version) $mode"
""
"- $($s.kind) · $($record.rule.minutes) 分钟 · 本里程碑涉及 $($record.topic)"
if ($s.independent) {'- 阶段独立任务，换新输入，独立完成核心实现。'} else {'- 可查资料、可用提示。'}
"- 前置里程碑　$($record.requires -join '、')"
"- 实验条件　$($s.setup)"
"- 观察　$($s.watch)"
"- 本段完成条件　$($s.accept)"
"- $($record.rule.tolerance)"
"- $($record.rule.methods)"
"- $($record.rule.exclude)"
switch ($s.experiment) {
    unity {'- Unity · Window → Shader Learning → Shader Debugger 或对应阶段的分项输出'}
    cpu {'- C# 实验 · 固定输入，断点查看记录'}
    default {"- [打开离线实验](../LEARNING/lab/index.html#$($s.experiment))"}
}
if ($record.attempts.Count) { $last=$record.attempts[-1]; "- 上次记录　$($last.result) · $($last.evidence)" }
if ($Result -and $Result -ne '作废') {
    ''
    & (Join-Path $PSScriptRoot 'after-class.ps1') -Id $Id -ProjectPath $ProjectPath
}
