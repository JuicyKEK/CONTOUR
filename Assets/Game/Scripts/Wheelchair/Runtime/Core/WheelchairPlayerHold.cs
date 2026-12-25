using AZE.AdvancedFirstPerson;
using Game.Scripts.Contracts;
using Game.Scripts.Player.Runtime.Interfaces;
using UnityEngine;

namespace Game.Scripts.Wheelchair.Core
{
    /// <summary>
    /// Игрок у ручек кресла-каталки. Пока он берётся за них и отпускает, его держит поимка (IPlayerCapture): вид идёт за
    /// глазами игрока из анимации рук, тело - под видом. Пока катит - управление у него, но взгляд ограничен. Между
    /// этим вид не прыгает: тело встаёт под глаза, взгляд - туда же, куда смотрели они.
    /// </summary>
    public sealed class WheelchairPlayerHold
    {
        // Насколько дальше места за ручками (м) отходит взгляд в клипах Grab и Release.
        private const float MaxStepBack = 0.7f;
        // Тело ближе этого (м) к месту под глазами - уже на месте.
        private const float PlaceTolerance = 0.02f;

        private readonly WheelchairHoldSettings m_Settings;
        private readonly WheelchairSurroundings m_Surroundings;
        private readonly Transform m_Chair;
        private readonly Collider[] m_Colliders;
        private readonly Transform m_Eyes;
        private readonly Transform m_View;
        private readonly Vector3 m_StandPoint;
        private readonly PlayerMovementStateMachine m_Player;
        private readonly IPlayerCapture m_Capture;
        private readonly IPlayerLookControl m_Look;
        private readonly IPlayerYawLimit m_YawLimit;
        private bool m_IsHeld;
        private bool m_IsLookLimited;
        private float m_BlendTime;
        private float m_MinViewZ;

        /// <param name="eyes">Глаза игрока в анимации рук.</param>
        /// <param name="view">За чем идёт вид игрока: глаза, но не дальше назад, чем пускает стена.</param>
        /// <param name="standPoint">Где игрок стоит, пока катит, в осях кресла.</param>
        public WheelchairPlayerHold(WheelchairHoldSettings settings, WheelchairSurroundings surroundings, Transform chair,
            Collider[] colliders, Transform eyes, Transform view, Vector3 standPoint, PlayerMovementStateMachine player,
            IPlayerCapture capture, IPlayerLookControl look, IPlayerYawLimit yawLimit)
        {
            m_Settings = settings;
            m_Surroundings = surroundings;
            m_Chair = chair;
            m_Colliders = colliders;
            m_Eyes = eyes;
            m_View = view;
            m_StandPoint = standPoint;
            m_Player = player;
            m_Capture = capture;
            m_Look = look;
            m_YawLimit = yawLimit;
        }

        public Vector3 BodyPosition => m_Player.transform.position;

        /// <summary>
        /// Подтянуть игрока к ручкам: руки уже стоят на первом кадре клипа Grab. Возвращает, сколько секунд.
        /// </summary>
        public float Pull()
        {
            SetCollisions(false);
            Hold();
            float distance = Vector3.Distance(m_Player.CameraTransform.position, m_View.position);
            float seconds = Mathf.Lerp(m_Settings.MinPullSeconds, m_Settings.MaxPullSeconds, distance / m_Settings.FarDistance);
            AttachView(seconds);
            return seconds;
        }

        /// <summary>
        /// Игрок за ручками - управление у него, взгляд ограничен.
        /// </summary>
        public void LetPush()
        {
            HandOver();
            m_YawLimit.SetYawLimit(m_Settings.LookSide, m_Settings.LookSide);
            m_Look.SetPitchLimit(m_Settings.LookUp, m_Settings.LookDown);
            m_IsLookLimited = true;
        }

        public void TurnBody(float yaw)
        {
            m_Look.TurnBody(yaw);
        }

        /// <summary>
        /// Игрок отпускает ручки: вид снова идёт за глазами в анимации.
        /// </summary>
        public void StepBack()
        {
            ClearLookLimit();
            Hold();
            AttachView(m_Settings.ReleaseViewSeconds);
        }

        /// <summary>
        /// Игрок отошёл от кресла - управление у него.
        /// </summary>
        public void LetGo()
        {
            HandOver();
            SetCollisions(true);
        }

        /// <summary>
        /// Вернуть игроку всё сразу, что бы он ни делал. Чужую поимку не отпускает.
        /// </summary>
        public void Drop()
        {
            // Игрока могли уже удалить вместе со сценой.
            if (m_Player == null)
            {
                return;
            }

            ClearLookLimit();
            SetCollisions(true);

            if (m_IsHeld)
            {
                m_IsHeld = false;
                m_Capture.Release();
            }
        }

        /// <summary>
        /// Тело - под глазами. Пока вид переезжает к ним, тело ведёт PlayerGrabPullView.
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (!m_IsHeld)
            {
                return;
            }

            m_BlendTime -= deltaTime;

            if (m_BlendTime <= 0f)
            {
                m_Player.Controller.Move(GetStepUnderView());
            }
        }

        /// <summary>
        /// Вид - за глазами. После аниматора и до камеры.
        /// </summary>
        public void UpdateView()
        {
            if (!m_IsHeld)
            {
                return;
            }

            var position = m_Chair.InverseTransformPoint(m_Eyes.position);
            position.z = Mathf.Max(position.z, m_MinViewZ);
            m_View.SetPositionAndRotation(m_Chair.TransformPoint(position), m_Eyes.rotation);
        }

        private void Hold()
        {
            m_IsHeld = true;
            m_Capture.Capture(null);
            m_MinViewZ = m_StandPoint.z - m_Surroundings.GetFreeDistance(m_Chair.TransformPoint(m_StandPoint), -m_Chair.forward, MaxStepBack);
            UpdateView();
        }

        private void AttachView(float seconds)
        {
            m_BlendTime = seconds;
            m_Capture.AttachView(m_View, seconds);
        }

        private void HandOver()
        {
            PlaceBody();
            m_IsHeld = false;
            // Поимка возвращает наклон взгляда, который был до неё, - свой ставится после.
            m_Capture.Release();
            m_Look.SetPitch(Mathf.DeltaAngle(0f, m_View.eulerAngles.x));
        }

        private void PlaceBody()
        {
            var body = m_Player.transform;
            m_Player.Controller.Move(GetStepUnderView());
            var step = GetStepUnderView();

            // Не дошёл (зацепился по дороге), а место свободно - ставим сразу туда.
            if (step.sqrMagnitude > PlaceTolerance * PlaceTolerance && m_Surroundings.IsBodyFree(body.position + step))
            {
                body.position += step;
                Physics.SyncTransforms();
            }

            body.rotation = Quaternion.Euler(0f, m_View.eulerAngles.y, 0f);
        }

        private Vector3 GetStepUnderView()
        {
            var step = m_View.position - m_Player.transform.position;
            step.y = 0f;
            return step;
        }

        private void ClearLookLimit()
        {
            if (!m_IsLookLimited)
            {
                return;
            }

            m_IsLookLimited = false;
            m_YawLimit.ClearYawLimit();
            m_Look.ClearPitchLimit();
        }

        private void SetCollisions(bool isEnabled)
        {
            foreach (var collider in m_Colliders)
            {
                if (collider != null)
                {
                    Physics.IgnoreCollision(m_Player.Controller, collider, !isEnabled);
                }
            }
        }
    }
}
