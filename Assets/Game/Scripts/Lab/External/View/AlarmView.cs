using System;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Lab.View
{
    /// <summary>
    /// Тревога, пока стоит флаг сюжета: мигалки крутятся и светят всё время, а сирена воет только в начале и стихает - дальше
    /// игрок должен слышать монстра. Сцену загрузили посреди тревоги - мигалки работают, сирена молчит.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(135)]
    public class AlarmView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [Tooltip("Флаг сюжета: тревога идёт.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_AlarmFlag;

        [Header("Мигалки")]
        [Tooltip("Что горит, только пока идёт тревога: свет и горящий колпак. В сцене выключено.")]
        [SerializeField] private GameObject[] m_Lights = Array.Empty<GameObject>();
        [Tooltip("Что крутится: отражатель вместе со светом.")]
        [SerializeField] private Transform[] m_Rotors = Array.Empty<Transform>();
        [Tooltip("Ось вращения в осях отражателя.")]
        [SerializeField] private Vector3 m_Axis = Vector3.up;
        [Tooltip("Оборотов в минуту.")]
        [SerializeField] private float m_TurnsPerMinute = 45f;

        [Header("Сирена")]
        [Tooltip("Источник с записью сирены (зациклен). Необязательно.")]
        [SerializeField] private AudioSource m_Siren;
        [Tooltip("Сколько секунд сирена воет в полную силу.")]
        [SerializeField, Min(0f)] private float m_SirenDuration = 12f;
        [Tooltip("За сколько секунд потом стихает.")]
        [SerializeField, Min(0.1f)] private float m_SirenFade = 5f;

        // В сцене без ядра игры сюжета нет.
        [Inject(IsOptional = true)] private IStoryState m_State;

        private float m_SirenVolume;
        private float m_SirenTime;
        private bool m_IsOn;

        public void MethodInit()
        {
            if (m_Siren != null)
            {
                m_SirenVolume = m_Siren.volume;
            }
        }

        public void MethodStart()
        {
            m_IsOn = m_State != null && m_State.GetFlag(m_AlarmFlag);
            SetLights();

            if (m_State != null)
            {
                m_State.Changed += OnStoryChanged;
            }
        }

        public void CustomUpdate()
        {
            if (m_IsOn)
            {
                foreach (var rotor in m_Rotors)
                {
                    rotor.localRotation *= Quaternion.AngleAxis(m_TurnsPerMinute * 6f * Time.deltaTime, m_Axis);
                }
            }

            UpdateSiren();
        }

        private void OnStoryChanged(string key)
        {
            if (key != m_AlarmFlag || m_State.GetFlag(m_AlarmFlag) == m_IsOn)
            {
                return;
            }

            m_IsOn = !m_IsOn;
            SetLights();

            if (m_IsOn && m_Siren != null)
            {
                m_SirenTime = 0f;
                m_Siren.volume = m_SirenVolume;
                m_Siren.Play();
            }
        }

        private void SetLights()
        {
            foreach (var item in m_Lights)
            {
                item.SetActive(m_IsOn);
            }
        }

        private void UpdateSiren()
        {
            if (m_Siren == null || !m_Siren.isPlaying)
            {
                return;
            }

            // Тревогу сняли раньше, чем сирена стихла сама, - стихает сразу.
            m_SirenTime = m_IsOn ? m_SirenTime + Time.deltaTime : Mathf.Max(m_SirenTime, m_SirenDuration) + Time.deltaTime;
            float fade = (m_SirenTime - m_SirenDuration) / m_SirenFade;
            m_Siren.volume = m_SirenVolume * (1f - Mathf.Clamp01(fade));

            if (fade >= 1f)
            {
                m_Siren.Stop();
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
