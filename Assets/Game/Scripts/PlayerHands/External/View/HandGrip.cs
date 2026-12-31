using Game.Scripts.PlayerHands.Runtime.Data;
using UnityEngine;

namespace Game.Scripts.PlayerHands.View
{
    /// <summary>
    /// Точка хвата: пустышка прямо на движущейся части (рукоятка, маховик, полка), рука едет вместе с ней. Стоит там, где
    /// рука касается предмета; z - куда смотрят пальцы, y - тыльная сторона кисти. У плеча - где оно прижато к предмету, y -
    /// от предмета к игроку. Сама ничего не двигает, вид рук (<see cref="HandsOnObjectView"/>) находит её на части.
    /// </summary>
    public class HandGrip : MonoBehaviour
    {
        // Перехват: насколько рука отходит от обода.
        private const float RegripLift = 0.06f;
        // Левая рука перехватывает чуть позже правой.
        private const float RegripShareRight = 0.9f;
        private const float RegripShareLeft = 0.97f;

        [SerializeField] private HandSide m_Side = HandSide.Right;
        [SerializeField] private HandGripKind m_Kind = HandGripKind.Fist;

        [Tooltip("На сколько градусов кисть может отвернуться от направления точки, чтобы запястье было ровно: кулак - " +
                 "вокруг ручки (180 - как угодно), палец и щепоть - в любую сторону, ладонь - на месте.")]
        [SerializeField, Range(0f, 180f)] private float m_FreeTurn = 40f;

        [Tooltip("Какая доля поворота части передаётся кисти: 1 - рука повёрнута вместе с ней, 0 - часть скользит в пальцах.")]
        [SerializeField, Range(0f, 1f)] private float m_TurnShare = 1f;

        [Tooltip("Вдоль края: берётся там, где стоит игрок, но не дальше стольких метров от точки вбок (по её x). 0 - ровно в точке.")]
        [SerializeField, Min(0f)] private float m_Slide;

        [Header("Перехват")]
        [Tooltip("Маховик: повернув его на столько градусов, рука перехватывается и возвращается на столько же. Меньше " +
                 "нуля - маховик крутится в обратную сторону. 0 - без перехвата.")]
        [SerializeField, Range(-180f, 180f)] private float m_RegripAngle;
        [Tooltip("Ось маховика в его осях.")]
        [SerializeField] private Vector3 m_Axis = Vector3.forward;
        [Tooltip("За сколько секунд рука перехватывается.")]
        [SerializeField, Min(0.05f)] private float m_RegripTime = 0.3f;

        private Transform m_Part;
        private Quaternion m_Home = Quaternion.identity;
        private Quaternion m_LastRotation;
        private float m_PartAngle;
        private Vector3 m_SlideOffset;
        private float m_Offset;
        private float m_RegripFrom;
        private float m_RegripProgress = 1f;

        public HandSide Side => m_Side;
        public HandGripKind Kind => m_Kind;

        /// <summary>
        /// Запомнить, как часть стоит в модели. Зовётся один раз, пока её ещё никто не повернул.
        /// </summary>
        public void Prepare()
        {
            m_Part = transform.parent;

            if (m_Part != null)
            {
                m_Home = m_Part.localRotation;
                m_LastRotation = m_Home;
            }
        }

        /// <summary>
        /// Рука берётся за точку. shoulder - где плечо: вдоль края рука встаёт напротив него. Перехват начинается с начала
        /// хода.
        /// </summary>
        public void Begin(Vector3 shoulder)
        {
            if (m_Slide > 0f)
            {
                m_SlideOffset = transform.InverseTransformVector(GetSlide(shoulder));
            }

            if (Mathf.Approximately(m_RegripAngle, 0f) || m_Part == null)
            {
                return;
            }

            TrackPart();
            float sweep = Mathf.Abs(m_RegripAngle);
            m_Offset = Mathf.Sign(m_RegripAngle) * (Mathf.Repeat(m_PartAngle * Mathf.Sign(m_RegripAngle), sweep) - sweep * 0.5f) - m_PartAngle;
            m_RegripProgress = 1f;
        }

        /// <summary>
        /// Где рука взялась бы за край, если плечо в shoulder.
        /// </summary>
        public Vector3 GetPlace(Vector3 shoulder)
        {
            return transform.position + GetSlide(shoulder);
        }

