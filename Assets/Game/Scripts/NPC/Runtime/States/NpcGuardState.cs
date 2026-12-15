using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.States
{
    /// <summary>
    /// Охрана: бот стоит на месте (агент остановлен), в покое играет 'Idle', раз в случайную паузу делает действие по ключу
    /// анимации/звука (Blackboard.GuardActionKey: ключник звенит ключами, отдаёт честь) и снова стоит. Ключа нет - просто
    /// стоит. Автоматических переходов нет - выход только по внешней команде. Задаётся NpcController.StandGuard (шаг графа
    /// "NPC/Guard"); новая команда охраны состояние не перезапускает - начатое действие доигрывает.
    /// </summary>
    public class NpcGuardState : NpcState
    {
        private bool m_IsActing;
        private bool m_IsIdlePlayed;
        private float m_ActionTimeLeft;

        public override NpcStateId Id => NpcStateId.Guard;

        public override void Enter(NpcBlackboard blackboard)
        {
            // Анимацию включает ближайший Tick: сразу действие или покой, без 'Idle' на один кадр перед действием.
            m_IsActing = false;
            m_IsIdlePlayed = false;
            NpcNavigation.Halt(blackboard.Agent);
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            blackboard.GuardNextActionIn = Mathf.Max(0f, blackboard.GuardNextActionIn - deltaTime);

            if (m_IsActing)
            {
                m_ActionTimeLeft -= deltaTime;

                if (m_ActionTimeLeft > 0f)
                {
                    return null;
                }

                m_IsActing = false;
                m_IsIdlePlayed = false;

                // Срок ещё идёт, только если во время действия пришла новая команда охраны - он от неё, а не от конца действия.
                if (blackboard.GuardNextActionIn <= 0f)
                {
                    blackboard.GuardNextActionIn = Random.Range(blackboard.GuardPauseMin, blackboard.GuardPauseMax);
                }
            }

            if (blackboard.GuardNextActionIn <= 0f && !string.IsNullOrEmpty(blackboard.GuardActionKey))
            {
                m_IsActing = true;
                m_ActionTimeLeft = blackboard.GuardActionDuration;
                blackboard.Controller.PlayAnimationSound(blackboard.GuardActionKey);
            }
            else if (!m_IsIdlePlayed)
            {
                m_IsIdlePlayed = true;
                blackboard.Controller.PlayAnimationSound("Idle");
            }

            return null;
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            NpcNavigation.SetStopped(blackboard.Agent, false);
        }
    }
}
