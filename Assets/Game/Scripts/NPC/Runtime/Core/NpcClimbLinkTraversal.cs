using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Data;
using Game.Scripts.NPC.Runtime.Interfaces;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Runtime.Core
{
    /// <summary>
    /// Перелезание бота по связи NavMesh (NpcClimbLink + INpcClimbAnimations профиля анимаций).
    /// Агент дошёл до связи перелезания и встал (сам он по ней не идёт): бот доворачивается так, чтобы анимация привела
    /// его ровно в другой конец связи, аниматор играет её с первого кадра, тело идёт так, как в анимации - корень объекта
    /// стоит на месте начала, капсула бота идёт под костью тела. В конце анимации бот сразу стоит там, где она его оставила,
    /// аниматор - в состоянии после неё без перехода, агент снова на NavMesh и идёт дальше (есть куда - сразу со своей
    /// скоростью: после перелезания в погоне - бегом, аниматор первые доли секунды получает скорость агента - бег сразу,
    /// без шага). Пока бот перелезает, состояние поведения не тикает. Игрок оказался рядом с телом посреди перелезания -
    /// оно кончается там, где тело (FinishAtBody), и бот нападает (NpcController).
    /// Связь "обратно только спокойным" (NpcClimbLink): не спокойный бот (не в своём спокойном состоянии) обратно по ней не
    /// перелезает - её область убирается из его Area Mask (перелез по ней туда не спокойным или встал на неё обратно), он
    /// ищет дальше на этой стороне; вернулся к спокойному поведению - область снова в маске (OpenWayBack).
    /// </summary>
    public sealed class NpcClimbLinkTraversal
    {
        // Доворот к началу анимации закончен, если осталось меньше этого (градусов).
        private const float TurnDoneDegrees = 1f;
        // С какой скоростью (м/с) бот встаёт точно в начало связи, пока доворачивается, - не медленнее этого, обычно с той,
        // с которой подошёл (агент встаёт на связь, не дойдя до её начала около полуметра: в погоне бот добегает бегом).
        private const float AlignSpeed = 0.5f;
        private const float AnimatorFadeSeconds = 0.25f;
        // Последние секунды анимации капсула уходит из-под кости тела точно туда, где бот встанет.
        private const float BodyToEndSeconds = 0.5f;
        private const float SampleDistance = 0.6f;
        // Сколько секунд после перелезания аниматор получает скорость агента, пока тот идёт дальше по пути.
        private const float KeepSpeedSeconds = 0.3f;

        private NpcClimbClip m_Clip;
        private NpcClimbLink m_Link;
        private bool m_IsForward;
        private int m_ClosedAreas;
        private float m_KeepSpeedTime;
        private bool m_IsTurning;
        private int m_TurnFrame;
        private float m_ArriveSpeed;
        private float m_Time;
        private int m_BeginFrame;
        private Vector3 m_Start;
        private Quaternion m_StartRotation;
        private Vector3 m_End;
        private Quaternion m_EndRotation;
        private Vector3 m_Destination;
        private bool m_HasDestination;
        private CapsuleCollider m_Capsule;
        private Vector3 m_CapsuleCenter;
        private Transform m_BodyBone;
        private Vector3 m_BodyStart;

        public bool IsActive { get; private set; }

        /// <summary>
        /// С какой скоростью (м/с) бот сейчас идёт сам - встаёт в начало связи; это скорость для аниматора (шаг или бег),
        /// агент в это время стоит. Пока идёт анимация перелезания - 0.
        /// </summary>
        public float MoveSpeed { get; private set; }

        /// <summary>Анимация ведёт на другой этаж (EndHeight не 0): под телом наклонный пол.</summary>
        public bool IsToOtherFloor => IsActive && m_Clip.EndHeight != 0f;

        /// <summary>
        /// Агент бота под его профиль: без анимаций перелезания области связей перелезания убираются из его Area Mask - он их
        /// обходит. С анимациями - ничего не меняется: по связи перелезания агент не идёт сам (это решается на ходу, в TryStart).
        /// </summary>
        public void Bind(NavMeshAgent agent, INpcClimbAnimations animations)
        {
            if (agent == null || animations != null && animations.HasClimbClips)
            {
                return;
            }

            int climbAreas = NpcClimbLink.AreaMask;

            if (climbAreas != 0)
            {
                agent.areaMask &= ~climbAreas;
            }
        }

        /// <summary>
        /// Начать перелезание, если агент встал на связь перелезания и в профиле бота есть её анимация. true - началось.
        /// </summary>
        public bool TryStart(NpcBlackboard blackboard, INpcClimbAnimations animations, NpcAnimatorDriver animator)
        {
            var agent = blackboard.Agent;

            if (animations == null || !animations.HasClimbClips || !NpcNavigation.IsReady(agent))
            {
                return false;
            }

            // Связь перелезания впереди на пути - агент по ней сам не идёт, её проходит анимация. По другим связям - как обычно.
            // Связь впереди ещё не известна (путь к новой цели не посчитан) - агент сам тоже не идёт: в длинном кадре он
            // успевал дойти до связи перелезания и пройти её раньше, чем её увидят здесь.
            // Бот проходит обычные связи своим ходом (NpcController, Walk Nav Mesh Links) - агенту они не отдаются и здесь:
            // иначе агент шёл бы по связи сам вместе с ботом.
            var data = agent.isOnOffMeshLink ? agent.currentOffMeshLinkData : agent.nextOffMeshLinkData;
            var link = FindClimbLink(data);
            agent.autoTraverseOffMeshLink = data.valid && link == null && !blackboard.Controller.WalkNavMeshLinks;

            if (link == null || !agent.isOnOffMeshLink || blackboard.Controller.IsPosed)
            {
                return false;
            }

            var position = blackboard.Self.position;
            var start = link.StartPosition;
            var end = link.EndPosition;
            bool isForward = Flat(position - start).sqrMagnitude <= Flat(position - end).sqrMagnitude;

            // В длинном кадре агент встаёт на связь, когда бот ещё перед запертой дверью: к началу связи он пошёл бы сквозь неё.
            if (NpcDoorNavigator.IsBlockedByDoor(blackboard, position, isForward ? start : end))
            {
                StepOffLink(blackboard, agent.hasPath || agent.pathPending, agent.destination);
                return false;
            }

            // Обратно - только спокойным: не спокоен - связь обратно ему закрыта, ищет на этой стороне.
            if (!isForward && link.BackOnlyWhenCalm && !IsCalm(blackboard))
            {
                TurnBackFromLink(blackboard, link);
                return false;
            }

            string state = isForward ? link.ForwardClip : link.BackClip;

            if (!animations.TryGetClimbClip(state, out var clip))
            {
                Debug.LogWarning($"[NPC] {blackboard.Self.name}: в профиле нет анимации перелезания '{state}' для связи " +
                                 $"'{link.name}' - бот переходит её сразу.", blackboard.Self);
                agent.CompleteOffMeshLink();
                return false;
            }

            m_Link = link;
            m_IsForward = isForward;
            Begin(blackboard, animator, clip, isForward ? start : end, isForward ? end : start);
            return true;
        }

        public void Tick(NpcBlackboard blackboard, NpcAnimatorDriver animator, float deltaTime)
        {
            if (!IsActive)
            {
                return;
            }

            var self = blackboard.Self;

            if (m_IsTurning)
            {
                // В кадре, где бот встал на связь, агент его уже сдвинул: в этом кадре только поворот.
                bool isArriveFrame = Time.frameCount == m_TurnFrame;
                float speed = isArriveFrame ? 0f : Mathf.Max(m_ArriveSpeed, AlignSpeed);
                var rotation = Quaternion.RotateTowards(self.rotation, m_StartRotation, blackboard.Agent.angularSpeed * deltaTime);
                var position = Vector3.MoveTowards(self.position, m_Start, speed * deltaTime);
                MoveSpeed = isArriveFrame ? m_ArriveSpeed
                    : deltaTime > 0f ? Vector3.Distance(Flat(position), Flat(self.position)) / deltaTime : 0f;
                self.SetPositionAndRotation(position, rotation);

                if (Quaternion.Angle(rotation, m_StartRotation) > TurnDoneDegrees || (position - m_Start).sqrMagnitude > 1e-6f)
                {
                    return;
                }

                self.SetPositionAndRotation(m_Start, m_StartRotation);
                MoveSpeed = 0f;
                m_IsTurning = false;
                m_Time = 0f;
                m_BeginFrame = Time.frameCount;
                m_BodyStart = BodyLocal(self);
                animator.TrySetTrigger(m_Clip.AnimatorState, 0f, AnimatorFadeSeconds);
                blackboard.Controller.PlayActionSound(m_Clip.AnimatorState); // звук перелаза по имени клипа
                blackboard.Controller.LogDebug($"перелезает ({m_Clip.AnimatorState})");
                return;
            }

            // В кадре, где анимация началась, аниматор показывает её первый кадр (переход ещё не сдвинул её время).
            if (Time.frameCount != m_BeginFrame)
            {
                m_Time += deltaTime;
            }

            FollowBody(self);

            if (m_Time >= m_Clip.Duration)
            {
                Complete(blackboard, animator);
            }
        }

        /// <summary>
        /// Перелезание прервала команда (другое состояние, перенос): бот остаётся на той стороне, откуда начал (там стоит
        /// его корень), агент снова на NavMesh там же.
        /// </summary>
        public void Finish(NpcBlackboard blackboard)
        {
            if (!IsActive)
            {
                return;
            }

            IsActive = false;
            MoveSpeed = 0f;
            RestoreCapsule();
            var agent = blackboard.Agent;

            if (agent == null)
            {
                return;
            }

            if (NavMesh.SamplePosition(blackboard.Self.position, out var hit, SampleDistance, agent.areaMask))
            {
                agent.Warp(hit.position);
            }

            agent.updatePosition = true;
            agent.updateRotation = true;
            agent.isStopped = false;
            blackboard.Controller.LogDebug("перелезание прервано");
        }

        /// <summary>
        /// Где сейчас тело бота (м, в мире): там стоял бы корень, если бы шёл за телом, - по капсуле (FollowBody). Бот ещё
        /// доворачивается или в скелете нет кости тела - место корня.
        /// </summary>
        public Vector3 BodyPosition(Transform self)
        {
            return IsActive && m_Capsule != null ? self.TransformPoint(m_Capsule.center - m_CapsuleCenter) : self.position;
        }

        /// <summary>
        /// Перелезание прервано, чтобы схватить игрока: бот сразу стоит там, где его тело, аниматор - в состоянии после
        /// анимации. NavMesh под телом нет - агент встаёт у ближнего к телу конца связи и бота не двигает.
        /// </summary>
        public void FinishAtBody(NpcBlackboard blackboard, NpcAnimatorDriver animator)
        {
            if (!IsActive)
            {
                return;
            }

            var self = blackboard.Self;
            var agent = blackboard.Agent;
            var body = BodyPosition(self);
            var nearest = (body - m_End).sqrMagnitude < (body - m_Start).sqrMagnitude ? m_End : m_Start;
            IsActive = false;
            MoveSpeed = 0f;
            RestoreCapsule();

            if (NavMesh.SamplePosition(nearest, out var hit, SampleDistance, agent.areaMask))
            {
                agent.Warp(hit.position);
            }

            if (agent.isOnOffMeshLink)
            {
                agent.CompleteOffMeshLink();
            }

            self.position = body;

            // Корень уже у тела: поза из середины анимации увела бы тело ещё раз на столько же.
            if (!m_IsTurning)
            {
                animator.PlayStateNow(m_Clip.ExitState);
            }

            blackboard.Controller.LogDebug($"игрок рядом с телом - перелезание прервано ({m_Clip.AnimatorState}, {m_Time:0.00} с), хватает");
        }

        private void Begin(NpcBlackboard blackboard, NpcAnimatorDriver animator, NpcClimbClip clip, Vector3 start, Vector3 end)
        {
            var self = blackboard.Self;
            var agent = blackboard.Agent;
            m_Clip = clip;

            // Поворот в начале - такой, чтобы анимация (EndOffset) привела ровно в другой конец связи.
            var offset = new Vector3(clip.EndOffset.x, 0f, clip.EndOffset.y);
            var across = Flat(end - start);
            float yaw = across.sqrMagnitude > 1e-6f && offset.sqrMagnitude > 1e-6f
                ? (Mathf.Atan2(across.x, across.z) - Mathf.Atan2(offset.x, offset.z)) * Mathf.Rad2Deg
                : self.eulerAngles.y;

            m_Start = new Vector3(start.x, self.position.y, start.z);
            m_StartRotation = Quaternion.Euler(0f, yaw, 0f);
            m_End = m_Start + m_StartRotation * offset + Vector3.up * clip.EndHeight;
            m_EndRotation = m_StartRotation * Quaternion.Euler(0f, clip.EndTurn, 0f);
            m_HasDestination = agent.hasPath || agent.pathPending;
            m_Destination = agent.destination;
            m_ArriveSpeed = Flat(agent.velocity).magnitude;
            m_TurnFrame = Time.frameCount;

            agent.isStopped = true;
            agent.velocity = Vector3.zero;
            agent.updatePosition = false;
            agent.updateRotation = false;

            m_Capsule = self.GetComponent<CapsuleCollider>();
            m_CapsuleCenter = m_Capsule != null ? m_Capsule.center : Vector3.zero;
            m_BodyBone = FindChild(animator.Animator != null ? animator.Animator.transform : self, clip.BodyBone);
            m_IsTurning = true;
            m_Time = 0f;
            MoveSpeed = 0f;
            IsActive = true;
        }

        /// <summary>
        /// Анимация кончилась: бот сразу стоит там, где она его оставила, аниматор - в состоянии после неё, агент - на NavMesh.
        /// </summary>
        private void Complete(NpcBlackboard blackboard, NpcAnimatorDriver animator)
        {
            IsActive = false;
            RestoreCapsule();
            var self = blackboard.Self;
            var agent = blackboard.Agent;
            var end = m_End;

            if (agent.isOnOffMeshLink)
            {
                agent.CompleteOffMeshLink();
            }

            if (NavMesh.SamplePosition(end, out var hit, SampleDistance, agent.areaMask))
            {
                agent.Warp(hit.position);
                end = hit.position;
            }

            self.SetPositionAndRotation(end, m_EndRotation);
            agent.updatePosition = true;
            agent.updateRotation = true;
            agent.isStopped = false;
            animator.PlayStateNow(m_Clip.ExitState);

            // Перелез туда не спокойным, а обратно - только спокойным: связь обратно закрыта, пока не успокоится.
            if (m_IsForward && m_Link != null && m_Link.BackOnlyWhenCalm && !IsCalm(blackboard))
            {
                CloseWayBack(blackboard, m_Link);
            }

            m_KeepSpeedTime = m_HasDestination && agent.isOnNavMesh && ContinuePath(agent) ? KeepSpeedSeconds : 0f;
            blackboard.Controller.LogDebug($"перелез ({m_Clip.AnimatorState})");
        }

        /// <summary>
        /// Бот вернулся к спокойному поведению: связи, закрытые ему "обратно только спокойным", снова открыты.
        /// </summary>
        public void OpenWayBack(NpcBlackboard blackboard)
        {
            var agent = blackboard.Agent;

            if (m_ClosedAreas == 0 || agent == null)
            {
                return;
            }

            agent.areaMask |= m_ClosedAreas;
            m_ClosedAreas = 0;
            blackboard.Controller.LogDebug("спокоен - обратно через связь перелезания снова может");
        }

        /// <summary>
        /// Скорость для аниматора сразу после перелезания: первые KeepSpeedSeconds, пока агент идёт дальше по пути, - не
        /// меньше его скорости (в кадре приземления агент ещё стоит - аниматор успевал перейти с бега на шаг и обратно).
        /// </summary>
        public float SpeedAfterClimb(NavMeshAgent agent, float speed, float deltaTime)
        {
            if (m_KeepSpeedTime <= 0f)
            {
                return speed;
            }

            m_KeepSpeedTime -= deltaTime;

            if (!NpcNavigation.IsReady(agent) || agent.isStopped || !agent.hasPath && !agent.pathPending)
            {
                m_KeepSpeedTime = 0f;
                return speed;
            }

            return Mathf.Max(speed, agent.speed);
        }

        /// <summary>
        /// Дальше по пути. Есть куда идти - сразу со скоростью агента вдоль первого отрезка пути, а не с места (true).
        /// </summary>
        private bool ContinuePath(NavMeshAgent agent)
        {
            var path = new NavMeshPath();

            if (!agent.CalculatePath(m_Destination, path) || path.corners.Length < 2)
            {
                agent.SetDestination(m_Destination);
                return false;
            }

            agent.SetPath(path);
            var segment = Flat(path.corners[1] - path.corners[0]);
            float distance = 0f;

            for (int i = 1; i < path.corners.Length; i++)
            {
                distance += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            }

            if (segment.sqrMagnitude > 1e-6f && distance > agent.stoppingDistance + 0.5f)
            {
                agent.velocity = segment.normalized * agent.speed;
                return true;
            }

            return false;
        }

        private static bool IsCalm(NpcBlackboard blackboard)
        {
            return blackboard.Controller.CurrentState == blackboard.CalmState;
        }

        /// <summary>
        /// Связь обратно закрыта этому боту: её область убрана из его Area Mask - пути через неё нет, точки поиска за ней
        /// не выбираются, - пока он не вернётся к спокойному поведению (OpenWayBack).
        /// </summary>
        private void CloseWayBack(NpcBlackboard blackboard, NpcClimbLink link)
        {
            var agent = blackboard.Agent;
            int area = link.Link.area > 0 ? 1 << link.Link.area : 0;

            if (agent == null || (agent.areaMask & area) == 0)
            {
                return;
            }

            agent.areaMask &= ~area;
            m_ClosedAreas |= area;
            blackboard.Controller.LogDebug($"не спокоен - обратно через '{link.name}' не перелезает, ищет на этой стороне");
        }

        /// <summary>
        /// Агент встал на связь обратно, а бот не спокоен: связь ему закрывается, он сходит с неё на этой стороне и идёт к той
        /// же цели уже без неё (цель за связью - до ближайшего места на этой стороне).
        /// </summary>
        private void TurnBackFromLink(NpcBlackboard blackboard, NpcClimbLink link)
        {
            var agent = blackboard.Agent;
            bool hadPath = agent.hasPath || agent.pathPending;
            var destination = agent.destination;
            CloseWayBack(blackboard, link);
            StepOffLink(blackboard, hadPath, destination);
        }

        /// <summary>
        /// Агент сходит со связи там, где стоит бот, и ищет путь к своей цели заново.
        /// </summary>
        private static void StepOffLink(NpcBlackboard blackboard, bool hadPath, Vector3 destination)
        {
            var agent = blackboard.Agent;
            agent.Warp(blackboard.Self.position);

            if (hadPath && agent.isOnNavMesh)
            {
                agent.SetDestination(destination);
            }
        }

        /// <summary>
        /// Капсула под телом: смещение кости тела от начала анимации по полу, последние BodyToEndSeconds - плавно туда,
        /// где бот встанет. Анимация на другой этаж (EndHeight не 0) - капсула идёт за телом и по высоте. Кости нет -
        /// капсула стоит на месте начала.
        /// </summary>
        private void FollowBody(Transform self)
        {
            if (m_Capsule == null || m_BodyBone == null)
            {
                return;
            }

            var body = BodyLocal(self) - m_BodyStart;
            Vector3 end;

            if (m_Clip.EndHeight == 0f)
            {
                body.y = 0f;
                end = new Vector3(m_Clip.EndOffset.x, 0f, m_Clip.EndOffset.y);
            }
            else
            {
                // Конец - в осях объекта бота (с его масштабом): EndOffset и EndHeight заданы в метрах мира.
                end = self.InverseTransformVector(m_StartRotation *
                                                  new Vector3(m_Clip.EndOffset.x, m_Clip.EndHeight, m_Clip.EndOffset.y));
            }

            float toEnd = Mathf.SmoothStep(0f, 1f, (m_Time - (m_Clip.Duration - BodyToEndSeconds)) / BodyToEndSeconds);
            m_Capsule.center = m_CapsuleCenter + Vector3.Lerp(body, end, toEnd);
        }

        private Vector3 BodyLocal(Transform self)
        {
            return m_BodyBone != null ? self.InverseTransformPoint(m_BodyBone.position) : Vector3.zero;
        }

        private void RestoreCapsule()
        {
            if (m_Capsule != null)
            {
                m_Capsule.center = m_CapsuleCenter;
            }
        }

        private static NpcClimbLink FindClimbLink(OffMeshLinkData data)
        {
            return data.valid && data.owner is Component owner ? owner.GetComponent<NpcClimbLink>() : null;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        private static Transform FindChild(Transform root, string childName)
        {
            if (root == null || string.IsNullOrEmpty(childName))
            {
                return null;
            }

            foreach (var child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == childName)
                {
                    return child;
                }
            }

            return null;
        }
    }
}
