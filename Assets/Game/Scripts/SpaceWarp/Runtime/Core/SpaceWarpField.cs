using UnityEngine;

namespace Game.Scripts.SpaceWarp.Core
{
    /// <summary>
    /// Изгиб пространства для одной камеры: точка прямого мира -> точка, где её видно. Всё в координатах зоны: z вдоль коридора,
    /// x поперёк, y от пола. Та же формула в шейдере - SpaceWarp.hlsl, править вместе; числа в шейдер уходят из этих же полей.
    /// </summary>
    public struct SpaceWarpField
    {
        private const float FullTurn = Mathf.PI * 2f;
        private const float MinLength = 0.1f;

        // Содержимое полей - как в SpaceWarp.hlsl.
        public Vector4 Zone;
        public Vector4 Twist;
        public Vector4 TwistRamp;
        public Vector4 Curl;
        public Vector4 BendX;
        public Vector4 BendY;
        public Vector4 Squeeze;
        public Vector4 Lean;
        public Vector4 Bow;
        public Vector4 Camera;
        public Vector4 CameraAxis;
        public Vector4 CameraTurn;

        private struct Section
        {
            public Vector2 Axis;
            public float Twist;
            public Vector3 Shape;
        }

        /// <param name="camera">Камера в координатах зоны.</param>
        public static SpaceWarpField Create(in SpaceWarpSpace space, in SpaceWarpShape shape, in SpaceWarpPhases phases, Vector3 camera)
        {
            float length = Mathf.Max(space.Length, MinLength * 2f);
            float fade = Mathf.Clamp(space.Fade, 0.01f, length * 0.5f);
            float axisHeight = Mathf.Max(space.AxisHeight, 0.01f);
            float twistSpan = Mathf.Max(length - fade, 0.01f);

            var field = new SpaceWarpField
            {
                Zone = new Vector4(length, axisHeight, 1f / fade, space.Strength),
                Twist = new Vector4(shape.TwistTurns * FullTurn / twistSpan, shape.TwistSway, Frequency(shape.TwistLength), phases.Twist),
                TwistRamp = new Vector4(fade, twistSpan, 1f / axisHeight, space.NearCalm > 0.01f ? 1f / space.NearCalm : 0f),
                Curl = new Vector4(shape.Curl * 0.5f, shape.CurlStart, 1f / Mathf.Max(shape.CurlLength, MinLength),
                    Mathf.Clamp(camera.z, 0f, length)),
                BendX = new Vector4(shape.BendX, Frequency(shape.BendLengthX), phases.BendX),
                BendY = new Vector4(shape.BendY, Frequency(shape.BendLengthY), phases.BendY),
                Squeeze = new Vector4(shape.Squeeze, Frequency(shape.SqueezeLength), phases.Squeeze),
                Lean = new Vector4(shape.Lean, Frequency(shape.LeanLength), phases.Lean),
                Bow = new Vector4(shape.Bow, Frequency(shape.BowLength), phases.Bow),
                Camera = camera
            };

            field.GetSection(camera.z, out var section, out var slope);
            float cosine = Mathf.Cos(section.Twist);
            float sine = Mathf.Sin(section.Twist);
            var bentCamera = section.Axis + Rotate(field.ShapePoint(camera, section.Shape), cosine, sine);
            field.CameraAxis = new Vector4(bentCamera.x, bentCamera.y, slope.Axis.x, slope.Axis.y);
            field.CameraTurn = new Vector4(cosine, sine);

            return field;
        }

        /// <summary>Где видно точку прямого мира.</summary>
        public Vector3 Bend(Vector3 position)
        {
            var offset = GetOffset(position);

            return new Vector3(position.x + offset.x, position.y + offset.y, position.z);
        }

