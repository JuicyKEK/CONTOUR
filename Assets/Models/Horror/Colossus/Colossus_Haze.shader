// Рука колосса растворяется в небе: чем дальше от камеры, тем сильнее закрашена цветом неба, поэтому конца плеча не видно.
// Кладётся вторым слоем на ту же сетку, сама рука - обычный Lit. Цвет неба - та же формула и та же панорама, что у купола
// (Game/Environment/VoidHaze с _Sky = 1), числа в материале те же, что в View_Sky.mat. От тумана сцены не зависит.
Shader "Game/Environment/ColossusHaze"
{
    Properties
    {
        [Header(Haze)]
        _FadeFrom ("Starts At Distance, m", Float) = 48
        _FadeTo ("Full At Distance, m", Float) = 75
        [Header(Sky as in View_Sky material)]
        [NoScaleOffset] _SkyMap ("Sky Panorama", 2D) = "grey" {}
        _SkyPeak ("Sky Peak Brightness", Range(0.1, 1)) = 1
        [HDR] _Compensation ("Color Grading Compensation", Color) = (0.339, 0.697, 2.94, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-100" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Haze"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma editor_sync_compilation
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_SkyMap);
            SAMPLER(sampler_SkyMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _Compensation;
                float _FadeFrom;
                float _FadeTo;
                half _SkyPeak;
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
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            // Как в VoidHaze.
            half3 SkyColor(float elevation)
            {
                half3 sky = SAMPLE_TEXTURE2D_LOD(_SkyMap, sampler_SkyMap, float2(0.5, elevation * INV_PI + 0.5), 0).rgb;
                half brightest = max(max(sky.r, sky.g), max(sky.b, 0.001));
                half knee = _SkyPeak * 0.6;
                half compressed = brightest < knee ? brightest : knee + (_SkyPeak - knee) * (1 - exp(-(brightest - knee) / (_SkyPeak - knee)));
                return sky * compressed / brightest;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 toPoint = input.positionWS - _WorldSpaceCameraPos;
                float distanceToPoint = max(length(toPoint), 0.001);
                half fade = smoothstep(_FadeFrom, _FadeTo, distanceToPoint);
                clip(fade - 0.002);
                float elevation = asin(clamp(toPoint.y / distanceToPoint, -1, 1));
                return half4(SkyColor(elevation) * _Compensation.rgb, fade);
            }
            ENDHLSL
        }
    }
}
