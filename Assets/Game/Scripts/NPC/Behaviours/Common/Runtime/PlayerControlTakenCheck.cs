using System;
using AZE.AdvancedFirstPerson;
using Game.Scripts.Contracts;
using Game.Scripts.NPC.Runtime.Interfaces;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Common
{
    /// <summary>
    /// У игрока сейчас отнято управление: осмотр предмета, рывок рычага, анимация, окно с курсором. Удержание E сюда не
    /// входит: ходить и смотреть игрок при нём может.
    /// </summary>
    public sealed class PlayerControlTakenCheck : INpcPlayerCheck
    {
        private readonly Func<Transform> m_Player;
        private readonly IItemInspection m_ItemInspection;
        private PlayerMovementStateMachine m_Movement;

        /// <param name="player">Игрок.</param>
        /// <param name="itemInspection">Осмотр предметов; может не быть (null).</param>
        public PlayerControlTakenCheck(Func<Transform> player, IItemInspection itemInspection)
        {
            m_Player = player;
            m_ItemInspection = itemInspection;
        }

        public bool IsMet
        {
            get
            {
                if (m_ItemInspection != null && m_ItemInspection.IsInspecting)
                {
                    return true;
                }

                var movement = Movement;
                return movement != null && (!movement.IsCanMove || movement.IsUseMouse);
            }
        }

        /// <summary>Движение игрока; null - игрока нет.</summary>
        public PlayerMovementStateMachine Movement
        {
            get
            {
                var player = m_Movement == null ? m_Player() : null;

                if (player != null)
                {
                    m_Movement = player.GetComponentInParent<PlayerMovementStateMachine>();

                    if (m_Movement == null)
                    {
                        m_Movement = player.root.GetComponentInChildren<PlayerMovementStateMachine>();
                    }
                }

                return m_Movement;
            }
        }
    }
}
