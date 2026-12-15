# Unity Shader 方言词典

把网格看作输入记录集合。顶点程序处理顶点记录，光栅化在三角形内生成片元并插值，片元程序输出候选颜色。测试和混合后才得到渲染目标的值。GPU 会并行执行许多次调用，一个局部变量属于其中一次调用。

**用 C# 的经验读一行**　例如 `float3 normalWS : TEXCOORD0;`。冒号左侧像结构体里的三分量字段，在 C# 中可以类比 Vector3。右侧语义描述 GPU 如何把上一阶段的同一槽位接进来。你不用在 C# 手动调用 frag，光栅化替你产生了一整批输入。类比只帮助读语法，HLSL 的乘法、精度和零长度单位化要按对应函数单独核对。

**定位**　[当前 Shader](../../Assets/Shaders/ShaderLearning/FlatColor.shader) 可直接搜索下表中的记号。[URP 参考](../reference/README.md) 是指定版本副本。当前安装包请查 Library/PackageCache 下相应包与符号。Unity 菜单 Window → Shader Learning → Shader Inspector 可以查看预处理结果。临时实验用副本，保持正式材质不变。

| 归属和记号 | 在哪里产生，在哪里读 | 最小写法与一次观测 |
|---|---|---|
| ShaderLab · Shader / Properties | Shader 名称与材质公开参数，由 Unity 读取 | `_Gain("Gain", Float)=1`，在材质上改值，预处理后找同名变量 |
| ShaderLab · SubShader / Pass / Tags | 管线选择可用实现和绘制阶段 | 在 FlatColor 搜 `"LightMode" = "UniversalForward"`，Frame Debugger 找实际 Pass |
| Unity · HLSLPROGRAM / ENDHLSL | 划定传给着色器编译器的代码范围 | 在 Shader Inspector 看同一 Pass 的两个阶段 |
| 编译指令 · #pragma | 指定入口和变体 | `#pragma vertex vert` 与 `#pragma fragment frag`，对照函数签名 |
| 预处理 · #include | 编译前插入文件，类似把依赖的定义带进来 | 搜 FlatColor 的 Core.hlsl，在预处理结果找 TransformObjectToHClip |
| HLSL · float3 / half3 | 三个浮点分量。half 允许较低精度，实际精度依后端而定 | `float3 a=float3(3,4,0)`，检查 length(a) 和对应 half3 变体 |
| HLSL · .xyz / .rgb | 访问相同的前三个分量，顺序可以改变 | `float3 b=a.zyx`，把 b 输出与 a 比较。FlatColor 使用 positionOS.xyz |
| HLSL · 运算符和构造 | 向量和标量按分量运算，标量扩展到每个分量 | `half4(color,1)` 把三分量加上 alpha。观察 color 与原始方向值 |
| HLSL · length / normalize | 长度是标量，非零向量的单位方向仍是向量 | 搜 lengthCross，比较 crossRaw 与 T 的长度。零方向单独处理 |
| HLSL · dot / cross | 两个同维向量的内积给标量，两个三维向量的叉积给三维向量 | 实验室交换输入，观察两个运算的次序效应 |
| HLSL · saturate / abs | 逐分量截到 [0,1] 或取绝对值 | 对负输入比较两个输出，见 [T0.2 验证](../notes/shader-math.md) |
| HLSL · mul | 根据操作数形状做线性代数乘法。不要把普通逐分量乘号认作矩阵复合 | `mul(M,v)`，在矩阵实验交换变换顺序 |
| GPU 顶点语义 · POSITION / NORMAL | Mesh 提供位置与法线，冒号后面的语义连接到 Attributes | `float3 normalOS : NORMAL`，观察顶点 0 与球面插值法线的区别 |
| GPU 顶点语义 · TANGENT | Mesh 的 xyz 是切线，w 是朝向符号 | 在 LitForwardPass 搜 tangentOS.w，再看切线探针分布 |
| GPU 阶段接口 · TEXCOORD0 | 顶点写入、光栅化插值、片元读取。槽位也能装法线 | `float3 normalWS : TEXCOORD0`，观察归一化前后的长度 |
| GPU 系统语义 · SV_POSITION | 顶点输出裁剪空间位置，片元输入对应光栅化位置 | `float4 positionHCS : SV_POSITION`，比较 vert 写入和 frag 可见的位置含义 |
| GPU 系统语义 · SV_Target | 片元输出送到颜色附件 | `float4 frag(Varyings IN) : SV_Target`，Debugger 的浮点目标可保留负数 |
| Unity 宏 · CBUFFER_START / END | CPU 上传一组参数，Shader 以同名字段读取 | `CBUFFER_START(UnityPerMaterial)` 与 `CBUFFER_END` 之间声明 `float _Gain;`，调材质后观察输出。搜 [LitInput](../reference/urp-shaders/LitInput.hlsl.txt) |
| URP · TransformObjectToHClip | 物体位置乘模型与视投影变换，生成裁剪位置 | FlatColor 的 vert 输入 positionOS.xyz，移动模型看屏幕位置 |
| URP · TransformObjectToWorldNormal | 物体法线变世界法线，非均匀缩放时通常走逆转置路径，保持与切平面垂直 | 搜 core 包 ShaderLibrary/SpaceTransforms.hlsl，非均匀缩放斜面，比较变换后法线与切线点积 |
| URP · GetMainLight() | 管线提供主光参数，函数组装 Light。direction 指向光源 | `Light m=GetMainLight();`，旋转平行光比较 m.direction 和 [RealtimeLights](../reference/urp-shaders/RealtimeLights.hlsl.txt) 的 _MainLightPosition.xyz |
| 命名约定 · OS / WS / TS / HCS | 物体、世界、切线、齐次裁剪空间。变量名本身不做变换 | 对照 normalOS、normalWS 的赋值行，转动物体后观察 |
| Unity 观察通路 · _LEARNING_PROBE | 临时材质关键字，_LabSlot 选择记录的变量，_LabAxis 选择预览方向 | 在 [观察器](../../Assets/Editor/ShaderLearningDebugger.cs) 搜 DrawMesh 和 AsyncGPUReadback，切换轴采集同一像素 |

[HLSL 函数索引](https://learn.microsoft.com/zh-cn/windows/win32/direct3dhlsl/dx-graphics-hlsl-intrinsic-functions) · [HLSL 语义](https://learn.microsoft.com/zh-cn/windows/win32/direct3dhlsl/dx-graphics-hlsl-semantics) · [源码索引](../reference/README.md)
