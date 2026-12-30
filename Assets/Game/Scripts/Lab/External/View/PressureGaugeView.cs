using System;
using Game.Scripts.Basement.Runtime.Core;
using Game.Scripts.InteractionObjects.Controllers;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Lab.View
{
    /// <summary>
    /// Манометр: стрелка поднимается вместе с вентилями (InteractionHold), все открыты - стоит в рабочей зоне и дрожит.
    /// Насос без тока - давления нет, стрелка на нуле.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(135)]
    public class PressureGaugeView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [Tooltip("Вентили, которые поднимают давление.")]
        [SerializeField] private InteractionHold[] m_Valves = Array.Empty<InteractionHold>();
        [Tooltip("Флаг сюжета: насос работает. Пусто - работает всегда.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_PumpFlag;

        [Header("Стрелка")]
        [Tooltip("Имя стрелки в модели: опора на её оси.")]
        [SerializeField] private string m_NeedleName = "Needle";
        [Tooltip("Ось поворота в осях стрелки.")]
        [SerializeField] private Vector3 m_Axis = Vector3.forward;
        [Tooltip("На сколько градусов от нуля стоит стрелка при полном давлении.")]
        [SerializeField] private float m_FullAngle = -200f;
        [Tooltip("За сколько секунд стрелка догоняет давление.")]
        [SerializeField, Min(0.01f)] private float m_FollowTime = 0.6f;
        [Tooltip("Насколько дрожит под давлением, градусы.")]
        [SerializeField, Min(0f)] private float m_Shake = 1.5f;

        // В сцене без ядра игры сюжета нет.
        [Inject(IsOptional = true)] private IStoryState m_State;

        private Transform m_Needle;
        private Quaternion m_Rest;
        private float m_Pressure;
        private float m_Velocity;

        public void MethodInit()
        {
            m_Needle = MechanismParts.Find(this, null, m_NeedleName);

            if (m_Needle != null)
            {
                m_Rest = m_Needle.localRotation;
            }
        }

        public void MethodStart()
        {
            m_Pressure = GetTarget();
        }

        public void CustomUpdate()
        {
            if (m_Needle == null)
            {
                return;
            }

            m_Pressure = Mathf.SmoothDamp(m_Pressure, GetTarget(), ref m_Velocity, m_FollowTime);
            float shake = (Mathf.PerlinNoise(Time.time * 9f, 0.5f) - 0.5f) * 2f * m_Shake * m_Pressure;
            m_Needle.localRotation = m_Rest * Quaternion.AngleAxis(m_FullAngle * m_Pressure + shake, m_Axis);
        }

        private float GetTarget()
        {
            if (m_Valves.Length == 0 || (m_State != null && !string.IsNullOrEmpty(m_PumpFlag) && !m_State.GetFlag(m_PumpFlag)))
            {
                return 0f;
            }

            float sum = 0f;

            foreach (var valve in m_Valves)
            {
                sum += valve.HoldProgress?.CurrentValue ?? 0f;
            }

            return sum / m_Valves.Length;
        }
    }
}
