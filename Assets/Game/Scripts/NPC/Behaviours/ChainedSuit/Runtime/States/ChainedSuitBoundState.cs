using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Behaviours.ChainedSuit
{
    /// <summary>
    /// Скован за обе руки. Сначала лебёдки тянут его к точке удержания (Hold Point) со скоростью Drag Speed, лицом туда, куда смотрит
    /// точка (Dragged_R - волокут в сторону его правой руки, Dragged_L - левой; клип ускорен в долю Drag Speed / Drag Clip Speed,
    /// переход в него и из него - Drag Fade Seconds). Потом мечется там (Bound_Thrash), никого не трогает. Через Bound Seconds рука,
    /// пойманная раньше, вырывается (Snared, Break_R / Break_L: зажим слетает на Break Release Seconds); на второй он снова на привязи
    /// длиной Leash Length. Шею за это время взяли - на колени.
    /// </summary>
    public sealed class ChainedSuitBoundState : NpcState
    {
        private const float NavMeshSnapDistance = 2f;

        private readonly ChainedSuitMind m_Mind;
        private float m_Left;
        private float m_DragTime;
        private float m_DragSeconds;
        private Vector3 m_DragFrom;
        private Vector3 m_DragTo;
        private Quaternion m_TurnFrom;
        private Quaternion m_TurnTo;
        private string m_DragKey;
        private bool m_IsDragging;
        // Пока идёт свой переход (Drag Fade Seconds), клип не перезапускать: KeepPlaying начал бы общий переход 0,25 с заново.
        private float m_FadeLeft;

        public ChainedSuitBoundState(ChainedSuitMind mind)
        {
            m_Mind = mind;
        }

        public override NpcStateId Id => NpcStateId.Bound;

        /// <summary>Сколько секунд до того, как рука вырвется (для отладки).</summary>
        public float SecondsLeft => m_Left;

        /// <summary>Его ещё тянут к точке удержания.</summary>
        public bool IsDragging => m_IsDragging;

        public override void Enter(NpcBlackboard blackboard)
        {
            var settings = m_Mind.Settings;
            NpcNavigation.Halt(blackboard.Agent);
            m_Left = settings.BoundSeconds;
            m_FadeLeft = 0f;
            m_IsDragging = StartDrag(blackboard);

            if (!m_IsDragging)
            {
                m_Mind.Body.Play(settings.BoundKey);
                blackboard.Controller.LogDebug($"скован за обе руки, рука вырвется через {m_Left:0} с");
            }
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            var settings = m_Mind.Settings;
            var bonds = m_Mind.Bonds;

            if (bonds.IsKneeling)
            {
                return NpcStateId.Kneel;
            }

            if (!bonds.IsBound)
            {
                return NpcStateId.Patrol;
            }

            if (m_IsDragging)
            {
                Drag(blackboard, deltaTime);
                return null;
            }

            m_FadeLeft -= deltaTime;

            if (m_FadeLeft <= 0f)
            {
                m_Mind.Body.KeepPlaying(settings.BoundKey);
            }

            m_Left -= deltaTime;

            if (m_Left > 0f || !bonds.TryGetOldestHand(out var hand))
            {
                return null;
            }

            // Руку отпускает сам рывок (Snared), на кадре, где зажим слетает.
            m_Mind.Jerk = ChainedSuitJerk.BreakFree;
            m_Mind.BreakingHand = hand;
            blackboard.Controller.LogDebug($"вырывает руку {hand}");
            return NpcStateId.Snared;
        }

        private bool StartDrag(NpcBlackboard blackboard)
        {
            var hold = m_Mind.HoldPoint;

            if (hold == null)
            {
                return false;
            }

            var settings = m_Mind.Settings;
            var self = m_Mind.Self;
            var target = hold.position;

            if (blackboard.Agent != null && NavMesh.SamplePosition(target, out var hit, NavMeshSnapDistance, blackboard.Agent.areaMask))
            {
                target = hit.position;
            }

            var way = target - self.position;
            way.y = 0f;
            // Ровно Drag Speed, клип - в долю скорости: на зацепе подошва стоит на полу. Конец - на любом кадре цикла, переход в
            // Bound_Thrash его скрывает (целое число циклов при такой доле получилось бы только на путях, кратных 1,62 м).
            m_DragSeconds = Mathf.Max(0.1f, way.magnitude / settings.DragSpeed);
            float speed = way.magnitude / m_DragSeconds;
            m_DragFrom = self.position;
            m_DragTo = target;
            m_TurnFrom = self.rotation;
            m_TurnTo = Quaternion.Euler(0f, hold.eulerAngles.y, 0f);
            m_DragTime = 0f;
            m_DragKey = Vector3.Dot(way, self.right) >= 0f ? settings.DraggedRightKey : settings.DraggedLeftKey;
            m_Mind.Body.SetFloat(settings.DragSpeedParameter, speed / settings.DragClipSpeed);
            m_Mind.Body.CrossFade(m_DragKey, settings.DragFadeSeconds);
            m_FadeLeft = settings.DragFadeSeconds + 0.05f;
            blackboard.Controller.LogDebug($"скован за обе руки: тянут к точке удержания, {way.magnitude:0.0} м за {m_DragSeconds:0.0} с " +
                                           $"({speed:0.00} м/с, клип x{speed / settings.DragClipSpeed:0.00}, {m_DragKey})");
            return true;
        }

        private void Drag(NpcBlackboard blackboard, float deltaTime)
        {
            var settings = m_Mind.Settings;
            m_DragTime += deltaTime;
            // Ровно: ноги клипа идут с постоянной скоростью.
            float t = Mathf.Clamp01(m_DragTime / m_DragSeconds);
            m_Mind.Body.MoveTo(Vector3.Lerp(m_DragFrom, m_DragTo, t));
            m_Mind.Self.rotation = Quaternion.Slerp(m_TurnFrom, m_TurnTo, Mathf.SmoothStep(0f, 1f, t));
            m_FadeLeft -= deltaTime;

            if (m_FadeLeft <= 0f)
            {
                m_Mind.Body.KeepPlaying(m_DragKey);
            }

            if (m_DragTime < m_DragSeconds)
            {
                return;
            }

            m_IsDragging = false;
            m_Mind.Body.CrossFade(settings.BoundKey, settings.DragFadeSeconds);
            m_FadeLeft = settings.DragFadeSeconds + 0.05f;
            blackboard.Controller.LogDebug($"у точки удержания, рука вырвется через {m_Left:0} с");
        }
    }
}
