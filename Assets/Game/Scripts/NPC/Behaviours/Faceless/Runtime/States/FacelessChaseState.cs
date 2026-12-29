using System;
using Game.Scripts.NPC.Behaviours.Common;
using Game.Scripts.NPC.Runtime.Core;

namespace Game.Scripts.NPC.Behaviours.Faceless
{
    /// <summary>
    /// Погоня разозлённого Faceless: потерял игрока из виду на Lose Sight Seconds - возвращается на место (NpcShortChaseState).
    /// Накопленный взгляд после погони забыт.
    /// </summary>
    public class FacelessChaseState : NpcShortChaseState
    {
        private readonly FacelessGaze m_Gaze;
        private readonly FacelessHome m_Home;

        public FacelessChaseState(FacelessGaze gaze, FacelessHome home, FacelessGazeSettingsSO settings, Func<bool> isPlayerHidden)
            : base(settings.LoseSightSeconds, isPlayerHidden)
        {
            m_Gaze = gaze;
            m_Home = home;
        }

        public override void Enter(NpcBlackboard blackboard)
        {
            m_Home.Leave();
            base.Enter(blackboard);
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            m_Gaze.Reset();
            base.Exit(blackboard);
        }
    }
}