        /// <summary>
        /// Куда руке тянуться в этом кадре. elbow - примерно где локоть: по нему кисть доворачивается, чтобы запястье не
        /// ломалось.
        /// </summary>
        public HandTarget Evaluate(Vector3 elbow, float deltaTime)
        {
            Vector3 position = transform.TransformPoint(m_SlideOffset);
            Quaternion rotation = transform.rotation;

            if (m_Part == null)
            {
                return new HandTarget(position, rotation, 0f);
            }

            float open = 0f;
            Quaternion reference = rotation;

            if (!Mathf.Approximately(m_RegripAngle, 0f))
            {
                TrackPart();
                open = StepRegrip(deltaTime);
                Quaternion turn = m_Part.rotation * Quaternion.AngleAxis(m_Offset, m_Axis) * Quaternion.Inverse(m_Part.rotation);
                position = m_Part.position + turn * (position - m_Part.position);
                rotation = turn * rotation;
                reference = rotation;
            }
            else
            {
                Quaternion parent = m_Part.parent != null ? m_Part.parent.rotation : Quaternion.identity;
                reference = parent * m_Home * transform.localRotation;

                if (m_TurnShare < 1f)
                {
                    rotation = parent * Quaternion.SlerpUnclamped(Quaternion.identity, m_Part.localRotation * Quaternion.Inverse(m_Home), m_TurnShare) *
                               m_Home * transform.localRotation;
                    reference = rotation;
                }
            }

            rotation = TurnToArm(rotation, reference, (position - elbow).normalized);
            return new HandTarget(position + rotation * Vector3.up * (open * RegripLift), rotation, open);
        }

        private Vector3 GetSlide(Vector3 shoulder)
        {
            Vector3 along = transform.right;
            return along * Mathf.Clamp(Vector3.Dot(shoulder - transform.position, along), -m_Slide, m_Slide);
        }

        private Quaternion TurnToArm(Quaternion rotation, Quaternion reference, Vector3 arm)
        {
            if (m_FreeTurn <= 0f)
            {
                return rotation;
            }

            if (m_Kind == HandGripKind.Point || m_Kind == HandGripKind.Pinch)
            {
                Vector3 forward = rotation * Vector3.forward;
                Vector3 turned = Vector3.RotateTowards(forward, arm, m_FreeTurn * Mathf.Deg2Rad, 0f);
                return Quaternion.FromToRotation(forward, turned) * rotation;
            }

            // Ось, вокруг которой кисть свободна: кулак - вокруг ручки, ладонь - на плоскости.
            Vector3 axis = rotation * (m_Kind == HandGripKind.Fist ? Vector3.right : Vector3.up);
            Vector3 from = Vector3.ProjectOnPlane(reference * Vector3.forward, axis);
            Vector3 to = Vector3.ProjectOnPlane(arm, axis);

            if (from.sqrMagnitude < 0.0001f || to.sqrMagnitude < 0.0001f)
            {
                return rotation;
            }

            Vector3 along = Quaternion.AngleAxis(Mathf.Clamp(Vector3.SignedAngle(from, to, axis), -m_FreeTurn, m_FreeTurn), axis) * from;
            return m_Kind == HandGripKind.Fist
                ? Quaternion.LookRotation(along, Vector3.Cross(along, axis))
                : Quaternion.LookRotation(along, axis);
        }

        /// <summary>
        /// Сколько градусов часть уже прошла: угол копится по кадрам, больше оборота - тоже.
        /// </summary>
        private void TrackPart()
        {
            Quaternion current = m_Part.localRotation;
            (Quaternion.Inverse(m_LastRotation) * current).ToAngleAxis(out float angle, out var axis);
            m_LastRotation = current;
            angle = Mathf.DeltaAngle(0f, angle);

            // Без поворота ось не определена.
            if (Mathf.Abs(angle) > 0.0001f)
            {
                m_PartAngle += angle * Mathf.Sign(Vector3.Dot(axis, m_Axis));
            }
        }

        private float StepRegrip(float deltaTime)
        {
            float sweep = Mathf.Abs(m_RegripAngle);
            float share = m_Side == HandSide.Right ? RegripShareRight : RegripShareLeft;

            if (m_RegripProgress >= 1f)
            {
                if ((m_PartAngle + m_Offset) * Mathf.Sign(m_RegripAngle) < sweep * 0.5f * share)
                {
                    return 0f;
                }

                m_RegripFrom = m_Offset;
                m_RegripProgress = 0f;
            }

            m_RegripProgress = Mathf.Min(1f, m_RegripProgress + deltaTime / m_RegripTime);
            m_Offset = m_RegripFrom - m_RegripAngle * Mathf.SmoothStep(0f, 1f, m_RegripProgress);
            return Mathf.Sin(m_RegripProgress * Mathf.PI);
        }
    }
}