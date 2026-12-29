// Край экрана, пока игрок смотрит в лицо Faceless: картинка у края плывёт, расслаивается по цвету и темнеет, середина чистая.
// Прямоугольник (Quad) растягивается на весь экран прямо здесь, где бы он ни стоял; картинка берётся из Opaque Texture камеры.
// Силу _Level каждый кадр ставит FacelessGazeScreenView.
Shader "Game/Screen/GazeEdge"
{
    Properties
    {
        _Level ("Сила (0 - нет, 1 - монстр разозлён)", Range(0, 1)) = 0
        _Inner ("Где начинается край (0 - середина, 1 - угол экрана)", Range(0, 1)) = 0.22
        _Wobble ("Насколько плывёт картинка (доля экрана)", Range(0, 0.1)) = 0.03
        _WobbleScale ("Частота волн", Range(1, 60)) = 17
        _WobbleSpeed ("Скорость волн", Range(0, 20)) = 5
        _Pull ("Стягивание края к середине (доля экрана)", Range(0, 0.3)) = 0.12
        _Split ("Расслоение цвета у края (доля экрана)", Range(0, 0.05)) = 0.012
        _Dark ("Затемнение края", Range(0, 1)) = 0.95
        _Desaturation ("Обесцвечивание края", Range(0, 1)) = 0.6
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+500" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "GazeEdge"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Level;
                float _Inner;
                float _Wobble;
                float _WobbleScale;
                float _WobbleSpeed;
                float _Pull;
                float _Split;
                float _Dark;
                float _Desaturation;
            CBUFFER_END

            struct Attributes
            {
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = float4(input.uv * 2.0 - 1.0, UNITY_NEAR_CLIP_VALUE, 1.0);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.positionCS.xy / _ScaledScreenParams.xy;
                float2 fromCenter = uv - 0.5;
                float time = _Time.y * _WobbleSpeed;

                // Неровная граница: край не похож на ровную рамку.
                float ripple = sin(uv.x * 9.0 + time * 0.6) * sin(uv.y * 7.0 - time * 0.45) * 0.06;
                float radius = length(fromCenter) * 1.41421 + ripple;
                float edge = smoothstep(_Inner, 1.0, radius) * _Level;

                float2 wave = float2(sin(uv.y * _WobbleScale + time), cos(uv.x * _WobbleScale * 1.3 - time * 0.8));
                float2 offset = wave * _Wobble * edge - fromCenter * _Pull * edge;
                float2 split = fromCenter * _Split * edge * 2.0;
                half3 color;
                color.r = SampleSceneColor(saturate(uv + offset + split)).r;
                color.g = SampleSceneColor(saturate(uv + offset)).g;
                color.b = SampleSceneColor(saturate(uv + offset - split)).b;
                color = lerp(color, dot(color, half3(0.2126, 0.7152, 0.0722)).xxx, _Desaturation * edge);
                color *= 1.0 - _Dark * edge;
                return half4(color, saturate(edge * 4.0));
            }
            ENDHLSL
        }
    }

    FallBack Off
}
