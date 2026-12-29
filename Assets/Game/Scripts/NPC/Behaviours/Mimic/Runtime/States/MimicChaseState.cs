using System;
using Game.Scripts.NPC.Behaviours.Common;
using Game.Scripts.NPC.Runtime.Core;

namespace Game.Scripts.NPC.Behaviours.Mimic
{
    /// <summary>
    /// Погоня разозлённого мимика - только по своему залу: игрок вышел из зала или пропал из виду - успокаивается.
    /// </summary>
    public class MimicChaseState : NpcShortChaseState
    {
        private readonly MimicAnger m_Anger;
        private readonly MimicHall m_Hall;
        private readonly MimicAnimations m_Animations;

        public MimicChaseState(MimicAnger anger, MimicHall hall, MimicSettingsSO settings, MimicAnimations animations,
            Func<bool> isPlayerHidden)
            : base(settings.LoseSightSeconds, isPlayerHidden)
        {
            m_Anger = anger;
            m_Hall = hall;
            m_Animations = animations;
        }

        public override void Enter(NpcBlackboard blackboard)
        {
            base.Enter(blackboard);
            m_Animations.Run();
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            m_Anger.Reset();
            base.Exit(blackboard);
        }

        protected override bool IsOutOfReach(NpcBlackboard blackboard)
        {
            return blackboard.PlayerTransform == null || !m_Hall.Contains(blackboard.PlayerTransform.position);
        }
    }
}
