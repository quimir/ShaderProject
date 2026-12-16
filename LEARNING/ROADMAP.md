# ShaderProject · 从一个像素到渲染器

[当前进度](PROGRESS.md) · [前九段](lessons/start.md) · [三维实验](lab/index.html) · [方言词典](lessons/dialect.md) · [验收机制](exercises/README.md)

28 个里程碑，86 个独立小段。每段 30 分钟，留 10 分钟弹性。预估用时不包含补课、查证、返工与项目集成，因此不显示虚假的结课倒计时。先打开实验，查资料和提示都允许。阶段最后一个独立任务才用新输入验收。

主线从 T0.3-01 继续。T1.6–1.7 为 CPU 支线，T5 为光追支线，分别在 T1.1 和 T0.5 后开放。T5.5 需要已完成 T1.5。可以跳回主线，已经保存的实验留在原来的卡上。实施基线为 Unity 6000.0.60f1 和锁定的 URP 17.0.4，其他机器以实际版本为准。参考副本版本单列。

要读一张卡，运行 `pwsh -File LEARNING/segment.ps1 -Id T0.3-04`。本页只列顺序，所有判据统一取自[课程索引](task-knowledge.json)。每段课后可选看视频或文档，随时提问，不计验收。可在[今日简报](../.daily/TODAY.md)回看最近一段，或运行 `pwsh -File LEARNING/after-class.ps1 -Id T0.3-01`。资料见[资源索引](resources-index.json)。

## 阶段 0 · 空间与方向

| 里程碑 | 前置 | 按顺序每次只做一项 |
|---|---|---|
| T0.1 常量颜色 | 无 | 观察颜色分量 → 区分截断与缩放 |
| T0.2 点乘灰度 | T0.1 | 辨认背光 → 对比背光处理 |
| T0.3 从像素回到切线空间 | T0.2 | 追踪一个法线从网格到屏幕 → 同一向量换坐标 → 分开投影和余弦 → 从面积看叉乘 → 验证次序与退化 → 区分两种切线来源 → 核对三根方向 |
| T0.4 矩阵作用于方向 | T0.3 | 观察基向量如何移动 → 把旋转接回 Shader |
| T0.5 独立空间实验 | T0.4 | 检查变换前的垂直关系 → 独立完成方向可视化 |

<details><summary>本阶段可查的资料</summary>

