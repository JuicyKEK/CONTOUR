using System;
using Game.Scripts.Basement.Runtime.Core;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Lab.View
{
    /// <summary>
    /// Работает, пока поднят флаг сюжета: части крутятся (маховик насоса), частицы идут (вода и пар душа, дым двигателя). Флаг
    /// сняли - части останавливаются плавно, частицы дотаивают сами. Звук и лампы - StoryGlowView рядом.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(135)]
    public class StoryRunView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [Tooltip("Флаг сюжета: пока он поднят, механизм работает.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_Flag;

        [Header("Частицы")]
        [SerializeField] private ParticleSystem[] m_Particles = Array.Empty<ParticleSystem>();

        [Header("Вращение")]
        [Tooltip("Имя вращающейся части в модели: опора на её оси. Пусто - ничего не крутится.")]
        [SerializeField] private string m_PartName;
        [Tooltip("Ось поворота в осях этой части.")]
        [SerializeField] private Vector3 m_Axis = Vector3.forward;
        [SerializeField, Min(0f)] private float m_TurnsPerMinute = 90f;
        [Tooltip("За сколько секунд раскручивается и останавливается.")]
        [SerializeField, Min(0.01f)] private float m_Rise = 3f;

        // В сцене без ядра игры сюжета нет.
        [Inject(IsOptional = true)] private IStoryState m_State;

        private Transform m_Part;
        private float m_Speed;
        private bool m_IsOn;

        public void MethodInit()
        {
            m_Part = string.IsNullOrEmpty(m_PartName) ? null : MechanismParts.Find(this, null, m_PartName);
        }

        public void MethodStart()
        {
            if (m_State == null)
            {
                return;
            }

            m_State.Changed += OnStoryChanged;
            SetOn(m_State.GetFlag(m_Flag));
            m_Speed = m_IsOn ? 1f : 0f;
        }

        public void CustomUpdate()
        {
            m_Speed = Mathf.MoveTowards(m_Speed, m_IsOn ? 1f : 0f, Time.deltaTime / m_Rise);

            if (m_Part != null && m_Speed > 0f)
            {
                m_Part.localRotation *= Quaternion.AngleAxis(m_TurnsPerMinute * 6f * m_Speed * Time.deltaTime, m_Axis);
            }
        }

        private void OnStoryChanged(string key)
        {
            if (key == m_Flag && m_State.GetFlag(m_Flag) != m_IsOn)
            {
                SetOn(!m_IsOn);
            }
        }

        private void SetOn(bool isOn)
        {
            m_IsOn = isOn;

            foreach (var item in m_Particles)
            {
                if (isOn)
                {
                    item.Play();
                }
                else
                {
                    item.Stop();
                }
            }
        }

        private void OnDestroy()
        {
            if (m_State != null)
            {
                m_State.Changed -= OnStoryChanged;
            }
        }
    }
}
