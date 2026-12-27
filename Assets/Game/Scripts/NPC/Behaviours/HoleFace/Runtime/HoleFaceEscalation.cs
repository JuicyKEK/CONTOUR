using System.Collections.Generic;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.HoleFace
{
    /// <summary>
    /// Нарастание HoleFace: на какой ступени он сейчас - по числу букетов на столе. Состояния бота берут числа отсюда.
    /// </summary>
    public sealed class HoleFaceEscalation
    {
        private readonly HoleFaceStage m_Start;
        private readonly IReadOnlyList<HoleFaceStage> m_Stages;

        /// <param name="start">Пока букетов на столе нет.</param>
        /// <param name="stages">По порядку: один букет, два... Букетов больше, чем строк, - последняя.</param>
        public HoleFaceEscalation(HoleFaceStage start, IReadOnlyList<HoleFaceStage> stages)
        {
            m_Start = start;
            m_Stages = stages;
            Current = start;
        }

        public HoleFaceStage Current { get; private set; }

        public void SetDelivered(int count)
        {
            int index = Mathf.Min(count, m_Stages.Count) - 1;
            Current = index < 0 ? m_Start : m_Stages[index];
        }
    }
}
