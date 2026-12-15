using Game.Scripts.NPC.Runtime.Interfaces;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Data
{
    /// <summary>
    /// Анимации монстра в ванне: кроме общих, он убивает, не вставая.
    /// </summary>
    [CreateAssetMenu(menuName = "NPC/Animation Profile - Bathtub", fileName = "NpcAnimationProfile")]
    public class BathtubAnimationProfileSO : NpcAnimationProfileSO, INpcReachKillAnimation
    {
        [Header("Убийство не вставая")]
        [Tooltip("Игрок подошёл к вытянутым рукам (NpcTypeDefinitionSO 'Агрессия не вставая'): бот остаётся на месте, игрока " +
                 "подтягивает к нему - камера в кости глаз игрока (Kill Eye Bone выше). В случайный выбор убийств не входит; " +
                 "Distance и End Offset здесь не нужны. Пусто или выключено - бот играет действие 'Kill'.")]
        [SerializeField] private NpcKillClip m_ReachKill = new() { Use = true };

        public NpcKillClip ReachKill => m_ReachKill;
    }
}