- 3Blue1Brown《线性代数的本质》 · [B 站 BV1ys411472E](https://www.bilibili.com/video/BV1ys411472E)
- 3Blue1Brown《微积分的本质》 · [B 站 BV1qW411N7FU](https://www.bilibili.com/video/BV1qW411N7FU)
- Freya Holmér — *The Math of Computer Graphics* · [YouTube](https://www.youtube.com/watch?v=MOYiVLEnhrw)
- 《3D 数学基础：图形与游戏开发》 · [gamemath.com](https://gamemath.com/)
- [ShaderToy](https://www.shadertoy.com/)

</details>

## 阶段 1 · 从顶点到光照材质

| 里程碑 | 前置 | 按顺序每次只做一项 |
|---|---|---|
| T1.1 从顶点到像素 | T0.5 | 定位数据来源 → 建立可切换调试输出 |
| T1.2 UV 棋盘 | T1.1 | 查看 UV → 构造棋盘 → 观察欠采样 |
| T1.3 Lambert 漫反射 | T1.2 | 对齐空间 → 手写漫反射因子 |
| T1.4 Blinn-Phong 高光 | T1.3 | 追踪半程方向 → 手写高光因子 |
| T1.5 法线贴图材质 | T1.4 | 辨认符号 → 接入解码 → 独立制作光照材质 |
| T1.6 CPU 三角形填充 | T1.1 | 求重心权重 → 填充 Texture2D |
| T1.7 CPU 深度缓冲 | T1.6 | 实现深度写入 → 独立验证遮挡 |

<details><summary>本阶段可查的资料</summary>

- **GAMES101 现代计算机图形学入门**（闫令琪） · [games-cn.org/intro-graphics](https://games-cn.org/intro-graphics/)
- LearnOpenGL（中文版） · [learnopengl-cn.github.io](https://learnopengl-cn.github.io/) / [英文原版](https://learnopengl.com/)
- 《Unity Shader 入门精要》冯乐乐 · [人民邮电出版社页面](https://www.ptpress.com.cn/shopping/buy?bookId=f0f004f8-1386-44bb-8c22-92c44894de4a) / [出版介绍](https://www.ptpress.com.cn/publishing/book/f0f004f8-1386-44bb-8c22-92c44894de4a)
- Unity URP 自定义 Shader 官方文档 · [Writing custom shaders in URP](https://docs.unity3d.com/6000.5/Documentation/Manual/urp/writing-custom-shaders-urp.html)
- Unity URP Renderer Features 官方文档 · [Renderer features](https://docs.unity3d.com/6000.5/Documentation/Manual/urp/renderer-features/renderer-features-landing.html)

</details>

## 阶段 2 · 微表面与直接光

| 里程碑 | 前置 | 按顺序每次只做一项 |
|---|---|---|
| T2.1 从入射光到 BRDF | T1.5 | 建立线性观测 → 离散近似积分 → 分离各项 |
| T2.2 GGX 分布 | T2.1 | 检查粗糙度参数 → 手写 D → 观察峰值 |
| T2.3 组装直接光 | T2.2 | 手写 Schlick F → 手写 Smith G → 接入材质 → 组合 BRDF |
| T2.4 分项调试与材质球 | T2.3 | 接入变体 → 独立核对材质球 |

<details><summary>本阶段可查的资料</summary>

- **Real-Time Rendering 4th**（RTR4） · [realtimerendering.com](https://www.realtimerendering.com/) / [图书详情页](http://www.tup.com.cn/bookscenter/book_08077601.html) / [文轩购买](https://item.winxuan.com/1204313880) / [天珑（ISBN 9787302661276）](https://www.tenlong.com.tw/products/9787302661276)
- RTR4 社区中文翻译 · [Real-Time-Rendering-4th-CN](https://github.com/Morakito/Real-Time-Rendering-4th-CN)
- **Google Filament — 材质系统文档** · [google.github.io/filament/Materials.html](https://google.github.io/filament/Materials.html)
- Sébastien Lagarde — PBR 推导 · [Frostbite 的 PBR 系列](https://seblagarde.wordpress.com/)
- **Physically Based Rendering (PBRT) 4th** · [pbr-book.org](https://pbr-book.org/)
- Disney BRDF Explorer · [github.com/wdas/brdf](https://github.com/wdas/brdf)

</details>

## 阶段 3 · 阴影与屏幕空间效果

| 里程碑 | 前置 | 按顺序每次只做一项 |
|---|---|---|
| T3.1 手写阴影贴图 | T2.4 | 建立深度观测 → 统一深度约定 → 手写比较 → 测试偏移 → 手写 PCF |
| T3.2 级联阴影 | T3.1 | 划分两级 → 绑定两张深度图 → 混合级联 |
| T3.3 屏幕空间遮蔽 | T3.1 | 重建位置 → 生成半球方向 → 接入遮蔽 Pass |
| T3.4 屏幕空间反射 | T3.3, T3.2 | 生成反射射线 → 检查命中 → 验证滤波 → 独立组装场景 |

<details><summary>本阶段可查的资料</summary>

- **GAMES202 高质量实时渲染**（闫令琪） · [games-cn.org/games202](https://games-cn.org/games202/)
- **Ray Tracing Gems I / II** · [realtimerendering.com/raytracinggems](https://www.realtimerendering.com/raytracinggems/)
- Sebastian Lague — 阴影/球谐光照系列 · [YouTube 频道](https://www.youtube.com/c/SebastianLague)
- Acerola — 图形学系列 · [YouTube 频道](https://www.youtube.com/c/Acerola_t)

</details>

## 阶段 4 · 渲染管线工程

| 里程碑 | 前置 | 按顺序每次只做一项 |
|---|---|---|
| T4.1 可调度的描边 | T3.4 | 识别 Pass 顺序 → 声明资源依赖 → 法线外扩 → 深度边缘 |
| T4.2 延迟渲染 | T4.1 | 写多目标 → 还原法线 → 接回光照 → 估算带宽 |
| T4.3 后处理和性能基线 | T4.2 | 分离亮部 → 实现 Bloom → 接入色调映射 → 检查调色 → 独立记录性能基线 |

<details><summary>本阶段可查的资料</summary>

- **URP 源码** · [Unity-Technologies/Graphics](https://github.com/Unity-Technologies/Graphics)
- URP 官方文档（自定义渲染） · [Customizing URP](https://docs.unity.com/en-us/engine/6000.6/manual/render-pipelines/universal-render-pipeline/customizing-urp)
- **Advances in Real-Time Rendering**（SIGGRAPH 年度课程） · [advances.realtimerendering.com](https://advances.realtimerendering.com/)
- GDC Vault 渲染专题 · [gdcvault.com](https://www.gdcvault.com/)
- GPUOpen / NVIDIA 技术博客 · [gpuopen.com](https://gpuopen.com/)

</details>

## 阶段 5 · 光线追踪

| 里程碑 | 前置 | 按顺序每次只做一项 |
|---|---|---|
| T5.1 CPU 光线求交 | T0.5 | 观察相机射线 → 手写求交 → 处理未命中 |
| T5.2 反弹与材质 | T5.1 | 验证镜面 → 验证漫反射采样 → 限制反弹 |
| T5.3 GPU 渐进路径追踪 | T5.2 | 核对采样权重 → 验证线程覆盖 → 对照 CPU 命中 → 渐进累积 |
| T5.4 降噪 | T5.3 | 测量噪声 → 限制历史 → 邻域滤波 |
| T5.5 两条渲染路径对照 | T5.4, T1.5 | 对齐相机 → 独立对比辐射结果 |

<details><summary>本阶段可查的资料</summary>

- **Ray Tracing in One Weekend**（三册） · [raytracing.github.io](https://raytracing.github.io/)
- **PBRT 4th** （蒙特卡洛）、（采样） · [pbr-book.org](https://pbr-book.org/)
- Veach 1997 博士论文（MIS 源头） · [graphics.stanford.edu](https://graphics.stanford.edu/papers/veach_thesis/)

</details>

引擎架构、底层图形 API 与通读教材留到主线以后。
