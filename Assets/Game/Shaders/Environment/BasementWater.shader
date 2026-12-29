// Вода по щиколотку в подвале: тёмная, мутная, почти стоячая. Плоскость смотрит вверх, наложение - по мировым координатам,
// поэтому соседние плоскости стыкуются без шва, а развёртка не нужна.
// - Глубина: чем длиннее путь взгляда в воде, тем меньше видно дно (под ногами его видно, вдаль - нет); у стен вода сходит на нет.
// - Свет: блики ламп на мелкой ряби, рассеянный свет в мути, отражение проб.
// - Плёнка: пятна пыли и жира, они тусклее и светлее воды.
// - Круги от шагов: массив _BasementWaterRings (x, z центра, радиус, высота волны) от WaterSurfaceController.
// Рисуется раньше остальных прозрачных (пар, брызги), дно берётся из картинки и глубины непрозрачных объектов.
Shader "Game/Environment/BasementWater"
{
    Properties
    {
        [Header(Murk)]
        _WaterColor ("Murk Color", Color) = (0.075, 0.078, 0.058, 1)
        _DeepTint ("Bottom Tint Through Water", Color) = (0.62, 0.62, 0.5, 1)
        _Murkiness ("Murkiness, 1/m", Range(0, 40)) = 9
        _Refraction ("Refraction", Range(0, 0.2)) = 0.05
        _EdgeFade ("Fade At Walls, m", Range(0.001, 0.1)) = 0.015

        [Header(Surface)]
        _Smoothness ("Smoothness", Range(0, 1)) = 0.93
        [NoScaleOffset] _DetailMap ("Detail (RG slope, B film)", 2D) = "gray" {}
        _WaveTile ("Wave Repeat, m", Range(0.2, 10)) = 2.4
        _WaveStrength ("Wave Strength", Range(0, 1)) = 0.12
        _WaveDrift ("Wave Drift, m/s", Range(0, 0.5)) = 0.03

        [Header(Film)]
        _FilmColor ("Film Color", Color) = (0.17, 0.165, 0.13, 1)
        _FilmAmount ("Film Amount", Range(0, 1)) = 0.35
        _FilmTile ("Film Repeat, m", Range(1, 20)) = 7
        _FilmSmoothness ("Film Smoothness", Range(0, 1)) = 0.6

        [Header(Rings From Steps)]
        _RingStep ("Step Between Rings, m", Range(0.03, 0.4)) = 0.13
        _RingSharpness ("Crest Sharpness", Range(1, 16)) = 6
        _RingStrength ("Ring Strength", Range(0, 4)) = 1
        _RingCrest ("Crest Brightness In Lamp Light", Range(0, 20)) = 6
        _RingGlow ("Crest Own Light (seen away from lamps)", Color) = (0.13, 0.135, 0.115, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-100" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            // Глубину не пишет: пар и брызги у самой воды тают мягко, а не срезаются по ней ступенькой.
            ZWrite Off
            ZTest LEqual
            Blend One Zero

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            // Столько же, сколько Capacity в WaterRings.cs.
            #define WATER_RING_MAX 32
            // Высота волны обычного шага, м: с ней сравнивается яркость гребня (Height в WaterRingSettings.cs).
            #define WATER_RING_HEIGHT 0.012

            float4 _BasementWaterRings[WATER_RING_MAX];
            int _BasementWaterRingCount;

            TEXTURE2D(_DetailMap);
            SAMPLER(sampler_DetailMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _WaterColor;
                half4 _DeepTint;
                half4 _FilmColor;
                float _Murkiness;
                float _Refraction;
                float _EdgeFade;
                half _Smoothness;
                float _WaveTile;
                float _WaveStrength;
                float _WaveDrift;
                half _FilmAmount;
                float _FilmTile;
                half _FilmSmoothness;
                float _RingStep;
                float _RingSharpness;
                float _RingStrength;
                float _RingCrest;
                half4 _RingGlow;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half fogFactor : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            // Уклон мелкой ряби: два слоя ползут навстречу друг другу.
            float2 WaveSlope(float2 p)
            {
                float drift = _Time.y * _WaveDrift;
                float2 a = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, (p + float2(drift, drift * 0.37)) / _WaveTile).rg * 2 - 1;
                float2 b = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, (p.yx - float2(drift * 0.61, drift)) / (_WaveTile * 0.43)).gr * 2 - 1;
                return (a + b * 0.6) * _WaveStrength;
            }

            // Уклон и рисунок кругов от шагов. Круг - четыре кольца: внешнее слабое, второе самое сильное, к середине шаг между
            // ними всё меньше. wobble - рябь: она ведёт линию из стороны в сторону. sharpness - насколько гребень тонкий.
            // crest - тонкие гребни (1 - обычный шаг), hollow - впадины между ними.
            float2 RingSlope(float2 p, float wobble, float sharpness, out float crest, out float hollow)
            {
                float2 slope = 0;
                crest = 0;
                hollow = 0;

                [loop] for (int i = 0; i < min(_BasementWaterRingCount, WATER_RING_MAX); i++)
                {
                    float4 ring = _BasementWaterRings[i];
                    float2 toPoint = p - ring.xy;
                    float distanceToCenter = length(toPoint);
                    // Сколько шагов кольца от внешнего гребня внутрь круга.
                    float s = (ring.z - distanceToCenter + wobble) / _RingStep;

                    if (s > -0.5 && s < 3.6)
                    {
                        float t = (s - 1.3) / 1.45;
                        float envelope = exp(-t * t) * smoothstep(-0.5, -0.1, s) * ring.w * _RingStrength;
                        float phase = TWO_PI * s * (0.81 + 0.19 * s);
                        float wave = cos(phase);
                        crest += pow(saturate(wave), sharpness) * envelope / WATER_RING_HEIGHT;
                        hollow += saturate(-wave) * envelope / WATER_RING_HEIGHT;
                        slope += toPoint / max(distanceToCenter, 0.02) * (sin(phase) * envelope * 5 / _RingStep);
                    }
                }

                return slope;
            }

            float3 ScenePosition(float2 uv, float rawDepth)
            {
                #if !UNITY_REVERSED_Z
                rawDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1, rawDepth);
                #endif
                return ComputeWorldSpacePosition(uv, rawDepth, UNITY_MATRIX_I_VP);
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 p = input.positionWS.xz;
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                half3 viewDirection = GetWorldSpaceNormalizeViewDir(input.positionWS);

                half film = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, p / _FilmTile).b;
                film *= SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, p.yx / (_FilmTile * 0.31) + 0.37).b * 2;
                film = smoothstep(0.35, 0.95, film) * _FilmAmount;

                float surfaceDepth = LinearEyeDepth(input.positionWS, UNITY_MATRIX_V);
                float2 waves = WaveSlope(p);
                // Вдали тонкая линия мельче точки экрана и мерцала бы - там гребень шире.
                float sharpness = max(_RingSharpness / (1 + surfaceDepth * surfaceDepth * 0.04), 1);
                float crest;
                float hollow;
                float2 rings = RingSlope(p, (waves.x - waves.y) * 0.065, sharpness, crest, hollow);
                float2 slope = waves * (1 - film * 0.7) + rings;
                float3 normalWS = normalize(float3(-slope.x, 1, -slope.y));

                // Дно под водой: сквозь рябь, но не то, что стоит перед водой.
                float2 bottomUV = screenUV - slope * _Refraction / max(surfaceDepth, 0.5);
                float rawDepth = SampleSceneDepth(bottomUV);

                if (LinearEyeDepth(ScenePosition(bottomUV, rawDepth), UNITY_MATRIX_V) < surfaceDepth)
                {
                    bottomUV = screenUV;
                    rawDepth = SampleSceneDepth(screenUV);
                }

                float path = distance(ScenePosition(bottomUV, rawDepth), input.positionWS);
                half murk = 1 - exp(-_Murkiness * path);
                half opacity = saturate(murk + film * 0.5);
                half3 bottom = SampleSceneColor(bottomUV) * lerp(half3(1, 1, 1), _DeepTint.rgb, saturate(path * 8));

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewDirection;
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #endif
                inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1), input.fogFactor);
                inputData.normalizedScreenSpaceUV = screenUV;
                inputData.bakedGI = SampleSH(normalWS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                // Гребень круга светлее воды, впадина темнее - круг видно и там, где в воде нет блика.
                // Рябь рвёт линию: местами гребень почти пропадает.
                half ridge = saturate(crest) * saturate(0.8 + (waves.x + waves.y) * 5);
                surface.albedo = lerp(_WaterColor.rgb * opacity, _FilmColor.rgb, film) * (1 + ridge * _RingCrest);
                surface.smoothness = lerp(_Smoothness, _FilmSmoothness, film);
                surface.occlusion = 1;
                surface.alpha = 1;
                surface.normalTS = half3(0, 0, 1);

                half3 color = UniversalFragmentPBR(inputData, surface).rgb;
                half fresnel = 0.04 + 0.96 * pow(1 - saturate(dot(normalWS, viewDirection)), 5);
                color += bottom * (1 - opacity) * (1 - fresnel);
                // Склон, отвёрнутый от смотрящего, отражает больше: ближняя и дальняя дуги ярче боковых.
                half away = saturate(dot(rings, normalize(viewDirection.xz + 1e-4)) * 3);
                color = color * (1 - saturate(hollow) * 0.35) + _RingGlow.rgb * ridge * (1.15 + away * 0.6) * (1 - film * 0.5);
                color = MixFog(color, inputData.fogCoord);

                // У стен и порогов вода сходит на нет, без жёсткой кромки.
                half edge = saturate(distance(ScenePosition(screenUV, SampleSceneDepth(screenUV)), input.positionWS) / _EdgeFade);
                return half4(lerp(SampleSceneColor(screenUV), color, edge), 1);
            }
            ENDHLSL
        }
    }
}