        /// <summary>Какая точка прямого мира видна здесь: обратное к <see cref="Bend"/>. Для луча взаимодействия по гнутой картинке.</summary>
        public Vector3 Unbend(Vector3 position)
        {
            if (Zone.w <= 0f)
            {
                return position;
            }

            GetSection(position.z, out var section, out _);
            var fromCamera = Rotate(new Vector2(position.x - Camera.x, position.y - Camera.y), CameraTurn.x, CameraTurn.y);
            float ahead = position.z - Camera.z;
            var shaped = Rotate(new Vector2(fromCamera.x + CameraAxis.x + CameraAxis.z * ahead - section.Axis.x,
                fromCamera.y + CameraAxis.y + CameraAxis.w * ahead - section.Axis.y), Mathf.Cos(section.Twist), -Mathf.Sin(section.Twist));
            float y = shaped.y / (1f - 0.5f * section.Shape.x);
            float height = y * TwistRamp.z;

            return new Vector3((shaped.x - section.Shape.y * y - section.Shape.z * height * height) / (1f + section.Shape.x),
                y + Zone.y, position.z);
        }

        /// <summary>Сдвиг видимой точки поперёк коридора.</summary>
        public Vector2 GetOffset(Vector3 position)
        {
            if (Zone.w <= 0f)
            {
                return Vector2.zero;
            }

            GetSection(position.z, out var section, out _);
            var bent = section.Axis
                + Rotate(ShapePoint(position, section.Shape), Mathf.Cos(section.Twist), Mathf.Sin(section.Twist));
            float ahead = position.z - Camera.z;
            var fromCamera = new Vector2(bent.x - CameraAxis.x - CameraAxis.z * ahead, bent.y - CameraAxis.y - CameraAxis.w * ahead);
            var turned = Rotate(fromCamera, CameraTurn.x, -CameraTurn.y);

            return new Vector2(Camera.x + turned.x - position.x, Camera.y + turned.y - position.y);
        }

        /// <summary>Нормаль и касательная поверхности после изгиба.</summary>
        public void BendDirections(Vector3 position, ref Vector3 normal, ref Vector3 tangent)
        {
            if (Zone.w <= 0f)
            {
                return;
            }

            GetSection(position.z, out var section, out var slope);
            float sine = Mathf.Sin(section.Twist);
            float cosine = Mathf.Cos(section.Twist);
            float turnCosine = cosine * CameraTurn.x + sine * CameraTurn.y;
            float turnSine = sine * CameraTurn.x - cosine * CameraTurn.y;

            var from = new Vector2(position.x, position.y - Zone.y);
            float height = from.y * TwistRamp.z;
            var shaped = Rotate(ShapePoint(position, section.Shape), cosine, sine);
            var shapedSlope = new Vector2(from.x * slope.Shape.x + slope.Shape.y * from.y + slope.Shape.z * height * height,
                -0.5f * slope.Shape.x * from.y);

            var alongX = Rotate(new Vector2(1f + section.Shape.x, 0f), turnCosine, turnSine);
            var alongY = Rotate(new Vector2(section.Shape.y + 2f * section.Shape.z * height * TwistRamp.z, 1f - 0.5f * section.Shape.x),
                turnCosine, turnSine);
            var alongZ = Rotate(new Vector2(slope.Axis.x - CameraAxis.z - slope.Twist * shaped.y,
                    slope.Axis.y - CameraAxis.w + slope.Twist * shaped.x), CameraTurn.x, -CameraTurn.y)
                + Rotate(shapedSlope, turnCosine, turnSine);

            float determinant = alongX.x * alongY.y - alongX.y * alongY.x;
            var bentNormal = new Vector2(alongY.y * normal.x - alongX.y * normal.y, alongX.x * normal.y - alongY.x * normal.x) / determinant;
            normal = new Vector3(bentNormal.x, bentNormal.y, normal.z - Vector2.Dot(alongZ, bentNormal)).normalized;
            tangent = new Vector3(alongX.x * tangent.x + alongY.x * tangent.y + alongZ.x * tangent.z,
                alongX.y * tangent.x + alongY.y * tangent.y + alongZ.y * tangent.z, tangent.z).normalized;
        }

