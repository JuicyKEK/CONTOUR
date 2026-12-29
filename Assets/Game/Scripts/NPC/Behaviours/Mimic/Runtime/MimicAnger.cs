using System;
using R3;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Mimic
{
    /// <summary>
    /// Злость мимика: 0 - спокоен, 1 - бросается. Игрок у него на виду делает не то же, что он, - растёт (но сперва игроку дают
    /// время подстроиться); повторяет или его не видно - спадает. Управление у игрока отнято или он на миг пропал из виду - стоит на месте.
    /// </summary>
    public sealed class MimicAnger : IDisposable
    {
        private readonly MimicSettingsSO m_Settings;
        private readonly MimicRoutine m_Routine;
        private readonly ReactiveProperty<float> m_Level = new(0f);
        private float m_AdjustTime;
        private float m_UnseenTime;
        private bool m_IsWarned;

        public MimicAnger(MimicSettingsSO settings, MimicRoutine routine)
        {
            m_Settings = settings;
            m_Routine = routine;
        }

        public ReadOnlyReactiveProperty<float> Level => m_Level;

        /// <summary>Пора показать игроку, что он ошибается.</summary>
        public bool IsWarning => m_Level.Value >= m_Settings.WarningLevel;

        /// <summary>Терпение кончилось - мимик бросается.</summary>
        public bool IsFull => m_Level.Value >= 1f;

        /// <summary>Игрок исправился - мимик возвращается к своим действиям.</summary>
        public bool IsCalm => m_Level.Value <= m_Settings.CalmLevel;

        /// <param name="isPlayerSeen">Мимик видит игрока, и тот в его зале.</param>
        /// <param name="isPlayerInHall">Игрок в его зале и не спрятан, хотя бы его и не было видно.</param>
        /// <param name="player">Что игрок делает.</param>
        public void Tick(bool isPlayerSeen, bool isPlayerInHall, in MimicPlayerAction player, float deltaTime)
        {
            m_UnseenTime = isPlayerSeen ? 0f : m_UnseenTime + deltaTime;

            // Мелькнул за машиной или сбоку от взгляда - ничего не забыто. Вышел из зала или спрятался - успокаивается сразу.
            if (!isPlayerSeen && isPlayerInHall && m_UnseenTime < m_Settings.KeepAngerSeconds)
            {
                if (!m_Routine.IsShown && !m_IsWarned)
                {
                    m_AdjustTime = 0f;
                }

                return;
            }

            // Время идёт, только пока действие видно целиком. Управление вернулось - подстроиться снова столько же.
            // Показал знак ошибки - действие больше не крутится, ждать его начала нечего.
            bool isAdjusting = isPlayerSeen && (m_Routine.IsShown || m_IsWarned) && !player.IsHelpless;
            m_AdjustTime = isAdjusting ? m_AdjustTime + deltaTime : 0f;

            if (!isPlayerSeen || m_Settings.IsRepeating(m_Routine.Act.Kind, player))
            {
                m_Level.Value = Mathf.Max(0f, m_Level.Value - deltaTime / m_Settings.CalmSeconds);
            }
            else if (!player.IsHelpless && (player.IsRunning || m_AdjustTime >= m_Settings.AdjustSeconds))
            {
                float speed = m_IsWarned ? (1f - m_Settings.WarningLevel) / m_Settings.WarningSeconds : 1f / m_Settings.PatienceSeconds;
                m_Level.Value = Mathf.Min(1f, m_Level.Value + deltaTime * speed);
            }

            m_IsWarned = m_IsWarned ? !IsCalm : IsWarning;
        }

        public void Reset()
        {
            m_Level.Value = 0f;
            m_AdjustTime = 0f;
            m_UnseenTime = 0f;
            m_IsWarned = false;
        }

        public void Dispose()
        {
            m_Level.Dispose();
        }
    }
}
