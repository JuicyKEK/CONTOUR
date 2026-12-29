using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.States;

namespace Game.Scripts.NPC.Behaviours.CrabShell
{
    /// <summary>
    /// Погоня CrabShell - штатная (скорость погони типа бота, догнал - убийство). Игрок в шкафу не виден. Потерял из виду - бежит,
    /// где видел последним (GoToLastSeen), а не в штатный поиск. Игрок ушёл из его места - за ним не идёт: осматривается и идёт
    /// ложиться.
    /// </summary>
    public sealed class CrabShellChaseState : NpcChaseState
    {
        private readonly CrabShellSenses m_Senses;
        private readonly CrabShellSettingsSO m_Settings;

        public CrabShellChaseState(CrabShellSenses senses, CrabShellSettingsSO settings)
        {
            m_Senses = senses;
            m_Settings = settings;
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            m_Senses.Begin(blackboard);
            NpcStateId? next;

            if (!blackboard.IsHunting && m_Senses.IsPlayerOutside(blackboard))
            {
                blackboard.Controller.LogDebug("игрок ушёл из его места - не идёт за ним");
                next = CrabShellLoss.GiveUp(blackboard, m_Settings);
            }
            else
            {
                next = base.Tick(blackboard, deltaTime);
            }

            m_Senses.End(blackboard);
            return next == NpcStateId.Search ? NpcStateId.GoToLastSeen : next;
        }
    }
}
