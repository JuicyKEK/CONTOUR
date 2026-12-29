// Вид за дверью морозильника: дома на цепях в пустоте. Без источников света: солнце и рассеянный свет заданы самим
// материалом (_SunDir, _SunColor, _AmbientColor), мгла - своя, по расстоянию от камеры (_HazeColor, _HazeDensity), и не
// зависит от тумана сцены: в морозильнике он тёмный и густой, а за дверью должно быть видно далеко.
// Купол неба - тот же шейдер с _Sky = 1: панорама _SkyMap по направлению взгляда, купол всегда кажется бесконечно далёким.
// _TopFade - дальние цепи растворяются в небе снизу вверх: углы над горизонтом в градусах, где начинает и где кончает
// растворяться, и расстояния в метрах, с которого и к которому это включается. Конца цепи не видно. Нули - выключено.
// _Compensation - обратная поправка к тёплой цветокоррекции игры, чтобы мгла на экране была серо-голубой. Белый - без поправки.
Shader "Game/Environment/VoidHaze"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        [Header(Light)]
        _SunDir ("Direction To Sun", Vector) = (-0.696, 0.616, -0.37, 0)
        _SunColor ("Sun Color", Color) = (0.935, 0.906, 0.848, 1)
        _AmbientColor ("Ambient Color", Color) = (0.69, 0.675, 0.675, 1)
        [Header(Haze)]
        _HazeColor ("Haze Color", Color) = (0.47, 0.486, 0.612, 1)
        _HazeDensity ("Haze Density", Range(0, 0.05)) = 0.0042
        _TopFade ("Fade Into Sky: From Deg, To Deg, From Distance, To Distance", Vector) = (0, 0, 0, 0)
        [HDR] _SkyCompensation ("Sky Compensation For Fade (as in sky material)", Color) = (1, 1, 1, 1)
        [HDR] _Compensation ("Color Grading Compensation", Color) = (1, 1, 1, 1)
        [Header(Sky)]
        [Toggle] _Sky ("Sky Dome", Float) = 0
        [NoScaleOffset] _SkyMap ("Sky Panorama", 2D) = "grey" {}
        _SkyPeak ("Sky Peak Brightness", Range(0.1, 1)) = 0.456
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);
        SAMPLER(sampler_BumpMap);
        TEXTURE2D(_SkyMap);
        SAMPLER(sampler_SkyMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float4 _SunDir;
            float4 _TopFade;
            half4 _SkyCompensation;
            half4 _SunColor;
            half4 _AmbientColor;
            half4 _HazeColor;
            half4 _Compensation;
            float _HazeDensity;
            half _Sky;
            half _SkyPeak;
            float _Cull;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 tangentOS : TANGENT;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            half4 tangentWS : TEXCOORD2;
            float2 uv : TEXCOORD3;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings vert(Attributes input)
        {
            Varyings output;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.tangentWS = half4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w * GetOddNegativeScale());
            output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
            return output;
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

            half3 SkyColor(float elevation)
            {
                half3 sky = SAMPLE_TEXTURE2D_LOD(_SkyMap, sampler_SkyMap, float2(0.5, elevation * INV_PI + 0.5), 0).rgb;
                // Ярче _SkyPeak небо не бывает: иначе после цветокоррекции синий канал упирается в потолок и небо выходит бежевым.
                half brightest = max(max(sky.r, sky.g), max(sky.b, 0.001));
                half knee = _SkyPeak * 0.6;
                half compressed = brightest < knee ? brightest : knee + (_SkyPeak - knee) * (1 - exp(-(brightest - knee) / (_SkyPeak - knee)));
                return sky * compressed / brightest;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 toPoint = input.positionWS - _WorldSpaceCameraPos;
                float distanceToPoint = max(length(toPoint), 0.001);
                float elevation = asin(clamp(toPoint.y / distanceToPoint, -1, 1));

                if (_Sky > 0.5)
                {
                    return half4(SkyColor(elevation) * _Compensation.rgb, 1);
                }

                half3 normalTS = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv));
                half3 bitangent = cross(input.normalWS, input.tangentWS.xyz) * input.tangentWS.w;
                half3 normal = normalize(normalTS.x * input.tangentWS.xyz + normalTS.y * bitangent + normalTS.z * input.normalWS);
                half3 light = _AmbientColor.rgb + _SunColor.rgb * saturate(dot(normal, normalize((half3)_SunDir.xyz)));
                half3 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb * light;
                half haze = 1 - exp(-_HazeDensity * distanceToPoint);
                color = lerp(color, _HazeColor.rgb, haze) * _Compensation.rgb;

                if (_TopFade.y > 0)
                {
                    half fade = smoothstep(_TopFade.x, _TopFade.y, degrees(elevation)) * smoothstep(_TopFade.z, _TopFade.w, distanceToPoint);
                    color = lerp(color, SkyColor(elevation) * _SkyCompensation.rgb, fade);
                }

                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull [_Cull]
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            half4 frag(Varyings input) : SV_Target
            {
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            Cull [_Cull]
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            half4 frag(Varyings input) : SV_Target
            {
                return half4(NormalizeNormalPerPixel(input.normalWS), 0);
            }
            ENDHLSL
        }
    }
}
