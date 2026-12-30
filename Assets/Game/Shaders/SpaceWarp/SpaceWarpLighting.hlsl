#ifndef CONTOUR_SPACE_WARP_LIGHTING_INCLUDED
#define CONTOUR_SPACE_WARP_LIGHTING_INCLUDED

// Лампы и зонды отражений без экранных тайлов. Подключать до Lighting.hlsl.
// В Forward+ пиксель берёт список ламп из тайла, в который он попал на экране, а тайлы посчитаны по прямому миру: у гнутого
// пикселя список чужой. Здесь перебираются все видимые лампы и зонды подряд. Их числа URP уже отдаёт шейдеру:
// URP_FP_PROBES_BEGIN - число ламп, кроме направленных (они лежат в начале массива и у URP идут отдельным циклом),
// urp_ReflProbes_Count - число зондов, они отсортированы по важности.
// Подменены только ClusterInit и ClusterNext: через них лампы читает Lighting.hlsl, а зонды - GlobalIllumination.hlsl.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Clustering.hlsl"

#if USE_CLUSTER_LIGHT_LOOP

struct SpaceWarpLightIterator
{
    float3 positionWS;
    uint next;
    uint end;
    bool isLights;
};

SpaceWarpLightIterator SpaceWarpLightInit(float2 normalizedScreenSpaceUV, float3 positionWS, int headerIndex)
{
    SpaceWarpLightIterator it;
    it.positionWS = positionWS;
    it.isLights = headerIndex == 0;

    if (it.isLights)
    {
        it.next = 0;
        it.end = min(URP_FP_PROBES_BEGIN, MAX_VISIBLE_LIGHTS - min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS));
    }
    else
    {
        // Номера зондов в URP идут после ламп.
        it.next = URP_FP_PROBES_BEGIN;
        it.end = URP_FP_PROBES_BEGIN + min((uint)urp_ReflProbes_Count, MAX_REFLECTION_PROBES);
    }

    return it;
}

// Лампа, до которой дальше её радиуса, ничего не даёт: пропустить её до чтения теней и cookie.
bool SpaceWarpIsLightInRange(uint lightIndex, float3 positionWS)
{
#if USE_STRUCTURED_BUFFER_FOR_LIGHT_DATA
    float4 lightPosition = _AdditionalLightsBuffer[lightIndex].position;
    float inverseRangeSquared = _AdditionalLightsBuffer[lightIndex].attenuation.x;
#else
    float4 lightPosition = _AdditionalLightsPosition[lightIndex];
    float inverseRangeSquared = _AdditionalLightsAttenuation[lightIndex].x;
#endif
    float3 toLight = lightPosition.xyz - positionWS;

    return dot(toLight, toLight) * inverseRangeSquared < 1.0;
}

bool SpaceWarpLightNext(inout SpaceWarpLightIterator it, out uint entityIndex)
{
    if (it.isLights)
    {
        [loop] while (it.next < it.end && !SpaceWarpIsLightInRange(it.next + URP_FP_DIRECTIONAL_LIGHTS_COUNT, it.positionWS))
        {
            it.next++;
        }
    }

    entityIndex = it.next;
    it.next++;

    return entityIndex < it.end;
}

#define ClusterIterator SpaceWarpLightIterator
#define ClusterInit SpaceWarpLightInit
#define ClusterNext SpaceWarpLightNext

#endif

#endif
