using System;
using System.Collections.Generic;
using System.Diagnostics;
using Game.Scripts.LocationFloors.Runtime.Data;

namespace Game.Scripts.LocationFloors.Runtime.Core
{
    /// <summary>
    /// Включает и выключает части этажей: очередь тех, что стоят не так, как нужно, и лимит времени на кадр. Сначала
    /// включаются части ближе к этажу, вокруг которого включены этажи, выключаются - после того, как всё нужное включено.
    /// </summary>
    public sealed class LocationFloorSwitcher
    {
        private readonly List<LocationFloorPartState> m_Parts;
        private readonly LocationFloorHold m_Floors;
        private readonly LocationFloorHold m_KeptObjects;
        private readonly List<LocationFloorPartState> m_Pending = new();
        private readonly Stopwatch m_FrameWatch = new();
        private readonly Stopwatch m_PartWatch = new();

        private LocationFloorSwitchStats m_Stats;
        private int m_FocusFloor = -1;

        /// <summary>
        /// floors и keptObjects - какие этажи и Kept Objects каких этажей сейчас держать включёнными.
        /// </summary>
        public LocationFloorSwitcher(List<LocationFloorPartState> parts, LocationFloorHold floors, LocationFloorHold keptObjects)
        {
            m_Parts = parts;
            m_Floors = floors;
            m_KeptObjects = keptObjects;
        }

        public int PendingCount => m_Pending.Count;

        /// <summary>
        /// Сколько миллисекунд прошло с <see cref="StartFrame"/>.
        /// </summary>
        public double FrameMs => m_FrameWatch.Elapsed.TotalMilliseconds;

        /// <summary>
        /// Собирает очередь заново. focusFloor - этаж, от которого считается, что ближе; -1 - порядок не важен.
        /// </summary>
        public void RebuildPending(int focusFloor)
        {
            m_FocusFloor = focusFloor;
            m_Pending.Clear();

            foreach (var state in m_Parts)
            {
                if (state.Part != null && IsPartNeeded(state) != state.IsOn)
                {
                    m_Pending.Add(state);
                }
            }

            m_Pending.Sort(ComparePending);
        }

        /// <summary>
        /// С этого момента считается время кадра.
        /// </summary>
        public void StartFrame()
        {
            m_FrameWatch.Restart();
        }

        /// <summary>
        /// Включает все невключённые части этажа сразу, без лимита. Возвращает, сколько их было.
        /// </summary>
        public int SwitchOnFloor(int floor)
        {
            int count = 0;

            for (int i = m_Pending.Count - 1; i >= 0; i--)
            {
                var state = m_Pending[i];

                if (!state.IsOn && state.IsOnFloor(floor))
                {
                    SwitchPart(state);
                    m_Pending.RemoveAt(i);
                    count++;
                }
            }

            return count;
        }

        /// <summary>
        /// Переключает части по очереди, пока не потрачен лимит кадра (хотя бы одну часть за кадр). true - очередь
        /// закончилась.
        /// </summary>
        public bool SwitchPending(double budgetMs)
        {
            int count = 0;

            while (count < m_Pending.Count && (count == 0 || FrameMs < budgetMs))
            {
                SwitchPart(m_Pending[count]);
                count++;
            }

            m_Pending.RemoveRange(0, count);

            double frameMs = FrameMs;
            m_Stats.Frames++;
            m_Stats.TotalMs += frameMs;
            m_Stats.MaxFrameMs = Math.Max(m_Stats.MaxFrameMs, frameMs);

            return m_Pending.Count == 0;
        }

        /// <summary>
        /// Счёт с прошлого вызова; дальше он идёт с нуля.
        /// </summary>
        public LocationFloorSwitchStats TakeStats()
        {
            var stats = m_Stats;
            m_Stats = default;
            return stats;
        }

        private void SwitchPart(LocationFloorPartState state)
        {
            if (state.Part == null)
            {
                return;
            }

            bool isOn = IsPartNeeded(state);

            if (isOn == state.IsOn)
            {
                return;
            }

            m_PartWatch.Restart();
            state.Part.SetActive(isOn);
            state.IsOn = isOn;
            double partMs = m_PartWatch.Elapsed.TotalMilliseconds;

            if (isOn)
            {
                m_Stats.SwitchedOn++;
            }
            else
            {
                m_Stats.SwitchedOff++;
            }

            if (partMs > m_Stats.MaxPartMs)
            {
                m_Stats.MaxPartMs = partMs;
                m_Stats.MaxPartName = state.Part.name;
            }
        }

        private bool IsPartNeeded(LocationFloorPartState state)
        {
            for (int i = state.LowestFloor; i <= state.HighestFloor; i++)
            {
                if (m_Floors.IsOn(i))
                {
                    return true;
                }
            }

            if (state.KeptBy != null)
            {
                for (int i = 0; i < state.KeptBy.Length; i++)
                {
                    if (state.KeptBy[i] && m_KeptObjects.IsOn(i))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private int ComparePending(LocationFloorPartState a, LocationFloorPartState b)
        {
            if (a.IsOn != b.IsOn)
            {
                return a.IsOn ? 1 : -1;
            }

            return DistanceToFocus(a).CompareTo(DistanceToFocus(b));
        }

        private int DistanceToFocus(LocationFloorPartState state)
        {
            if (m_FocusFloor < 0)
            {
                return 0;
            }

            if (m_FocusFloor < state.LowestFloor)
            {
                return state.LowestFloor - m_FocusFloor;
            }

            return m_FocusFloor > state.HighestFloor ? m_FocusFloor - state.HighestFloor : 0;
        }
    }
}
