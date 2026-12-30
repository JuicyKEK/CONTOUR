// Земля выкопанных туннелей. Лист кладётся с трёх сторон по мировым координатам, поэтому куски сходятся без швов при любом
// порядке. Матовая: гладкость, затенение впадин и высота - в карте Mask, второе частое зерно - в карте Grain.
// Цвет вершин, белый - обычная сухая рыхлая земля:
//   R - сухость (0 - здесь сочится вода), G - рыхлость (0 - утоптано), B - затенение углов, A - 0 у корешков.
// Мокрое сначала собирается во впадинах (по высоте из Mask), поэтому край у потёка рваный, а не вырезанный.
Shader "Custom/TunnelEarth"
{
    Properties
    {
        [Header(Earth)]
        [NoScaleOffset] _BaseMap ("Albedo", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [NoScaleOffset][Normal] _NormalMap ("Normal Map", 2D) = "bump" {}
        _NormalStrength ("Normal Strength", Range(0, 2)) = 1
        [NoScaleOffset] _MaskMap ("Mask: R Smoothness, G Occlusion, B Height (linear)", 2D) = "grey" {}
        _TileMeters ("Texture Repeat, m", Range(0.5, 10)) = 5
        _TriplanarSharpness ("Triplanar Sharpness", Range(1, 16)) = 5
        _SmoothnessScale ("Smoothness Scale", Range(0, 2)) = 1
        _OcclusionStrength ("Occlusion Strength", Range(0, 1)) = 1

        [Header(Grain)]
        [NoScaleOffset] _GrainMap ("Grain: RG Slope, B Roughness, A Height (linear)", 2D) = "grey" {}
        _GrainMeters ("Grain Repeat, m", Range(0.2, 3)) = 0.93
        _GrainStrength ("Grain Strength", Range(0, 2)) = 1

        [Header(Wet)]
        _WetSmoothness ("Wet Smoothness", Range(0, 1)) = 0.55
        _WetDarken ("Wet Darkening", Range(0, 1)) = 0.5

        [Header(Trampled And Roots)]
        _TrampledSmoothness ("Trampled: Extra Smoothness", Range(0, 0.3)) = 0.07
        _RootColor ("Rootlets Color", Color) = (0.17, 0.12, 0.08, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _RootColor;
            float _TileMeters;
            float _GrainMeters;
            half _NormalStrength;
            half _TriplanarSharpness;
            half _SmoothnessScale;
            half _OcclusionStrength;
            half _GrainStrength;
            half _WetSmoothness;
            half _WetDarken;
            half _TrampledSmoothness;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DYNAMICLIGHTMAP_ON
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);    SAMPLER(sampler_BaseMap);
            TEXTURE2D(_NormalMap);  SAMPLER(sampler_NormalMap);
            TEXTURE2D(_MaskMap);    SAMPLER(sampler_MaskMap);
            TEXTURE2D(_GrainMap);   SAMPLER(sampler_GrainMap);

            struct Attributes
            {
                float4 positionOS       : POSITION;
                float3 normalOS         : NORMAL;
                half4 color             : COLOR;
                float2 staticLightmapUV : TEXCOORD1;
                float2 dynamicLightmapUV: TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float3 positionWS   : TEXCOORD0;
                float3 normalWS     : TEXCOORD1;
                half4 fogFactorAndVertexLight : TEXCOORD2;
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 3);
            #ifdef DYNAMICLIGHTMAP_ON
                float2 dynamicLightmapUV : TEXCOORD4;
            #endif
            #ifdef USE_APV_PROBE_OCCLUSION
                float4 probeOcclusion : TEXCOORD5;
            #endif
                half4 color         : TEXCOORD6;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs positionInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInputs = GetVertexNormalInputs(input.normalOS);
                output.positionCS = positionInputs.positionCS;
                output.positionWS = positionInputs.positionWS;
                output.normalWS = normalInputs.normalWS;
                output.color = input.color;

                half3 vertexLight = VertexLighting(positionInputs.positionWS, normalInputs.normalWS);
                output.fogFactorAndVertexLight = half4(ComputeFogFactor(positionInputs.positionCS.z), vertexLight);

                OUTPUT_LIGHTMAP_UV(input.staticLightmapUV, unity_LightmapST, output.staticLightmapUV);
            #ifdef DYNAMICLIGHTMAP_ON
                output.dynamicLightmapUV = input.dynamicLightmapUV.xy * unity_DynamicLightmapST.xy + unity_DynamicLightmapST.zw;
            #endif
                OUTPUT_SH4(positionInputs.positionWS, output.normalWS.xyz, GetWorldSpaceNormalizeViewDir(positionInputs.positionWS), output.vertexSH, output.probeOcclusion);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                // Три проекции. Лист на обратных сторонах отражён вместе с нормалью, иначе цвет и рельеф разойдутся.
                float3 n = normalize(input.normalWS);
                float3 side = n < 0 ? -1 : 1;
                float3 p = input.positionWS;
                float2 uvX = float2(p.z * side.x, p.y);
                float2 uvY = float2(p.x * side.y, p.z);
                float2 uvZ = float2(-p.x * side.z, p.y);
                float tile = 1.0 / _TileMeters;
                float grainTile = 1.0 / _GrainMeters;

                half3 maskX = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uvX * tile).rgb;
                half3 maskY = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uvY * tile).rgb;
                half3 maskZ = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uvZ * tile).rgb;

                // Переход между проекциями идёт по высоте: выступы одной стороны ложатся во впадины другой.
                float3 w = pow(abs(n), _TriplanarSharpness);
                w /= w.x + w.y + w.z;
                w *= 0.25 + float3(maskX.b, maskY.b, maskZ.b);
                w = w * w;
                w /= max(w.x + w.y + w.z, 1e-5);

                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvX * tile).rgb * w.x
                             + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvY * tile).rgb * w.y
                             + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvZ * tile).rgb * w.z;
                half3 mask = maskX * w.x + maskY * w.y + maskZ * w.z;
                half4 grainX = SAMPLE_TEXTURE2D(_GrainMap, sampler_GrainMap, uvX * grainTile);
                half4 grainY = SAMPLE_TEXTURE2D(_GrainMap, sampler_GrainMap, uvY * grainTile);
                half4 grainZ = SAMPLE_TEXTURE2D(_GrainMap, sampler_GrainMap, uvZ * grainTile);
                half4 grain = grainX * w.x + grainY * w.y + grainZ * w.z;

                half root = 1.0 - input.color.a;
                half trampled = (1.0 - input.color.g) * (1.0 - root);
                half height = mask.b * 0.75 + grain.a * 0.25;
                half wet = smoothstep(0.0, 0.32, (1.0 - input.color.r) - height * 0.68) * (1.0 - root);

                // Нормали: лист и зерно складываются наклонами, потом поворачиваются на свою сторону.
                half grainAmount = _GrainStrength * lerp(1.0, 0.8, trampled) * lerp(1.0, 0.35, wet);
                half baseAmount = _NormalStrength * lerp(1.0, 0.7, trampled) * lerp(1.0, 0.75, wet);
                float2 slopeX = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uvX * tile)).xy * baseAmount + (grainX.rg * 2.0 - 1.0) * grainAmount;
                float2 slopeY = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uvY * tile)).xy * baseAmount + (grainY.rg * 2.0 - 1.0) * grainAmount;
                float2 slopeZ = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uvZ * tile)).xy * baseAmount + (grainZ.rg * 2.0 - 1.0) * grainAmount;
                float3 bend = float3(0, slopeX.y, slopeX.x * side.x) * w.x
                            + float3(slopeY.x * side.y, 0, slopeY.y) * w.y
                            + float3(-slopeZ.x * side.z, slopeZ.y, 0) * w.z;
                float3 normalWS = normalize(n + bend);

                half occlusion = lerp(1.0, mask.g, _OcclusionStrength) * input.color.b;
                albedo *= _BaseColor.rgb * lerp(0.68, 1.26, grain.a) * lerp(1.0, 0.9, trampled);
                albedo = lerp(albedo, _RootColor.rgb * lerp(0.5, 1.4, grain.a), root);
                albedo *= lerp(1.0, _WetDarken, wet) * lerp(0.55, 1.0, occlusion);

                half smoothness = (mask.r + trampled * _TrampledSmoothness) * _SmoothnessScale * lerp(1.45, 0.55, grain.b);
                smoothness = lerp(smoothness, _WetSmoothness * lerp(1.15, 0.8, height), wet);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
            #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
            #else
                inputData.shadowCoord = float4(0, 0, 0, 0);
            #endif
                inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactorAndVertexLight.x);
                inputData.vertexLighting = input.fogFactorAndVertexLight.yzw;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
            #if defined(DYNAMICLIGHTMAP_ON)
                inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.dynamicLightmapUV, input.vertexSH, inputData.normalWS);
                inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
            #elif !defined(LIGHTMAP_ON) && (defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2))
                inputData.bakedGI = SAMPLE_GI(input.vertexSH, GetAbsolutePositionWS(inputData.positionWS), inputData.normalWS,
                                              inputData.viewDirectionWS, input.positionCS.xy, input.probeOcclusion, inputData.shadowMask);
            #else
                inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, inputData.normalWS);
                inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
            #endif

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.alpha = 1;
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = occlusion;
                surface.smoothness = saturate(smoothness);

                half4 color = UniversalFragmentPBR(inputData, surface);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                color.a = 1;
                return color;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 ShadowVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS)));
            }

            half4 ShadowFrag() : SV_Target
            {
                return 0;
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

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
