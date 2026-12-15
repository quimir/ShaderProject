<#
.SYNOPSIS
    Standalone bridge to the MCP for Unity server that serves this project.

.DESCRIPTION
    Talks Streamable HTTP MCP directly to the FastMCP endpoint the Unity plugin
    launches, so Unity can be driven from a shell without depending on any editor
    integration being loaded.

    Endpoint discovery (first match wins, each candidate is identity-checked):
      1. -Url                                 explicit override
      2. $env:UNITY_MCP_URL                   explicit override
      3. Library/MCPForUnity/RunState          pid file written by THIS project's plugin
      4. http://127.0.0.1:8082/mcp             this project's fixed port
      5. http://127.0.0.1:8081/mcp             fallback ONLY; normally another project

    Every candidate must answer mcpforunity://instances with this project's name
    (default: the folder name, "ShaderProject"). If 8081 is serving client-E2 it is
    rejected instead of silently driving the wrong editor.

.EXAMPLE
    pwsh -NoProfile -File .unity-mcp/unity-mcp.ps1 discover     # 只查端点，列出每个候选的结论
    pwsh -NoProfile -File .unity-mcp/unity-mcp.ps1 probe
    pwsh -NoProfile -File .unity-mcp/unity-mcp.ps1 tools
    pwsh -NoProfile -File .unity-mcp/unity-mcp.ps1 assets -FilterType Shader -PageSize 20
    pwsh -NoProfile -File .unity-mcp/unity-mcp.ps1 read mcpforunity://editor/state
    pwsh -NoProfile -File .unity-mcp/unity-mcp.ps1 probe -NoFallback        # 严格模式，不碰 8081
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [string]$Command,

    [Parameter(Position = 1, ValueFromRemainingArguments = $true)]
    [string[]]$Rest,

    [string]$Url,
    [int]$TimeoutSec = 300,
    [switch]$Raw,

    # 身份校验期望的 Unity 实例名。默认取本工程目录名（ShaderProject）
    [string]$Project,

    # 禁用 8081 回退（CI / 严格模式用）
    [switch]$NoFallback
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

$projectRoot = Split-Path -Parent $PSScriptRoot

# ── 端点解析 ────────────────────────────────────────────────────────────────
# 优先级：-Url > 环境变量 UNITY_MCP_URL > RunState 里本工程自己的 pid 文件 > 8082 > 8081
# 每个候选都要过「身份校验」：读 mcpforunity://instances，确认实例名 == 本工程目录名。
# 校验不过就跳过——所以 8081 上如果跑着 client-E2，会被自动拒绝，而不是串线操作错工程。
$script:expectedProject = if ($Project) { $Project }
                          elseif ($env:UNITY_MCP_PROJECT) { $env:UNITY_MCP_PROJECT }
                          else { Split-Path -Leaf $projectRoot }

$script:endpoint = $null
$script:endpointSource = $null
$script:initResult = $null
$script:session = $null
$script:nextId = 0

function Get-EndpointCandidates {
    $cands = @()

    if ($Url) { return @(@{ Url = $Url; Source = '-Url 参数' }) }
    if ($env:UNITY_MCP_URL) { return @(@{ Url = $env:UNITY_MCP_URL; Source = '环境变量 UNITY_MCP_URL' }) }

    # 本工程 Unity 插件写下的 pid 文件名里带真实端口，最可信
    $runState = Join-Path $projectRoot 'Library\MCPForUnity\RunState'
    if (Test-Path $runState) {
        Get-ChildItem $runState -Filter 'mcp_http_*.pid' -ErrorAction SilentlyContinue |
            Sort-Object LastWriteTime -Descending | ForEach-Object {
                if ($_.BaseName -match 'mcp_http_(\d+)$') {
                    $cands += @{ Url = "http://127.0.0.1:$($Matches[1])/mcp"; Source = "RunState（$($_.Name)）" }
                }
            }
    }

    # 固定端口：本工程 8082；8081 只作为回退，且必须通过身份校验
    $ports = if ($NoFallback) { @(8082) } else { @(8082, 8081) }
    foreach ($p in $ports) {
        $u = "http://127.0.0.1:$p/mcp"
        if (-not ($cands | Where-Object { $_.Url -eq $u })) {
            $src = if ($p -eq 8082) { '本项目固定端口 8082' } else { '回退端口 8081（默认属于别的工程，需身份校验）' }
            $cands += @{ Url = $u; Source = $src }
        }
    }
    return $cands
}

