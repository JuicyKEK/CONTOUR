using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;

namespace Game.Scripts.NPC.External.View
{
    /// <summary>
    /// Отладка бота в окне сцены: конус обзора, где видел игрока, область поиска, цель и подпись над головой.
    /// </summary>
    public static class NpcGizmosView
    {
        private const int ConeSegments = 24;
        private const int CircleSegments = 32;
        private const float LabelHeight = 2.3f;

        /// <param name="blackboard">Null - бот ещё не запущен (сцена не в Play): только конус обзора.</param>
        public static void DrawSelected(NpcController npc, NpcBlackboard blackboard, NpcPerception perception)
        {
            var self = npc.transform;
            var definition = npc.Definition;
            var eye = self.position + Vector3.up * definition.EyeHeight;
            Gizmos.color = npc.CanSeePlayer ? new Color(1f, 0.2f, 0.2f) : new Color(1f, 0.9f, 0.2f);
            DrawViewCone(self, eye, definition.ViewDistance, Mathf.Clamp(definition.ViewHalfAngle, 0f, 180f));

            if (blackboard == null)
            {
                return;
            }

            if (blackboard.HasLastKnownPlayerPosition)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawWireSphere(blackboard.LastKnownPlayerPosition + Vector3.up * 0.1f, 0.3f);
            }

            if (npc.CurrentState == NpcStateId.Search)
            {
                Gizmos.color = new Color(1f, 0.6f, 0f);
                DrawCircle(blackboard.SearchCenter, definition.SearchRadius);
            }

            if (npc.CurrentState == NpcStateId.MoveTo)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawLine(self.position, blackboard.MoveTarget);
                Gizmos.DrawWireSphere(blackboard.MoveTarget, 0.25f);
            }

            if (perception != null && npc.CanSeePlayer)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawLine(perception.LastEyePosition, perception.LastTargetPosition);
            }
        }

#if UNITY_EDITOR
        public static void DrawLabel(NpcController npc, bool hasAnger)
        {
            string label = $"{npc.name}\n{npc.CurrentState}" +
                           (npc.IsHunting ? " (сюжетная погоня)" : string.Empty) +
                           (npc.IsRelentless ? " (не сбрасывается)" : string.Empty) +
                           (npc.IsAggressive ? " · агрессивен" : string.Empty) +
                           (hasAnger ? $"\nзлость {npc.Anger:P0}" : string.Empty);
            UnityEditor.Handles.Label(npc.transform.position + Vector3.up * LabelHeight, label);
        }
#endif

        private static void DrawViewCone(Transform self, Vector3 eye, float distance, float halfAngle)
        {
            var previous = eye + Quaternion.Euler(0f, -halfAngle, 0f) * self.forward * distance;
            Gizmos.DrawLine(eye, previous);

            for (int i = 1; i <= ConeSegments; i++)
            {
                float angle = Mathf.Lerp(-halfAngle, halfAngle, i / (float)ConeSegments);
                var next = eye + Quaternion.Euler(0f, angle, 0f) * self.forward * distance;
                Gizmos.DrawLine(previous, next);
                previous = next;
            }

            Gizmos.DrawLine(eye, previous);
        }

        private static void DrawCircle(Vector3 center, float radius)
        {
            var previous = center + new Vector3(radius, 0.1f, 0f);

            for (int i = 1; i <= CircleSegments; i++)
            {
                float angle = i * Mathf.PI * 2f / CircleSegments;
                var next = center + new Vector3(Mathf.Cos(angle) * radius, 0.1f, Mathf.Sin(angle) * radius);
                Gizmos.DrawLine(previous, next);
                previous = next;
            }
        }
    }
}
