using System.Collections.Generic;
using Game.Scripts.Hiding.Runtime.Interfaces;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Shadow
{
    /// <summary>
    /// Какие шкафы ElevatorShadow осматривает, потеряв игрока. Видел, как игрок залез, - только этот шкаф. Иначе - ближайшие
    /// ряды (шкафы с общим родителем) у места, где потерял: в ряду 1-2 шкафа; игрок сидит в этом ряду - его шкаф с шансом
    /// Player Locker Chance за одно осматривание ряда, иначе соседние с ним; игрока в ряду нет - любые.
    /// </summary>
    public sealed class ShadowLockerPlan
    {
        private readonly ShadowSettingsSO m_Settings;
        private readonly IReadOnlyList<IHidingLocker> m_Lockers;
        private readonly Queue<IHidingLocker> m_Queue = new();
        private readonly List<Transform> m_Rows = new();
        private readonly List<float> m_RowDistances = new();
        private readonly List<IHidingLocker> m_Row = new();
        private readonly List<IHidingLocker> m_Pick = new();

        public ShadowLockerPlan(ShadowSettingsSO settings, IReadOnlyList<IHidingLocker> lockers)
        {
            m_Settings = settings;
            m_Lockers = lockers;
        }

        public int Count => m_Queue.Count;

        /// <summary>Сколько раз в плане был шкаф игрока (для отладки и проверки шанса).</summary>
        public int PlayerLockerPlanned { get; private set; }

        public bool TryNext(out IHidingLocker locker)
        {
            while (m_Queue.Count > 0)
            {
                locker = m_Queue.Dequeue();

                if (locker is Object unityObject && unityObject != null)
                {
                    return true;
                }
            }

            locker = null;
            return false;
        }

        public void Clear()
        {
            m_Queue.Clear();
        }

        /// <param name="center">Где бот потерял игрока.</param>
        /// <param name="seen">Шкаф, в который игрок залез у бота на глазах.</param>
        /// <param name="playerLocker">Шкаф, где сидит игрок (null - игрок не в шкафу).</param>
        public void Build(Vector3 center, IHidingLocker seen, IHidingLocker playerLocker)
        {
            m_Queue.Clear();

            if (seen != null)
            {
                m_Queue.Enqueue(seen);
                PlayerLockerPlanned += seen == playerLocker ? 1 : 0;
                return;
            }

            CollectRows(center);

            for (int r = 0; r < m_Rows.Count && r < m_Settings.MaxRows; r++)
            {
                PlanRow(m_Rows[r], playerLocker);
            }
        }

        private void CollectRows(Vector3 center)
        {
            m_Rows.Clear();
            m_RowDistances.Clear();

            if (m_Lockers == null)
            {
                return;
            }

            float radius = m_Settings.LockerSearchRadius;

            foreach (var locker in m_Lockers)
            {
                if (!(locker is Object unityObject && unityObject != null) || locker.Row == null)
                {
                    continue;
                }

                var offset = locker.MonsterPoint - center;
                offset.y = 0f;
                float distance = offset.magnitude;

                if (distance > radius)
                {
                    continue;
                }

                int index = m_Rows.IndexOf(locker.Row);

                if (index < 0)
                {
                    m_Rows.Add(locker.Row);
                    m_RowDistances.Add(distance);
                }
                else if (distance < m_RowDistances[index])
                {
                    m_RowDistances[index] = distance;
                }
            }

            // Ближние ряды - первыми.
            for (int i = 1; i < m_Rows.Count; i++)
            {
                for (int j = i; j > 0 && m_RowDistances[j] < m_RowDistances[j - 1]; j--)
                {
                    (m_Rows[j], m_Rows[j - 1]) = (m_Rows[j - 1], m_Rows[j]);
                    (m_RowDistances[j], m_RowDistances[j - 1]) = (m_RowDistances[j - 1], m_RowDistances[j]);
                }
            }
        }

        private void PlanRow(Transform row, IHidingLocker playerLocker)
        {
            m_Row.Clear();

            foreach (var locker in m_Lockers)
            {
                if (locker is Object unityObject && unityObject != null && locker.Row == row)
                {
                    m_Row.Add(locker);
                }
            }

            if (m_Row.Count == 0)
            {
                return;
            }

            // По порядку вдоль ряда: соседи - рядом в списке.
            var axis = row.right;
            m_Row.Sort((a, b) => Vector3.Dot(a.Transform.position, axis).CompareTo(Vector3.Dot(b.Transform.position, axis)));
            int count = Mathf.Min(m_Row.Count, Random.Range(m_Settings.LockersPerRowMin, m_Settings.LockersPerRowMax + 1));
            int playerIndex = playerLocker != null ? m_Row.IndexOf(playerLocker) : -1;
            m_Pick.Clear();

            if (playerIndex >= 0)
            {
                bool isPlayerOpened = Random.value < m_Settings.PlayerLockerChance;

                if (isPlayerOpened)
                {
                    m_Pick.Add(playerLocker);
                    PlayerLockerPlanned++;
                }

                // Соседние с игроком: ближайшие по ряду, кроме его шкафа.
                for (int step = 1; m_Pick.Count < count && step < m_Row.Count; step++)
                {
                    TryAddNeighbour(playerIndex - step);
                    TryAddNeighbour(playerIndex + step);
                }

                while (m_Pick.Count > count)
                {
                    m_Pick.RemoveAt(m_Pick.Count - 1);
                }

                // Шкаф игрока - не обязательно первый.
                Shuffle(m_Pick);
            }
            else
            {
                var start = Random.Range(0, m_Row.Count);

                for (int i = 0; i < count; i++)
                {
                    m_Pick.Add(m_Row[(start + i) % m_Row.Count]);
                }
            }

            foreach (var locker in m_Pick)
            {
                m_Queue.Enqueue(locker);
            }
        }

        private void TryAddNeighbour(int index)
        {
            if (index >= 0 && index < m_Row.Count && m_Pick.Count < m_Row.Count && !m_Pick.Contains(m_Row[index]))
            {
                m_Pick.Add(m_Row[index]);
            }
        }

        private static void Shuffle(List<IHidingLocker> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
