using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Flesh
{
    /// <summary>
    /// Куда Flesh_3 идёт, бродя по морозильнику: из случайных мест на его NavMesh - то, где он давно не был и до которого
    /// ближе идти. Только что пройденное место хуже на Roam Recent Cost метров пути; ближе Roam Min Distance не берётся.
    /// Путь меряется только у нескольких лучших по прямой: замер пути дорогой.
    /// </summary>
    public sealed class FleshRoamPicker
    {
        // У скольких лучших по прямой мест мерить путь.
        private const int PathChecks = 3;
        private const int MaxCandidates = 32;

        private readonly FleshArena m_Arena;
        private readonly FleshVisitMemory m_Visits;
        private readonly FleshHuntSettingsSO m_Settings;
        private readonly Vector3[] m_Places = new Vector3[MaxCandidates];
        private readonly float[] m_Costs = new float[MaxCandidates];

        public FleshRoamPicker(FleshArena arena, FleshVisitMemory visits, FleshHuntSettingsSO settings)
        {
            m_Arena = arena;
            m_Visits = visits;
            m_Settings = settings;
        }

        public bool TryPick(float time, out Vector3 place)
        {
            int count = CollectCandidates(time);
            float bestCost = float.MaxValue;
            place = m_Arena.Bot;

            for (int check = 0; check < PathChecks; check++)
            {
                int index = TakeCheapest(count);

                if (index < 0)
                {
                    break;
                }

                var candidate = m_Places[index];

                if (!m_Arena.TryMeasurePath(candidate, out float length) || length > m_Settings.RoamMaxDistance)
                {
                    continue;
                }

                float cost = length + GetRecentCost(candidate, time);

                if (cost < bestCost)
                {
                    bestCost = cost;
                    place = candidate;
                }
            }

            return bestCost < float.MaxValue;
        }

        // Случайные места не ближе Roam Min Distance по прямой; прикидка цены - по прямой.
        private int CollectCandidates(float time)
        {
            int count = 0;
            int wanted = Mathf.Min(m_Settings.RoamCandidates, MaxCandidates);
            var bot = m_Arena.Bot;

            for (int i = 0; i < wanted; i++)
            {
                if (!m_Arena.TryGetRandomPlace(out var candidate))
                {
                    continue;
                }

                var offset = candidate - bot;
                offset.y = 0f;
                float straight = offset.magnitude;

                if (straight < m_Settings.RoamMinDistance)
                {
                    continue;
                }

                m_Places[count] = candidate;
                m_Costs[count] = straight + GetRecentCost(candidate, time);
                count++;
            }

            return count;
        }

        private int TakeCheapest(int count)
        {
            int best = -1;

            for (int i = 0; i < count; i++)
            {
                if (m_Costs[i] < float.MaxValue && (best < 0 || m_Costs[i] < m_Costs[best]))
                {
                    best = i;
                }
            }

            if (best >= 0)
            {
                m_Costs[best] = float.MaxValue;
            }

            return best;
        }

        private float GetRecentCost(Vector3 place, float time)
        {
            return m_Visits.GetFreshness(place, time, m_Settings.RoamForgetSeconds) * m_Settings.RoamRecentCost;
        }
    }
}
