# Unity-MCP 常驻链接（本仓库）

本文件记录 **ShaderProject** 与 Unity Editor 之间的 MCP 通道，保证换会话、重启 DSH 之后依然能连上
`http://127.0.0.1:8082`。**默认只走 8082**；8081 属于另一个工程 client-E2，仅在本工程身份校验通过时作应急回退
（脚本自动判定，见 §1.1 与 §3.1）。

## 1. 端点事实（2026-10-12 实测）

| 项 | 值 |
|---|---|
| Base URL | `http://127.0.0.1:8082` |
| MCP 端点 | `http://127.0.0.1:8082/mcp`（FastMCP Streamable HTTP；`/` 会返回 404） |
| 健康检查 | `GET /health` → `{"status":"healthy","version":"10.2.0","message":"MCP for Unity server is running"}` |
| 服务器 | 包版本 `10.2.0`；`initialize` 的 serverInfo 报告 `mcp-for-unity-server` 3.4.7（Python FastMCP） |
| Unity 实例 | `ShaderProject@fcb4641ce9ab8fc5`，Unity `6000.0.60f1`，`projectRoot = D:/Project/ShaderProject` |
| 工具数 | 48 + 动态 custom tools |
| 鉴权 | 无（只绑定 127.0.0.1，本地直连） |
| 进程 | `uvx --offline --from "mcpforunityserver==10.2.0" mcp-for-unity --transport http --http-url http://127.0.0.1:8082 --project-scoped-tools --pidfile D:\Project\ShaderProject\Library\MCPForUnity\RunState\mcp_http_8082.pid` |

服务器进程由 Unity 插件（`com.coplaydev.unity-mcp`，见 `Packages/manifest.json`）自动拉起，
PID 写在 `Library/MCPForUnity/RunState/mcp_http_8082.pid`，日志在
`Library/MCPForUnity/Logs/server-launch-8082.log`。

### 1.1 8081 和 8082 是两个工程，别串线

```text
8082  mcpforunityserver 10.2.0  →  本工程      ShaderProject                    ← 只用这个
8081  mcpforunityserver 9.7.3   →  另一个工程  client-E2 (D:\Project\project-e2\client-E2)
```

每个 Unity 工程用自己的 `--http-url / --pidfile / --unity-instance-token` 拉起各自的**独立服务进程**，
两侧实例注册表互不可见：连 8082 天生只能碰到 ShaderProject。所以在 DSH 里：

- 本仓库用 `mcp__unityRenderMCP__*`（→ 8082）；
- `mcp__unityMCP__*`（→ 8081）会操作到 client-E2，**在本仓库不要用**。

⚠️ 隐患：Unity 侧 `MCPForUnity.HttpUrl` 是**全局单值** EditorPrefs
（`HKCU\Software\Unity Technologies\Unity Editor 5.x`），当前值是 `http://127.0.0.1:8082`。
哪个工程的 Bridge 最后重启，它就被写成哪个端口。所以重启本工程的 MCP Bridge 之前，先确认
`Window ▸ MCP for Unity` 里的 URL 是 8082；被 client-E2 写过之后，本工程会抢不到自己的端口。

另注：两个服务端版本不同（9.7.3 vs 10.2.0），工具集可能有差异，以各自的
`mcpforunity://instances` 与工具表为准，别假设两边行为一致。

## 2. 通道 A：DSH 原生工具（模型直接调用）

配置在 DSH 桌面 profile：

`C:\Users\Administrator\.dsh\profiles\desktop\cordis.patch.yml`

```yaml
- insert:
    - id: unity-render-mcp
      name: "@deepseek-ai/dsh-mcp-client"
      config:
        serverName: unityRenderMCP
        transport: streamable-http
        url: http://127.0.0.1:8082/mcp
        failOnStartupError: false
        toolCallTimeoutMs: 600000
        reconnect:
          enabled: true
          maxAttempts: 1000000
```

