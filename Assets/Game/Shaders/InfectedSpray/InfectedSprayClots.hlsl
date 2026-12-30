#ifndef INFECTED_SPRAY_CLOTS_INCLUDED
#define INFECTED_SPRAY_CLOTS_INCLUDED

// Жидкость и чёрные сгустки внутри баллона (Custom/InfectedSpray). Оси сетки корпуса, метры:
// x -0.15..0.19 вверх, y -0.08..0.09 ширина (выше x = 0.04 баллон сужается), z -0.035..0.035 толщина.

#define IS_STEPS 12
#define IS_CLOTS 6
#define IS_HALF_THICKNESS 0.034
#define IS_MAX_DEPTH 0.11

// Середина сгустка (xyz) и его радиус (w).
static const float4 IS_Clot[IS_CLOTS] =
{
    float4(-0.090, -0.025,  0.004, 0.0270),
    float4(-0.050,  0.038, -0.006, 0.0230),
    float4(-0.010, -0.035,  0.006, 0.0210),
    float4( 0.020,  0.020, -0.004, 0.0220),
    float4( 0.070, -0.012,  0.003, 0.0180),
    float4( 0.120, -0.006, -0.002, 0.0140)
};

// Куда и насколько он плавает: размах вдоль баллона, по ширине, по толщине (м) и частота (рад/с).
static const float4 IS_Drift[IS_CLOTS] =
{
    float4(0.030, 0.026, 0.010, 0.31),
    float4(0.042, 0.022, 0.011, 0.23),
    float4(0.046, 0.028, 0.010, 0.27),
    float4(0.040, 0.030, 0.011, 0.19),
    float4(0.036, 0.022, 0.009, 0.25),
    float4(0.028, 0.018, 0.008, 0.33)
};

// Масштаб объекта по осям сетки: сетка модели в сантиметрах, объект увеличен в 100 раз.
float3 IS_ObjectScale()
{
    float4x4 m = GetObjectToWorldMatrix();
    return float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22));
}

// Расстояние до сгустков, м: шесть шаров, которые тянутся и сливаются друг с другом, с рваным шевелящимся краем.
float IS_ClotDistance(float3 p, float3 centers[IS_CLOTS], float time)
{
    // Плавный изгиб пространства: вместо шаров - вытянутые сгустки с отростками.
    p += float3(0.012, 0.012, 0.004) * sin(p.yxy * 75.0 + float3(time * 0.4, time * 0.29 + 1.7, time * 0.33));

    // Два слоя синусов вместо шума: край рвётся на нити и всё время меняется.
    float3 q = p * 150.0 + float3(0.0, time * 0.35, time * 0.2);
    float3 r = p * 390.0 + float3(time * 0.5, 0.0, -time * 0.3);
    float ragged = dot(sin(q + sin(q.yzx * 0.7)), 0.4) + dot(sin(r + sin(r.zxy)), 0.2);

    float sum = 0.0;

    UNITY_UNROLL
    for (int i = 0; i < IS_CLOTS; i++)
    {
        float d = length(p - centers[i]) - IS_Clot[i].w * _ClotSize;
        sum += exp(-d * 130.0);
    }

    return -log(max(sum, 1e-6)) / 130.0 + ragged * _ClotRagged;
}

// Цвет того, что видно за стенкой: p - точка поверхности, ray - преломлённый луч (единичный), всё в метрах по осям сетки.
half3 IS_Inside(float3 p, float3 ray, float2 pixel)
{
    float time = _Time.y * _ClotSpeed;
    float3 centers[IS_CLOTS];

    UNITY_UNROLL
    for (int i = 0; i < IS_CLOTS; i++)
    {
        float4 drift = IS_Drift[i];
        float phase = time * drift.w + i * 2.4;
        centers[i] = IS_Clot[i].xyz + drift.xyz * float3(sin(phase), sin(phase * 1.31 + 1.0), sin(phase * 0.83 + 2.0));
    }

    // Луч кончается у задней стенки: баллон плоский, её место задаёт толщина.
    float exit = ray.z > 0.0 ? IS_HALF_THICKNESS - p.z : p.z + IS_HALF_THICKNESS;
    float depth = min(max(exit, 0.004) / max(abs(ray.z), 0.02), IS_MAX_DEPTH);
    float stepLength = depth / IS_STEPS;
    float jitter = InterleavedGradientNoise(pixel, 0);
    float opacity = 0.0;
    float seen = 0.0;

    UNITY_UNROLL
    for (int k = 0; k < IS_STEPS; k++)
    {
        float t = (k + jitter) * stepLength;
        float d = IS_ClotDistance(p + ray * t, centers, time);
        float a = (1.0 - opacity) * (1.0 - exp(-_ClotDensity * stepLength * smoothstep(0.003, -0.005, d)));
        opacity += a;
        seen += a * exp(-_Murk * t);
    }

    half3 liquid = lerp(_LiquidColor.rgb, _LiquidDepthColor.rgb, 1.0 - exp(-depth * 18.0));
    return lerp(liquid, _ClotColor.rgb, saturate(seen));
}

#endif
