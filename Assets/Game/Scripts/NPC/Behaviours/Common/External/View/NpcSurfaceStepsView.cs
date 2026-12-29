using System;
using Game.Scripts.Audio.Footsteps;
using Game.Scripts.NPC.Runtime.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Behaviours.Common.View
{
    /// <summary>
    /// Свои шаги монстра на особой поверхности (вода в подвале). Луч вниз находит пол под ботом и его метку FootstepSurface
    /// (ту же, по которой звучат шаги игрока). Если для этой поверхности здесь заданы звуки, обычные шаги бота (источник
    /// Footsteps) глушатся, и на каждый шаг звучит свой звук. Моменты шагов прежние: по пройденному пути или по событиям
    /// анимации (NpcController.FootstepCount), поэтому в профиле звуков бота обычные шаги должны быть. Поверхности нет в
    /// списке или компонента на боте нет - шаги звучат как раньше.
    /// </summary>
    [JDIMonoController]
    public class NpcSurfaceStepsView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [Serializable]
        public class SurfaceSteps
        {
            [Tooltip("Поверхность пола (метка FootstepSurface, та же, что для шагов игрока), например FootstepSurface_Water.")]
            public FootstepSurfaceSO Surface;

            [Tooltip("Шаги шагом по этой поверхности (случайный, не повторяя предыдущий).")]
            public AudioClip[] WalkClips = Array.Empty<AudioClip>();

            [Tooltip("Шаги бегом. Пусто - звучат шаги шагом.")]
            public AudioClip[] RunClips = Array.Empty<AudioClip>();

            [Tooltip("Громкость шага.")]
            [Range(0f, 1f)] public float Volume = 1f;

            [Tooltip("Громкость шага бегом. 0 - как у шага (Volume).")]
            [Range(0f, 1f)] public float RunVolume;
        }

        // Луч вниз начинается над корнем бота (корень стоит на полу).
        private const float ProbeHeight = 0.5f;
        private const int MaxHits = 8;
        private const string FootstepSourceName = "Footsteps";

        [Tooltip("Бот (NpcController). Пусто - ищется на этом объекте и выше.")]
        [SerializeField] private NpcController m_Npc;

        [Tooltip("Источник обычных шагов бота. Пусто - дочерний объект Footsteps, который бот создаёт сам.")]
        [SerializeField] private AudioSource m_FootstepSource;

        [Tooltip("Свои шаги по поверхностям. Поверхности нет в списке - обычные шаги из профиля звуков бота.")]
        [SerializeField] private SurfaceSteps[] m_Surfaces = Array.Empty<SurfaceSteps>();

        [Header("Пол под ногами")]
        [Tooltip("Что считается полом для луча вниз (по умолчанию всё, кроме Ignore Raycast).")]
        [SerializeField] private LayerMask m_GroundMask = ~(1 << 2);

        [Tooltip("Как глубоко под корнем бота искать пол, м.")]
        [SerializeField, Min(0.05f)] private float m_ProbeDepth = 0.6f;

        [Tooltip("Как часто проверять пол под ногами, с.")]
        [SerializeField, Min(0.02f)] private float m_ProbeInterval = 0.2f;

        [Header("Отладка")]
        [Tooltip("Писать в консоль, когда бот ступил на поверхность со своими шагами и сошёл с неё.")]
        [SerializeField] private bool m_LogChanges;

        private readonly RaycastHit[] m_Hits = new RaycastHit[MaxHits];
        private FootstepSurfaceResolver m_Resolver;
        private NavMeshAgent m_Agent;
        private AudioSource m_Source;
        private AudioClip m_LastClip;
        private int m_LastFootstepCount;
        private int m_Current = -1;
        private float m_ProbeTimer;

        /// <summary>Сколько своих шагов прозвучало (для проверок).</summary>
        public int StepCount { get; private set; }

        /// <summary>Поверхность со своими шагами под ботом; null - обычные шаги.</summary>
        public FootstepSurfaceSO CurrentSurface => m_Current >= 0 ? m_Surfaces[m_Current].Surface : null;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_Npc == null)
            {
                m_Npc = GetComponentInParent<NpcController>();
            }

            if (m_Npc == null)
            {
                Debug.LogWarning($"[NPC] '{name}': у NpcSurfaceStepsView нет бота (NpcController) - шаги как раньше.", this);
                return;
            }

            m_Agent = m_Npc.GetComponent<NavMeshAgent>();
            m_Resolver = new FootstepSurfaceResolver(null);
            m_LastFootstepCount = m_Npc.FootstepCount;
        }

        public void CustomUpdate()
        {
            if (m_Npc == null || m_Resolver == null || !isActiveAndEnabled)
            {
                return;
            }

            m_ProbeTimer -= Time.deltaTime;

            if (m_ProbeTimer <= 0f)
            {
                m_ProbeTimer = m_ProbeInterval;
                SetCurrent(FindSurfaceIndex());
            }

            int count = m_Npc.FootstepCount;

            if (count == m_LastFootstepCount)
            {
                return;
            }

            m_LastFootstepCount = count;

            if (m_Current >= 0)
            {
                PlayStep(m_Surfaces[m_Current]);
            }
        }

        private int FindSurfaceIndex()
        {
            var self = m_Npc.transform;
            var origin = self.position + Vector3.up * ProbeHeight;
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, m_Hits, ProbeHeight + m_ProbeDepth, m_GroundMask,
                QueryTriggerInteraction.Ignore);
            int nearest = -1;

            for (int i = 0; i < count; i++)
            {
                if (m_Hits[i].collider.transform.IsChildOf(self) || nearest >= 0 && m_Hits[i].distance >= m_Hits[nearest].distance)
                {
                    continue;
                }

                nearest = i;
            }

            if (nearest < 0)
            {
                return -1;
            }

            var surface = m_Resolver.Resolve(m_Hits[nearest].collider, m_Hits[nearest].point);

            for (int i = 0; surface != null && i < m_Surfaces.Length; i++)
            {
                if (m_Surfaces[i] != null && m_Surfaces[i].Surface == surface)
                {
                    return i;
                }
            }

            return -1;
        }

        private void SetCurrent(int index)
        {
            if (index == m_Current)
            {
                return;
            }

            m_Current = index;

            if (m_FootstepSource == null)
            {
                m_FootstepSource = FindFootstepSource();
            }

            if (m_FootstepSource != null)
            {
                m_FootstepSource.mute = index >= 0;
            }

            if (m_LogChanges)
            {
                Debug.Log($"[NPC] {m_Npc.name}: шаги - {(index >= 0 ? $"свои, поверхность '{m_Surfaces[index].Surface.name}'" : "обычные")}", this);
            }
        }

        private AudioSource FindFootstepSource()
        {
            var child = m_Npc.transform.Find(FootstepSourceName);
            return child != null ? child.GetComponent<AudioSource>() : null;
        }

        private void PlayStep(SurfaceSteps steps)
        {
            float threshold = m_Npc.Definition != null && m_Npc.Definition.SoundProfile != null
                ? m_Npc.Definition.SoundProfile.RunSpeedThreshold
                : float.MaxValue;
            var velocity = m_Agent != null ? m_Agent.velocity : Vector3.zero;
            velocity.y = 0f;
            bool isRunning = velocity.magnitude >= threshold;
            var clips = isRunning && steps.RunClips != null && steps.RunClips.Length > 0 ? steps.RunClips : steps.WalkClips;
            var clip = PickClip(clips);

            if (clip == null || !EnsureSource())
            {
                return;
            }

            float volume = isRunning && steps.RunVolume > 0f ? steps.RunVolume : steps.Volume;
            m_Source.minDistance = m_FootstepSource.minDistance;
            m_Source.maxDistance = m_FootstepSource.maxDistance;
            m_Source.pitch = UnityEngine.Random.Range(0.92f, 1.08f);
            m_Source.PlayOneShot(clip, volume);
            m_LastClip = clip;
            StepCount++;
        }

        private AudioClip PickClip(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0)
            {
                return null;
            }

            var clip = clips[UnityEngine.Random.Range(0, clips.Length)];

            if (clip == m_LastClip && clips.Length > 1)
            {
                clip = clips[(Array.IndexOf(clips, clip) + 1 + UnityEngine.Random.Range(0, clips.Length - 1)) % clips.Length];
            }

            return clip;
        }

        // Свой источник - копия источника обычных шагов (группа микшера, дальность, затухание).
        private bool EnsureSource()
        {
            if (m_Source != null)
            {
                return true;
            }

            if (m_FootstepSource == null)
            {
                return false;
            }

            var holder = new GameObject("SurfaceSteps");
            holder.transform.SetParent(m_FootstepSource.transform, false);
            m_Source = holder.AddComponent<AudioSource>();
            m_Source.playOnAwake = false;
            m_Source.loop = false;
            m_Source.outputAudioMixerGroup = m_FootstepSource.outputAudioMixerGroup;
            m_Source.priority = m_FootstepSource.priority;
            m_Source.volume = m_FootstepSource.volume;
            m_Source.spatialBlend = m_FootstepSource.spatialBlend;
            m_Source.rolloffMode = m_FootstepSource.rolloffMode;
            m_Source.dopplerLevel = m_FootstepSource.dopplerLevel;
            m_Source.spread = m_FootstepSource.spread;
            m_Source.reverbZoneMix = m_FootstepSource.reverbZoneMix;

            if (m_FootstepSource.rolloffMode == AudioRolloffMode.Custom)
            {
                m_Source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, m_FootstepSource.GetCustomCurve(AudioSourceCurveType.CustomRolloff));
            }

            return true;
        }

        private void OnDisable()
        {
            if (m_FootstepSource != null)
            {
                m_FootstepSource.mute = false;
            }

            m_Current = -1;
        }
    }
}