同一个文件里还有一条 `unity-mcp` → `http://127.0.0.1:8081/mcp`，那是 client-E2 工作区在用，**别删**。

要点：

- 必须是 `- insert:` 包一层。profile patch 里**裸写**一个 `- id: ...` 行不是插入语法，
  会被 loader 警告并跳过（方言见 `cordis-composition-reference`）。
- `url` 是**完整端点**：客户端内部走 `new StreamableHTTPClientTransport(new URL(config.url))`，
  基址后面要自己带 `/mcp`。
- 行 id `unity-render-mcp` 用作 patch 目标键；`serverName: unityRenderMCP` 决定工具名前缀。
- `toolCallTimeoutMs` 提到 600000：跑测试/构建/烘焙会超过默认 60s。
- `maxAttempts` 不可写 0（`z.number().min(1)`），写大值≈长期不断线。
- 改 profile patch 会被运行中的宿主热加载，无需重启；生效后模型侧有 `mcp__unityRenderMCP__<tool>`。

### 2.1 `Session not found` 是什么意思

服务进程一重启，旧会话就作废。客户端若还拿着旧 `mcp-session-id`，每个请求都会拿到
`{"code":-32600,"message":"Session not found"}`。注意它是 **HTTP 200 里的 JSON-RPC 错误帧，不是断线**，
所以 `reconnect` 策略救不了它（那只处理传输层失败）。处置顺序：

1. 改一下 `cordis.patch.yml`（哪怕只改注释）触发宿主热加载 → 客户端重新 `initialize` 拿新会话；
2. 仍不行就重启 DSH 宿主；
3. 服务端侧的会话创建记录可在 `Library/MCPForUnity/Logs/server-launch-8082.log`
   里按 `Created new transport with session ID` 核对。

## 3. 通道 B：项目内脚本桥（不依赖任何客户端加载）

`.unity-mcp/unity-mcp.ps1`

```powershell
pwsh -NoProfile -File .unity-mcp/unity-mcp.ps1 discover                 # 只查端点：每个候选一行结论
pwsh -NoProfile -File .unity-mcp/unity-mcp.ps1 probe
pwsh -NoProfile -File .unity-mcp/unity-mcp.ps1 tools shader
pwsh -NoProfile -File .unity-mcp/unity-mcp.ps1 schema manage_shader
pwsh -NoProfile -File .unity-mcp/unity-mcp.ps1 resources
pwsh -NoProfile -File .unity-mcp/unity-mcp.ps1 read mcpforunity://project/info
pwsh -NoProfile -File .unity-mcp/unity-mcp.ps1 console -action get -types '["error","warning"]' -count 5
pwsh -NoProfile -File .unity-mcp/unity-mcp.ps1 call manage_shader -action read -name MyShader -path Assets/Shaders
pwsh -NoProfile -File .unity-mcp/unity-mcp.ps1 assets -FilterType Shader -PageSize 20   # 别名 → manage_asset
```

### 3.1 端点自动发现（2026-11-26 加入）

**不要在任何脚本或文档里写死端口。** 脚本按下面的顺序找，第一个「连得上且身份对」的就用：

| 顺序 | 候选 | 来源 |
|---|---|---|
| 1 | `-Url` 参数 | 显式指定，最高优先 |
| 2 | `$env:UNITY_MCP_URL` | 显式指定，适合 CI |
| 3 | `Library/MCPForUnity/RunState/mcp_http_<port>.pid` | **本工程自己的插件写下的真实端口**，最可信 |
| 4 | `http://127.0.0.1:8082/mcp` | 本工程固定端口 |
| 5 | `http://127.0.0.1:8081/mcp` | **仅作回退**，且必须过身份校验；`-NoFallback` 可禁用 |

**身份校验**：每个候选连上后都会读 `mcpforunity://instances`，要求实例名 == 本工程目录名
（默认 `ShaderProject`，可用 `-Project` / `$env:UNITY_MCP_PROJECT` 覆盖）。

