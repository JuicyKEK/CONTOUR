using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Data;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Runtime.Core
{
    /// <summary>
    /// Проход бота через дверной проём своей анимацией (NpcDoorway + NpcAnimationProfileSO, "Проход в дверной проём").
    /// Когда путь агента пересекает открытый проём и до проёма осталось StartDistance клипа, бот перестаёт идти по
    /// NavMesh: его ведут прямо через проём по кривой клипа (Progress: доля пути от доли времени), выравнивая по
    /// центру проёма, а аниматор играет клип прохода (шагом или бегом - по заданной скорости агента). После клипа агент снова ставится
    /// на NavMesh и продолжает свой путь. Пока бот в проёме, состояние поведения не тикает.
    /// </summary>
    public sealed class NpcDoorwayTraversal
    {
        private const float SearchRadius = 3.5f;
        private const float MinSpeed = 0.15f;
        // Проёмы этажей стоят точно друг над другом (этаж - около 4 м): проём не ближе этого по высоте (м) - на другом этаже.
        private const float SameFloorHeight = 1.5f;
        private const float AlignSeconds = 0.3f;
        // Run -> doorway clip blend: the pass often starts right at the door, and a long blend keeps the run pose in the opening.
        private const float AnimatorFadeSeconds = 0.1f;

        private NpcDoorway m_Doorway;
        private NpcDoorwayClip m_Clip;
        private float m_Time;
        private float m_StartTime;
        private int m_BeginFrame;
        private Vector3 m_Dir;
        private Vector3 m_Right;
        private float m_Lateral0;
        private float m_Y;
        private Quaternion m_Rotation0;
        private Vector3 m_Destination;
        private float m_MaxAlong; // how far past the plane the clip may carry the body straight (room ahead)

        public bool IsActive { get; private set; }

        /// <summary>Сейчас идёт проход беговым клипом (NpcDoorwayClip.Run).</summary>
        public bool IsRunClip => IsActive && m_Clip.Run;

        /// <summary>
        /// Начать проход, если бот идёт через проём и его профиль умеет проходить проёмы. true - проход начался.
        /// </summary>
        public bool TryStart(NpcBlackboard blackboard, NpcAnimationProfileSO profile, NpcAnimatorDriver animator)
        {
            var agent = blackboard.Agent;

            if (profile == null || !profile.HasDoorwayClips || !NpcNavigation.IsReady(agent) || !agent.hasPath ||
                agent.isStopped || blackboard.Controller.IsPosed)
            {
                return false;
            }

            var velocity = agent.velocity;
            velocity.y = 0f;
            float speed = velocity.magnitude;

            if (speed < MinSpeed)
            {
                return false;
            }

            var definition = blackboard.Definition;
            // Шагом или бегом - по заданной скорости агента (патруль/погоня), не по мгновенной: на развороте она падает.
            bool run = agent.speed >= (definition.PatrolSpeed + definition.ChaseSpeed) * 0.5f;

            if (!profile.TryGetDoorwayClip(run, out var clip))
            {
                return false;
            }

            var position = blackboard.Self.position;

            foreach (var doorway in NpcDoorway.All)
            {
                var rel = doorway.Centre - position;

                // Иначе открытая дверь этажом выше или ниже провела бы бота сквозь запертую на его этаже.
                if (Mathf.Abs(rel.y) >= SameFloorHeight)
                {
                    continue;
                }

                rel.y = 0f;

                if (rel.sqrMagnitude > SearchRadius * SearchRadius || !doorway.IsPassable)
                {
                    continue;
                }

                var n = doorway.Normal;
                float dn = Vector3.Dot(position - doorway.Centre, n);       // how far in front of the plane (signed)
                var dir = dn > 0f ? -n : n;                                  // across, toward the other side
                float distance = Mathf.Abs(dn);
                var right = Vector3.Cross(Vector3.up, dir);
                float lateral = Vector3.Dot(position - doorway.Centre, right);

                if (distance > clip.StartDistance + 0.05f || distance < 0.15f || Mathf.Abs(lateral) > doorway.Width / 2f ||
                    Vector3.Dot(velocity, dir) < MinSpeed * 0.5f || !PathCrosses(agent, doorway, n))
                {
                    continue;
                }

                Begin(blackboard, animator, doorway, clip, dir, right, lateral, distance);
                return true;
            }

            return false;
        }

        public void Tick(NpcBlackboard blackboard, float deltaTime)
        {
            if (!IsActive)
            {
                return;
            }

            // In the frame the pass began the animator shows the clip at m_StartTime (the cross-fade does not advance it yet).
            if (Time.frameCount != m_BeginFrame)
            {
                m_Time += deltaTime;
            }

            float u = m_Clip.Duration > 0f ? Mathf.Clamp01(m_Time / m_Clip.Duration) : 1f;
            float along = m_Clip.Travel * Progress(u) - m_Clip.StartDistance;   // metres past the plane
            // No room for the whole clip (NavMesh edge, the next doorway): the straight carry stops at m_MaxAlong.
            bool cut = m_MaxAlong < m_Clip.Travel - m_Clip.StartDistance - 0.001f && along >= m_MaxAlong;
            along = Mathf.Min(along, m_MaxAlong);
            float align = Mathf.SmoothStep(0f, 1f, (m_Time - m_StartTime) / AlignSeconds);
            var position = m_Doorway.Centre + m_Dir * along + m_Right * (m_Lateral0 * (1f - align));
            position.y = m_Y;
            var self = blackboard.Self;
            self.SetPositionAndRotation(position, Quaternion.Slerp(m_Rotation0, Quaternion.LookRotation(m_Dir), align));

            if (cut)
            {
                Finish(blackboard, ExitSpeed(u), true);
            }
            else if (m_Time >= m_Clip.Duration)
            {
                Finish(blackboard, ExitSpeed(1f));
            }
        }

        /// <summary>
        /// Закончить проход сейчас (конец клипа или внешняя команда): агент снова на NavMesh там, где бот стоит.
        /// exitSpeed больше 0 (конец клипа) - путь считается сразу, и агент идёт дальше с этой скоростью вдоль прохода, не с места.
        /// followPath (проход обрезан) - эта скорость сразу вдоль первого отрезка пути, а не вдоль прохода.
        /// </summary>
        public void Finish(NpcBlackboard blackboard, float exitSpeed = 0f, bool followPath = false)
        {
            if (!IsActive)
            {
                return;
            }

            IsActive = false;
            var agent = blackboard.Agent;

            if (agent == null)
            {
                return;
            }

            var position = blackboard.Self.position;

            if (NavMesh.SamplePosition(position, out var hit, 0.6f, agent.areaMask))
            {
                agent.Warp(hit.position);
            }

            agent.updatePosition = true;
            agent.updateRotation = true;
            agent.isStopped = false;

            if (agent.isOnNavMesh)
            {
                if (exitSpeed <= 0f)
                {
                    agent.SetDestination(m_Destination);
                }
                else
                {
                    // End of the clip: the path right away and the clip's end speed, so the bot does not stop and start again.
                    var path = new NavMeshPath();
                    float speed = Mathf.Min(exitSpeed, agent.speed);
                    var dir = m_Dir;

                    if (agent.CalculatePath(m_Destination, path))
                    {
                        agent.SetPath(path);

                        // Pass cut, or a NavMesh edge within the braking distance straight ahead: start along the path's first
                        // segment, not on past the cut / into the edge. In open space keep the pass direction - the agent turns by itself.
                        float lookAhead = speed * speed / (2f * Mathf.Max(agent.acceleration, 0.01f));
                        var from = agent.nextPosition;
                        var corners = path.corners;

                        if (corners.Length >= 2 && (followPath || NavMesh.Raycast(from, from + m_Dir * lookAhead, out _, agent.areaMask)))
                        {
                            var segment = corners[1] - corners[0];
                            segment.y = 0f;

                            if (segment.sqrMagnitude > 1e-6f)
                            {
                                dir = segment.normalized;
                            }
                        }
                    }
                    else
                    {
                        agent.SetDestination(m_Destination);
                    }

                    agent.velocity = dir * speed;
                }
            }

            blackboard.Controller.LogDebug("прошёл проём");
        }

        private void Begin(NpcBlackboard blackboard, NpcAnimatorDriver animator, NpcDoorway doorway, NpcDoorwayClip clip,
            Vector3 dir, Vector3 right, float lateral, float distance)
        {
            var agent = blackboard.Agent;
            m_Doorway = doorway;
            m_Clip = clip;
            m_Dir = dir;
            m_Right = right;
            m_Lateral0 = lateral;
            m_Y = blackboard.Self.position.y;
            m_Rotation0 = blackboard.Self.rotation;
            m_Destination = agent.destination;
            // Closer than the clip's start: the clip is entered where its root would be now.
            m_StartTime = TimeAt(clip, clip.StartDistance - distance);
            m_Time = m_StartTime;
            m_BeginFrame = Time.frameCount;
            float full = clip.Travel - clip.StartDistance;
            m_MaxAlong = MaxAlong(agent, full);
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
            agent.updatePosition = false;
            agent.updateRotation = false;
            IsActive = true;
            animator.TrySetTrigger(clip.AnimatorState, m_StartTime, AnimatorFadeSeconds); // pose at the body's clip time, short blend
            blackboard.Controller.PlayActionSound(clip.AnimatorState, m_StartTime); // звук прохода по имени клипа, с того же места
            blackboard.Controller.LogDebug($"проходит проём ({clip.AnimatorState}), до проёма {distance:0.00} м");

            if (m_MaxAlong < full - 0.001f)
            {
                blackboard.Controller.LogDebug($"проход обрежется на {m_MaxAlong:0.00} м за проёмом (клип {full:0.00} м)");
            }
        }

        /// <summary>
        /// Докуда за плоскостью проёма (м, по m_Dir от центра) клип может нести тело прямо: до края NavMesh (без 0.1 м)
        /// и до плоскости другого проёма впереди (без радиуса агента), но не меньше радиуса агента.
        /// </summary>
        private float MaxAlong(NavMeshAgent agent, float full)
        {
            var centre = m_Doorway.Centre;
            var to = centre + m_Dir * full;
            float limit = full;

            if (NavMesh.SamplePosition(centre, out var start, 0.6f, agent.areaMask))
            {
                var end = to;
                end.y = start.position.y;

                if (NavMesh.Raycast(start.position, end, out var edge, agent.areaMask))
                {
                    limit = Vector3.Dot(edge.position - centre, m_Dir) - 0.1f;
                }
            }

            foreach (var other in NpcDoorway.All)
            {
                if (other == m_Doorway || Mathf.Abs(other.Centre.y - centre.y) >= SameFloorHeight)
                {
                    continue;
                }

                var n = other.Normal;
                float a = Vector3.Dot(centre - other.Centre, n);
                float b = Vector3.Dot(to - other.Centre, n);

                if (a * b >= 0f)
                {
                    continue;
                }

                float t = a / (a - b);
                var crossing = Vector3.Lerp(centre, to, t);

                if (Mathf.Abs(Vector3.Dot(crossing - other.Centre, Vector3.Cross(Vector3.up, n))) <= other.Width / 2f + agent.radius)
                {
                    limit = Mathf.Min(limit, full * t - agent.radius);
                }
            }

            return Mathf.Max(Mathf.Min(full, limit), agent.radius);
        }

        private float Progress(float u)
        {
            return m_Clip.Progress != null && m_Clip.Progress.length > 0 ? m_Clip.Progress.Evaluate(u) : u;
        }

        /// <summary>Скорость клипа (м/с) в доле времени u: Travel на наклон кривой Progress у u, делённое на Duration.</summary>
        private float ExitSpeed(float u)
        {
            const float du = 0.01f;
            float u0 = Mathf.Max(u - du, 0f);
            return m_Clip.Duration > 0f && u > u0 ? m_Clip.Travel * (Progress(u) - Progress(u0)) / (u - u0) / m_Clip.Duration : 0f;
        }

        private static float TimeAt(NpcDoorwayClip clip, float travelled)
        {
            if (travelled <= 0f || clip.Travel <= 0f)
            {
                return 0f;
            }

            const int steps = 60;

            for (int k = 1; k <= steps; k++)
            {
                float u = k / (float)steps;
                float s = clip.Travel * (clip.Progress != null && clip.Progress.length > 0 ? clip.Progress.Evaluate(u) : u);

                if (s >= travelled)
                {
                    return u * clip.Duration;
                }
            }

            return clip.Duration;
        }

        /// <summary>Путь агента проходит через плоскость проёма в пределах его ширины.</summary>
        private static bool PathCrosses(NavMeshAgent agent, NpcDoorway doorway, Vector3 n)
        {
            var corners = agent.path.corners;
            var right = Vector3.Cross(Vector3.up, n);
            var prev = agent.transform.position;

            for (int i = 0; i <= corners.Length; i++)
            {
                var next = i < corners.Length ? corners[i] : agent.destination;
                float a = Vector3.Dot(prev - doorway.Centre, n);
                float b = Vector3.Dot(next - doorway.Centre, n);

                if (a * b < 0f)
                {
                    var hit = Vector3.Lerp(prev, next, a / (a - b));
                    return Mathf.Abs(Vector3.Dot(hit - doorway.Centre, right)) < doorway.Width / 2f + 0.25f;
                }

                prev = next;
            }

            return false;
        }
    }
}