        private void GetSection(float z, out Section section, out Section slope)
        {
            float length = Zone.x;
            float strength = Zone.w;
            float inside = z >= 0f && z <= length ? 1f : 0f;
            z = Mathf.Clamp(z, 0f, length);

            float enter = Mathf.Clamp01(z * Zone.z);
            float leave = Mathf.Clamp01((length - z) * Zone.z);
            float enterEase = enter * enter * (3f - 2f * enter);
            float leaveEase = leave * leave * (3f - 2f * leave);
            float ease = strength * enterEase * leaveEase;
            float easeSlope = strength * Zone.z * 6f * (enter * (1f - enter) * leaveEase - enterEase * leave * (1f - leave));

            float fade = TwistRamp.x;
            float ramp = fade * enter * enter * enter * (1f - 0.5f * enter)
                + Mathf.Clamp(z - fade, 0f, TwistRamp.y - fade)
                + fade * (0.5f - leave * leave * leave * (1f - 0.5f * leave));

            float ahead = z - Curl.w;
            float side = ahead < 0f ? -1f : 1f;
            float away = Mathf.Abs(ahead);
            float curl = Mathf.Max(0f, away - Curl.y) * Curl.z;
            float nearby = TwistRamp.w > 0f ? Mathf.Clamp01(away * TwistRamp.w) : 1f;
            float calm = nearby * nearby * (3f - 2f * nearby);
            float calmSlope = 6f * nearby * (1f - nearby) * TwistRamp.w * side;

            GetWave(z, Twist.y, Twist.z, Twist.w, ease, easeSlope, out float sway, out float swaySlope);
            GetWave(z, BendX.x, BendX.y, BendX.z, ease, easeSlope, out section.Axis.x, out slope.Axis.x);
            GetWave(z, BendY.x, BendY.y, BendY.z, ease, easeSlope, out section.Axis.y, out slope.Axis.y);
            float shapeEase = ease * calm;
            float shapeSlope = easeSlope * calm + ease * calmSlope;
            GetWave(z, Squeeze.x, Squeeze.y, Squeeze.z, shapeEase, shapeSlope, out section.Shape.x, out slope.Shape.x);
            GetWave(z, Lean.x, Lean.y, Lean.z, shapeEase, shapeSlope, out section.Shape.y, out slope.Shape.y);
            GetWave(z, Bow.x, Bow.y, Bow.z, shapeEase, shapeSlope, out section.Shape.z, out slope.Shape.z);

            section.Twist = strength * Twist.x * ramp + sway + strength * Curl.x * Mathf.Log(1f + curl * curl);
            slope.Twist = inside * (Twist.x * ease + swaySlope + strength * Curl.x * 2f * curl * Curl.z * side / (1f + curl * curl));
            slope.Axis *= inside;
            slope.Shape *= inside;
        }

        private static void GetWave(float z, float size, float frequency, float phase, float ease, float easeSlope, out float value, out float slope)
        {
            float angle = z * frequency + phase;
            float sine = Mathf.Sin(angle);
            value = ease * size * sine;
            slope = size * (easeSlope * sine + ease * frequency * Mathf.Cos(angle));
        }

        private Vector2 ShapePoint(Vector3 position, Vector3 shape)
        {
            float y = position.y - Zone.y;
            float height = y * TwistRamp.z;

            return new Vector2(position.x * (1f + shape.x) + shape.y * y + shape.z * height * height, y * (1f - 0.5f * shape.x));
        }

        private static Vector2 Rotate(Vector2 value, float cosine, float sine)
        {
            return new Vector2(cosine * value.x - sine * value.y, sine * value.x + cosine * value.y);
        }

        private static float Frequency(float length)
        {
            return FullTurn / Mathf.Max(length, MinLength);
        }
    }
}