```text
8081 上跑着 client-E2   →  REJECT   服务的是 [client-E2]，不是 ShaderProject   ← 自动跳过，不会串线
8081 上确实是本工程     →  USE      但会打黄色告警，提醒去确认 HttpUrl 是 8082
8082 正常               →  USE
都连不上                →  报错并逐条列出「试了谁、为什么不行」
```

`discover` 就是把这个决策过程打印出来，排障时先跑它：

```text
endpoint                     source                       state   note
http://127.0.0.1:8082/mcp    RunState（mcp_http_8082.pid）   USE     server mcp-for-unity-server 3.4.11
http://127.0.0.1:8081/mcp    回退端口 8081（…需身份校验）    REJECT  服务的是 [client-E2]，不是 ShaderProject
```

`probe` 会额外回显 `source` 与 `project (identity verified)`，一眼看出这次连的是哪条候选、验过没有。

> 设计取舍：**为什么还要留 8081 回退**——Unity 的 `MCPForUnity.HttpUrl` 是全局 EditorPrefs，
> 被另一个工程写过后本工程可能抢不到 8082。此时回退到 8081 能救急；但因为有身份校验，
> 它不会在「8081 属于别的工程」时误操作。想彻底不碰 8081 就加 `-NoFallback`。

## 4. 协议坑（踩过的，别再踩）

1. **必须带双 Accept**：`Accept: application/json, text/event-stream`，否则初始化就是 `406 Not Acceptable`。
2. **会话头**：`initialize` 响应头带回 `mcp-session-id`，后续每个请求都要在 `mcp-session-id` 头里回传。
3. **只能连一次 initialize**：同一会话重复 initialize 会得到 `Session not found`。
   PowerShell 里 `Invoke-WebRequest` 每次调用是新进程/新连接，所以要在**一次进程内**完成
   initialize → (notifications/initialized) → tools/list。
4. **SSE 会夹杂通知帧**：`resources/read` 之前服务器会先推 `notifications/message`
   （例如 "Listing Unity instances"），**不要取第一帧**，要按响应 `id` 取匹配帧。
5. **`contents` vs `content`**：`resources/read` 的结果字段是 `result.contents`（复数），
   `tools/call` 是 `result.content`（单数）。写解析器两个都要认。
6. **`notification` 不要当 request 发**：`notifications/initialized` 作为带 id 的请求发会被 pydantic
   拒绝（31 条校验错误）。
7. 工具结果统一包在 `{"success":bool,"message":str,"data":...}` 里；资源文本外面再套一层
   `{"data":{...}}`，字段路径是 `data.<section>.<field>`。
8. **PowerShell 会把单元素 JSON 数组摊平成标量**：`'["error"]' | ConvertFrom-Json` 在 PS 7 里
   返回的是字符串 `"error"`，于是 `-types '["error"]'` 会被服务端拒收
   （`types must be a list, got str`）。桥里已修（按原文是否以 `[` 开头强制 `,@()` 保住数组），
   自己写一次性脚本时要记得这个坑。

## 5. 自检

```powershell
# 1) 端口活着，并确认是 MCP-for-Unity
Invoke-RestMethod http://127.0.0.1:8082/health

# 2) 通道 B 能打通
pwsh -NoProfile -File .unity-mcp/unity-mcp.ps1 probe

# 3) 模型侧：调用 mcp__unityRenderMCP__manage_scene（action=get_active）或读 mcpforunity://instances
```

`probe` 应输出：`endpoint : http://127.0.0.1:8082/mcp`、`server : mcp-for-unity-server 3.4.7`、
`tools : 48`，以及 `instance_count: 1` 与实例名 `ShaderProject@fcb4641ce9ab8fc5`。

## 6. 回滚

```powershell
Copy-Item "C:\Users\Administrator\.dsh\profiles\desktop\cordis.patch.yml.bak-20261012-pre8082doc" `
          "C:\Users\Administrator\.dsh\profiles\desktop\cordis.patch.yml" -Force
