using System;
using Game.Scripts.NPC.Runtime.Interfaces;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Flesh
{
    /// <summary>
    /// Проверка игрока для штатного "бежит туда, где видел последним" (NpcGoToLastSeenState): игрок за границей морозильника
    /// (ушёл на кухню) - проверка пройдена, бот его отпускает и снова бродит.
    /// </summary>
    public sealed class FleshBorderCheck : INpcPlayerCheck
    {
        private readonly FleshArena m_Arena;
        private readonly Func<Transform> m_Player;

        public FleshBorderCheck(FleshArena arena, Func<Transform> player)
        {
            m_Arena = arena;
            m_Player = player;
        }

        public bool IsMet
        {
            get
            {
                var player = m_Player?.Invoke();
                return player != null && !m_Arena.Contains(player.position);
            }
        }
    }
}
