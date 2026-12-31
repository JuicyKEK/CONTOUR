using Game.Scripts.Music.Core;
using Game.Scripts.Music.Data;
using Game.Scripts.NPC.Behaviours.PoolManager;
using Game.Scripts.NPC.Behaviours.PoolManager.Controllers;
using Game.Scripts.NPC.Runtime.Controllers;

namespace Game.Scripts.Music.Controllers
{
    /// <summary>
    /// Управляющий бассейном в воде всегда в одном состоянии (Patrol): что он делает, видно по шагу плавания. На суше - как все,
    /// а запертый в сауне - просто враг рядом.
    /// </summary>
    public sealed class PoolManagerMusicThreat : NpcMusicThreat
    {
        private readonly PoolManagerBehaviour m_Behaviour;

        public PoolManagerMusicThreat(NpcController npc, PoolManagerBehaviour behaviour) : base(npc)
        {
            m_Behaviour = behaviour;
        }

        protected override MusicStateLevel GetState(MusicStateTable states)
        {
            var mind = m_Behaviour.Mind;

            if (mind == null)
            {
                return base.GetState(states);
            }

            if (mind.Phase == PoolManagerPhase.Water)
            {
                return new MusicStateLevel(Npc.CurrentState, GetSwimLevel(mind.Swim.Current));
            }

            return mind.IsTrapped ? new MusicStateLevel(Npc.CurrentState, MusicLevel.Near) : base.GetState(states);
        }

        private static MusicLevel GetSwimLevel(PoolManagerSwim.Step step)
        {
            switch (step)
            {
                case PoolManagerSwim.Step.Strike:
                case PoolManagerSwim.Step.DeepGrab:
                    return MusicLevel.Chase;

                case PoolManagerSwim.Step.ToSound:
                case PoolManagerSwim.Step.Watch:
                    return MusicLevel.Search;

                default:
                    return MusicLevel.Near;
            }
        }
    }
}
