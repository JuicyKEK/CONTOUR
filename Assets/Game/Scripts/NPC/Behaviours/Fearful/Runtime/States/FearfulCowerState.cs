using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Fearful
{
    /// <summary>
    /// Бежать некуда (все выходы ближе к игроку или мимо него), и он видит игрока (слова владельца: «она садиться и
    /// начинает трястись»): добегает до ближайшего угла, где забиваются (Cower Search Distance по пути, путь не мимо
    /// игрока), садится в него спиной и трясётся (ключ Cower). Такого угла рядом нет - садится, где стоит, лицом к игроку.
    /// Сидит - его можно разорвать (IsSeated). Встаёт, только если игрок не преследует его Relocate Seconds: крадётся к
    /// самому дальнему углу, откуда игрока видно (Sneak).
    /// </summary>
    public class FearfulCowerState : NpcState
    {
        private enum Phase
        {
            Running,
            Turning,
            Seated
        }

        private readonly FearfulContext m_Context;
        private readonly NearestCornerPicker m_Picker;
        private INpcCorner m_Corner;
        private Phase m_Phase;

        public FearfulCowerState(FearfulContext context)
        {
            m_Context = context;
            m_Picker = new NearestCornerPicker(NpcCornerKind.Cower, context.Settings.CowerSearchDistance);
        }

        public override NpcStateId Id => NpcStateId.Cower;

        public override void Enter(NpcBlackboard blackboard)
        {
            m_Context.IsSeated = false;
            m_Corner = m_Picker.Pick(m_Context.CreateQuery(blackboard));

            if (m_Corner != null && CornerPaths.TryGetApproach(blackboard.Agent, m_Corner, out var approach)
                                 && NpcNavigation.TrySetDestination(blackboard.Agent, approach))
            {
                m_Phase = Phase.Running;
                NpcNavigation.SetSpeed(blackboard.Agent, m_Context.Settings.FleeSpeed);
                NpcNavigation.SetStopped(blackboard.Agent, false);
                return;
            }

            m_Corner = null;
            m_Phase = Phase.Turning;
            NpcNavigation.Halt(blackboard.Agent);
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            if (m_Context.IsTorn)
            {
                return null;
            }

            switch (m_Phase)
            {
                case Phase.Running:
                    FearfulMoves.HandleDoorAhead(blackboard, true);

                    if (!blackboard.Agent.pathPending && FearfulMoves.HasArrived(blackboard))
                    {
                        NpcNavigation.Halt(blackboard.Agent);
                        blackboard.Controller.SetPose(m_Corner.Pose);
                        m_Context.CurrentCorner = m_Corner;
                        SitDown(blackboard);
                    }

                    return null;

                case Phase.Turning:
                    if (FearfulMoves.FacePlayer(blackboard, deltaTime))
                    {
                        SitDown(blackboard);
                    }

                    return null;

                default:
                    return m_Context.TryPickRelocation(blackboard) ? NpcStateId.Sneak : null;
            }
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            m_Context.IsSeated = false;
            NpcNavigation.SetStopped(blackboard.Agent, false);
        }

        private void SitDown(NpcBlackboard blackboard)
        {
            m_Phase = Phase.Seated;
            m_Context.IsSeated = true;
            m_Context.Senses.ResetNotChased();
            blackboard.Controller.PlayAnimationSound(m_Context.Settings.CowerKey);
            blackboard.Controller.LogDebug(m_Corner != null ? "забилась в угол, трясётся" : "села, где стоит, трясётся");
        }
    }
}
