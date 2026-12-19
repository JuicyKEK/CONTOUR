// HoleFace: дыра в голове, вариант 3 - «бездна, как на арте» (часть 8, 16.12; слова владельца в OWNER_ANSWERS_2:
// «внутри головы должна быть черная дыра, напоминающая бездну, как на арте»).
// Слот материала HoleFace_Void в HoleFace_Rigged.fbx (v2). Без своего освещения от источников (unlit), но яркость
// берётся от окружения у входа в дыру (SH + главный свет, _LightInfluence) - в тёмном коридоре дыра тоже тёмная.
//
// Что видно: труба уходит в голову; у входа - мясистые кольца-рёбра (цвет края), глубже - тёмно-красные, ещё
// глубже - чернота. Кольца уходят вдаль с перспективой при любом взгляде: шейдер для каждой точки дыры продолжает
// луч взгляда внутрь воображаемой трубы (эллиптический цилиндр за входом) и рисует кольцо по глубине точки, где луч
// упёрся в стенку (interior mapping). Сетку и её развёртку не трогали: форма трубы задаётся векторами ниже.
//
// Векторы трубы в мировых координатах ставит каждый кадр HoleFaceVoidDriver.cs (тот же каталог) из кости Head:
//   _HoleCenterWS - центр входа; _HoleAxisWS - ось наружу (из дыры к зрителю); _HoleUpWS - верх входа (длинная ось
//   овала); _HoleRadius.xy - полуширина поперёк и полувысота вдоль _HoleUpWS (м). Пока _HoleRadius = 0 - просто чёрное.
// Голова HoleFace v2 жёсткая (веса головы целиком на кости Head), поэтому дыра движется вместе с костью без искажений.
//
// Та же математика собрана нодами в Blender (scripts/v2_abyss_mat.py) - превью в m19_dec16/v2/abyss/. Отличие одно:
// сглаживание мелких колец вдали (fwidth, _RingAA) есть только здесь; в Blender его заменяют сэмплы EEVEE.
// Черновик 16.12: не компилировался (Unity не запускали). URP 17.3, Forward и Forward+.
Shader "Custom/HoleFace/Void_Abyss2"
{
    Properties
    {
        [Header(Hole frame (set by HoleFaceVoidDriver every frame))]
        _HoleCenterWS ("Hole Center (world)", Vector) = (0, 0, 0, 0)
        _HoleAxisWS ("Hole Axis Out (world)", Vector) = (0, 0, 1, 0)
        _HoleUpWS ("Hole Up (world)", Vector) = (0, 1, 0, 0)
        _HoleRadius ("Hole Radius (x across, y along up; m)", Vector) = (0, 0, 0, 0)

        [Header(Tube)]
        _RingPeriod ("Ring Period (m)", Range(0.003, 0.05)) = 0.013
        _RingSharp ("Ring Sharpness", Range(1, 8)) = 1.5
        _RingWobble ("Ring Wobble (rings)", Range(0, 1.5)) = 0.35
        _DepthFade ("Depth To Black (m, e-fold)", Range(0.02, 0.5)) = 0.09
        _LipDepth ("Rim Color Depth (m, e-fold)", Range(0.005, 0.2)) = 0.03
        [Toggle] _RingAA ("Ring Antialias (fwidth)", Float) = 1

        [Header(Colors)]
        _RimColor ("Rim Flesh", Color) = (0.66, 0.42, 0.38, 1)
        _FleshColor ("Deep Flesh", Color) = (0.45, 0.16, 0.13, 1)
        _GrooveColor ("Groove", Color) = (0.20, 0.05, 0.04, 1)
        _VoidColor ("Void", Color) = (0, 0, 0, 1)
        _Brightness ("Brightness", Range(0, 4)) = 0.85

        [Header(Light at the opening)]
        _LightInfluence ("Light Influence (0 = always as lit)", Range(0, 1)) = 1
        _LightGain ("Light Gain", Range(0, 4)) = 1

        [Header(Rendering)]
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _HoleCenterWS;
            float4 _HoleAxisWS;
            float4 _HoleUpWS;
            float4 _HoleRadius;
            float _RingPeriod;
            half _RingSharp;
            half _RingWobble;
            float _DepthFade;
            float _LipDepth;
            half _RingAA;
            half4 _RimColor;
            half4 _FleshColor;
            half4 _GrooveColor;
            half4 _VoidColor;
            half _Brightness;
            half _LightInfluence;
            half _LightGain;
            float _Cull;
        CBUFFER_END

        // The tube (the same steps as the Blender nodes, v2_abyss_mat.py):
        // p, dl - the point and the view ray in the tube's frame (x across, y up, z out of the hole); the ray goes on
        // from the point to the wall of the elliptic cylinder |(x / Rx, y / Ry)| = 1 behind the opening; s = how deep
        // (m) the wall point is; th = its angle round the tube. Returns rgb before the light.
        half3 HFV2_Tube(float3 positionWS, float3 cameraWS, out float ringPhase)
        {
            float3 A = normalize(_HoleAxisWS.xyz);
            float3 U = normalize(_HoleUpWS.xyz - A * dot(_HoleUpWS.xyz, A));
            float3 V = cross(U, A);
            float2 R = max(_HoleRadius.xy, 1e-4);
            float3 q = positionWS - _HoleCenterWS.xyz;
            float3 d = normalize(positionWS - cameraWS);
            float3 p = float3(dot(q, V), dot(q, U), dot(q, A));
            float3 dl = float3(dot(d, V), dot(d, U), dot(d, A));
            float2 P2 = p.xy / R;
            float2 D2 = dl.xy / R;
            P2 *= min(1.0, 0.98 / max(length(P2), 1e-5));          // a point outside the tube: from just inside it
            float a = dot(D2, D2);
            float b = dot(P2, D2);
            float c = dot(P2, P2) - 1.0;
            float t = (-b + sqrt(max(b * b - a * c, 0.0))) / max(a, 1e-6);
            float sr = -(p.z + t * dl.z);                              // < 0: the lip in front of the opening
            float s = max(sr, 0.0);
            float2 h = P2 + t * D2;
            float th = atan2(h.y, h.x);
            float ph = sr / _RingPeriod + _RingWobble * (0.5 * sin(3.0 * th + 1.3) + 0.3 * sin(7.0 * th + 4.1));
            ringPhase = ph;
            float cr = cos(6.2831853 * ph);
            float rib = pow(0.5 + 0.5 * cr, _RingSharp);
            float flank = 0.75 + 0.25 * sin(6.2831853 * ph + 0.6);   // the side of each rib that faces the opening
            if (_RingAA > 0.5)
            {
                float k = saturate(1.0 - 1.2 * fwidth(ph));            // far away the rings melt into their mean
                rib = lerp(0.45, rib, k);
                flank = lerp(0.75, flank, k);
            }
            half3 flesh = lerp(_FleshColor.rgb, _RimColor.rgb, (half)exp(-s / _LipDepth));
            half3 col = lerp(_GrooveColor.rgb, flesh, (half)rib) * (half)flank;
            float lip = saturate((sr + 0.10) / 0.06);                   // the hole's floor far in front of the opening
            lip = lip * lip * (3.0 - 2.0 * lip);                        // (its lower lip): the ribs fade into flesh
            col = lerp(_RimColor.rgb * 0.8, col, (half)lip);
            return lerp(_VoidColor.rgb, col, (half)exp(-s / _DepthFade));
        }
        ENDHLSL

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float  fogFactor  : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                if (_HoleRadius.x <= 0.0 || _HoleRadius.y <= 0.0)
                    return half4(_VoidColor.rgb, 1.0);                  // no frame yet (no driver): plain black

                float ph;
                half3 col = HFV2_Tube(input.positionWS, GetCameraPositionWS(), ph) * _Brightness;

                // the light that comes into the opening: ambient (SH) along the axis + the main light from the front
                float3 A = normalize(_HoleAxisWS.xyz);
                Light mainLight = GetMainLight();
                half3 light = SampleSH(A) + mainLight.color * saturate(dot(A, mainLight.direction));
                col *= lerp((half3)1.0, light * _LightGain, _LightInfluence);

                col = MixFog(col, (half)input.fogFactor);
                return half4(col, 1.0);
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
            Cull [_Cull]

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
            Cull [_Cull]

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
            Cull [_Cull]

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

            half4 NormalsFrag(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                normalWS = IS_FRONT_VFACE(face, normalWS, -normalWS);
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