# 连上某个端点后，读实例表确认「服务的是不是本工程」。返回 $null = 通过，否则返回原因。
function Test-EndpointIdentity {
    try {
        $raw = Invoke-McpRequest -Method 'resources/read' -Params @{ uri = 'mcpforunity://instances' }
        $text = @($raw.result.contents | ForEach-Object { $_.text }) -join "`n"
        $info = $text | ConvertFrom-Json -Depth 20
        $names = @($info.instances | ForEach-Object { $_.name })
        if ($names.Count -eq 0) { return '服务端没有注册任何 Unity 实例' }
        if ($names -contains $script:expectedProject) {
            $matching = @($info.instances | Where-Object name -eq $script:expectedProject)
            if ($matching.Count -ne 1) { return '有多个同名工程，无法确定实例' }
            # 多实例共享端点时必须在本次 HTTP 会话内绑定工程。
            if ($names.Count -gt 1) {
                $target = $matching[0].id
                if (!$target) { return '本工程缺少实例 ID' }
                $selection = Invoke-McpRequest -Method 'tools/call' -Params @{
                    name = 'set_active_instance'; arguments = @{ instance = $target }
                }
                $confirmation = @($selection.result.content | ForEach-Object { $_.text }) -join ' '
                if ($selection.result.isError -or !$confirmation.Contains($target)) { return '本会话未能绑定目标实例' }
            }
            return $null
        }
        return "服务的是 [$($names -join ', ')]，不是 $($script:expectedProject)"
    } catch {
        return "读实例表失败：$($_.Exception.Message.Split([Environment]::NewLine)[0])"
    }
}

function Invoke-McpRequest {
    param([string]$Method, $Params)

    $script:nextId++
    $payload = @{
        jsonrpc = '2.0'
        id      = $script:nextId
        method  = $Method
        params  = $Params
    } | ConvertTo-Json -Depth 40 -Compress

    $headers = @{
        'Accept'       = 'application/json, text/event-stream'
        'Content-Type' = 'application/json'
    }
    if ($script:session) { $headers['mcp-session-id'] = $script:session }

    try {
        $resp = Invoke-WebRequest -Uri $script:endpoint -Method Post -Headers $headers `
            -Body ([System.Text.Encoding]::UTF8.GetBytes($payload)) -TimeoutSec $TimeoutSec -UseBasicParsing
    } catch {
        $hint = "Unity Editor not reachable at $script:endpoint. " +
                "Open the project's Unity Editor and confirm the MCP for Unity window shows 'Running'."
        throw "$hint`n$($_.Exception.Message)"
    }

    $sid = $resp.Headers['mcp-session-id']
    if ($sid -and $sid.Count -gt 0) { $script:session = $sid[0] }

    $frames = @()
    foreach ($line in ($resp.Content -split "`r?`n")) {
        if ($line -match '^data:\s*(.*)$') { $frames += $Matches[1] }
    }
    # The server interleaves notifications (e.g. "Listing Unity instances") with the
    # real reply, so select the frame carrying this request's id, not the first one.
    $deferred = $null
    foreach ($frame in $frames) {
        if ([string]::IsNullOrWhiteSpace($frame)) { continue }
        $msg = $frame | ConvertFrom-Json -Depth 40
        if ($msg.PSObject.Properties.Name -contains 'error') {
            throw "MCP error $($msg.error.code): $($msg.error.message)"
        }
        if ($msg.PSObject.Properties.Name -contains 'id' -and $msg.id -eq $script:nextId) {
            return $msg
        }
        if ($msg.PSObject.Properties.Name -contains 'id') { $deferred = $msg }
    }
    return $deferred
}

