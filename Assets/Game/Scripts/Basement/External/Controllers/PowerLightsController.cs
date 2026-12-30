using System;
using System.Collections.Generic;
using Game.Scripts.Basement.Runtime.Interfaces;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Basement.Controllers
{
    /// <summary>
    /// Обычный свет подвала (и зала лаборатории). Пока он не включён, горят только аварийные лампы. Включает его сюжет, когда рубильник дал
    /// питание (<see cref="IBasementStory"/>): лампы загораются с морганием по цепочке, от щитовой вдаль. Часть ламп мертва, часть так и мигает; какая
    /// именно - зависит от места лампы, поэтому после загрузки те же самые.
    /// Лампа - любой объект внутри группы, у которого есть ребёнок On (горящая колба и свет): он включается и выключается.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(140)]
    public class PowerLightsController : MonoBehaviour, ISequence, IUpdateSequence
    {
        private const string OnChildName = "On";

        private sealed class Lamp
        {
            public GameObject On;
            public float StartTime;
            public float NextToggle;
            public int BlinksLeft;
            public bool IsFlickering;
            public bool IsDone;
        }

        [Header("Группы ламп")]
        [Tooltip("Обычные лампы (Lights_Power).")]
        [SerializeField] private Transform m_PowerLights;
        [Tooltip("Аварийные лампы (Lights_Emergency).")]
        [SerializeField] private Transform m_EmergencyLights;
        [Tooltip("Аварийные гаснут, когда есть питание.")]
        [SerializeField] private bool m_EmergencyOffWithPower;

        [Header("Включение")]
        [Tooltip("Флаг сюжета: свет включён. Пусто - включает сюжет подвала (IBasementStory).")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_OnFlag;
        [Tooltip("Откуда бежит свет: щиток.")]
        [SerializeField] private Transform m_Origin;
        [Tooltip("С какой скоростью бежит, м/с.")]
        [SerializeField, Min(0.1f)] private float m_WaveSpeed = 11f;
        [Tooltip("Сколько раз лампа моргает, загораясь (от и до).")]
        [SerializeField] private Vector2Int m_StartBlinks = new(1, 4);

        [Header("Неисправные")]
        [Tooltip("Какая доля ламп не горит совсем.")]
        [SerializeField, Range(0f, 1f)] private float m_DeadShare = 0.12f;
        [Tooltip("Какая доля ламп так и мигает.")]
        [SerializeField, Range(0f, 1f)] private float m_FlickerShare = 0.14f;
        [Tooltip("Мигающая лампа: сколько секунд горит ровно между миганиями (от и до).")]
        [SerializeField] private Vector2 m_FlickerPause = new(0.8f, 6f);

        [Inject(IsOptional = true)] private IBasementStory m_Story;
        [Inject(IsOptional = true)] private IStoryState m_State;

        private readonly List<Lamp> m_Lamps = new();
        private IDisposable m_Subscription;
        private bool m_IsOn;

        public void MethodInit()
        {
            if (m_PowerLights == null)
            {
                return;
            }

            m_PowerLights.gameObject.SetActive(true);

            foreach (var part in m_PowerLights.GetComponentsInChildren<Transform>(true))
            {
                if (part.name != OnChildName)
                {
                    continue;
                }

                part.gameObject.SetActive(false);
                float share = GetShare(part.position);

                if (share >= m_DeadShare)
                {
                    m_Lamps.Add(new Lamp { On = part.gameObject, IsFlickering = share < m_DeadShare + m_FlickerShare });
                }
            }
        }

        public void MethodStart()
        {
            if (!string.IsNullOrEmpty(m_OnFlag))
            {
                BindFlag();
                return;
            }

            if (m_Story == null)
            {
                return;
            }

            if (m_Story.IsLightOn.CurrentValue)
            {
                TurnOnAtOnce();
            }

            m_Subscription = m_Story.IsLightOn.Skip(1).Where(isOn => isOn && !m_IsOn).Subscribe(_ => StartWave());
        }

        public void CustomUpdate()
        {
            if (!m_IsOn)
            {
                return;
            }

            float time = Time.time;

            foreach (var lamp in m_Lamps)
            {
                if (lamp.IsDone || time < lamp.StartTime || time < lamp.NextToggle)
                {
                    continue;
                }

                bool isLit = !lamp.On.activeSelf;
                lamp.On.SetActive(isLit);

                if (!isLit)
                {
                    lamp.NextToggle = time + UnityEngine.Random.Range(0.03f, 0.16f);
                }
                else if (lamp.BlinksLeft > 0)
                {
                    lamp.BlinksLeft--;
                    lamp.NextToggle = time + UnityEngine.Random.Range(0.04f, 0.12f);
                }
                else if (lamp.IsFlickering)
                {
                    lamp.BlinksLeft = UnityEngine.Random.Range(1, 5);
                    lamp.NextToggle = time + UnityEngine.Random.Range(m_FlickerPause.x, m_FlickerPause.y);
                }
                else
                {
                    lamp.IsDone = true;
                }
            }
        }

        private void BindFlag()
        {
            if (m_State == null)
            {
                return;
            }

            if (m_State.GetFlag(m_OnFlag))
            {
                TurnOnAtOnce();
                return;
            }

            m_State.Changed += OnStoryChanged;
        }

        private void OnStoryChanged(string key)
        {
            if (key == m_OnFlag && !m_IsOn && m_State.GetFlag(m_OnFlag))
            {
                StartWave();
            }
        }

        private void StartWave()
        {
            m_IsOn = true;
            var origin = m_Origin != null ? m_Origin.position : transform.position;

            foreach (var lamp in m_Lamps)
            {
                float distance = Vector3.Distance(origin, lamp.On.transform.position);
                lamp.StartTime = Time.time + distance / m_WaveSpeed + UnityEngine.Random.Range(0f, 0.25f);
                lamp.BlinksLeft = UnityEngine.Random.Range(m_StartBlinks.x, m_StartBlinks.y + 1);
            }

            UpdateEmergency();
        }

        private void TurnOnAtOnce()
        {
            m_IsOn = true;

            foreach (var lamp in m_Lamps)
            {
                lamp.On.SetActive(true);
                lamp.IsDone = !lamp.IsFlickering;
                lamp.NextToggle = Time.time + UnityEngine.Random.Range(m_FlickerPause.x, m_FlickerPause.y);
            }

            UpdateEmergency();
        }

        private void UpdateEmergency()
        {
            if (m_EmergencyLights != null && m_EmergencyOffWithPower)
            {
                m_EmergencyLights.gameObject.SetActive(false);
            }
        }

        /// <summary>Постоянное число 0..1 для этого места.</summary>
        private static float GetShare(Vector3 position)
        {
            return Mathf.Repeat(Mathf.Sin(position.x * 12.9898f + position.z * 78.233f) * 43758.547f, 1f);
        }

        private void OnDestroy()
        {
            m_Subscription?.Dispose();

            if (m_State != null)
            {
                m_State.Changed -= OnStoryChanged;
            }
        }
    }
}
