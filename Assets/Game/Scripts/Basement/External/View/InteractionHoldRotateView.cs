using Game.Scripts.Basement.Runtime.Core;
using Game.Scripts.InteractionObjects.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Basement.View
{
    /// <summary>
    /// Вентиль, который крутят удержанием E (InteractionHold): маховик поворачивается вместе с прогрессом, рывками, как
    /// перехватывают руки. Отпустили - остаётся, как был.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(135)]
    public class InteractionHoldRotateView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [SerializeField] private InteractionHold m_Hold;
        [Tooltip("Имя маховика в модели.")]
        [SerializeField] private string m_WheelName = "Wheel";
        [Tooltip("Маховик. Пусто - ищется по имени в этом же месте сцены.")]
        [SerializeField] private Transform m_Wheel;
        [Tooltip("Ось поворота в осях маховика.")]
        [SerializeField] private Vector3 m_Axis = Vector3.forward;
        [Tooltip("На сколько градусов поворачивается за всё действие.")]
        [SerializeField] private float m_Angle = 900f;
        [Tooltip("Сколько перехватов руками за всё действие.")]
        [SerializeField, Min(1)] private int m_Grips = 7;
        [Tooltip("Плавность: за столько секунд маховик догоняет прогресс.")]
        [SerializeField, Min(0f)] private float m_FollowTime = 0.12f;

        private Quaternion m_Rest;
        private float m_Position;
        private float m_Velocity;

        public void MethodInit()
        {
            m_Wheel = MechanismParts.Find(this, m_Wheel, m_WheelName);

            if (m_Wheel != null)
            {
                m_Rest = m_Wheel.localRotation;
            }
        }

        public void MethodStart()
        {
            // Уже открытый вентиль после загрузки сразу стоит открытым.
            m_Position = GetTarget();
            Apply();
        }

        public void CustomUpdate()
        {
            float target = GetTarget();

            if (Mathf.Abs(target - m_Position) < 0.00001f)
            {
                return;
            }

            m_Position = Mathf.SmoothDamp(m_Position, target, ref m_Velocity, m_FollowTime);
            Apply();
        }

        private float GetTarget()
        {
            if (m_Hold == null || m_Hold.HoldProgress == null)
            {
                return 0f;
            }

            // Внутри каждого перехвата: усилие, поворот, пауза.
            float grips = m_Hold.HoldProgress.CurrentValue * m_Grips;
            float whole = Mathf.Floor(grips);
            return (whole + Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((grips - whole) / 0.75f))) / m_Grips;
        }

        private void Apply()
        {
            if (m_Wheel != null)
            {
                m_Wheel.localRotation = m_Rest * Quaternion.AngleAxis(m_Angle * m_Position, m_Axis);
            }
        }
    }
}
