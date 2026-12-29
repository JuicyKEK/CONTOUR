using AZE.AdvancedFirstPerson;
using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Flesh
{
    /// <summary>
    /// Захват через низкое укрытие: пойманного игрока бот переносит над укрытием (иначе отход тянет его сквозь стол). С Lift
    /// Time.x до Lift Time.y секунды от начала захвата игрок идёт по дуге: сначала поднимается (низ капсулы выше верха укрытия
    /// на Lift Clearance), над укрытием переезжает к боту, у него опускается на пол перед ним - в Lift Land Distance (1,9 м,
    /// начало клипа убийства) от того места, где бот встанет после отхода (FleshGrabRecoil), а если там тесно - ближе, где
    /// капсула игрока встаёт. Место ищется к концу отхода: свой коллайдер бота (сейчас он ещё на месте захвата) не мешает,
    /// ближе радиуса бота и радиуса игрока от места после отхода игрок не ставится. Высота укрытия - та же, что для отхода. Все переходы плавные: камера едет с телом без рывков. Перед
    /// ботом встать негде - игрок остаётся, где пойман. Пока галочка Lift Player Over Cover включена, отход игрока не тянет;
    /// выключена - как раньше, отход тянет игрока за ботом (галочку снимут, когда игрока поведёт клип убийства).
    /// </summary>
    public sealed class FleshGrabLift
    {
        // Доли времени переноса: подъём до RiseEnd; над укрытием к боту - с MoveStart до MoveEnd; спуск - с DropStart. Ход к боту
        // начинается, когда низ уже почти над укрытием, спуск - когда игрок почти над местом приземления (с запасом LandMargin).
        private const float RiseEnd = 0.3f;
        private const float MoveStart = 0.25f;
        private const float MoveEnd = 0.75f;
        private const float DropStart = 0.7f;
        // Ближе этого (м по полу от бота после отхода) игрок не ставится - и не ближе радиуса бота и радиуса игрока; шаг поиска.
        private const float LandMin = 1.0f;
        private const float LandStep = 0.05f;
        // Пол под местом приземления - не дальше этого по высоте от пола бота.
        private const float FloorTolerance = 0.3f;
        private const float FloorRayTop = 1.0f;
        // Зазор капсулы над полом при проверке места; запас вокруг капсулы на месте приземления.
        private const float CheckLift = 0.05f;
        private const float LandMargin = 0.05f;
        private static readonly Collider[] s_Overlaps = new Collider[16];
        private static readonly RaycastHit[] s_Hits = new RaycastHit[16];

        private readonly Transform m_Self;
        private readonly FleshHuntSettingsSO m_Settings;
        private readonly FleshGrabRecoil m_Recoil;
        private NpcBlackboard m_Blackboard;
        private Transform m_CachedPlayer;
        private CharacterController m_Body;
        private PlayerMovementStateMachine m_Movement;
        private Vector3 m_From;
        private Vector3 m_To;
        private float m_PeakBottom;
        private float m_BottomOffset;
        private float m_Time;
        private bool m_IsActive;
        private bool m_IsStarted;
        private bool m_OwnsPlayer;

        public FleshGrabLift(Transform self, FleshHuntSettingsSO settings, FleshGrabRecoil recoil)
        {
            m_Self = self;
            m_Settings = settings;
            m_Recoil = recoil;
        }

        /// <summary>Игрока в этом захвате ведёт перенос (галочка включена): отход тянет только бота.</summary>
        public bool OwnsPlayer => m_OwnsPlayer;

        /// <summary>Перенос начат и ещё не кончился (или ждёт своего времени).</summary>
        public bool IsActive => m_IsActive;

        /// <summary>Начался захват через укрытие (после FleshGrabRecoil.Begin: высота укрытия и место бота после отхода).</summary>
        public void Begin(NpcBlackboard blackboard)
        {
            m_OwnsPlayer = m_Settings.LiftPlayerOverCover;
            m_IsActive = m_OwnsPlayer;
            m_Blackboard = blackboard;
            m_Time = 0f;
            m_IsStarted = false;
        }

        public void Tick(float deltaTime)
        {
            if (!m_IsActive)
            {
                return;
            }

            m_Time += deltaTime;
            float start = m_Settings.LiftStart;
            float end = m_Settings.LiftEnd;

            if (m_Time < start)
            {
                return;
            }

            if (!m_IsStarted && !TryStart())
            {
                m_IsActive = false;
                return;
            }

            float part = end > start ? Mathf.Clamp01(Mathf.InverseLerp(start, end, m_Time)) : 1f;
            float along = Ease(Mathf.InverseLerp(MoveStart, MoveEnd, part));
            float up = Ease(part / RiseEnd) * (1f - Ease(Mathf.InverseLerp(DropStart, 1f, part)));
            var position = Vector3.Lerp(m_From, m_To, along);
            float bottom = position.y - m_BottomOffset;
            position.y += Mathf.Max(0f, m_PeakBottom - bottom) * up;
            Place(position);

            if (part >= 1f)
            {
                m_IsActive = false;
            }
        }

        private bool TryStart()
        {
            m_IsStarted = true;
            var player = m_Blackboard.PlayerTransform;

            if (player == null || !m_Blackboard.Controller.IsPlayerCaptured)
            {
                m_Blackboard.Controller.LogDebug("захват через укрытие: игрок не пойман - не переносит");
                return false;
            }

            CacheBody(player);

            if (m_Body == null)
            {
                m_Blackboard.Controller.LogDebug("захват через укрытие: у игрока нет CharacterController - не переносит");
                return false;
            }

            var body = m_Body.transform;
            float scale = Mathf.Abs(body.lossyScale.y);
            m_From = body.position;
            m_BottomOffset = (m_Body.height * 0.5f - m_Body.center.y) * scale;
            float floor = m_Self.position.y;
            m_PeakBottom = floor + m_Recoil.CoverHeight + m_Settings.LiftClearance;

            if (!TryFindLanding(floor, out var landing))
            {
                m_Blackboard.Controller.LogDebug("захват через укрытие: перед ботом негде поставить игрока - остаётся, где пойман");
                return false;
            }

            m_To = landing + Vector3.up * (m_BottomOffset + m_Body.skinWidth * scale);
            m_Blackboard.Controller.LogDebug($"захват через укрытие: переносит игрока над укрытием (низ на {m_PeakBottom - floor:F2} м) " +
                                             $"на пол в {Horizontal(landing, m_Recoil.PlannedEnd):F2} м перед ботом");
            return true;
        }

        // Место на полу перед ботом (после отхода): не дальше Lift Land Distance, капсула игрока встаёт.
        private bool TryFindLanding(float floor, out Vector3 landing)
        {
            var origin = m_Recoil.PlannedEnd;
            var forward = -m_Recoil.Direction;
            float scale = Mathf.Abs(m_Body.transform.lossyScale.x);
            float radius = m_Body.radius * scale + LandMargin;
            float height = Mathf.Max(m_Body.height * Mathf.Abs(m_Body.transform.lossyScale.y), radius * 2f);
            var agent = m_Blackboard.Agent;
            float selfRadius = agent != null ? agent.radius * Mathf.Abs(m_Self.lossyScale.x) : 0f;
            float nearest = Mathf.Max(LandMin, selfRadius + radius);

            for (float distance = m_Settings.LiftLandDistance; distance >= nearest - 0.001f; distance -= LandStep)
            {
                var point = origin + forward * distance;

                if (!TryFloor(point, floor, out float y))
                {
                    continue;
                }

                point.y = y;

                if (IsFree(point, radius, height))
                {
                    landing = point;
                    return true;
                }
            }

            landing = default;
            return false;
        }

        private bool TryFloor(Vector3 point, float floor, out float y)
        {
            y = floor;
            var top = new Vector3(point.x, floor + FloorRayTop, point.z);
            int count = Physics.RaycastNonAlloc(top, Vector3.down, s_Hits, FloorRayTop + FloorTolerance, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;

            for (int i = 0; i < count; i++)
            {
                if (IsOwn(s_Hits[i].collider) || s_Hits[i].distance >= best)
                {
                    continue;
                }

                best = s_Hits[i].distance;
                y = s_Hits[i].point.y;
            }

            return best < float.MaxValue && Mathf.Abs(y - floor) <= FloorTolerance;
        }

        private bool IsFree(Vector3 feet, float radius, float height)
        {
            var low = feet + Vector3.up * (radius + CheckLift);
            var high = feet + Vector3.up * Mathf.Max(radius + CheckLift, height - radius);
            int count = Physics.OverlapCapsuleNonAlloc(low, high, radius, s_Overlaps, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                if (!IsOwn(s_Overlaps[i]))
                {
                    return false;
                }
            }

            return true;
        }

        // Коллайдеры игрока не мешают; бота - тоже: место считается к концу отхода, туша уйдёт (не ближе её радиуса - в поиске).
        private bool IsOwn(Collider collider)
        {
            var t = collider.transform;
            return t.IsChildOf(m_Self) || (m_Body != null && t.IsChildOf(m_Body.transform));
        }

        // Тело игрока ставится сразу (CharacterController на миг выключается - иначе он вернул бы прежнее место), падать не начинает.
        private void Place(Vector3 position)
        {
            if (m_Movement != null)
            {
                m_Movement.VerticalVelocity = 0f;
            }

            bool wasEnabled = m_Body.enabled;
            m_Body.enabled = false;
            m_Body.transform.position = position;
            m_Body.enabled = wasEnabled;
        }

        private void CacheBody(Transform player)
        {
            if (m_CachedPlayer == player)
            {
                return;
            }

            m_CachedPlayer = player;
            m_Body = player.GetComponentInParent<CharacterController>();
            m_Movement = m_Body != null ? m_Body.GetComponent<PlayerMovementStateMachine>() : null;
        }

        private static float Ease(float x)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(x));
        }

        private static float Horizontal(Vector3 a, Vector3 b)
        {
            float x = a.x - b.x;
            float z = a.z - b.z;
            return Mathf.Sqrt(x * x + z * z);
        }
    }
}
