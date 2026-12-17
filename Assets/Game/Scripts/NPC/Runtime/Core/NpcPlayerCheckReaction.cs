using Game.Scripts.NPC.Runtime.Interfaces;

namespace Game.Scripts.NPC.Runtime.Core
{
    /// <summary>
    /// Общие решения состояний бота с проверкой игрока (INpcPlayerCheck): что делать, когда бот видит игрока, и как
    /// начать погоню.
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
