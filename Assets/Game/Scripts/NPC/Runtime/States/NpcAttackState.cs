using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Data;

namespace Game.Scripts.NPC.Runtime.States
{
    /// <summary>
    /// Атака: бот останавливается, поворачивается к игроку и играет "Attack".
    ///  - Убийство (NpcTypeDefinitionSO.AttackKind): бот хватает игрока сразу, как подошёл на расстояние удара -
    ///    убежать нельзя; дальше NpcController: управление у игрока отбирается, поедание, затемнение, загрузка.
    ///  - Удар: через AttackHitDelay (замах) удар попадает, если игрок всё ещё рядом; отбежал - промах, погоня дальше.
    ///    После удара бот по AfterHit стоит и ждёт команды, возвращается к спокойному поведению или гонится дальше.
    ///    С галочкой бота "схватить перед ударом" игрок схвачен с начала замаха, как при убийстве, и удар попадает.
    ///    С галочкой типа "удар глазами игрока" схваченный игрок видит удар, как на витрине (NpcPlayerHit).
    /// </summary>
    public class NpcAttackState : NpcState
    {
        private const float FaceDegreesPerSecond = 540f;
        private const float ReachTolerance = 0.6f;

        private float m_Time;
        private bool m_IsResolved;
        private bool m_IsLanded;
        private bool m_HasCapturedPlayer;

        public override NpcStateId Id => NpcStateId.Attack;

        public override void Enter(NpcBlackboard blackboard)
        {
            m_Time = 0f;
            m_IsResolved = false;
            m_IsLanded = false;
            NpcNavigation.Halt(blackboard.Agent);
            blackboard.Controller.PlayAnimationSound("Attack");
            m_HasCapturedPlayer = blackboard.Controller.TryCapturePlayerOnHit();
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            var definition = blackboard.Definition;

            // Убийство - хватает сразу: игрок уже на расстоянии удара (поэтому погоня и перешла в атаку).
            if (definition.AttackKind == NpcAttackKind.Kill && !m_IsResolved)
            {
                m_IsResolved = true;

                if (blackboard.DistanceToPlayer <= definition.CatchDistance + ReachTolerance && !blackboard.Controller.IsPlayerCaptured)
                {
                    m_IsLanded = true;
                    // Бот переходит к поеданию (Perform 'Kill') прямо отсюда.
                    blackboard.Controller.ApplyAttack();
                    return null;
                }

                return NpcStateId.Chase;
            }

            m_Time += deltaTime;

            // Удар глазами игрока: бота к игроку уже повернул сам удар, а вид игрока - в скелете бота.
            if (blackboard.PlayerTransform != null && !m_IsLanded && !blackboard.Controller.IsHittingFromPlayerEyes)
            {
                NpcNavigation.FaceTowards(blackboard.Self, blackboard.PlayerTransform.position, FaceDegreesPerSecond, deltaTime);
            }

            if (!m_IsResolved && m_Time >= definition.AttackHitDelay)
            {
                m_IsResolved = true;
                bool isInReach = blackboard.DistanceToPlayer <= definition.CatchDistance + ReachTolerance;
                bool knowsWherePlayerIs = blackboard.CanSeePlayer || blackboard.IsHunting;

                // Схваченный игрок не убежит - удар попадает.
                if (m_HasCapturedPlayer || isInReach && knowsWherePlayerIs)
                {
                    m_IsLanded = true;
                    blackboard.Controller.ApplyAttack();
                }
                else
                {
                    blackboard.Controller.LogDebug("промах - игрок отбежал");
                }
            }

            if (m_Time < definition.AttackDuration)
            {
                return null;
            }

            blackboard.AttackCooldownTimer = definition.AttackCooldown;

            if (!m_IsLanded)
            {
                return NpcStateId.Chase;
            }

            if (definition.AttackKind == NpcAttackKind.Kill)
            {
                return NpcStateId.Idle;
            }

            switch (definition.AfterHit)
            {
                case NpcAfterHitBehaviour.ReturnToCalm:
                    blackboard.Controller.PrepareReturnToCalm();
                    return blackboard.CalmState;

                case NpcAfterHitBehaviour.KeepChasing:
                    return NpcStateId.Chase;

                default:
                    return NpcStateId.Idle;
            }
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            NpcNavigation.SetStopped(blackboard.Agent, false);

            // Бота перебили до удара - схваченного в начале удара игрока отпускаем.
            if (m_HasCapturedPlayer && !m_IsLanded)
            {
                blackboard.Controller.ReleaseCapturedPlayer();
            }

            m_HasCapturedPlayer = false;
        }
    }
}
