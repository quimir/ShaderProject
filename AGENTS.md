# AGENTS.md · ShaderProject

> 本文件是**跨壳入口**。任何 AI 编码代理（DeepSeek Harness / ZCode / Claude Code / Codex 等）
> 在本仓库工作前请先读这一段。项目根目录已无 `Assets/` 之外的干扰文件。

---

## 1. 这个仓库在干什么

两个目标并行：

1. **Unity 渲染项目**：`Assets/` 是一个 URP 工程（按 ProjectVersion.txt 和 packages-lock.json 核实实际版本，参考副本为 URP 17.5.0），
   正在按学习路线逐步长成一个自研渲染器。
2. **渲染学习体系**：`LEARNING/` 记录路线、进度与教法规约。学习者（YG，GitHub 账号 `quimir`）
   **Unity 工程熟练、渲染零基础**，每天只有 1–4 段、每段 30–40 分钟的碎片时间。

## 2. 开工前必做

```powershell
git pull                                                   # 先拿最新进度
pwsh -NoProfile -File LEARNING/sync.ps1 -Resume            # 打印当前状态与最后一条尾注
```

`sync.ps1 -Resume` 会输出顶端状态块（当前阶段 / 当前任务 / 任务状态 / 激活主机 / 下一段入口）。
**「激活主机」非空时，说明另一台电脑正在用，先别动手。**

## 3. 今日简报（每日 09:00 自动刷新）

读 **`.daily/TODAY.md`** —— 这是稳定入口，永远是最新一期。内容包含：

- 进度总览（当前任务、完成度 N/M、当前小段）
- 昨天学了什么（来自 PROGRESS.md 的段尾注）
- 今天要学什么（当前小段 + 下一段入口 + 冻结条件）
- **这一课的条件**（前置知识、输入、观察量与验收，来自 `LEARNING/task-knowledge.json`）
- **课后选读 / 选看**（最近收尾的小段，来自 `LEARNING/resources-index.json` 的 `afterClass`）。里程碑完成时另有 `LEARNING/task-supplements.json` 中的可选拓展。
- 上次留下的待验证清单（来自 `LEARNING/notes/shader-math.md`）

**引用讲次/章节时以 `LEARNING/resources-index.json` 为准**。先核对原始页面，缺项或有误时更新索引。GAMES101 按实际录像选集定位，暂定大纲编号有差异。**禁止编造视频时间戳**。

生成脚本：`LEARNING/daily-brief.ps1`（幂等，同日重复运行不覆盖；`-Force` 强制重建）。

### 3.1 设置提醒：能力驱动，不绑定平台

**用户的本意是「任何壳都能自动提醒」。** 所以规则是按**能力**判断，而不是写死某个平台的机制：

```text
当 AI 读到这个自动化任务时：
  ① 先检查当前壳有没有「创建定时/自动化任务」的能力
  ② 有   → 先查重，未创建时才用当前壳的原生机制创建它（各壳机制不同，按自己的来）
  ③ 没有 → 就不创建；只保证 .daily/TODAY.md 能按需生成即可
  ④ 任何情况下都不要去动操作系统级的调度器（Windows 计划任务 / cron / launchd 等）
```

已知各壳的例子（**仅作示例，不是白名单**）：

| 壳 | 原生机制 |
|---|---|
| DSH | 任务板卡片 + `schedule`（cron `0 9 * * *`） |
| ZCode | 工作区内的自动化任务配置 |

**为什么禁止 OS 级调度器**：它绑死在单机、单用户、单操作系统上，与「换壳、换机器都能用」相冲突。
用户明确要求过，勿再注册。

**只要 `.daily/TODAY.md` 存在且日期是今天，就直接用，不必自己生成。**

## 4. 教法规约（不可替换）

必读 [AI-HANDOFF](LEARNING/AI-HANDOFF.md)。从 [九段讲义](LEARNING/lessons/start.md)、[实验室](LEARNING/lab/index.html) 和 [方言词典](LEARNING/lessons/dialect.md) 进入。

1. 每段 30 分钟，最多额外 10 分钟。学习开始用 `pwsh -File LEARNING/segment.ps1 -Start` 冻结小段、公开输入、允许实现、容差和不评分内容。
2. 逐项讲直观、前置、三维演示、数学原理、Shader 实现与实验。先讲后问，等思路再纠正第一处错误假设，另用简单例子完整走一遍，最后复述。链接及证据按资源索引核验。
3. 光照、BRDF、TBN、矩阵、阴影和重要性采样核心由 YG 手写，AI 只写带 // TODO(YG) 的骨架。必须审代码和截图。
4. 数学判数值，工程判行为，探索留证据。日常允许提示，阶段末单独验收。不得因措辞、环境问题或主观预期扣分，坏题作废、订正并留原因。练习题均为可选。跨机沿用冻结卡。
5. **每小段收尾给一份可选视频或文档**，延续到下次的段也可以看。质量和本段相关性优先，同等质量优先中文，英文讲得更好就选英文并附中文导读。可提前联网查找，按 [教学约定](LEARNING/AI-HANDOFF.md) 核验并收录。给直达链接、具体看哪一小段和它与实验的联系。允许随时提问或跳过，不要求看完、复述、提交或验收，不影响成绩、进度和下一段。

