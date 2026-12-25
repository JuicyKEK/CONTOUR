using System;
using Game.Scripts.Enemies;
using Game.Scripts.NPC.Runtime.Core;
using R3;
using UnityEngine;

namespace Game.Scripts.NPC.External.View
{
    /// <summary>
    /// Тело бота к игроку поверх анимации: голова следит за ним (MonsterHeadLook), верх тела поворачивается, когда бот тянет
    /// руки не вставая (MonsterReachAim). Берутся с модели текущего облика; нет на ней - ничего не поворачивается.
    /// Пока идёт анимация убийства или броска от первого лица, голова - ровно как в анимации (как на витрине).
    /// </summary>
    public sealed class NpcBodyAimView : IDisposable
    {
        private readonly NpcBlackboard m_Blackboard;
        private readonly IDisposable m_ClipSubscription;

        private MonsterHeadLook m_HeadLook;
        private MonsterReachAim m_ReachAim;
        // Был ли поворот головы включён до анимации убийства.
        private bool m_WasHeadLookEnabled;
        private bool m_IsClipPlaying;

        public NpcBodyAimView(NpcBlackboard blackboard, ReadOnlyReactiveProperty<bool> isKillClipPlaying)
        {
            m_Blackboard = blackboard;
            m_ClipSubscription = isKillClipPlaying.Skip(1).Subscribe(OnKillClipPlayingChanged);
        }

        public void Dispose()
        {
            m_ClipSubscription.Dispose();
        }

        /// <summary>
        /// Модель сменилась (облик бота).
        /// </summary>
        public void Bind(Animator animator)
        {
            m_HeadLook = animator != null ? animator.GetComponentInChildren<MonsterHeadLook>(true) : null;
            m_ReachAim = animator != null ? animator.GetComponentInChildren<MonsterReachAim>(true) : null;
        }

        /// <summary>
        /// Голова к игроку, когда бот видит игрока и злость не ниже порога типа, а также при шипении и рыке. Только для режима
        /// "Шкала злости" - у остальных ботов голову не трогаем.
        /// </summary>
        public void UpdateHeadLook(NpcStateId state)
        {
            var angerMeter = m_Blackboard.AngerMeter;

            if (m_HeadLook == null || angerMeter == null)
            {
                return;
            }

            bool isAngryAtPlayer = m_Blackboard.CanSeePlayer
                                   && angerMeter.Anger.CurrentValue >= m_Blackboard.Definition.HeadLookAngerThreshold;
            bool isLooking = !m_IsClipPlaying && (isAngryAtPlayer || state == NpcStateId.Threaten || state == NpcStateId.Roar);
            m_HeadLook.Weight = isLooking ? 1f : 0f;
        }

        /// <summary>
        /// Верх тела поворачивается к игроку и следит за ним, пока бот тянет руки.
        /// </summary>
        public void TrackReach()
        {
            if (m_ReachAim != null)
            {
                m_ReachAim.Track(m_Blackboard.Self, m_Blackboard.PlayerTransform);
            }
        }

        /// <summary>
        /// Верх тела плавно возвращается в позу анимации: за duration секунд, а если она не задана - как при захвате игрока
        /// (MonsterReachAim).
        /// </summary>
        public void ReleaseReach(float duration)
        {
            if (m_ReachAim == null)
            {
                return;
            }

            if (duration > 0f)
            {
                m_ReachAim.Release(duration);
            }
            else
            {
                m_ReachAim.Release();
            }
        }

        /// <summary>
        /// Смещение от бота (в его осях) - в осях вытянутых рук, куда они сейчас повёрнуты.
        /// </summary>
        public Vector3 ToReachSpace(Vector3 offset)
        {
            return m_ReachAim != null ? m_ReachAim.ToReachSpace(offset) : offset;
        }

        private void OnKillClipPlayingChanged(bool isPlaying)
        {
            m_IsClipPlaying = isPlaying;

            if (m_HeadLook == null)
            {
                return;
            }

            if (isPlaying)
            {
                m_WasHeadLookEnabled = m_HeadLook.enabled;
                m_HeadLook.enabled = false;
            }
            else
            {
                m_HeadLook.enabled = m_WasHeadLookEnabled;
            }
        }
    }
}
