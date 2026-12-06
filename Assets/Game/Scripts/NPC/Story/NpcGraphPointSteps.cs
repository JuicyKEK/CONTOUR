using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using GBS.Steps;
using Game.Scripts.NPC.Runtime.Controllers;
using GBS;
using UnityEngine;

namespace Game.Scripts.NPC.Story
{
    /// <summary>
    /// Мгновенно переставить бота в точку графа (например после загрузки сохранения монстр сразу стоит у двери).
    /// </summary>
    [Serializable, GBSMenu("NPC/Teleport To Point")]
    public class NpcTeleportToPoint : GBSAction
    {
        [Tooltip("Ключ точки из списка точек NpcGraphRunner бота.")]
        [SerializeField] private string m_PointKey;
        [Tooltip("Повернуться так же, как повёрнута точка.")]
        [SerializeField] private bool m_FacePointRotation = true;

        public NpcTeleportToPoint()
        {
        }

        public NpcTeleportToPoint(string pointKey, bool facePointRotation = true)
        {
            m_PointKey = pointKey;
            m_FacePointRotation = facePointRotation;
        }

        public override UniTask ExecuteAsync(StoryContext context, CancellationToken token)
        {
            var owner = NpcGraphStep.GetOwner(context, "NPC/Teleport To Point");

            if (owner == null)
            {
                return UniTask.CompletedTask;
            }

            if (!owner.TryGetPoint(m_PointKey, out var point))
            {
                Debug.LogWarning($"[NPC] {owner.Npc.name}: в NpcGraphRunner нет точки '{m_PointKey}'.", owner);
                return UniTask.CompletedTask;
            }

            var npc = owner.Npc;
            npc.Teleport(point.position, m_FacePointRotation ? point.rotation : npc.transform.rotation);
            return UniTask.CompletedTask;
        }
    }

    /// <summary>
    /// Бот оказался рядом с точкой графа - всё равно как (погоня, обход, по команде).
    /// </summary>
    [Serializable, GBSMenu("NPC/Near Point")]
    public class NpcNearPoint : NpcGraphCondition
    {
        [Tooltip("Ключ точки из списка точек NpcGraphRunner бота.")]
        [SerializeField] private string m_PointKey;
        [Tooltip("Ближе этого расстояния (м) бот считается рядом с точкой.")]
        [SerializeField, Min(0f)] private float m_Distance = 1.5f;

        public NpcNearPoint()
        {
        }

        public NpcNearPoint(string pointKey, float distance)
        {
            m_PointKey = pointKey;
            m_Distance = distance;
        }

        protected override string StepName => "NPC/Near Point";

        protected override Func<bool> CreatePredicate(NpcGraphRunner owner, NpcController npc, NpcGraphRunner.Snapshot onNodeEnter)
        {
            if (!owner.TryGetPoint(m_PointKey, out var point))
            {
                Debug.LogWarning($"[NPC] {npc.name}: в NpcGraphRunner нет точки '{m_PointKey}' - условие 'NPC/Near Point' не сработает.", owner);
                return () => false;
            }

            float sqrDistance = m_Distance * m_Distance;
            return () => (npc.transform.position - point.position).sqrMagnitude <= sqrDistance;
        }
    }
}
