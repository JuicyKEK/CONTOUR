Shader "Custom/InfectedRoot"
{
    // Заражённый корень: чёрная мокрая кожа, корень медленно дышит. По желанию (_FlowAmount) под кожей вдоль корня бегут
    // красные сгустки, и корень под ними вздувается. Дешевле Custom/InfectedConcrete: без Вороного и трипланара, три выборки текстур.
    // Нужна модель с путём вдоль корня в uv3 (см. InfectedRootCommon.hlsl); без него корень просто неподвижен.
    // _InfectionAmount (0..1): при 0 ток и биение затихают. Имя то же, что у бетона, его может вести MoldInfectionVisual.
    // _FlowAmount (0..1): сколько тока видно - цвет, свечение и вздутие от сгустков вместе. При 0 тока нет, дыхание остаётся.
    // _CleanseProgress (0..1): корень плавится в лужу, как Custom/Cleanse/Melt, и впитывается в пол; ток гаснет вместе с ним.
    // Ведёт InfectionCleanupMeltView. При 0 плавление не считается.
    Properties
    {
        [Header(Skin)]
        _BaseMap ("Skin Albedo (A = vein under the skin)", 2D) = "white" {}
        _BaseColor ("Skin Tint", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Skin Normal", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0, 2)) = 1
        _MetallicGlossMap ("Mask (G = occlusion, A = smoothness)", 2D) = "white" {}
        _Smoothness ("Smoothness", Range(0, 1)) = 0.95

        [Header(Infection)]
        _InfectionAmount ("Infection Amount (0 = still)", Range(0, 1)) = 1

        [Header(Blood in the Root)]
        _FlowAmount ("Flow Amount (0 = no blood, breathing stays)", Range(0, 1)) = 0
        _FlowColor ("Flow Color", Color) = (0.2, 0.012, 0.018, 1)
        _FlowGlow ("Flow Glow (own light, weak)", Range(0, 4)) = 0.9
        _FlowSpeed ("Flow Speed, clots per s", Range(0, 3)) = 0.6
        _FlowFrequency ("Clots per m", Range(0.2, 6)) = 1.3
        _FlowHeight ("Clot Bulge on a Thick Root, m", Range(0, 0.04)) = 0.013
        _FlowSpread ("Flow outside the Veins", Range(0, 1)) = 0.15

        [Header(Breathing)]
        _PulseSpeed ("Breathing Speed", Range(0, 5)) = 1.3
        _PulseStrength ("Breathing Strength", Range(0, 1)) = 0.25

        [Header(Acid Melt)]
        _CleanseProgress ("Progress (0 whole, 1 gone)", Range(0, 1)) = 0
        _AcidColor ("Acid Color", Color) = (0.28, 0.36, 0.05, 1)
        _AcidDarkColor ("Puddle Color (almost cleaned)", Color) = (0.012, 0.026, 0.01, 1)
        _FoamColor ("Foam Color", Color) = (0.16, 0.24, 0.09, 1)
        _AcidGlow ("Acid Glow", Range(0, 3)) = 0.3
        _NoiseScale ("Noise Scale", Float) = 4
        _MeltSag ("Sag (how flat it ends)", Range(0, 1)) = 0.96
        _MeltSpread ("Puddle Spread", Range(0, 2)) = 0.8
        _MeltDrips ("Uneven Melting (drips)", Range(0, 1)) = 0.45
        _MeltWobble ("Boiling", Range(0, 0.05)) = 0.012
        [HideInInspector] _BoundsMin ("Bounds Min (object space, set from the mesh)", Vector) = (-0.5, -0.5, -0.5, 0)
        [HideInInspector] _BoundsMax ("Bounds Max (object space, set from the mesh)", Vector) = (0.5, 0.5, 0.5, 0)
        [HideInInspector] _MeltBoundsMin ("Melt Bounds Min (world, y = floor; w = 1 on; set by script)", Vector) = (0, 0, 0, 0)
        [HideInInspector] _MeltBoundsMax ("Melt Bounds Max (world; set by script)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale;
            half _Smoothness;
            half _InfectionAmount;
            half _FlowAmount;
            half4 _FlowColor;
            half _FlowGlow;
            float _FlowSpeed;
            float _FlowFrequency;
            float _FlowHeight;
            half _FlowSpread;
            float _PulseSpeed;
            half _PulseStrength;

            float _CleanseProgress;
            half4 _AcidColor;
            half4 _AcidDarkColor;
            half4 _FoamColor;
            half _AcidGlow;
            float _NoiseScale;
            float _MeltSag;
            float _MeltSpread;
            float _MeltDrips;
            float _MeltWobble;
            float4 _BoundsMin;
            float4 _BoundsMax;
            float4 _MeltBoundsMin;
            float4 _MeltBoundsMax;
        CBUFFER_END

        #include "Assets/Game/Shaders/InfectedRoot/InfectedRootCommon.hlsl"
        #include "Assets/Game/Shaders/InfectedRoot/InfectedRootMelt.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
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
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);          SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);          SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);

            struct Attributes
            {
                float4 positionOS       : POSITION;
                float3 normalOS         : NORMAL;
                float4 tangentOS        : TANGENT;
                half4 color             : COLOR;
                float2 uv               : TEXCOORD0;
                float2 staticLightmapUV : TEXCOORD1;
                float2 root             : TEXCOORD2;   // uv3 модели: путь и диаметр
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float3 positionWS   : TEXCOORD0;
                float3 normalWS     : TEXCOORD1;
                half4 fogFactorAndVertexLight : TEXCOORD2;
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 3);
            #ifdef USE_APV_PROBE_OCCLUSION
                float4 probeOcclusion : TEXCOORD4;
            #endif
                float4 tangentWS    : TEXCOORD5;
                float2 uv           : TEXCOORD6;
                float4 root         : TEXCOORD7;       // путь, диаметр, фаза, число объекта
                float4 positionOSMelt : TEXCOORD8;     // точка корня до сдвига вершин, w - сколько расплавилось
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float seed = IR_ObjectSeed();
                float3 displacedOS, displacedNormalOS;
                IR_Displace(input.positionOS.xyz, input.normalOS, input.tangentOS.xyz, input.root, input.color.g, seed, displacedOS, displacedNormalOS);
                output.positionOSMelt = float4(input.positionOS.xyz, IR_Melt(displacedOS, displacedNormalOS));

                VertexPositionInputs positionInputs = GetVertexPositionInputs(displacedOS);
                output.positionCS = positionInputs.positionCS;
                output.positionWS = positionInputs.positionWS;
                output.normalWS = TransformObjectToWorldNormal(displacedNormalOS);
                output.tangentWS = float4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w * GetOddNegativeScale());
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.root = float4(input.root, input.color.g, seed);

                half3 vertexLight = VertexLighting(positionInputs.positionWS, output.normalWS);
                output.fogFactorAndVertexLight = half4(ComputeFogFactor(positionInputs.positionCS.z), vertexLight);

                OUTPUT_LIGHTMAP_UV(input.staticLightmapUV, unity_LightmapST, output.staticLightmapUV);
                OUTPUT_SH4(positionInputs.positionWS, output.normalWS.xyz, GetWorldSpaceNormalizeViewDir(positionInputs.positionWS), output.vertexSH, output.probeOcclusion);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half4 skin = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half4 mask = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, input.uv);
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);

                float3 geometricN = normalize(input.normalWS);
                float3 bitangentWS = input.tangentWS.w * cross(geometricN, input.tangentWS.xyz);
                float3 normalWS = normalize(mul(normalTS, float3x3(input.tangentWS.xyz, bitangentWS, geometricN)));
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                // Ток: у самого сгустка ярче, хвост гаснет; ярче всего жилка под кожей, на волосках его почти нет.
                half clot = IR_Clot(IR_FlowCycle(input.root.x, input.root.z, input.root.w), 0.24, 0.96);
                half flow = clot * smoothstep(0.003, 0.018, input.root.y) * lerp(_FlowSpread, 1.0, skin.a) * _InfectionAmount * _FlowAmount;
                flow *= 1.0 - input.positionOSMelt.w;
                // Сквозь кожу видно там, где смотрим на корень прямо; к краю силуэта кожа толще.
                half through = 0.35 + 0.65 * saturate(dot(geometricN, viewDirWS));

                half3 albedo = lerp(skin.rgb * _BaseColor.rgb, _FlowColor.rgb, flow * 0.75);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewDirWS;
            #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
            #else
                inputData.shadowCoord = float4(0, 0, 0, 0);
            #endif
                inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactorAndVertexLight.x);
                inputData.vertexLighting = input.fogFactorAndVertexLight.yzw;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
            #if !defined(LIGHTMAP_ON) && (defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2))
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
                surface.occlusion = mask.g;
                surface.smoothness = mask.a * _Smoothness;
                surface.emission = _FlowColor.rgb * (_FlowGlow * flow * through);
                IR_MeltSurface(input.positionOSMelt, surface.albedo, surface.smoothness, surface.emission);

                half4 color = UniversalFragmentPBR(inputData, surface);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                color.a = 1;
                return color;
            }
            ENDHLSL
        }

        // Тени и глубина - с тем же сдвигом вершин, иначе вздутия не отбрасывают тень и мерцают.
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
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
                float4 tangentOS  : TANGENT;
                half4 color       : COLOR;
                float2 root       : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 ShadowVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 displacedOS, displacedNormalOS;
                IR_Displace(input.positionOS.xyz, input.normalOS, input.tangentOS.xyz, input.root, input.color.g, IR_ObjectSeed(), displacedOS, displacedNormalOS);
                IR_Melt(displacedOS, displacedNormalOS);
                float3 positionWS = TransformObjectToWorld(displacedOS);
                float3 normalWS = TransformObjectToWorldNormal(displacedNormalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                return ApplyShadowClamping(positionCS);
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
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                half4 color       : COLOR;
                float2 root       : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 DepthVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 displacedOS, displacedNormalOS;
                IR_Displace(input.positionOS.xyz, input.normalOS, input.tangentOS.xyz, input.root, input.color.g, IR_ObjectSeed(), displacedOS, displacedNormalOS);
                IR_Melt(displacedOS, displacedNormalOS);
                return TransformObjectToHClip(displacedOS);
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
            #pragma target 3.5
            #pragma vertex NormalsVert
            #pragma fragment NormalsFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                half4 color       : COLOR;
                float2 root       : TEXCOORD2;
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
                float3 displacedOS, displacedNormalOS;
                IR_Displace(input.positionOS.xyz, input.normalOS, input.tangentOS.xyz, input.root, input.color.g, IR_ObjectSeed(), displacedOS, displacedNormalOS);
                IR_Melt(displacedOS, displacedNormalOS);
                output.positionCS = TransformObjectToHClip(displacedOS);
                output.normalWS = TransformObjectToWorldNormal(displacedNormalOS);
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
