#ifndef CONTOUR_SPACE_WARP_INCLUDED
#define CONTOUR_SPACE_WARP_INCLUDED

// Искажение пространства: точка прямого мира -> точка, где её видно. Та же формула на C# - SpaceWarpField.cs, править вместе.
// Координаты зоны: z вдоль коридора 0..длина, x поперёк, y от пола. Глубина вдоль коридора не меняется, гнутся только сечения.
// Значения ставит SpaceWarpShaderState перед каждой камерой. Они глобальные, в UnityPerMaterial их нет: SRP Batcher работает.
// Подключать после Core.hlsl.

float4x4 _SpaceWarpWorldToZone;
float4x4 _SpaceWarpZoneToWorld;
float4 _SpaceWarpZone;       // длина, высота оси закрутки, 1 / длина входа, общая сила (0 - мир прямой)
float4 _SpaceWarpTwist;      // закрутка на метр внутри зоны (рад/м), качание (рад), частота качания, фаза
float4 _SpaceWarpTwistRamp;  // длина входа, длина зоны без входа, 1 / высота оси, 1 / расстояние покоя у камеры (0 - нет)
float4 _SpaceWarpCurl;       // сила / 2, начало (м), 1 / длина, z камеры, зажатый в зону
float4 _SpaceWarpBendX;      // размах (м), частота, фаза
float4 _SpaceWarpBendY;      // размах (м), частота, фаза
float4 _SpaceWarpSqueeze;    // доля, частота, фаза
float4 _SpaceWarpLean;       // наклон, частота, фаза
float4 _SpaceWarpBow;        // выгиб (м), частота, фаза
float4 _SpaceWarpCamera;     // xyz камеры в координатах зоны
float4 _SpaceWarpCameraAxis; // xy гнутой камеры, наклон оси коридора у камеры (dx/dz, dy/dz)
float4 _SpaceWarpCameraTurn; // cos и sin закрутки у камеры

struct SpaceWarpSection
{
    float2 axis;   // смещение оси коридора
    float twist;   // угол закрутки
    float3 shape;  // сжатие, наклон, выгиб
};

// Сечение коридора на расстоянии z и его производная по z.
void SpaceWarpGetSection(float z, out SpaceWarpSection section, out SpaceWarpSection slope)
{
    float zoneLength = _SpaceWarpZone.x;
    float strength = _SpaceWarpZone.w;
    float inside = step(0.0, z) * step(z, zoneLength);
    z = clamp(z, 0.0, zoneLength);

    // Плавный вход и выход.
    float enter = saturate(z * _SpaceWarpZone.z);
    float leave = saturate((zoneLength - z) * _SpaceWarpZone.z);
    float enterEase = enter * enter * (3.0 - 2.0 * enter);
    float leaveEase = leave * leave * (3.0 - 2.0 * leave);
    float ease = strength * enterEase * leaveEase;
    float easeSlope = strength * _SpaceWarpZone.z * 6.0
        * (enter * (1.0 - enter) * leaveEase - enterEase * leave * (1.0 - leave));

    // Пройденная закрутка: интеграл плавного входа и выхода, за зоной остаётся полной.
    float fade = _SpaceWarpTwistRamp.x;
    float ramp = fade * enter * enter * enter * (1.0 - 0.5 * enter)
        + clamp(z - fade, 0.0, _SpaceWarpTwistRamp.y - fade)
        + fade * (0.5 - leave * leave * leave * (1.0 - 0.5 * leave));

    // Закрутка и покой от расстояния до камеры.
    float ahead = z - _SpaceWarpCurl.w;
    float side = ahead < 0.0 ? -1.0 : 1.0;
    float away = abs(ahead);
    float curl = max(0.0, away - _SpaceWarpCurl.y) * _SpaceWarpCurl.z;
    float nearby = _SpaceWarpTwistRamp.w > 0.0 ? saturate(away * _SpaceWarpTwistRamp.w) : 1.0;
    float calm = nearby * nearby * (3.0 - 2.0 * nearby);
    float calmSlope = 6.0 * nearby * (1.0 - nearby) * _SpaceWarpTwistRamp.w * side;

    float swaySin, swayCos;
    sincos(z * _SpaceWarpTwist.z + _SpaceWarpTwist.w, swaySin, swayCos);
    float2 bendSin, bendCos;
    sincos(z * float2(_SpaceWarpBendX.y, _SpaceWarpBendY.y) + float2(_SpaceWarpBendX.z, _SpaceWarpBendY.z), bendSin, bendCos);
    float3 shapeFrequency = float3(_SpaceWarpSqueeze.y, _SpaceWarpLean.y, _SpaceWarpBow.y);
    float3 shapeSin, shapeCos;
    sincos(z * shapeFrequency + float3(_SpaceWarpSqueeze.z, _SpaceWarpLean.z, _SpaceWarpBow.z), shapeSin, shapeCos);

    float2 bend = float2(_SpaceWarpBendX.x, _SpaceWarpBendY.x);
    float3 shape = float3(_SpaceWarpSqueeze.x, _SpaceWarpLean.x, _SpaceWarpBow.x);

    section.axis = ease * bend * bendSin;
    section.twist = strength * _SpaceWarpTwist.x * ramp + ease * _SpaceWarpTwist.y * swaySin
        + strength * _SpaceWarpCurl.x * log(1.0 + curl * curl);
    section.shape = ease * calm * shape * shapeSin;

    slope.axis = inside * bend * (easeSlope * bendSin + ease * float2(_SpaceWarpBendX.y, _SpaceWarpBendY.y) * bendCos);
    slope.twist = inside * (_SpaceWarpTwist.x * ease
        + _SpaceWarpTwist.y * (easeSlope * swaySin + ease * _SpaceWarpTwist.z * swayCos)
        + strength * _SpaceWarpCurl.x * 2.0 * curl * _SpaceWarpCurl.z * side / (1.0 + curl * curl));
    slope.shape = inside * shape
        * ((easeSlope * calm + ease * calmSlope) * shapeSin + ease * calm * shapeFrequency * shapeCos);
}