```

备份是写入前原样复制的版本（含旧的拓扑注释）。只删 `- insert:` 那一段同样可以，其余 patch 行未改动。

## 7. `vendor/` 里是什么

从 `D:\DSH\resources\app.asar` 里抽出来的只读参考副本，用来锁定上面这套配置所依据的契约：

| 文件 | 用途 |
|---|---|
| `vendor\dsh-mcp-client.README.md` | `@deepseek-ai/dsh-mcp-client` 官方说明：配置字段表、重连策略、命名规则 |
| `vendor\dsh-mcp-client.index.js` | 该插件实现：`Config` schema（Schemastery）、URL 处理、工具名前缀算法 |
| `vendor\cordis-plugin-loader\index.js` | Cordis loader 实现，用于核对 patch 方言 |

DSH 升级后如果 MCP 行为变了，先比对这几个文件再改配置。

## 8. Burst `error code 4551` —— 根因与处理（已修复）

报错原文：

```
Unexpected error in Burst compilation: System.AggregateException: ...
(Unable to load the unmanaged library
 `...\Library\BurstCache\JIT\<hash>.dll`, error code 4551)
---> System.DllNotFoundException: ... error code 4551
```

### 4551 是什么

`4551 = 0x11C7 = ERROR_VIRUS_INFECTED`。它**不是**「文件损坏」「缺 VC 运行库」「缺 .NET」。
实测方式：直接让 Windows 加载器去加载那个 dll——

```powershell
[NativeLoad]::LoadLibraryExW($path, [IntPtr]::Zero, 0x00000008)   # 返回 0，GetLastError = 4551
# 系统给出的文案：应用程序控制策略已阻止此文件。
```

即：**是应用程序控制策略拒绝映射这个文件**，在 Unity 进程里被包装成了 `DllNotFoundException`。
本机该策略是 **Smart App Control**：`HKLM\SYSTEM\CurrentControlSet\Control\CI\Policy`
的 `VerifiedAndReputablePolicyState = 1`（开启）。Burst JIT 生成的包装 dll 没有数字签名
（`Get-AuthenticodeSignature` → `NotSigned`），正是 SAC 的拦截目标。

### 为什么它会一直重复

缓存文件本身没坏，PE 结构完整（8 个导出：`burst.initialize`、`burst.setup_extra` 等）。
但**加载被拒不会让 Burst 把这个缓存条目判定为坏**，所以它每次都拿同一个文件再去加载一次，
每次都被拒——于是每次启动编辑器都报一遍。清空缓存、升级 Burst 都没用，文件会原样回来。

### 修复（已验证）

删掉被拒的 dll，逼 Burst 重新编译；**刚写出来的新文件可以直接加载**，被拒状态不会复现。

```powershell
pwsh -NoProfile -File .unity-mcp/burst-cache-fix.ps1        # 只诊断，列出被拒文件
pwsh -NoProfile -File .unity-mcp/burst-cache-fix.ps1 -Fix   # 备份 + 删除，之后重载编辑器
```

脚本用 `LoadLibraryExW` 逐个探测 `Library/BurstCache/JIT/*.dll`，把 4551 的文件备份到
`.unity-mcp/burst-blocked-backup/` 再删除；随后重载编辑器或调用 `refresh_unity` 触发重编译。

本次实测结果：5 个被拒 dll 清除后重新生成，`f04c342a…dll`（2026/10/11 10:30:08）
与 `af32fe3ee247…dll`（10:30:09）均已可正常加载，控制台 error 归零。

### 会不会复发

会，但只在缓存变旧之后。SAC 的判断带时间/信誉因素：同一批字节，陈旧的会被拒，
刚生成的能加载。所以复发时**再跑一次同样的脚本即可**，不需要清空整个 `Library`。

想彻底不再出现，只有关掉 SAC（管理员 + 重启，且属于不可逆的降级操作，不建议随手做）。
`Set-MpPreference -ExclusionPath` 对此无效：SAC 的判定发生在 Defender 实时扫描之前，
排除路径管不到它。
