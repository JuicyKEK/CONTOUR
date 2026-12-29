using Game.Scripts.NPC.Runtime.Core;

namespace Game.Scripts.NPC.Behaviours.CrabShell
{
    /// <summary>Потерял игрока: осматривается на месте (Look Around) и идёт ложиться (Patrol).</summary>
    public static class CrabShellLoss
    {
        /// <returns>null: осмотр уже сменил состояние.</returns>
        public static NpcStateId? GiveUp(NpcBlackboard blackboard, CrabShellSettingsSO settings)
        {
            blackboard.Controller.PrepareReturnToCalm();

            if (settings.LookAroundSeconds <= 0f)
            {
                return NpcStateId.Patrol;
            }

            blackboard.Controller.LookAround(settings.LookAroundSeconds, settings.LookAroundAngle, settings.LookAroundPeriod,
                settings.LookAroundKey, NpcStateId.Patrol);
            return null;
        }
    }
}
