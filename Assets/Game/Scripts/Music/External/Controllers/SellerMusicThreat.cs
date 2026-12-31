using Game.Scripts.Music.Core;
using Game.Scripts.Music.Data;
using Game.Scripts.NPC.Behaviours.LeopardSeller.Controllers;
using Game.Scripts.NPC.Runtime.Controllers;

namespace Game.Scripts.Music.Controllers
{
    /// <summary>
    /// Продавщица на охоте сначала висит в углу и смотрит: пока она там, погони ещё нет.
    /// </summary>
    public sealed class SellerMusicThreat : NpcMusicThreat
    {
        private readonly LeopardSellerBehaviour m_Behaviour;

        public SellerMusicThreat(NpcController npc, LeopardSellerBehaviour behaviour) : base(npc)
        {
            m_Behaviour = behaviour;
        }

        protected override bool IsHarmful(MusicThreatRulesSO rules)
        {
            return m_Behaviour.IsHunting || base.IsHarmful(rules);
        }

        protected override MusicStateLevel GetState(MusicStateTable states)
        {
            bool isWaiting = m_Behaviour.IsHunting && m_Behaviour.Hunt != null && m_Behaviour.Hunt.IsInCorner;
            return isWaiting ? new MusicStateLevel(Npc.CurrentState, MusicLevel.Near) : base.GetState(states);
        }
    }
}
