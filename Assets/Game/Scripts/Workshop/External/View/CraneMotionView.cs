using System;
using Game.Scripts.Workshop.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Workshop.View
{
    /// <summary>
    /// Ход крана (<see cref="CraneController"/>) виден на его частях: колёса моста и тележки катятся по рельсам, барабан
    /// сматывает и наматывает тросы.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(135)]
    public class CraneMotionView : MonoBehaviour, IUpdateSequence, ISequence
    {
        [Header("Мост")]
        [SerializeField] private Transform m_Bridge;
        [SerializeField] private Transform[] m_BridgeWheels = Array.Empty<Transform>();
        [Tooltip("Путь за один оборот колеса, м.")]
        [SerializeField, Min(0.01f)] private float m_BridgeWheelPath = 1.76f;

        [Header("Тележка")]
        [SerializeField] private Transform m_Trolley;
        [SerializeField] private Transform[] m_TrolleyWheels = Array.Empty<Transform>();
        [Tooltip("Путь за один оборот колеса, м.")]
        [SerializeField, Min(0.01f)] private float m_TrolleyWheelPath = 1.01f;

        [Header("Лебёдка")]
        [SerializeField] private Transform m_Hook;
        [SerializeField] private Transform[] m_Drums = Array.Empty<Transform>();
        [Tooltip("Ход крюка за один оборот барабана, м.")]
        [SerializeField, Min(0.01f)] private float m_DrumPath = 0.72f;

        private Vector3 m_Position;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_Position = GetPosition();
        }

        public void CustomUpdate()
        {
            var position = GetPosition();
            var step = position - m_Position;

            if (step == Vector3.zero)
            {
                return;
            }

            m_Position = position;
            Turn(m_BridgeWheels, Vector3.back, step.x / m_BridgeWheelPath);
            Turn(m_TrolleyWheels, Vector3.right, step.z / m_TrolleyWheelPath);
            Turn(m_Drums, Vector3.right, step.y / m_DrumPath);
        }

        /// <summary>Где сейчас мост (x), крюк (y) и тележка (z).</summary>
        private Vector3 GetPosition()
        {
            return new Vector3(m_Bridge.localPosition.x, m_Hook.localPosition.y, m_Trolley.localPosition.z);
        }

        private static void Turn(Transform[] parts, Vector3 axis, float turns)
        {
            foreach (var part in parts)
            {
                part.localRotation *= Quaternion.AngleAxis(turns * 360f, axis);
            }
        }
    }
}
