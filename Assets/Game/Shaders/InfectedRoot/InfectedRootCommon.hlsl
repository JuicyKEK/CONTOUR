#ifndef INFECTED_ROOT_COMMON_INCLUDED
#define INFECTED_ROOT_COMMON_INCLUDED

// Общая часть шейдера Custom/InfectedRoot: корень медленно дышит; при _FlowAmount больше 0 вдоль него от основания к
// концам бегут сгустки крови, и корень под сгустком вздувается. Узор не считается по объёму: путь вдоль корня записан в модель.
//   uv3 (TEXCOORD2): x - расстояние от основания, м (ветки продолжают счёт родителя); y - местный диаметр, м (у кончика 0).
//   Цвет вершины G - фаза корня 0..1. Где диаметр 0 (тело массы под жгутами), поверхность не бьётся.
//   Первая развёртка: u - вдоль корня, по ней касательная.
// Свойства материала объявлены в InfectedRoot.shader, подключать после них.

// Своё число у каждого стоящего в сцене корня: два одинаковых префаба рядом не бьются в такт.
float IR_ObjectSeed()
{
    float3 p = UNITY_MATRIX_M._m03_m13_m23;
    return frac(sin(dot(p, float3(12.9898, 78.233, 37.719))) * 43758.5453);
}

// Место в цикле тока 0..1: 0 - сгусток только что подошёл, дальше его хвост. Скорость у стоящих рядом корней разная;
// у жил внутри одного корня разница ограничена (синус), чтобы на стыке жил ток не расслаивался со временем.
float IR_FlowCycle(float distanceAlong, float phase, float seed)
{
    float t = _Time.y;
    float run = frac(t * _FlowSpeed * (0.75 + 0.5 * seed)) + 0.22 * sin(t * 0.52 * _FlowSpeed + phase * 6.2832);
    return frac(run - distanceAlong * _FlowFrequency + phase * 0.9 + seed * 3.7);
}

// Резкий фронт, длинный хвост. front - ширина фронта: в вершинах шире, чем в пикселях, иначе вздутие дёргается по кольцам.
float IR_Clot(float cycle, float front, float tail)
{
    return smoothstep(0.0, front, cycle) * (1.0 - smoothstep(front, tail, cycle));
}

// На сколько метров поверхность сдвинута наружу.
float IR_Height(float distanceAlong, float diameter, float phase, float seed)
{
    float size = saturate(diameter / 0.09);
    float clot = IR_Clot(IR_FlowCycle(distanceAlong, phase, seed), 0.24, 0.90);
    float breath = sin(_Time.y * _PulseSpeed + (phase + seed) * 6.2832 - distanceAlong * 0.9);
    return (_FlowHeight * _FlowAmount * size * sqrt(size) * clot + min(diameter, 0.06) * 0.22 * _PulseStrength * breath) * _InfectionAmount;
}

void IR_Displace(float3 positionOS, float3 normalOS, float3 tangentOS, float2 root, float phase, float seed,
                 out float3 displacedOS, out float3 displacedNormalOS)
{
    float h = IR_Height(root.x, root.y, phase, seed);
    displacedOS = positionOS + normalOS * h;

    // Наклон по длине корня: разность высот на 2 см вперёд. Без него вздутие видно только по краю силуэта.
    float ahead = IR_Height(root.x + 0.02, root.y, phase, seed);
    displacedNormalOS = normalize(normalOS - tangentOS * ((ahead - h) / 0.02));
}

#endif
