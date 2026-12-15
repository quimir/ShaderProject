Shader "ShaderLearning/FlatColor"
{
    Properties
    {
        // T0.2 先不引入属性：颜色仍然算出来直接输出，
        // 这样「画面变化」的原因只有一个——光照方向在变。
        // 也刻意不加环境光项：背光侧就该是全黑——
        // 否则「负数写进颜色通道被截断成 0」这条结论会被偏置盖住，看不见。
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _LEARNING_PROBE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RealtimeLights.hlsl"

            // 只在观察器的临时材质上启用。固定正交观察窗口，绕过显示与后处理。
            #if defined(_LEARNING_PROBE)
            float4x4 _LabVP;
            float _LabSlot;
            float _LabAxis;
            float _LabAngle;
            #endif

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 positions1:POSITION0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS    : TEXCOORD0;
                float3 lightDirWS  : TEXCOORD1;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);

                #if defined(_LEARNING_PROBE)
                OUT.positionHCS = mul(_LabVP, float4(TransformObjectToWorld(IN.positionOS.xyz), 1));
                #endif
                // 选择世界空间以匹配光源的方向，
                // 两个向量只有在同一个坐标系里做点乘才有意义。
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);

                // URP 的主光方向是全局量。这里在顶点阶段取一次即可，
                // 因为它对一个 Pass 内所有像素都相同（平行光）。
                OUT.lightDirWS = _MainLightPosition.xyz;

                return OUT;
            }

            float4 frag(Varyings IN) : SV_Target
            {
                half3 N = normalize(IN.normalWS);
                half3 L = normalize(IN.lightDirWS);

                // T0.2 灰度实验见 LEARNING/notes/shader-math.md。
                // T0.3 这里只用固定参考轴构造 T。此处不读取网格的 UV 切线。
                half3 up = half3(0, 1, 0);
                half3 crossRaw = cross(N, up);
                half lengthCross = length(crossRaw);

                // 平行时保留原始读数，后续方向标为无定义。灰色只是显示占位。
                bool valid = lengthCross > 0;
                half3 T = valid ? normalize(crossRaw) : half3(0, 0, 0);
                half3 B = valid ? normalize(cross(N, T)) : half3(0, 0, 0);

                // YG 的默认显示。一次把一整根轴编码到 RGB。
                half3 color = T * 0.5 + 0.5;

                #if defined(_LEARNING_PROBE)
                if (_LabAxis == 1) color = B * 0.5 + 0.5;
                if (_LabAxis == 2) color = N * 0.5 + 0.5;
                if (_LabSlot == 1) return float4(IN.normalWS, 1);
                if (_LabSlot == 2) return float4(N, 1);
                if (_LabSlot == 3) return float4(up, 1);
                if (_LabSlot == 4) return float4(crossRaw, 1);
                if (_LabSlot == 5) return float4(lengthCross, 0, 0, 1);
                if (_LabSlot == 6) return float4(T, valid ? 1 : -1);
                if (_LabSlot == 7) return float4(B, valid ? 1 : -1);
                if (_LabSlot == 8) return float4(color, valid || _LabAxis == 2 ? 1 : -1);
                if (_LabSlot == 9)
                {
                    // TODO(YG) T0.4：用 _LabAngle（弧度）手写绕 Z 的旋转。
                    // 用 return float4(旋转结果, 1); 替换下方占位。-1 表示尚未接入。
                    return float4(0, 0, 0, -1);
                }
                // 回读通路校准，负数与大于 1 的值均应保留。
                if (_LabSlot == 10) return float4(-2, 0.5, 3, 1);
                #endif
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
