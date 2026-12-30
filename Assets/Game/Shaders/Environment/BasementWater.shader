// Вода по щиколотку в подвале: тёмная, мутная, почти стоячая. Плоскость смотрит вверх, наложение - по мировым координатам,
// поэтому соседние плоскости стыкуются без шва, а развёртка не нужна.
// - Глубина: чем длиннее путь взгляда в воде, тем меньше видно дно (под ногами его видно, вдаль - нет); у стен вода сходит на нет.
// - Свет: блики ламп на мелкой ряби, рассеянный свет в мути, отражение проб.
// - Плёнка: пятна пыли и жира, они тусклее и светлее воды.
// - Живая вода (Live Water): высота, уклон и сдвиг поверхности вокруг игрока из расчёта WaterFlow.compute (LiveWater.cs).
//   Плёнка, рябь и муть едут вместе с водой. Выключено - вода о расчёте не знает.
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

        [Header(Live Water Around Player)]
        [ToggleUI] _LiveWater ("Live Water", Float) = 0
        _LiveSlope ("Slope Strength", Range(0, 3)) = 1.3
        _LiveRelief ("Relief (far side brighter, near side darker)", Range(0, 1)) = 0.8
        _LiveCrest ("Crest Brightness In Lamp Light", Range(0, 20)) = 8.5
        _LiveGlow ("Crest Own Light (seen away from lamps)", Color) = (0.06, 0.0624, 0.0528, 1)
        _LiveChop ("Ripples In Wake", Range(0, 10)) = 2.5
        _LiveRipple ("Fine Ripples On Waves", Range(0, 2)) = 0.3
        _LiveMud ("Stirred Mud", Range(0, 1)) = 0.35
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
            // 0 - ровные круги, 1 - неровные и рваные (рядом с ними живая вода, WaterRings.IsBroken).
            float _BasementWaterRingBreak;

            // Расчёт LiveWater.cs: уклон (xy), высота (z), выпуклость (w); муть (x), взбитость (y), сдвиг поверхности (zw).
            // Окно: середина (xy), сколько раз окно укладывается в метр (z), половина видимой части (w), 0 - расчёта нет.
            TEXTURE2D(_LiveWaterSurface);
            TEXTURE2D(_LiveWaterCarry);
            float4 _LiveWaterWindow;

            // Сторона _LiveWaterSurface в точках: FineSize в LiveWater.cs.
            #define LIVE_WATER_SIZE 256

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
                half4 _LiveGlow;
                float _LiveWater;
                float _LiveSlope;
                float _LiveRelief;
                float _LiveCrest;
                float _LiveChop;
                float _LiveRipple;
                float _LiveMud;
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

            struct LiveWave
            {
                float2 slope;
                float height;
                // Больше нуля - гребень, меньше - впадина.
                float bulge;
                float chop;
                float mud;
                // На сколько метров вода уехала со своего места.
                float2 shift;
            };

            // Гладкая выборка (B-сплайн, четыре обращения): клетка расчёта 5 см вблизи не видна.
            float4 SampleSurface(float2 uv)
            {
                float2 position = uv * LIVE_WATER_SIZE - 0.5;
                float2 cell = floor(position);
                float2 f = position - cell;
                float2 f2 = f * f;
                float2 f3 = f2 * f;
                float2 w0 = (1 - 3 * f + 3 * f2 - f3) / 6;
                float2 w1 = (4 - 6 * f2 + 3 * f3) / 6;
                float2 w3 = f3 / 6;
                float2 g0 = w0 + w1;
                float2 g1 = 1 - g0;
                float2 uv0 = (cell - 0.5 + w1 / g0) / LIVE_WATER_SIZE;
                float2 uv1 = (cell + 1.5 + w3 / g1) / LIVE_WATER_SIZE;
                return (SAMPLE_TEXTURE2D_LOD(_LiveWaterSurface, sampler_LinearRepeat, uv0, 0) * g0.x +
                        SAMPLE_TEXTURE2D_LOD(_LiveWaterSurface, sampler_LinearRepeat, float2(uv1.x, uv0.y), 0) * g1.x) * g0.y +
                       (SAMPLE_TEXTURE2D_LOD(_LiveWaterSurface, sampler_LinearRepeat, float2(uv0.x, uv1.y), 0) * g0.x +
                        SAMPLE_TEXTURE2D_LOD(_LiveWaterSurface, sampler_LinearRepeat, uv1, 0) * g1.x) * g1.y;
            }

            // Живая вода в точке p. Плоскость воды плоская, поэтому p сдвигается туда, где взгляд встречает поднятую волну.
            LiveWave SampleLiveWave(inout float2 p, half3 viewDirection)
            {
                LiveWave wave = (LiveWave)0;

                [branch] if (_LiveWater > 0.5 && _LiveWaterWindow.w > 0)
                {
                    float2 inside = _LiveWaterWindow.w - abs(p - _LiveWaterWindow.xy);
                    float fade = smoothstep(0, 1.4, min(inside.x, inside.y));

                    [branch] if (fade > 0)
                    {
                        float2 lean = viewDirection.xz / max(viewDirection.y, 0.2);
                        float2 start = p;
                        p = start + lean * SampleSurface(start * _LiveWaterWindow.z).z * fade;
                        p = start + lean * SampleSurface(p * _LiveWaterWindow.z).z * fade;
                        float4 surface = SampleSurface(p * _LiveWaterWindow.z) * fade;
                        float4 carry = SAMPLE_TEXTURE2D_LOD(_LiveWaterCarry, sampler_LinearRepeat, p * _LiveWaterWindow.z, 0) * fade;
                        wave.slope = surface.xy * _LiveSlope;
                        wave.height = surface.z;
                        wave.bulge = surface.w;
                        wave.mud = carry.x;
                        wave.chop = carry.y;
                        wave.shift = carry.zw;
                    }
                }

                return wave;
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
                    float strength = ring.w;

                    if (_BasementWaterRingBreak > 0)
                    {
                        float2 away = toPoint / max(distanceToCenter, 0.02);
                        float seed = dot(ring.xy, float2(12.7, 7.3));
                        float bend = 0.6 * sin(away.x * 3.7 + away.y * 1.9 + seed) + 0.4 * sin(away.y * 6.1 - away.x * 4.3 + seed * 1.7);
                        float gap = sin(away.x * 2.9 - away.y * 4.7 + seed * 2.3) + 0.5 * sin(away.x * 7.3 + away.y * 5.9 - seed);
                        s += bend * 0.2 * ring.z / _RingStep;
                        strength *= smoothstep(-0.5, 0.9, gap) * smoothstep(2.7, 1.3, s);
                    }

                    if (s > -0.5 && s < 3.6)
                    {
                        float t = (s - 1.3) / 1.45;
                        float envelope = exp(-t * t) * smoothstep(-0.5, -0.1, s) * strength * _RingStrength;
                        float phase = TWO_PI * s * (0.81 + 0.19 * s);
                        float wave = cos(phase);
                        crest += pow(saturate(wave), sharpness) * envelope / WATER_RING_HEIGHT;
                        hollow += saturate(-wave) * envelope / WATER_RING_HEIGHT;
                        slope += toPoint / max(distanceToCenter, 0.02) * (sin(phase) * envelope * 5 / _RingStep);
                    }
                }

                return slope;
            }

            // Мелкая рябь на живой волне: на гребне и склонах её много, на ровной воде нет.
            float2 LiveRipple(float2 p, float2 dx, float2 dy, LiveWave wave)
            {
                float energy = saturate(length(wave.slope) * 2.2 + abs(wave.height) * 5 + wave.chop * 0.4);

                [branch] if (energy < 0.01)
                {
                    return 0;
                }

                float drift = _Time.y * 0.11;
                float2 a = SAMPLE_TEXTURE2D_GRAD(_DetailMap, sampler_DetailMap, (p + float2(drift, -drift * 0.6)) / 1.15, dx * 1.6, dy * 1.6).rg * 2 - 1;
                float2 b = SAMPLE_TEXTURE2D_GRAD(_DetailMap, sampler_DetailMap, (p.yx + float2(-drift * 0.7, drift * 1.2)) / 0.71, dx.yx * 2.6, dy.yx * 2.6).gr * 2 - 1;
                return (a + b * 0.8) * _LiveRipple * energy;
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
                LiveWave live = SampleLiveWave(p, viewDirection);
                // Рисунок плёнки и ряби едет вместе с водой.
                float2 drawn = p - live.shift;

                half film = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, drawn / _FilmTile).b;
                film *= SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, drawn.yx / (_FilmTile * 0.31) + 0.37).b * 2;
                // Взбитую воду плёнка затягивает не сразу.
                film = smoothstep(0.35, 0.95, film) * _FilmAmount * (1 - live.chop * 0.6);

                float surfaceDepth = LinearEyeDepth(input.positionWS, UNITY_MATRIX_V);
                float2 ripple = LiveRipple(drawn, ddx(input.positionWS.xz), ddy(input.positionWS.xz), live);
                float2 waves = WaveSlope(drawn) * (1 + live.chop * _LiveChop) + ripple;
                // Вдали тонкая линия мельче точки экрана и мерцала бы - там гребень шире.
                float sharpness = max(_RingSharpness / (1 + surfaceDepth * surfaceDepth * 0.04), 1);
                float crest;
                float hollow;
                float2 rings = RingSlope(p, (waves.x - waves.y) * 0.065, sharpness, crest, hollow);
                float2 slope = waves * (1 - film * 0.7) + rings + live.slope;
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
                half murk = 1 - exp(-_Murkiness * (1 + live.mud * _LiveMud * 3) * path);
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
                // Живая волна: гребень светлее, впадина темнее. Склон, отвёрнутый от смотрящего, отражает комнату и светлее, а
                // сквозь повёрнутый к нему видна тёмная вода. Рябь рвёт гребень, как у кругов. Поднятая муть - цвета плёнки.
                half lift = saturate(live.bulge * 0.12 + live.height * 3) * saturate(0.8 + (waves.x + waves.y) * 4);
                half dip = saturate(-live.bulge * 0.1);
                float facing = dot(live.slope + ripple * 0.7, normalize(viewDirection.xz + 1e-4));
                half relief = facing / (abs(facing) + 0.25) * _LiveRelief;
                relief = 1 + relief * (relief > 0 ? 1.7 : 0.9);
                half3 water = lerp(_WaterColor.rgb, _FilmColor.rgb, saturate(live.mud * _LiveMud) * 0.5) * opacity;
                surface.albedo = lerp(water, _FilmColor.rgb, film) * (1 + ridge * _RingCrest + lift * _LiveCrest);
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
                color = color * ((1 - dip * 0.35) * relief) + _LiveGlow.rgb * lift * relief;
                color = MixFog(color, inputData.fogCoord);

                // У стен и порогов вода сходит на нет, без жёсткой кромки.
                half edge = saturate(distance(ScenePosition(screenUV, SampleSceneDepth(screenUV)), input.positionWS) / _EdgeFade);
                return half4(lerp(SampleSceneColor(screenUV), color, edge), 1);
            }
            ENDHLSL
        }
    }
}
