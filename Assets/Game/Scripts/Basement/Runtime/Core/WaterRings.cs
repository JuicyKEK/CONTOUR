using Game.Scripts.Basement.Runtime.Data;
using UnityEngine;

namespace Game.Scripts.Basement.Runtime.Core
{
    /// <summary>
    /// Круги на воде для шейдера BasementWater: постоянный массив, самый старый круг уступает место новому. Каждый кадр
    /// (<see cref="Update"/>) в шейдер уходят центр, радиус и высота каждого круга. Памяти в кадре не выделяет.
    /// </summary>
    public sealed class WaterRings
    {
        // Столько же, сколько WATER_RING_MAX в BasementWater.shader.
        private const int Capacity = 32;

        private static readonly int s_RingsId = Shader.PropertyToID("_BasementWaterRings");
        private static readonly int s_CountId = Shader.PropertyToID("_BasementWaterRingCount");
        private static readonly int s_BreakId = Shader.PropertyToID("_BasementWaterRingBreak");

        private readonly WaterRingSettings m_Settings;
        private readonly Vector2[] m_Centers = new Vector2[Capacity];
        private readonly float[] m_Ages = new float[Capacity];
        private readonly float[] m_Strengths = new float[Capacity];
        private readonly Vector4[] m_ShaderRings = new Vector4[Capacity];
        private int m_Count;

        public WaterRings(WaterRingSettings settings)
        {
            m_Settings = settings;
        }

        /// <summary>Сколько кругов сейчас на воде.</summary>
        public int Count => m_Count;

        /// <summary>Круги неровные и рваные: рядом с живой водой ровные кольца выглядят чужими.</summary>
        public bool IsBroken { get; set; }

        public void Add(Vector3 position, float strength)
        {
            int index = m_Count < Capacity ? m_Count++ : FindOldest();
            m_Centers[index] = new Vector2(position.x, position.z);
            m_Ages[index] = 0f;
            m_Strengths[index] = strength;
        }

        public void Update(float deltaTime)
        {
            if (m_Count == 0)
            {
                return;
            }

            for (int i = m_Count - 1; i >= 0; i--)
            {
                m_Ages[i] += deltaTime;

                if (m_Ages[i] >= m_Settings.Life)
                {
                    RemoveAt(i);
                }
            }

            for (int i = 0; i < m_Count; i++)
            {
                float life = m_Ages[i] / m_Settings.Life;
                float radius = m_Settings.StartRadius + m_Settings.Reach * (1f - Mathf.Exp(-m_Settings.Speed * m_Ages[i] / m_Settings.Reach));
                // Круг вырастает из-под ноги почти сразу и слабеет ровно до конца: к полутора метрам ещё виден.
                float height = m_Settings.Height * m_Strengths[i] * Mathf.Clamp01(m_Ages[i] * 12f) * (1f - life);
                m_ShaderRings[i] = new Vector4(m_Centers[i].x, m_Centers[i].y, radius, height);
            }

            Publish();
        }

        public void Clear()
        {
            m_Count = 0;
            Publish();
        }

        private void Publish()
        {
            Shader.SetGlobalVectorArray(s_RingsId, m_ShaderRings);
            Shader.SetGlobalInteger(s_CountId, m_Count);
            Shader.SetGlobalFloat(s_BreakId, IsBroken ? 1f : 0f);
        }

        private int FindOldest()
        {
            int oldest = 0;

            for (int i = 1; i < m_Count; i++)
            {
                if (m_Ages[i] > m_Ages[oldest])
                {
                    oldest = i;
                }
            }

            return oldest;
        }

        private void RemoveAt(int index)
        {
            m_Count--;
            m_Centers[index] = m_Centers[m_Count];
            m_Ages[index] = m_Ages[m_Count];
            m_Strengths[index] = m_Strengths[m_Count];
        }
    }
}
