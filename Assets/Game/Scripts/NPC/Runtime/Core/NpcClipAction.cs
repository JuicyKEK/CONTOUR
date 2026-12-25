using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Scripts.NPC.Runtime.Controllers;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Runtime.Core
{
    /// <summary>
    /// Анимация, которую бот играет по команде от начала до конца (выбить или захлопнуть дверь, бросок, убийство): начать её
    /// с первого кадра, дождаться её момента, узнать, не перебила ли её другая команда, и встать туда, где она оставила бота.
    /// Действие узнают по его номеру (NpcController.ActionSerial).
    /// </summary>
    public sealed class NpcClipAction
    {
        private readonly NpcController m_Npc;
        private readonly NpcStateMachine m_StateMachine;
        private readonly NpcAnimatorDriver m_AnimatorDriver;
        private readonly NpcPose m_Pose;
        private readonly Animator m_Animator;

        public NpcClipAction(NpcController npc, NpcStateMachine stateMachine, NpcAnimatorDriver animatorDriver, NpcPose pose,
            Animator animator)
        {
            m_Npc = npc;
            m_StateMachine = stateMachine;
            m_AnimatorDriver = animatorDriver;
            m_Pose = pose;
            m_Animator = animator;
        }

        /// <summary>Действие с этим номером перебила другая команда (новое действие или другое состояние).</summary>
        public bool IsInterrupted(int serial)
        {
            return m_Npc.ActionSerial != serial || m_Npc.CurrentState != NpcStateId.Perform;
        }

        /// <summary>
        /// Время анимации (с от её начала): пока аниматор в её состоянии - по нему (затемнение и дверь идут ровно с картинкой,
        /// даже если кадр подвис); до входа в состояние и после выхода из него - по часам с этого момента.
        /// </summary>
        public Func<float> StartTimer(string animatorState)
        {
            float startTime = Time.time;

            return () =>
            {
                if (m_Animator != null)
                {
                    var info = m_Animator.GetCurrentAnimatorStateInfo(0);

                    if (info.IsName(animatorState))
                    {
                        return info.normalizedTime * info.length;
                    }
                }

                return Time.time - startTime;
            };
        }

        /// <summary>
        /// Ждать, пока анимация дойдёт до time секунд. Действие перебили - ожидание кончается сразу (<see cref="IsInterrupted"/>).
        /// </summary>
        public UniTask WaitAsync(int serial, Func<float> timer, float time, CancellationToken token)
        {
            return UniTask.WaitUntil(() => IsInterrupted(serial) || timer() >= time, cancellationToken: token);
        }

        /// <summary>
        /// Анимация с первого кадра и без перехода, как на витрине. Аниматор сразу встаёт в её кадр 0
        /// (Animator.Update(0)) - кость глаз игрока уже в позе начала анимации.
        /// </summary>
        public void PlayFromStart(string animatorState)
        {
            var animator = m_AnimatorDriver.Animator;

            if (animator == null || !animator.isActiveAndEnabled)
            {
                return;
            }

            animator.Play(animatorState, 0, 0f);
            animator.Update(0f);
        }

        /// <summary>То же - если такое состояние есть в аниматоре; нет - бот стоит без анимации (с предупреждением).</summary>
        public void PlayFromStartIfExists(string animatorState)
        {
            var animator = m_AnimatorDriver.Animator;

            if (animator != null && animator.HasState(0, Animator.StringToHash(animatorState)))
            {
                PlayFromStart(animatorState);
            }
            else
            {
                Debug.LogWarning($"[NPC] {m_Npc.name}: в аниматоре нет состояния '{animatorState}' - бот стоит без этой анимации.", m_Npc);
            }
        }

        /// <summary>Аниматор сейчас играет эту анимацию.</summary>
        public bool IsPlaying(string animatorState)
        {
            var animator = m_AnimatorDriver.Animator;
            return animator != null && animator.isActiveAndEnabled && animator.GetCurrentAnimatorStateInfo(0).IsName(animatorState);
        }

        /// <summary>
        /// Анимация, в которой бот сам уходит вперёд (выбить дверь, бросок), кончилась: бот сразу встаёт туда, где его
        /// оставила анимация, аниматор - в exitState без перехода (иначе тело на миг уехало бы дальше), агент снова водит
        /// бота. Дальше бот стоит (Idle) и ждёт команды.
        /// </summary>
        public void Finish(Vector2 endOffset, string exitState)
        {
            var self = m_Npc.transform;
            var agent = m_Npc.Agent;
            var rotation = self.rotation;
            var end = self.position + rotation * new Vector3(endOffset.x, 0f, endOffset.y);

            if (agent != null)
            {
                var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };

                if (NavMesh.SamplePosition(end, out var hit, 1f, filter))
                {
                    end = hit.position;
                }
            }

            m_Pose.Drop();

            if (agent != null && agent.isActiveAndEnabled)
            {
                agent.updatePosition = true;
                agent.updateRotation = true;
                agent.Warp(end);
            }

            self.SetPositionAndRotation(end, rotation);
            m_Npc.NotifyActionFinished();
            m_StateMachine.ChangeState(NpcStateId.Idle);
            EnterExitState(exitState);
        }

        private void EnterExitState(string exitState)
        {
            var animator = m_AnimatorDriver.Animator;

            if (!string.IsNullOrEmpty(exitState) && animator != null && animator.isActiveAndEnabled &&
                animator.HasState(0, Animator.StringToHash(exitState)))
            {
                animator.Play(exitState, 0, 0f);
                animator.Update(0f);
            }
        }
    }
}
