using System;
using R3;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Faceless
{
    /// <summary>
    /// Накопленный взгляд игрока в лицо Faceless: 0 - не смотрит, 1 - монстр разозлён. Пока игрок смотрит - растёт (вблизи
    /// быстрее), отвёл глаза - спадает.
    /// </summary>
    public sealed class FacelessGaze : IDisposable
    {
        private readonly FacelessGazeSettingsSO m_Settings;
        private readonly ReactiveProperty<float> m_Level = new(0f);

        public FacelessGaze(FacelessGazeSettingsSO settings)
        {
            m_Settings = settings;
        }

        public ReadOnlyReactiveProperty<float> Level => m_Level;

        /// <summary>Накопилось столько, что монстр предупреждает.</summary>
        public bool IsWarning => m_Level.Value >= m_Settings.WarningLevel;

        /// <summary>Накопилось полностью - монстр бросается.</summary>
        public bool IsFull => m_Level.Value >= 1f;

        /// <summary>Спало настолько, что предупреждение отменяется.</summary>
        public bool IsCalm => m_Level.Value <= m_Settings.CalmLevel;

        /// <param name="isWatched">Игрок сейчас смотрит монстру в лицо.</param>
        /// <param name="distance">От глаз игрока до лица, м.</param>
        public void Tick(bool isWatched, float distance, float deltaTime)
        {
            float step = isWatched ? deltaTime / m_Settings.FillSeconds(distance) : -deltaTime / m_Settings.ForgetSeconds;
            m_Level.Value = Mathf.Clamp01(m_Level.Value + step);
        }

        public void Reset()
        {
            m_Level.Value = 0f;
        }

        public void Dispose()
        {
            m_Level.Dispose();
        }
    }
}
