// Экран телевизора, у которого кончился эфир: чёрно-белый "снег" (зерно меняется скачком несколько десятков раз в
// секунду), слабые строки развёртки, медленно бегущая вниз светлая полоса и затемнение к краям кинескопа. Экран светится
// сам (без освещения сцены), поэтому виден в темноте; свет в комнату даёт отдельный источник света (TvStaticView).
// Общую яркость экрана меняет TvStaticView через _Flicker - так экран и свет мерцают вместе.
// Вешается на сетку экрана, повторяющую стекло кинескопа (UV 0..1 по экрану), материал - TvStatic.mat.
Shader "Game/Environment/TvStatic"
{
    Properties
    {
        [Header(Noise)]
        _NoiseGrid ("Зёрен по ширине (x) и высоте (y)", Vector) = (96, 128, 0, 0)
        _NoiseFps ("Смен узора в секунду", Range(1, 60)) = 30
        _Contrast ("Контраст шума", Range(0.5, 3)) = 1.5
        _LineNoise ("Полосатость: яркость строк скачет (0 - нет)", Range(0, 1)) = 0.3

        [Header(Brightness)]
        _Tint ("Оттенок экрана", Color) = (0.8, 0.87, 1, 1)
        _Brightness ("Яркость свечения", Range(0, 4)) = 0.9
        _Flicker ("Мерцание: множитель яркости (каждый кадр задаёт TvStaticView)", Range(0, 2)) = 1

        [Header(Scanlines and roll)]
        _ScanlineCount ("Строк развёртки", Range(0, 600)) = 220
        _ScanlineStrength ("Заметность строк", Range(0, 1)) = 0.25
        _RollSpeed ("Бегущая полоса: экранов в секунду", Range(-2, 2)) = 0.12
        _RollWidth ("Бегущая полоса: ширина (доля экрана)", Range(0.01, 0.5)) = 0.12
        _RollStrength ("Бегущая полоса: яркость", Range(0, 1)) = 0.3
        _Vignette ("Затемнение к краям кинескопа", Range(0, 1)) = 0.45
        _CornerRadius ("Скругление углов экрана (доля стороны)", Range(0, 0.5)) = 0.12
        _EdgeSoftness ("Мягкость края экрана (доля стороны)", Range(0.001, 0.1)) = 0.015
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _NoiseGrid;
            float _NoiseFps;
            half _Contrast;
            half _LineNoise;
            half4 _Tint;
            half _Brightness;
            half _Flicker;
            float _ScanlineCount;
            half _ScanlineStrength;
            float _RollSpeed;
            float _RollWidth;
            half _RollStrength;
            half _Vignette;
            half _CornerRadius;
            half _EdgeSoftness;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half fogFactor    : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Целочисленный хеш (pcg3d, как в BroadcastNoise): одинаковый на всех видеокартах, без полос и повторов.
            float3 Hash3(uint3 v)
            {
                v = v * 1664525u + 1013904223u;
                v.x += v.y * v.z;
                v.y += v.z * v.x;
                v.z += v.x * v.y;
                v ^= v >> 16u;
                v.x += v.y * v.z;
                v.y += v.z * v.x;
                v.z += v.x * v.y;
                return float3(v) * (1.0 / 4294967296.0);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                uint frame = (uint)floor(_Time.y * _NoiseFps);

                // Зерно: ячейка сетки, новое значение каждый кадр узора. Сумма двух случайных - не плоский, а мягкий
                // "снег" (больше серого, меньше чисто белого и чёрного), потом контраст.
                uint2 cell = (uint2)floor(uv * _NoiseGrid.xy);
                float3 h = Hash3(uint3(cell, frame));
                half grain = (half)((h.x + h.y) * 0.5);
                grain = saturate((grain - 0.5h) * _Contrast + 0.5h);

                // Строки целиком светлее или темнее - горизонтальная полосатость аналогового шума.
                float lineRandom = Hash3(uint3(cell.y, frame, 7919u)).x;
                grain = saturate(grain + (half)(lineRandom - 0.5) * _LineNoise);

                // Строки развёртки.
                half scan = 1.0h - _ScanlineStrength * (half)(0.5 + 0.5 * cos(uv.y * _ScanlineCount * 6.2831853));

                // Медленно бегущая вниз светлая полоса.
                float rollPos = frac(-_Time.y * _RollSpeed);
                float d = abs(uv.y - rollPos);
                d = min(d, 1.0 - d);
                half roll = 1.0h + _RollStrength * (half)exp(-(d * d) / max(_RollWidth * _RollWidth, 1e-4));

                // Затемнение к краям и углам кинескопа.
                float2 c = uv * 2.0 - 1.0;
                half vignette = 1.0h - _Vignette * (half)smoothstep(0.4, 1.4, dot(c, c));

                // Скруглённые углы кинескопа: за краем экрана - чёрное (там уже рамка телевизора).
                float2 q = abs(uv - 0.5) - (0.5 - _CornerRadius);
                float edge = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - _CornerRadius;
                half mask = 1.0h - (half)smoothstep(-_EdgeSoftness, 0.0, edge);

                half3 color = _Tint.rgb * (grain * scan * roll * vignette * mask * _Brightness * _Flicker);
                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 DepthVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
            }

            half DepthFrag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex NormalsVert
            #pragma fragment NormalsFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
            };

            Varyings NormalsVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 NormalsFrag(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                float2 remapped = saturate(octNormalWS * 0.5 + 0.5);
                return half4(PackFloat2To888(remapped), 0.0);
            #else
                return half4(normalWS, 0.0);
            #endif
            }
            ENDHLSL
        }
    }
}
