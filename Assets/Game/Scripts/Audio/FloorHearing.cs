using System.Collections.Generic;
using UnityEngine;

namespace Game.Scripts.Audio
{
    /// <summary>
    /// Слышимость источников через этажи: дальность каждого меняется по разнице высот со слушателем. На своём этаже она
    /// прежняя, с соседнего - короткая, через этаж и дальше звука нет, между ними - плавно. Громкость не трогает: её ведёт
    /// тот, кто играет звук. Затихание у источников - линейное: логарифмический за своей дальностью не смолкает.
    /// </summary>
    public sealed class FloorHearing
    {
        // Разница высот в этажах: до SameFloor - свой этаж, от NextFloorFrom до NextFloorTo - соседний, от Silent - тишина.
        private const float SameFloor = 0.45f;
        private const float NextFloorFrom = 0.8f;
        private const float NextFloorTo = 1.2f;
        private const float Silent = 1.6f;

        // Дальность меняется ступенями, столько их от своего этажа до соседнего: на лестнице не пересчитывается каждый кадр.
        private const float Steps = 40f;

        // Тишина: звук кончается сразу за расстоянием полной громкости, а ближе этажа до источника не бывает.
        private const float SilentMargin = 0.05f;

        private readonly struct Entry
        {
            public readonly AudioSource Source;
            public readonly float MinDistance;
            public readonly float MaxDistance;

            public Entry(AudioSource source, float minDistance, float maxDistance)
            {
                Source = source;
                MinDistance = minDistance;
                MaxDistance = maxDistance;
            }
        }

        private readonly List<Entry> m_Entries = new();
        private float m_NextFloorDistance;
        private float m_Level; // 0 - свой этаж, 1 - соседний, 2 - тишина

        /// <summary>Источник с его обычной дальностью: сейчас она ещё не изменена.</summary>
        public void Add(AudioSource source)
        {
            if (source != null)
            {
                m_Entries.Add(new Entry(source, source.minDistance, source.maxDistance));
            }
        }

        /// <summary>Источник, созданный на ходу: обычная дальность у него та же, что у original.</summary>
        public void AddCopy(AudioSource copy, AudioSource original)
        {
            foreach (var entry in m_Entries)
            {
                if (entry.Source == original)
                {
                    var added = new Entry(copy, entry.MinDistance, entry.MaxDistance);
                    m_Entries.Add(added);
                    Apply(added);
                    return;
                }
            }
        }

        /// <param name="height">На сколько метров источники выше или ниже слушателя.</param>
        /// <param name="isOwnFloorOnly">С соседнего этажа тоже не слышно.</param>
        public void Update(FloorHearingSettings settings, float height, bool isOwnFloorOnly = false)
        {
            float level = settings.FloorHeight > 0f ? GetLevel(Mathf.Abs(height) / settings.FloorHeight) : 0f;
            float nextFloorDistance = isOwnFloorOnly ? 0f : settings.NextFloorDistance;

            if (level == m_Level && nextFloorDistance == m_NextFloorDistance)
            {
                return;
            }

            m_Level = level;
            m_NextFloorDistance = nextFloorDistance;

            foreach (var entry in m_Entries)
            {
                Apply(entry);
            }
        }

        private static float GetLevel(float floors)
        {
            float level = Mathf.InverseLerp(SameFloor, NextFloorFrom, floors) + Mathf.InverseLerp(NextFloorTo, Silent, floors);
            return Mathf.Round(level * Steps) / Steps;
        }

        private void Apply(Entry entry)
        {
            if (entry.Source == null)
            {
                return;
            }

            float silent = Mathf.Min(entry.MaxDistance, entry.MinDistance + SilentMargin);
            float nextFloor = Mathf.Clamp(m_NextFloorDistance, silent, entry.MaxDistance);
            entry.Source.maxDistance = Blend(entry.MaxDistance, nextFloor, silent);
        }

        private float Blend(float sameFloor, float nextFloor, float silent)
        {
            return m_Level <= 1f ? Mathf.Lerp(sameFloor, nextFloor, m_Level) : Mathf.Lerp(nextFloor, silent, m_Level - 1f);
        }
    }
}
