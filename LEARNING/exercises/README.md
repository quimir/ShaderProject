# 练习与判据

**日常只按当前小段验收。** [九段讲义](../lessons/start.md)配合 [离线实验](../lab/index.html)，题库是可选的自测。T0.3 旧判据把同一个词混用了两次，见[订正](../lessons/T0.3-切线空间.md)。不再要求刷完一组题。

## 记录一段

在仓库根目录运行。以下输入用自己的实际证据替换，支线用相同的 -Id 开始、记录和查看。

```powershell
pwsh -File LEARNING/segment.ps1
pwsh -File LEARNING/segment.ps1 -Start
pwsh -File LEARNING/segment.ps1 -Result 继续 -Evidence "已看 normalWS，下一段对照 N"
```

- 预览只读。开始时冻结版本、实验输入、观察项、通过条件与允许方法。记录在 LEARNING/sessions/段号.json。换机同步该文件，旧版本即使索引随后调整也仍能回看。
- 通过代表已按卡验收。继续保留实验进展。环境异常标待验证。错题用作废并写明原因，修订和提版后再次开始将归档原卡。提交记录使用 [收尾规约](../AI-HANDOFF.md)。支线的进度按自己的段号记录。
- 探索实验写下预测、控制变量和实际现象。猜错不扣分。工程实验在同一条件下比较输出和证据，允许等价实现。只有阶段独立任务要求独立完成。
- 已接入的 FlatColor 用 Shader Debugger 读 GPU。工程练习框填写的是**你实测的值**，只验证输入的数值，不能自动证明代码来源或整个模型的正确性。阶段作品另审手写行和截图。

## 可选自测

Unity → Window → Shader Learning → 练习题。数值题先独立重算，再按题面容差逐分量比较。空输入、非有限值、退化归一化与损坏题卡不计为答错。选择题只检查选项结构，歧义应退回订正。源码题要求指定赋值右侧的完整成员链，保留大小写，允许点号两侧空白。工程题 T0.3-E01 只查单位长度与垂直，T1.3-E01 比较三组漫反射结果。两种都不对源码做字符串匹配。

判题由 S0-quiz.json 驱动。每道题有独立 version，数值题必须给出有效 recompute、格式、正容差和参考答案。改题时提升 version，保留旧题历史。提交时 results.json 记录完整题面、版本、输入与结果。换机从文件恢复；旧版只有判定标签时先备份，仅从 EditorPrefs 找回本机草稿。清空作答只开始新一轮，不删除历史。

## 复查工具

- Unity → Tools → Shader Learning → 练习题自检，核对数据与源码位置。
- Unity → Tools → Shader Learning → 判分回归测试，额外检查错误分量、容差边界、非有限值、退化、多解与首次偏差。
- `pwsh -File LEARNING/test-learning.ps1` 在临时目录验证段卡和简报。浏览器数学自检使用 `node LEARNING/lab/test.cjs`。
