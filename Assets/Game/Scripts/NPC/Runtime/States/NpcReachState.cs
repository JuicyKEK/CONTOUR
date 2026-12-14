using Game.Scripts.NPC.Runtime.Core;

namespace Game.Scripts.NPC.Runtime.States
{
    /// <summary>
    /// Агрессия не вставая (NpcTypeDefinitionSO.SeatedAggression, монстр в ванне): шкала злости заполнилась - бот не встаёт
    /// и не гонится, а сидя в позе на точке тянет руки (ключ анимации/звука ReachKey; клип держит последний кадр) в сторону
    /// игрока: верх тела (MonsterReachAim) и голова (MonsterHeadLook) следят за ним.
    ///  - Пока видит игрока - тянет. Руки уже вытянуты (ReachGrabFrom) и игрок подошёл к ним
    ///    (<see cref="Controllers.NpcController.IsPlayerInReach"/>) - убийство на месте
    ///    (<see cref="Controllers.NpcController.KillInReach"/>): бот не двигается, игрока подтягивает к нему.
    ///  - Потерял из виду (или игрок опустил шкалу ниже порога шипения) - опускает руки (ReachReturnKey,
    ///    ReachReturnDuration секунд) и возвращается к своим делам с действия ReachReturnActionKey; шкала злости - как после
    ///    погони (KeepAngerAfterChase).
    /// </summary>
    public class NpcReachState : NpcState
    {
        // Столько секунд подряд не видит игрока - опускает руки (на краю обзора руки не дёргаются туда-сюда).
        private const float LoseSightSeconds = 0.5f;

        private float m_Time;
        private float m_ReturnTime;
        private bool m_IsReturning;

        public override NpcStateId Id => NpcStateId.Reach;

        public override void Enter(NpcBlackboard blackboard)
        {
            m_Time = 0f;
            m_ReturnTime = 0f;
            m_IsReturning = false;
            NpcNavigation.Halt(blackboard.Agent);
            blackboard.Controller.PlayAnimationSound(blackboard.Definition.ReachKey);
            blackboard.Controller.TrackReachAim();
            blackboard.Controller.LogDebug("шкала злости полна - тянет руки, не вставая");
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            var definition = blackboard.Definition;
            var controller = blackboard.Controller;

            if (m_IsReturning)
            {
                m_ReturnTime += deltaTime;

                if (m_ReturnTime < definition.ReachReturnDuration)
                {
                    return null;
                }

                blackboard.NextRoutineActionKey = definition.ReachReturnActionKey;
                controller.PrepareReturnToCalm();
                return blackboard.CalmState;
            }

            m_Time += deltaTime;
            bool isAngry = blackboard.IsThreatening || blackboard.IsAggressive;

            if (isAngry && m_Time >= definition.ReachGrabFrom && controller.IsPlayerInReach())
            {
                controller.KillInReach();
                return null;
            }

            if (!isAngry || blackboard.TimeSincePlayerLastSeen >= LoseSightSeconds)
            {
                m_IsReturning = true;
                controller.PlayAnimationSound(definition.ReachReturnKey);
                controller.ReleaseReachAim(definition.ReachReturnDuration);
                controller.LogDebug(isAngry
                    ? "потерял игрока из виду - опускает руки"
                    : $"успокоился (злость {controller.Anger:P0}) - опускает руки");
            }

            return null;
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            blackboard.Controller.ReleaseReachAim();
            NpcNavigation.SetStopped(blackboard.Agent, false);
        }
    }
}
