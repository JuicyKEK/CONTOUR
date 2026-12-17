using Game.Scripts.NPC.Runtime.Data;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Scripts.NPC.Behaviours.HoleFace.View
{
    /// <summary>
    /// Рана на экране при ударе в глаз (EyeStabScreenView): круг с мягким краем и линии-щупальца от его края - у круга
    /// толстые, дальше тоньше и прозрачнее, изогнутые; каждая покачивается по-своему (у круга почти нет, к концу больше,
    /// вдоль линии бежит небольшая волна). Рисуется сеткой интерфейса вокруг своей точки (центр RectTransform); цвет -
    /// цвет картинки (color), его ведёт EyeStabScreenView. Размеры задаются в высотах экрана (SetShape).
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class EyeStabWoundGraphic : MaskableGraphic
    {
        // Кольца мягкого края круга: доля полосы края -> прозрачность (плавно, как SmoothStep).
        private static readonly float[] s_EdgeRings = { 0f, 0.25f, 0.5f, 0.75f, 1f };

        [Tooltip("Сколько отрезков в каждой линии: больше - плавнее изгиб.")]
        [SerializeField, Range(4, 64)] private int m_LineSegments = 24;

        [Tooltip("Сколько отрезков по кругу: больше - круглее.")]
        [SerializeField, Range(12, 128)] private int m_CircleSegments = 48;

        private float m_Radius;
        private float m_Softness;
        private float m_Unit;
        private float m_Time;
        private NpcKillScreenTentacles m_Tentacles;
        private Line[] m_Lines = new Line[0];

        // Своя для каждой линии случайность (из Seed): направление, длина, изгиб, толщина, скорость и сдвиг покачивания.
        private struct Line
        {
            public float Angle;
            public float Length;
            public float Bend;
            public float Width;
            public float Speed;
            public float Phase;
        }

        /// <summary>Сколько линий сейчас рисуется (для отладки и проверок).</summary>
        public int LineCount => m_Lines.Length;

        /// <summary>
        /// Задать форму: радиус круга и линии - в высотах экрана, unit - высота экрана в единицах холста.
        /// </summary>
        public void SetShape(float radius, float softness, NpcKillScreenTentacles tentacles, float unit)
        {
            m_Radius = Mathf.Max(0f, radius);
            m_Softness = Mathf.Clamp01(softness);
            m_Tentacles = tentacles;
            m_Unit = Mathf.Max(0f, unit);
            BuildLines();
            SetVerticesDirty();
        }

        /// <summary>Время покачивания линий, секунды.</summary>
        public void SetTime(float time)
        {
            m_Time = time;

            if (m_Lines.Length > 0 && m_Tentacles.SwayAngle > 0f)
            {
                SetVerticesDirty();
            }
        }

        /// <summary>
        /// Точка на линии line на доле длины along (0 - у круга, 1 - конец) в единицах холста от центра круга в текущее
        /// время покачивания (для отладки и проверок).
        /// </summary>
        public Vector2 LinePoint(int line, float along)
        {
            if (line < 0 || line >= m_Lines.Length)
            {
                return Vector2.zero;
            }

            int segments = Mathf.Max(1, m_LineSegments);
            var point = LineStart(m_Lines[line]);
            int steps = Mathf.RoundToInt(Mathf.Clamp01(along) * segments);

            for (int i = 0; i < steps; i++)
            {
                point += LineStep(m_Lines[line], (float)i / segments, segments);
            }

            return point;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();

            if (m_Radius <= 0f || m_Unit <= 0f)
            {
                return;
            }

            AddCircle(vh);

            for (int i = 0; i < m_Lines.Length; i++)
            {
                AddLine(vh, m_Lines[i]);
            }
        }

        private void BuildLines()
        {
            int count = Mathf.Max(0, m_Tentacles.Count);

            if (count == 0 || m_Tentacles.Width <= 0f || m_Tentacles.Length.y <= 0f)
            {
                m_Lines = new Line[0];
                return;
            }

            var random = new System.Random(m_Tentacles.Seed);
            float step = 360f / count;
            m_Lines = new Line[count];

            for (int i = 0; i < count; i++)
            {
                m_Lines[i] = new Line
                {
                    Angle = (i + Range(random, -0.35f, 0.35f)) * step,
                    Length = Mathf.Lerp(m_Tentacles.Length.x, m_Tentacles.Length.y, (float)random.NextDouble()),
                    Bend = m_Tentacles.Bend * Range(random, 0.4f, 1f) * (random.NextDouble() < 0.5 ? -1f : 1f),
                    Width = m_Tentacles.Width * Range(random, 0.75f, 1.15f),
                    Speed = m_Tentacles.SwaySpeed * Range(random, 0.7f, 1.3f),
                    Phase = (float)random.NextDouble(),
                };
            }
        }

        private static float Range(System.Random random, float min, float max)
        {
            return Mathf.Lerp(min, max, (float)random.NextDouble());
        }

        // Круг: середина и кольца мягкого края - от сплошного к прозрачному.
        private void AddCircle(VertexHelper vh)
        {
            float radius = m_Radius * m_Unit;
            float inner = radius * (1f - m_Softness);
            int segments = Mathf.Max(3, m_CircleSegments);
            int center = vh.currentVertCount;
            vh.AddVert(Vector3.zero, Tint(1f), Vector2.zero);

            for (int ring = 0; ring < s_EdgeRings.Length; ring++)
            {
                float along = s_EdgeRings[ring];
                float ringRadius = Mathf.Lerp(inner, radius, along);
                var tint = Tint(1f - Mathf.SmoothStep(0f, 1f, along));

                for (int i = 0; i < segments; i++)
                {
                    float angle = i * Mathf.PI * 2f / segments;
                    vh.AddVert(new Vector3(Mathf.Cos(angle) * ringRadius, Mathf.Sin(angle) * ringRadius), tint, Vector2.zero);
                }
            }

            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                vh.AddTriangle(center, center + 1 + i, center + 1 + next);

                for (int ring = 1; ring < s_EdgeRings.Length; ring++)
                {
                    int a = center + 1 + (ring - 1) * segments;
                    int b = center + 1 + ring * segments;
                    vh.AddTriangle(a + i, b + i, b + next);
                    vh.AddTriangle(a + i, b + next, a + next);
                }
            }
        }

        // Линия: полоса вдоль изогнутой средней линии, к концу уже и прозрачнее.
        private void AddLine(VertexHelper vh, Line line)
        {
            int segments = Mathf.Max(1, m_LineSegments);
            int first = vh.currentVertCount;
            var point = LineStart(line);

            for (int i = 0; i <= segments; i++)
            {
                float along = (float)i / segments;
                var step = LineStep(line, Mathf.Min(along, 1f - 1f / segments), segments);
                var normal = new Vector2(-step.y, step.x).normalized;
                float halfWidth = line.Width * m_Unit * 0.5f * Mathf.Pow(1f - along, 1.2f);
                var tint = Tint(1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, along)));
                vh.AddVert(point + normal * halfWidth, tint, Vector2.zero);
                vh.AddVert(point - normal * halfWidth, tint, Vector2.zero);

                if (i < segments)
                {
                    point += LineStep(line, along, segments);
                }
            }

            for (int i = 0; i < segments; i++)
            {
                int a = first + i * 2;
                vh.AddTriangle(a, a + 1, a + 3);
                vh.AddTriangle(a, a + 3, a + 2);
            }
        }

        // Линия начинается там, где у круга начинается мягкий край, - выходит из круга без зазора.
        private Vector2 LineStart(Line line)
        {
            float start = m_Radius * m_Unit * (1f - m_Softness);
            float angle = line.Angle * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * start;
        }

        // Шаг вдоль линии с доли along: направление загибается по длине, покачивание растёт к концу, вдоль бежит волна.
        private Vector2 LineStep(Line line, float along, int segments)
        {
            float wave = Mathf.Sin((line.Speed * m_Time + line.Phase - m_Tentacles.SwayWaves * along) * Mathf.PI * 2f);
            float angle = (line.Angle + line.Bend * along + m_Tentacles.SwayAngle * along * wave) * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (line.Length * m_Unit / segments);
        }

        private Color32 Tint(float alpha)
        {
            var tint = color;
            tint.a *= alpha;
            return tint;
        }
    }
}
