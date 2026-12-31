using Game.Scripts.Houses.Runtime.Data;
using Game.Scripts.Houses.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Houses.View
{
    /// <summary>
    /// Натянутая цепь дома: низ держится за крышу, верх уходит вместе с миром снаружи. Цепь поворачивается вслед и чуть
    /// вытягивается; пока рука колосса поднимается - дрожит. Пивот цепи - нижний конец, до поворота она смотрит как в сцене.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(156)]
    public class TautChainView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [SerializeField] private ColossusHandSettingsSO m_Settings;
        [Tooltip("Верхний конец цепи - пустой объект, не ребёнок цепи. Где стоит в сцене, туда цепь и натянута.")]
        [SerializeField] private Transform m_Top;
        [Tooltip("Точка подвеса дома - та же, что у OutsideWorldView.")]
        [SerializeField] private Transform m_Suspension;

        [Inject] private IHouseSway m_Sway;
        [Inject(IsOptional = true)] private IColossusHand m_Hand;

        private Vector3 m_StartDirection;
        private Quaternion m_StartRotation;
        private float m_StartLength;
        private float m_Seed;

        public void MethodInit()
        {
            m_StartDirection = m_Top.position - transform.position;
            m_StartLength = m_StartDirection.magnitude;
            m_StartRotation = transform.rotation;
            m_Seed = Mathf.Abs(transform.position.x * 3.1f + transform.position.z * 1.7f);
        }

        public void MethodStart()
        {
        }

        public void CustomUpdate()
        {
            var pivot = m_Suspension.position;
            var top = pivot + m_Sway.OutsideRotation * (m_Top.position - pivot) + GetTremble();
            var direction = top - transform.position;
            transform.rotation = Quaternion.FromToRotation(m_StartDirection, direction) * m_StartRotation;

            // Звенья тянутся вдоль цепи: какая из осей модели вдоль неё, решает поворот в сцене.
            var axis = Quaternion.Inverse(m_StartRotation) * (m_StartDirection / m_StartLength);
            float stretch = direction.magnitude / m_StartLength - 1f;
            transform.localScale = Vector3.one + new Vector3(Mathf.Abs(axis.x), Mathf.Abs(axis.y), Mathf.Abs(axis.z)) * stretch;
        }

        private Vector3 GetTremble()
        {
            if (m_Hand == null || m_Hand.Stage.CurrentValue != ColossusStage.Rise)
            {
                return Vector3.zero;
            }

            // Чем ближе удар, тем сильнее.
            float force = m_Settings.ChainTremble * Mathf.Clamp01(m_Hand.StageTime / m_Settings.RiseSeconds);
            float time = Time.time * m_Settings.ChainTrembleRate;
            return new Vector3(Mathf.PerlinNoise(m_Seed, time) - 0.5f, 0f, Mathf.PerlinNoise(time, m_Seed) - 0.5f) * (2f * force);
        }
    }
}