## 5. 一段学习结束的收尾（必须做）

以下为格式示例，替换为实际读数、时长和下一段。支线带 -Id。同步前检查无关改动，收尾会 git add -A 并推送。

```powershell
pwsh -File LEARNING/segment.ps1 -Result 通过 -Evidence "本次实测读数与路径"
pwsh -NoProfile -File LEARNING/sync.ps1 -Message "stage0: 追踪法线" -Task T0.3 -Minutes 30 -NextTask T0.3 -NextSegment T0.3-02 -NextState 进行中 -NextEntry "打开坐标系实验" -Note "实际收获和下一步"
```

未完成用「继续」或「待验证」，保留段号。跳过推送同时设 `$env:GIT_SKIP_AUTOPUSH='1'` 和 -NoPush。

## 6. 可用工具

### Unity MCP（本工作区固定 8082，别走 8081）

```
http://127.0.0.1:8082/mcp        # Streamable HTTP，需 Accept: application/json, text/event-stream
```

**端点规则（2026-11-26 统一）**：本工程只认 **8082**。任何脚本、文档、临时命令都不要写死别的端口，
也不要把 8081 当默认值。拿不准就跑一次发现命令，它会把每个候选的结论打出来：

```powershell
pwsh -NoProfile -File .unity-mcp/unity-mcp.ps1 discover
#   USE     http://127.0.0.1:8082/mcp   （本工程）
#   REJECT  http://127.0.0.1:8081/mcp   服务的是 [client-E2]，不是 ShaderProject
```

发现顺序：`-Url` > `$env:UNITY_MCP_URL` > `Library/MCPForUnity/RunState` 的 pid 文件 >
`8082` > `8081`（**仅回退**）。每个候选都要读 `mcpforunity://instances` 做**身份校验**，
实例名必须等于本工程目录名；不匹配就跳过 —— 所以 8081 上若跑着 client-E2，
会被拒绝而不是串线操作错工程。想完全不碰 8081：加 `-NoFallback`。
细节见 [`.unity-mcp/UNITY-MCP.md`](.unity-mcp/UNITY-MCP.md) §3.1。

DSH 里本工程的工具名形如 `mcp__unityRenderMCP__manage_shader`，对应 **8082 = ShaderProject**。
⚠️ `mcp__unityMCP__*` 是 **8081**，指向另一个工程 client-E2 —— 在本仓库调用它等于操作错工程。
ZCode 里是 MCP 工具 `unity-mcp`（端点由该端自己的 profile 决定）。
没有 MCP 时可用项目内脚本桥：

```powershell
pwsh -NoProfile -File .unity-mcp/unity-mcp.ps1 discover     # 先看端点：USE / REJECT / DOWN
pwsh -NoProfile -File .unity-mcp/unity-mcp.ps1 probe        # 端点/来源/项目校验/版本/工具数/实例
pwsh -NoProfile -File .unity-mcp/unity-mcp.ps1 shader -action read -name <名字> -path Assets/Shaders
pwsh -NoProfile -File .unity-mcp/unity-mcp.ps1 console -action get -types '["error","warning"]'
```

细节与协议坑见 [`UNITY-MCP.md`](.unity-mcp/UNITY-MCP.md)。

### 已知环境问题

编辑器控制台若出现 Burst `error code 4551`，那是 Windows **Smart App Control** 拦截了
Burst 生成的未签名 dll，不是代码问题。处理：

```powershell
pwsh -NoProfile -File .unity-mcp/burst-cache-fix.ps1        # 诊断
pwsh -NoProfile -File .unity-mcp/burst-cache-fix.ps1 -Fix   # 备份并清除被拦缓存
```

## 6b. Shader 学习工具链