# 在 $script:endpoint 上完成 initialize + notifications/initialized
function Connect-McpAtEndpoint {
    $init = Invoke-McpRequest -Method 'initialize' -Params @{
        protocolVersion = '2024-11-05'
        capabilities    = @{}
        clientInfo      = @{ name = 'shaderproject-bridge'; version = '1.1.0' }
    }
    # Notifications carry no id and expect no reply; the server answers with 202.
    $headers = @{
        'Accept'       = 'application/json, text/event-stream'
        'Content-Type' = 'application/json'
    }
    if ($script:session) { $headers['mcp-session-id'] = $script:session }
    $note = '{"jsonrpc":"2.0","method":"notifications/initialized","params":{}}'
    try {
        Invoke-WebRequest -Uri $script:endpoint -Method Post -Headers $headers `
            -Body ([System.Text.Encoding]::UTF8.GetBytes($note)) -TimeoutSec 30 -UseBasicParsing | Out-Null
    } catch { }
    return $init.result
}

# 只连一次：按候选顺序试，身份校验通过才把端点固定下来
function Connect-Mcp {
    if ($script:endpoint -and $script:initResult) { return $script:initResult }

    $tried = @()
    foreach ($c in (Get-EndpointCandidates)) {
        $script:session = $null
        $script:endpoint = $c.Url

        try {
            $script:initResult = Connect-McpAtEndpoint
        } catch {
            $tried += "  x $($c.Url)  [$($c.Source)]  连不上"
            $script:endpoint = $null; $script:initResult = $null
            continue
        }

        $why = Test-EndpointIdentity
        if ($why) {
            $tried += "  x $($c.Url)  [$($c.Source)]  可达但拒绝：$why"
            $script:endpoint = $null; $script:initResult = $null; $script:session = $null
            continue
        }

        $script:endpointSource = $c.Source
        if ($c.Url -match ':8081/') {
            Write-Host "[unity-mcp] ! 走的是 8081。身份校验通过（确实服务本工程），但 8081 平时属于 client-E2，" -ForegroundColor Yellow
            Write-Host "[unity-mcp]   请确认 Window > MCP for Unity 里的 HttpUrl 是 8082。" -ForegroundColor Yellow
        }
        return $script:initResult
    }

    Write-Host "[unity-mcp] 连不上本工程的 Unity MCP（期望实例名 $($script:expectedProject)）。已尝试：" -ForegroundColor Red
    foreach ($t in $tried) { Write-Host $t -ForegroundColor DarkGray }
    Write-Host "[unity-mcp] 提示：打开本工程的 Unity Editor，确认 Window > MCP for Unity 显示 Running，且 URL 是 http://127.0.0.1:8082" -ForegroundColor Yellow
    throw "no usable Unity MCP endpoint (expected instance: $($script:expectedProject))"
}

# Unwrap the common { success, message, data } envelope the Unity tools return.
# tools/call answers with result.content (singular); resources/read answers with
# result.contents (plural) — accept either so one formatter covers both.
function Format-McpResult {
    param($Message)

    $blocks = @()
    if ($Message -and $Message.PSObject.Properties.Name -contains 'result' -and $Message.result) {
        $env = $Message.result
        if ($env.PSObject.Properties.Name -contains 'content') { $blocks += @($env.content) }
        if ($env.PSObject.Properties.Name -contains 'contents') { $blocks += @($env.contents) }
    }

    $texts = @()
    foreach ($b in $blocks) {
        if ($b.text) { $texts += $b.text }
        elseif ($b.type) { $texts += "[$($b.type) content]" }
    }
    $text = ($texts -join "`n").Trim()
    if (-not $text) { return '(<empty result>)' }

    $parsed = $null
    try { $parsed = $text | ConvertFrom-Json -Depth 40 } catch { }

    if ($parsed -and ($parsed.PSObject.Properties.Name -contains 'data') -and $null -ne $parsed.data) {
        $ok = if ($parsed.PSObject.Properties.Name -contains 'success') { [bool]$parsed.success } else { $true }
        $head = if ($ok) { "# ok" } else { "# FAILED" }
        if ($parsed.message) { $head += "  $($parsed.message)" }
        if (-not $ok -and $parsed.error) { $head += "  error: $($parsed.error)" }
        return "$head`n$($parsed.data | ConvertTo-Json -Depth 40)"
    }
    return $text
}

function Get-ToolSchema {
    param([string]$Name)
    $list = Invoke-McpRequest -Method 'tools/list' -Params @{}
    return $list.result.tools | Where-Object { $_.name -eq $Name }
}

function Convert-ArgValue {
    param([string]$Text)
    if ($Text -match '^(true|false)$') { return [bool]$Text }
    if ($Text -match '^-?\d+$') { return [int64]$Text }
    if ($Text -match '^-?\d*\.\d+$') { return [double]$Text }
    if ($Text -match '^[\[{]') {
        try {
            $parsed = $Text | ConvertFrom-Json -Depth 40
            # PowerShell 7 的 ConvertFrom-Json 会把「只有一个元素的数组」摊平成标量，
            # 于是 -types '["error"]' 会变成字符串 "error" 被服务端拒收（types must be a list）。
            # 这里按原文是否以 [ 开头强制保住数组形状。
            if ($Text.TrimStart().StartsWith('[')) { return ,@($parsed) }
            return $parsed
        } catch { }
    }
    return $Text
}

$toolAliases = @{
    assets     = 'manage_asset'
    scene      = 'manage_scene'
    editor     = 'manage_editor'
    gameobject = 'manage_gameobject'
    shader     = 'manage_shader'
    material   = 'manage_material'
    script     = 'manage_script'
    build      = 'manage_build'
    camera     = 'manage_camera'
    components = 'manage_components'
    prefabs    = 'manage_prefabs'
    console    = 'read_console'
    tests      = 'run_tests'
    testjob    = 'get_test_job'
    refresh    = 'refresh_unity'
}

# Bare tool aliases: 'assets -FilterType Shader' == 'call manage_asset -FilterType Shader'.
if ($toolAliases.ContainsKey($Command)) {
    $Rest = @($toolAliases[$Command]) + @($Rest)
    $Command = 'call'
}

switch ($Command.ToLowerInvariant()) {

    'probe' {
        $init = Connect-Mcp
        $info = $init.serverInfo
        $tools = (Invoke-McpRequest -Method 'tools/list' -Params @{}).result.tools
        $instances = Format-McpResult (Invoke-McpRequest -Method 'resources/read' -Params @{ uri = 'mcpforunity://instances' })
        Write-Output "endpoint   : $script:endpoint"
        Write-Output "source     : $script:endpointSource"
        Write-Output "project    : $($script:expectedProject)  (identity verified)"
        Write-Output "server     : $($info.name) $($info.version)"
        Write-Output "tools      : $($tools.Count)"
        Write-Output "unity      : $instances"
    }

    'discover' {
        # 只看端点，不谈业务：逐个候选打一行，最后给出结论。找不到时退出码 1。
        $chosen = $null
        Write-Output ("{0,-34} {1,-46} {2,-9} {3}" -f 'endpoint', 'source', 'state', 'note')
        Write-Output ('-' * 120)
        foreach ($c in (Get-EndpointCandidates)) {
            $script:session = $null
            $script:endpoint = $c.Url
            $state = ''
            $note = ''
            try {
                $init = Connect-McpAtEndpoint
                $why = Test-EndpointIdentity
                if ($why) { $state = 'REJECT'; $note = $why }
                else {
                    $state = 'USE'
                    $note = "server $($init.serverInfo.name) $($init.serverInfo.version)"
                    if (-not $chosen) { $chosen = $c.Url }
                }
            } catch {
                $state = 'DOWN'
                $note = 'no listener / handshake failed'
            }
            Write-Output ("{0,-34} {1,-46} {2,-9} {3}" -f $c.Url, $c.Source, $state, $note)
            $script:endpoint = $null; $script:initResult = $null; $script:session = $null
        }
        Write-Output ''
        if ($chosen) {
            Write-Output "结论：用 $chosen   （期望实例 $($script:expectedProject)）"
            Write-Output "提示：设 UNITY_MCP_URL 可强制指定；-NoFallback 可禁用 8081。"
        } else {
            Write-Output "结论：没有可用的本工程 MCP。打开 Unity，确认 Window > MCP for Unity 是 Running 且 URL 为 8082。"
            exit 1
        }
    }

    'tools' {
        $null = Connect-Mcp
        $tools = (Invoke-McpRequest -Method 'tools/list' -Params @{}).result.tools
        if ($Rest -and $Rest.Count -gt 0) {
            $tools = $tools | Where-Object { $_.name -like "*$($Rest[0])*" }
        }
        foreach ($t in ($tools | Sort-Object name)) {
            Write-Output ("{0,-32} {1}" -f $t.name, $t.description)
        }
    }

    'schema' {
        $null = Connect-Mcp
        if (-not $Rest -or $Rest.Count -lt 1) { throw 'usage: schema <toolName>' }
        $tool = Get-ToolSchema -Name $Rest[0]
        if (-not $tool) { throw "no such tool: $($Rest[0])" }
        $tool | ConvertTo-Json -Depth 40
    }

    'read' {
        $null = Connect-Mcp
        if (-not $Rest -or $Rest.Count -lt 1) { throw 'usage: read <mcpforunity://uri>' }
        $msg = Invoke-McpRequest -Method 'resources/read' -Params @{ uri = $Rest[0] }
        $texts = @($msg.result.contents | ForEach-Object { $_.text })
        $joined = ($texts -join "`n")
        try { $joined = ($joined | ConvertFrom-Json -Depth 40) | ConvertTo-Json -Depth 40 } catch { }
        Write-Output $joined
    }

    'resources' {
        $null = Connect-Mcp
        $list = Invoke-McpRequest -Method 'resources/list' -Params @{}
        foreach ($r in $list.result.resources) { Write-Output ("{0,-24} {1}" -f $r.name, $r.uri) }
    }

    'call' {
        $null = Connect-Mcp
        if (-not $Rest -or $Rest.Count -lt 1) { throw 'usage: call <toolName> [-Key value] [-Flag]' }
        $toolName = $Rest[0]
        $argsTable = @{}
        $i = 1
        while ($i -lt $Rest.Count) {
            $token = $Rest[$i]
            if ($token -match '^-{1,2}(.+)$') {
                $key = $Matches[1]
                $nextIsValue = ($i + 1 -lt $Rest.Count) -and ($Rest[$i + 1] -notmatch '^-{1,2}[A-Za-z]')
                if ($nextIsValue) {
                    $argsTable[$key] = Convert-ArgValue $Rest[$i + 1]
                    $i += 2
                } else {
                    $argsTable[$key] = $true
                    $i += 1
                }
            } else {
                throw "unexpected positional token '$token' after '$toolName'; use -Key value pairs"
            }
        }
        $msg = Invoke-McpRequest -Method 'tools/call' -Params @{ name = $toolName; arguments = $argsTable }
        if ($Raw) { $msg | ConvertTo-Json -Depth 40; break }
        Format-McpResult $msg
    }

    'raw' {
        $null = Connect-Mcp
        if (-not $Rest -or $Rest.Count -lt 2) { throw 'usage: raw <method> <jsonParams>' }
        $params = $Rest[1] | ConvertFrom-Json -Depth 40
        $msg = Invoke-McpRequest -Method $Rest[0] -Params $params
        $msg | ConvertTo-Json -Depth 40
    }

    default {
        throw "unknown command '$Command'. Use: discover | probe | tools [filter] | schema <tool> | resources | read <uri> | call <tool> [-Key value] | raw <method> <json>"
    }
}

