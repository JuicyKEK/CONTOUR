using Game.Scripts.NPC.Runtime.Interfaces;

namespace Game.Scripts.NPC.Runtime.Core
{
    /// <summary>
    /// Общие решения состояний бота с проверкой игрока (INpcPlayerCheck): что делать, когда бот видит игрока или слышит
    /// его, и как начать погоню.
    /// </summary>
    public static class NpcPlayerCheckReaction
    {
        /// <summary>
        /// Бот видит игрока: проверка пройдена - спокойное поведение (обход - с ближайшей точки), нет - "заметил" (Notice).
        /// Не видит - null.
        /// </summary>
        public static NpcStateId? OnPlayerSeen(NpcBlackboard blackboard, INpcPlayerCheck check)
        {
            if (!blackboard.CanSeePlayer)
            {
                return null;
            }

            if (check != null && check.IsMet)
            {
                blackboard.Controller.PrepareReturnToCalm();
                return blackboard.CalmState;
            }

            return NpcStateId.Notice;
        }

        /// <summary>
        /// Спокойный бот не видит игрока, но услышал его (INpcHearing): идёт на звук (GoToLastSeen), что бы игрок в это
        /// время ни делал, - проверить его он может, только когда увидит. Не слышал (или слуха нет) - null.
        /// </summary>
        public static NpcStateId? OnPlayerHeard(NpcBlackboard blackboard, INpcHearing hearing)
        {
            if (hearing == null || blackboard.IsAggressive || blackboard.CanSeePlayer || !hearing.TryHear(out var place))
            {
                return null;
            }

            blackboard.LastKnownPlayerPosition = place;
            blackboard.HasLastKnownPlayerPosition = true;
            blackboard.Controller.LogDebug("услышал игрока - идёт на звук");
            return NpcStateId.GoToLastSeen;
        }

        /// <summary>
        /// Бот решил напасть: включает агрессию (тип бота - "Ручное переключение"; снимает её тот, кто потерял игрока) и
        /// начинает погоню.
        /// </summary>
        public static NpcStateId StartChase(NpcBlackboard blackboard)
        {
            blackboard.Controller.SetAggressive(true);
            blackboard.Controller.LogDebug("проверку не прошёл - погоня");
            return NpcStateId.Chase;
        }
    }
}