| 工具 | 位置 | 用途 |
|---|---|---|
| **片元观察器** | Window ▸ Shader Learning ▸ Shader Debugger | FlatColor 独立正交预览，分开 GPU 实测与 C# 参考 |
| **Shader 学习检视器** | `Assets/Editor/ShaderLearningInspector.cs`，菜单 `Window ▸ Shader Learning ▸ Shader Inspector` | 看预处理后代码、编译器生成的 HLSL、逐 Pass stage 与关键字、单变体编译与消息 |
| **切线空间可视化** | `Assets/Editor/VertexFrameGizmos.cs`，菜单 `Tools ▸ Shader Learning ▸ Vertex Frames ▸ …` | 选中带 MeshFilter 的物体，在 Scene 视图把**每个顶点**的 T/B/N 画成红/绿/蓝三根箭头。**三条轴可分别开关**（`总开关` + `显示 T/B/N`，后三者快捷键 Ctrl+Alt+1/2/3），想「只看一根轴」就关掉另外两个；`VertexStride` 采样、`ArrowLength` 调长度。讲「切线空间 / 法线贴图为什么相对表面」时先用它。**必须用 `SceneView.duringSceneGui` + `Handles` 实现**：`[DrawGizmo]`/`OnDrawGizmos` 那套渲染通道**不进 MCP 的 Scene 视图截图**（截到的只有 GUI 通道，Transform 工具能看到），改完没法验证 |
| **URP 官方参考副本** | `LEARNING/reference/urp-shaders/*.txt` | 11 个最值得学的 URP HLSL（BRDF / Lighting / Shadows / GI …），加 `.txt` 后缀所以不参与编译，但可搜索、可读、AI 能直接查 |
| **练习题 + 判分** | `LEARNING/exercises/S0-quiz.json` + `Assets/Editor/LearningQuizWindow.cs`；菜单 `Window ▸ Shader Learning ▸ 练习题`、`Tools ▸ Shader Learning ▸ 练习题自检` | 17 道可选练习，含行为等价检查。数值题带 `recompute` 会被窗口**独立重算**：重算与答案不符时顶部报「题卡自检失败」——那是题目错了，不是答错了。资料页在 `LEARNING/lessons/` |
| **切线探针** | `Assets/Editor/TangentSpaceProbe.cs`；菜单 `Tools ▸ Shader Learning ▸ 切线探针` | 只用顶点位置 + UV 反解切线，与 `mesh.tangents` 比夹角，并验证 URP 的 `sgn·cross(N,T)`。把「切线空间相对什么」从争论变成一次测量（内置球实测：平均差 1.9°，公式角点符号符合率 99.96%），读数写到 `LEARNING/notes/tangent-probe-last.txt` |
| **参考索引** | `LEARNING/reference/README.md` | 哪个文件对应哪个学习阶段、该搜什么关键词 |
| **刷新脚本** | `LEARNING/reference/refresh-urp-reference.ps1` | Unity 升级 URP 后重跑，更新参考副本 |

Unity 内置的 **Rendering Debugger**（`Window ▸ Analysis ▸ Rendering Debugger`）与
**Frame Debugger** 无需安装任何东西，却能直接可视化 NdotL、法线、基础色、金属度、粗糙度
这些中间量——讲光照原理时优先用它们做演示。

### 改 `ShaderLearningInspector.cs` 前必读

它用的是 **Unity 6 才公开的 API**，训练数据里的写法大多是错的。改之前先用 `unity_reflect`
核对。已踩过的坑：

- `ShaderType` / `ShaderCompilerPlatform` 在 `UnityEditor.Rendering`，**不在** `UnityEngine.Rendering`
- `ShaderCompilerPlatform` 的成员是 **`D3D`**，不是 `D3D11`
- `ShaderData` 及其嵌套类型（`Pass` / `PreprocessedVariant` / `VariantCompileInfo`）在 `UnityEditor` 下
- `PreprocessVariant` / `CompileVariant` 需要第 5 个参数 `stripLineDirectives`（bool）
- `PassIdentifier` 只有公开构造函数 `(uint, uint)`，属性只读，**不能用对象初始化器**
- `ShaderUtil.GetPassKeywords` 有效重载带 `ref`，而编辑器语言版本是 C# 9（`ref` 传 `in` 报 CS9194）——
  故代码里用反射兼容层 `GetPassKeywordsCompat`
- **`ShaderData.VariantCompileInfo` 没有 `ResourceBindings` 成员**（6000.0 与 6000.5 文档 + 本地反射三处一致，
  属早期凭猜测补的假 API，CS1061 就是这么来的）。它只有 `Success` / `Messages` / `ShaderData` /
  `Attributes` / `TextureBindings` / `ConstantBuffers` 六个 —— 别再补回来

### 现阶段明确不装的第三方插件

可视化 Shader 编辑器（Amplify Shader Editor 等）、Shader 参考导航器（URPShaderViewer 等）暂不引入，
理由与时机见 `LEARNING/reference/README.md` 末尾。**Shader Graph 17.5.0 已随 URP 装好**，无需额外安装。

## 7. 仓库纪律

- **绝不提交** `Library/`、`Temp/`、`Logs/`、`obj/`、`.vs/`（已在 `.gitignore` 排除，别改）。
  它们是可重建的生成物，提交会让仓库从 22MB 涨到数 GB。
- **不要改 Unity 根目录的 `package.json`**：它由 Unity Package Manager 读取，
  加 `scripts` / husky 之类字段会导致 UPM 解析异常。所以自动 push 走 git 原生钩子。
- git 钩子（`.git/hooks/`）**不随仓库同步**，每台新机器跑一次
  `pwsh -NoProfile -File LEARNING/install-hooks.ps1` 即可。
- 文件索引：`LEARNING/ROADMAP.md`（路线与资源链接）· `LEARNING/PROGRESS.md`（进度与状态块）·
  `LEARNING/AI-HANDOFF.md`（教法）· `LEARNING/HANDOFF.md`（换机上手）· `.daily/TODAY.md`（今日简报）。
