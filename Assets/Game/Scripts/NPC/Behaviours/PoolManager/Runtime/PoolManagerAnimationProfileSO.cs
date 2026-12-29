using System;
using Game.Scripts.NPC.Runtime.Data;
using Game.Scripts.NPC.Runtime.Interfaces;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.PoolManager
{
    /// <summary>
    /// Анимации PoolManager: кроме общих (убийство на суше - Kill Clips), он убивает из воды, не вылезая (NpcController.KillInReach):
    /// бот остаётся в воде, игрока подтягивает к нему, камера - в кости глаз игрока клипа. Два таких убийства:
    ///  - удар рукой с воды достал игрока на борту - Reach Kill (Kill_FromWater, в клипе есть борт);
    ///  - игрок сам зашёл в воду - Deep Water Kill (Kill_PoolManager, корень на дне, лицо над водой).
    /// Какое из двух сейчас - выбирает PoolManagerBehaviour перед каждой хваткой (UseDeepWaterKill); в ассет это не пишется.
    /// </summary>
    [CreateAssetMenu(menuName = "NPC/Animation Profile - PoolManager", fileName = "NpcAnimationProfile")]
    public class PoolManagerAnimationProfileSO : NpcAnimationProfileSO, INpcReachKillAnimation
    {
        [Header("Убийство из воды")]
        [Tooltip("Удар рукой из воды достал игрока на борту (Kill_FromWater): бот остаётся на месте, игрока подтягивает к нему - " +
                 "камера в кости глаз игрока (Kill Eye Bone выше); в клипе игрок в 1,95 м перед корнем. В случайный выбор убийств " +
                 "на суше не входит; Distance и End Offset здесь не нужны.")]
        [SerializeField] private NpcKillClip m_ReachKill = new() { Use = true };
        [Tooltip("Игрок сам зашёл в воду глубже порога (Kill_PoolManager): так же, не вставая; корень на дне, лицо над водой.")]
        [SerializeField] private NpcKillClip m_DeepWaterKill = new() { Use = true };

        [NonSerialized] private bool m_IsDeepWater;

        public NpcKillClip ReachKill => m_IsDeepWater ? m_DeepWaterKill : m_ReachKill;

        /// <summary>Следующее убийство не вставая - игрока в воде (true) или с борта (false).</summary>
        public void UseDeepWaterKill(bool isDeepWater)
        {
            m_IsDeepWater = isDeepWater;
        }
    }
}
