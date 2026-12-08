using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using GBS.Steps;
using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Core;
using GBS;
using UnityEngine;

namespace Game.Scripts.NPC.Story
{
    /// <summary>
    /// Бот стоит и осматривается: поворачивается корпусом влево-вправо. Конец - условие "NPC/Action Finished".
    /// </summary>
    [Serializable, GBSMenu("NPC/Look Around")]
    public class NpcLookAround : GBSAction
    {
        [Tooltip("Сколько секунд осматривается.")]
        [SerializeField, Min(0f)] private float m_Seconds = 10f;
        [Tooltip("На сколько градусов поворачивается влево и вправо.")]
        [SerializeField, Range(0f, 180f)] private float m_Angle = 60f;
        [Tooltip("За сколько секунд поворачивается влево, вправо и обратно.")]
        [SerializeField, Min(0.5f)] private float m_Period = 5f;
        [Tooltip("Ключ анимации/звука из профиля бота, с которым он стоит (например 'Idle').")]
        [SerializeField] private string m_ActionKey = "Idle";
        [Tooltip("Что бот делает после осмотра.")]
        [SerializeField] private NpcStateId m_NextState = NpcStateId.Idle;

        public NpcLookAround()
        {
        }

        public NpcLookAround(float seconds, float angle, float period, string actionKey, NpcStateId nextState = NpcStateId.Idle)
        {
            m_Seconds = seconds;
            m_Angle = angle;
            m_Period = period;
            m_ActionKey = actionKey;
            m_NextState = nextState;
        }

        public override UniTask ExecuteAsync(StoryContext context, CancellationToken token)
        {
            NpcGraphStep.GetOwner(context, "NPC/Look Around")?.Npc.LookAround(m_Seconds, m_Angle, m_Period, m_ActionKey, m_NextState);
            return UniTask.CompletedTask;
        }
    }

    /// <summary>
    /// Бот не видит игрока уже столько секунд подряд (например потерял его за баррикадой).
    /// </summary>
    [Serializable, GBSMenu("NPC/Not Sees Player")]
    public class NpcNotSeesPlayer : NpcGraphCondition
    {
        [Tooltip("Сколько секунд подряд бот не должен видеть игрока. 0 - не видит сейчас.")]
        [SerializeField, Min(0f)] private float m_ForSeconds = 1f;

        public NpcNotSeesPlayer()
        {
        }

        public NpcNotSeesPlayer(float forSeconds)
        {
            m_ForSeconds = forSeconds;
        }

        protected override string StepName => "NPC/Not Sees Player";

        protected override Func<bool> CreatePredicate(NpcGraphRunner owner, NpcController npc, NpcGraphRunner.Snapshot onNodeEnter)
        {
            return () => !npc.CanSeePlayer && npc.TimeSincePlayerSeen >= m_ForSeconds;
        }
    }
}
