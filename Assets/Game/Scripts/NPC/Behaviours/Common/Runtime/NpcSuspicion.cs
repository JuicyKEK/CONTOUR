using System;
using Game.Scripts.NPC.Runtime.Interfaces;
using R3;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Common
{
    /// <summary>
    /// Подозрение монстра: каждая встреча с игроком прибавляет шаг, и на следующих встречах бот даёт игроку меньше времени
    /// (INpcWindowScale). Встречу сокращают только прошлые: первая - всегда с полным временем. В спокойствии шаги по одному
    /// спадают. Когда встреча, а когда спокойствие, говорит поведение монстра.
    /// </summary>
    public sealed class NpcSuspicion : INpcWindowScale, IDisposable
    {
        private readonly ReactiveProperty<int> m_Steps = new(0);
        private readonly int m_MaxSteps;
        private readonly float m_StepShare;
        private readonly float m_MinScale;
        private readonly float m_DecaySeconds;
        private float m_CalmTime;

        /// <param name="maxSteps">Больше шагов не копится.</param>
        /// <param name="stepShare">На какую долю полного времени сокращает один шаг.</param>
        /// <param name="minScale">Короче этой доли время не становится.</param>
        /// <param name="decaySeconds">За сколько секунд спокойствия спадает один шаг.</param>
        public NpcSuspicion(int maxSteps, float stepShare, float minScale, float decaySeconds)
        {
            m_MaxSteps = maxSteps;
            m_StepShare = stepShare;
            m_MinScale = minScale;
            m_DecaySeconds = decaySeconds;
        }

        /// <summary>Сколько шагов накоплено.</summary>
        public ReadOnlyReactiveProperty<int> Steps => m_Steps;

        /// <summary>
        /// Доля полного времени без подозрения (бот сам по себе стал нетерпеливее); шаги сокращают уже её. Действует со
        /// следующей встречи.
        /// </summary>
        public float BaseScale { get; set; } = 1f;

        /// <summary>Доля полного времени на текущей встрече. От начала встречи до следующей не меняется.</summary>
        public float WindowScale { get; private set; } = 1f;

        /// <summary>Новая встреча: время на неё - по прошлым шагам, сама она сократит следующие.</summary>
        public void BeginEncounter()
        {
            WindowScale = Mathf.Max(m_MinScale, BaseScale * (1f - m_Steps.Value * m_StepShare));
            AddStep();
        }

        public void AddStep()
        {
            m_Steps.Value = Mathf.Min(m_MaxSteps, m_Steps.Value + 1);
        }

        /// <summary>Бот спокоен ещё deltaTime секунд.</summary>
        public void CoolDown(float deltaTime)
        {
            if (m_Steps.Value == 0)
            {
                return;
            }

            m_CalmTime += deltaTime;

            if (m_CalmTime < m_DecaySeconds)
            {
                return;
            }

            m_CalmTime = 0f;
            m_Steps.Value--;
        }

        public void Reset()
        {
            m_CalmTime = 0f;
            WindowScale = 1f;
            m_Steps.Value = 0;
        }

        public void Dispose()
        {
            m_Steps.Dispose();
        }
    }
}
