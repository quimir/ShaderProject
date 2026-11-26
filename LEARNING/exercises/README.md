# 题库（exercises）

> **为什么要有这个目录**：2026-11-09 那次「切线空间相对什么」的题，答案是主观措辞、判据不可证伪，
> 于是答了两次都判错，整条学习线卡住。这里的题目全部改成**能算出唯一答案**的形式，
> 并且答案本身会被程序重算一遍——题目错了会当场暴露。

## 一、怎么用

| 入口 | 用途 |
|---|---|
| Unity 菜单 `Window ▸ Shader Learning ▸ 练习题` | 做题、看提示、看推导、自动判分 |
| Unity 菜单 `Tools ▸ Shader Learning ▸ 练习题自检` | 不打开窗口，直接把题库自检结果打进 Console |
| `LEARNING/exercises/S0-quiz.json` | 题库本体（单一真相源，改题只改这里） |
| `LEARNING/exercises/results.json` | 作答记录（做完自动写，可被别的工具读） |

当前题库：**14 题** —— 数值 9 · 选择 4 · 源码 1。覆盖 T0.3，外加两道 T0.2 复习题。

## 二、三类题，三种判分方式

| kind | 答什么 | 怎么判 | 为什么它没有「答案不唯一」的问题 |
|---|---|---|---|
| `numeric` | 一个数或一个三维向量 | 与 `answer` 逐分量比较，容差 `tolerance` | `recompute` 会**独立重算**一遍；重算与 `answer` 不一致 → 题卡自检报错 |
| `choice` | 四选一 | 索引相等 | 选项由推导唯一排除，每个错项都在 `traps` 里写清病因 |
| `source` | 一个表达式 / 记号 | 必须能在工程文件的那一行里找到 | 窗口把源码原文读出来当证据，不是凭印象判 |

**关键机制：`recompute`。** 每道数值题除了写 `answer`，还写「怎么算出来」的算子。
做题窗口每次打开都会用 `recompute` 重算一遍，与 `answer` 比对：

```text
一致   → 顶部绿条「题卡自检通过」：答错就是答错
不一致 → 顶部红条「题卡自检失败」：是题目错了，不是你错了
```

这是对「AI 出的题可能本身没答案」的结构性防御，不是纪律口号。

## 三、加一道题

在 `S0-quiz.json` 的 `questions` 数组里追加一项，然后跑一次
`Tools ▸ Shader Learning ▸ 练习题自检` 确认自检通过。字段：

```jsonc
{
  "id": "T0.3-Q13",              // 唯一；排序即显示顺序
  "task": "T0.3",                // 分组标题
  "kind": "numeric",             // numeric | choice | source
  "format": "vec3",              // vec3 | scalar（仅 numeric）
  "title": "一句话标题",
  "prompt": "题干。要求能算出唯一答案。",
  "hint": "一句提示（不给答案）",
  "material": "lessons/T0.3-切线空间.md §2",   // 指向资料页小节
  "answer": [0, 0, 1],
  "tolerance": 0.001,
  "recompute": { "op": "normalize_cross", "a": [0.6,0.8,0], "b": [0,1,0] },
  "why": "为什么答案唯一（一句话）",
  "solution": "推导过程",
  "traps": [ { "value": [0,0,-1], "why": "这个错法的病因" } ]
}
```

- `recompute.op` 支持：`cross` / `dot` / `length_cross` / `normalize_cross` / `normalize`
- `choice` 题用 `options` + `answerIndex`，`traps` 里用 `choice` 指错误选项
- `source` 题用 `answerText` + `mustContain` + `sourceFile` + `sourcePattern`

写题的硬规则（与 [`../lessons/README.md`](../lessons/README.md) 一致）：

1. **有唯一答案**：数值、二选一、或能在文件里 grep 到
2. **有出处**：`material` 必须指到资料页的具体小节
3. **错法有名字**：`traps` 要写「这个错法为什么错」，不是只标红
4. **能现场观测**：读者三步内能自己验证（改一行代码 / 转一下物体 / 跑一次工具）

## 四、题库与资料页的关系

题库不重复讲知识，只**检验**资料页里的结论。所以改题库时先看
[`../lessons/S0-知识地图.md`](../lessons/S0-知识地图.md) 的「判据必须可证伪」一节。
