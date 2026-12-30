using Game.Scripts.NPC.Runtime.Core;

namespace Game.Scripts.NPC.Behaviours.ChainedSuit
{
    /// <summary>
    /// Скован за шею: на коленях (Kneel_Idle) навсегда, никого не трогает. Капсула ниже, агент выключен - проход к пультовой
    /// свободен. После загрузки с флагом «скован» - сразу здесь.
    /// </summary>
    public sealed class ChainedSuitKneelState : NpcState
    {
        private readonly ChainedSuitMind m_Mind;

        public ChainedSuitKneelState(ChainedSuitMind mind)
        {
            m_Mind = mind;
        }

        public override NpcStateId Id => NpcStateId.Kneel;

        public override void Enter(NpcBlackboard blackboard)
        {
            NpcNavigation.Halt(blackboard.Agent);
            m_Mind.Body.Kneel();
            m_Mind.Body.Play(m_Mind.Settings.KneelKey);
            blackboard.Controller.LogDebug("на коленях");
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            return null;
        }
    }
}
