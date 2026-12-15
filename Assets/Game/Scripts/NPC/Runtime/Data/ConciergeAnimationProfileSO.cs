using Game.Scripts.NPC.Runtime.Interfaces;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Data
{
    /// <summary>
    /// Анимации ключника: кроме общих, он выбивает дверь с разбега и хватает и бросает игрока.
    /// </summary>
    [CreateAssetMenu(menuName = "NPC/Animation Profile - Concierge", fileName = "NpcAnimationProfile")]
    public class ConciergeAnimationProfileSO : NpcAnimationProfileSO, INpcDoorBreakAnimation, INpcThrowAnimation
    {
        [Header("Выбить дверь с разбега")]
        [SerializeField] private NpcDoorBreakClip m_DoorBreak;

        [Header("Схватить и бросить игрока")]
        [Tooltip("Камера игрока до броска - в кости глаз игрока (Kill Eye Bone выше).")]
        [SerializeField] private NpcThrowClip m_Throw;

        public NpcDoorBreakClip DoorBreak => m_DoorBreak;
        public NpcThrowClip Throw => m_Throw;
    }
}
