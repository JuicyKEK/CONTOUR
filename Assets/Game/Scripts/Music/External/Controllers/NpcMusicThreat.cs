using Game.Scripts.Music.Core;
using Game.Scripts.Music.Data;
using Game.Scripts.NPC.Behaviours.LeopardSeller.Controllers;
using Game.Scripts.NPC.Behaviours.PoolManager.Controllers;
using Game.Scripts.NPC.Runtime.Controllers;
using UnityEngine;

namespace Game.Scripts.Music.Controllers
{
    /// <summary>
    /// Один монстр глазами музыки: какой уровень он сейчас даёт. Обычному монстру хватает его состояния (MusicThreatRulesSO);
    /// тому, у кого за одним состоянием прячется разное, нужен свой наследник.
    /// </summary>
    public class NpcMusicThreat
    {
        private readonly MusicThreatMemory m_Memory = new();

        public NpcController Npc { get; }

        protected NpcMusicThreat(NpcController npc)
        {
            Npc = npc;
        }

        public static NpcMusicThreat Create(NpcController npc)
        {
            if (npc.TryGetComponent<PoolManagerBehaviour>(out var poolManager))
            {
                return new PoolManagerMusicThreat(npc, poolManager);
            }

            if (npc.TryGetComponent<LeopardSellerBehaviour>(out var seller))
            {
                return new SellerMusicThreat(npc, seller);
            }

            return new NpcMusicThreat(npc);
        }

        public MusicLevel Read(MusicThreatRulesSO rules, MusicStateTable states, Vector3 player, float deltaTime)
        {
            if (Npc == null || !Npc.isActiveAndEnabled || !Npc.IsInitialized)
            {
                m_Memory.Reset();
                return MusicLevel.Calm;
            }

            var offset = Npc.BodyPosition - player;
            float distance = new Vector2(offset.x, offset.z).magnitude;
            return m_Memory.Read(GetState(states), IsHarmful(rules), distance, Mathf.Abs(offset.y), rules.Distances, deltaTime);
        }

        /// <summary>Может ли он сейчас навредить игроку.</summary>
        protected virtual bool IsHarmful(MusicThreatRulesSO rules)
        {
            return rules.IsHarmful(Npc);
        }

        protected virtual MusicStateLevel GetState(MusicStateTable states)
        {
            return states.Get(Npc.CurrentState);
        }
    }
}
