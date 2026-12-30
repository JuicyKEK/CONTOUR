#ifndef INFECTED_ROOT_MELT_INCLUDED
#define INFECTED_ROOT_MELT_INCLUDED

// Плавление корня: те же формулы, что у Custom/Cleanse/Melt (Cleanse/CleanseCommon.hlsl), поверх тока и биения.
// Вырезания пикселей (clip) нет: лужа не исчезает дырами, а впитывается в пол - вершины уходят под него. Поэтому тени и
// глубина целого корня стоят столько же, сколько без плавления.
// Подключать после свойств материала (см. InfectedRoot.shader).

// Свойства других эффектов из CleanseCommon.hlsl: здесь не вызываются, но файл требует, чтобы они были объявлены.
static const float4 _Source0 = 0.0;
static const float4 _Source1 = 0.0;
static const float4 _Source2 = 0.0;
static const float4 _Source3 = 0.0;
static const float _FrontNoise = 1.0;
static const float _ArrivalMax = 1.0;
static const half4 _GlowColor = 0.0;
static const half _GlowIntensity = 0.0;
static const float _GlowWidth = 1.0;
static const half4 _CharColor = 0.0;
static const float _CharWidth = 1.0;
static const float _ScorchWidth = 1.0;
static const float _CurlAmount = 0.0;
static const float _PitScale = 1.0;
static const float _PitSpread = 1.0;
static const float _FoamWidth = 1.0;
static const half4 _AshColor = 0.0;
static const float _AshWidth = 1.0;
static const float _CrackScale = 1.0;
static const float _CrumbleWidth = 1.0;
static const float _FallDistance = 0.0;

#define CLEANSE_MELT 1
#include "Assets/Game/Shaders/Cleanse/CleanseCommon.hlsl"

// Конец плавления (последние 15%, как у Custom/Cleanse/Melt): лужа впитывается пятнами, края высыхают раньше середины.
void IR_Soak(inout float3 positionOS, float3 original)
{
    float soak = saturate((_CleanseProgress - 0.85) / 0.15);
    if (soak <= 0.0)
    {
        return;
    }

    bool world = _MeltBoundsMin.w > 0.5;
    float height = world ? _MeltBoundsMax.y - _MeltBoundsMin.y : Cl_BoundsSize().y;
    float thickness = max(height, 0.0) * (1.0 - _MeltSag) + 0.03;
    float patches = Cl_Fbm(original / Cl_Size() * _NoiseScale * 2.0);
    float3 position = world ? TransformObjectToWorld(positionOS) : positionOS;
    position.y -= thickness * saturate(soak * 2.0 - patches) * 1.5;
    positionOS = world ? TransformWorldToObject(position) : position;
}

// Сдвиг вершин. Возвращает, сколько расплавилось: 0 - корень цел, 1 - лужа.
float IR_Melt(inout float3 positionOS, inout float3 normalOS)
{
    float melt = 0.0;
    UNITY_BRANCH
    if (_CleanseProgress > 0.0)
    {
        float3 original = positionOS;
        Cl_MeltVertex(positionOS, normalOS, melt);
        IR_Soak(positionOS, original);
    }
    return melt;
}

// positionOSMelt: точка корня до сдвига вершин (узор не плывёт вместе с лужей) и сколько расплавилось.
void IR_MeltSurface(float4 positionOSMelt, inout half3 albedo, inout half smoothness, inout half3 emission)
{
    UNITY_BRANCH
    if (_CleanseProgress > 0.0)
    {
        float clipValue;
        Cl_MeltSurface(positionOSMelt.xyz, positionOSMelt.w, albedo, smoothness, emission, clipValue);
    }
}

#endif