float2 SpaceWarpRotate(float2 value, float cosine, float sine)
{
    return float2(cosine * value.x - sine * value.y, sine * value.x + cosine * value.y);
}

// Точка сечения после сжатия, наклона и выгиба. from - точка от оси закрутки.
float2 SpaceWarpShapePoint(float2 from, float3 shape)
{
    float height = from.y * _SpaceWarpTwistRamp.z;
    return float2(from.x * (1.0 + shape.x) + shape.y * from.y + shape.z * height * height, from.y * (1.0 - 0.5 * shape.x));
}

// Сдвиг видимой точки поперёк коридора, в координатах зоны.
float2 SpaceWarpOffset(float3 zonePosition)
{
    SpaceWarpSection section, slope;
    SpaceWarpGetSection(zonePosition.z, section, slope);

    float sine, cosine;
    sincos(section.twist, sine, cosine);
    float2 bent = section.axis
        + SpaceWarpRotate(SpaceWarpShapePoint(zonePosition.xy - float2(0.0, _SpaceWarpZone.y), section.shape), cosine, sine);
    float2 fromCamera = bent - _SpaceWarpCameraAxis.xy - _SpaceWarpCameraAxis.zw * (zonePosition.z - _SpaceWarpCamera.z);

    return _SpaceWarpCamera.xy + SpaceWarpRotate(fromCamera, _SpaceWarpCameraTurn.x, -_SpaceWarpCameraTurn.y) - zonePosition.xy;
}

float3 SpaceWarpPosition(float3 positionWS)
{
    float3 offset = 0.0;

    UNITY_BRANCH if (_SpaceWarpZone.w > 0.0)
    {
        float3 zonePosition = mul(_SpaceWarpWorldToZone, float4(positionWS, 1.0)).xyz;
        offset = mul((float3x3)_SpaceWarpZoneToWorld, float3(SpaceWarpOffset(zonePosition), 0.0));
    }

    return positionWS + offset;
}

float4 SpaceWarpWorldToHClip(float3 positionWS)
{
    return TransformWorldToHClip(SpaceWarpPosition(positionWS));
}

// Поворот нормали и касательной вместе с поверхностью. Нормаль - обратной транспонированной матрицей производных, касательная - прямой.
void SpaceWarpDirections(float3 positionWS, inout float3 normalWS, inout float3 tangentWS)
{
    UNITY_BRANCH if (_SpaceWarpZone.w <= 0.0)
    {
        return;
    }

    float3 zonePosition = mul(_SpaceWarpWorldToZone, float4(positionWS, 1.0)).xyz;
    SpaceWarpSection section, slope;
    SpaceWarpGetSection(zonePosition.z, section, slope);

    float sine, cosine;
    sincos(section.twist, sine, cosine);
    float turnCosine = cosine * _SpaceWarpCameraTurn.x + sine * _SpaceWarpCameraTurn.y;
    float turnSine = sine * _SpaceWarpCameraTurn.x - cosine * _SpaceWarpCameraTurn.y;

    float2 from = zonePosition.xy - float2(0.0, _SpaceWarpZone.y);
    float height = from.y * _SpaceWarpTwistRamp.z;
    float2 shaped = SpaceWarpRotate(SpaceWarpShapePoint(from, section.shape), cosine, sine);
    float2 shapedSlope = float2(from.x * slope.shape.x + slope.shape.y * from.y + slope.shape.z * height * height,
        -0.5 * slope.shape.x * from.y);

    float2 alongX = SpaceWarpRotate(float2(1.0 + section.shape.x, 0.0), turnCosine, turnSine);
    float2 alongY = SpaceWarpRotate(float2(section.shape.y + 2.0 * section.shape.z * height * _SpaceWarpTwistRamp.z,
        1.0 - 0.5 * section.shape.x), turnCosine, turnSine);
    float2 alongZ = SpaceWarpRotate(slope.axis - _SpaceWarpCameraAxis.zw + slope.twist * float2(-shaped.y, shaped.x),
        _SpaceWarpCameraTurn.x, -_SpaceWarpCameraTurn.y) + SpaceWarpRotate(shapedSlope, turnCosine, turnSine);

    float3 normal = mul((float3x3)_SpaceWarpWorldToZone, normalWS);
    float3 tangent = mul((float3x3)_SpaceWarpWorldToZone, tangentWS);
    float determinant = alongX.x * alongY.y - alongX.y * alongY.x;
    float2 bentNormal = float2(alongY.y * normal.x - alongX.y * normal.y, alongX.x * normal.y - alongY.x * normal.x) / determinant;

    normalWS = normalize(mul((float3x3)_SpaceWarpZoneToWorld, float3(bentNormal, normal.z - dot(alongZ, bentNormal))));
    // Касательной у сетки может не быть: нулевую не нормировать.
    tangentWS = SafeNormalize(mul((float3x3)_SpaceWarpZoneToWorld,
        float3(alongX * tangent.x + alongY * tangent.y + alongZ * tangent.z, tangent.z)));
}

#endif
