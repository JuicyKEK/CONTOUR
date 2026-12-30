using System;
using System.Collections.Generic;
using Game.Scripts.Audio;
using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Data
{
    /// <summary>
    /// Одна дорожка звука действия. Дорожек у действия может быть несколько (например сопение и бряканье тарелками):
    /// все начинаются вместе с анимацией, каждая через свою задержку.
    /// </summary>
    [Serializable]
    public struct NpcActionSound
    {
        [Tooltip("Звук дорожки.")]
        [NpcClipPreview] public AudioClip Clip;

        [Tooltip("Через сколько секунд от начала анимации звучит дорожка. 0 - сразу. Если до этого началось другое " +
                 "действие со звуком, дорожка не прозвучит.")]
        [Min(0f)] public float Delay;

        [Tooltip("Громкость. 0 - полная (как 1).")]
        [Range(0f, 1f)] public float Volume;

        [Tooltip("Зациклить (например 'дыхание' в покое или 'бег' в погоне) - звучит, пока не начнётся другое действие " +
                 "с зацикленной дорожкой. Разовые звуки других действий играют поверх.")]
        public bool Loop;

        public float EffectiveVolume => Volume > 0f ? Volume : 1f;

        /// <summary>Есть хотя бы одна дорожка со звуком.</summary>
        public static bool HasAny(NpcActionSound[] sounds)
        {
            if (sounds == null)
            {
                return false;
            }

            foreach (var sound in sounds)
            {
                if (sound.Clip != null)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Есть хотя бы одна зацикленная дорожка со звуком.</summary>
        public static bool HasLoop(NpcActionSound[] sounds)
        {
            if (sounds == null)
            {
                return false;
            }

            foreach (var sound in sounds)
            {
                if (sound.Clip != null && sound.Loop)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>
    /// Звук действия: логический ключ, по которому его запрашивает код, граф или точка маршрута, и дорожки.
    /// </summary>
    [Serializable]
    public struct NpcSoundEntry
    {
        [Tooltip("Ключ действия: его называет код бота ('Roar', 'Kill', 'Knock'...), граф или точка маршрута. Может быть и " +
                 "именем состояния аниматора ('Grab_Throw').")]
        public string Key;

        [Tooltip("Звуки действия: одна дорожка или несколько (например сопение и бряканье тарелками).")]
        public NpcActionSound[] Sounds;
    }

    /// <summary>
    /// Голос бота в одном состоянии поведения: сопение, рык, бормотание - у каждого состояния своё.
    /// </summary>
    [Serializable]
    public struct NpcVoiceEntry
    {
        [Tooltip("Состояние поведения, в котором звучит этот голос.")]
        public NpcStateId State;

        [Tooltip("Звуки (выбирается случайный).")]
        [NpcClipPreview] public AudioClip[] Clips;

        [Tooltip("Звучать непрерывно (зациклить) вместо отдельных звуков через паузы.")]
        public bool Loop;

        [Tooltip("Пауза (сек) после окончания одного звука до следующего - случайно между min и max.")]
        public float MinInterval;
        public float MaxInterval;

        [Tooltip("Громкость. 0 - полная (как 1).")]
        [Range(0f, 1f)] public float Volume;

        public float EffectiveVolume => Volume > 0f ? Volume : 1f;
    }

    /// <summary>
    /// Длина спокойного шага на одной скорости: у медленной походки шаг короче.
    /// </summary>
    [Serializable]
    public struct NpcStepLength
    {
        [Tooltip("Скорость бота, м/с.")]
        [Min(0f)] public float Speed;

        [Tooltip("Длина шага на этой скорости, м: скорость, умноженная на время между касаниями пола в клипе.")]
        [Min(0.1f)] public float Distance;
    }

    /// <summary>
    /// Звуки одного типа бота (или одного его облика - см. NpcAppearance):
    ///  - действия по логическому ключу ("Chase", "Attack", "Transform"...);
    ///  - шаги: свои для спокойного шага и для бега;
    ///  - голос по состояниям поведения (в покое сопит, в погоне рычит и т.д.).
    /// Какая анимация играет по ключу - в профиле анимаций (NpcAnimationProfileSO). Звук анимации убийства - там же, у неё
    /// самой; нет своего - действие 'Kill' отсюда.
    /// </summary>
    [CreateAssetMenu(menuName = "NPC/Sound Profile", fileName = "NpcSoundProfile")]
    public class NpcSoundProfileSO : ScriptableObject
    {
        [Header("Действия")]
        [SerializeField] private NpcSoundEntry[] m_Actions = Array.Empty<NpcSoundEntry>();

        [Header("Шаги")]
        [Tooltip("Шаги приходят событиями анимации (функция Footstep у NpcAnimationEventRelay на объекте с Animator) - " +
                 "тогда бот сам их не считает. Выключено - бот звучит шагом каждые N метров пройденного пути.")]
        [SerializeField] private bool m_FootstepsFromAnimation;
        [SerializeField, NpcClipPreview] private AudioClip[] m_WalkSteps = Array.Empty<AudioClip>();
        [Tooltip("Шаги при быстром движении (погоня, бег). Пусто - звучат обычные шаги.")]
        [SerializeField, NpcClipPreview] private AudioClip[] m_RunSteps = Array.Empty<AudioClip>();
        [Tooltip("Со скорости (м/с) звучат шаги бега.")]
        [SerializeField, Min(0f)] private float m_RunSpeedThreshold = 3f;
        [Tooltip("Длина шага (метры) спокойным шагом и бегом.")]
        [SerializeField, Min(0.1f)] private float m_WalkStepDistance = 0.7f;
        [SerializeField, Min(0.1f)] private float m_RunStepDistance = 1.3f;
        [Tooltip("Длина спокойного шага по скоростям, если походок несколько: между скоростями списка - плавно, медленнее и " +
                 "быстрее - как у крайней. Порядок любой. Пусто - всегда Walk Step Distance. На шаги бега не влияет.")]
        [SerializeField] private NpcStepLength[] m_WalkStepLengths = Array.Empty<NpcStepLength>();
        [SerializeField, Range(0f, 1f)] private float m_StepVolume = 0.8f;
        [Tooltip("Громкость шагов бега. 0 - как у спокойного шага (Step Volume), больше 1 - громче записи.")]
        [SerializeField, Range(0f, 2f)] private float m_RunStepVolume;

        [Header("Голос по состояниям")]
        [SerializeField] private NpcVoiceEntry[] m_Voices = Array.Empty<NpcVoiceEntry>();

        [Header("Звук в пространстве")]
        [Tooltip("Для источников шагов и голоса, которые бот создаёт сам: ближе этого расстояния звук на полной громкости...")]
        [SerializeField, Min(0.1f)] private float m_MinDistance = 1f;
        [Tooltip("...и затихает к этому расстоянию. Звук действий берёт дальность из AudioSource на боте.")]
        [SerializeField, Min(0.2f)] private float m_MaxDistance = 20f;
        [Tooltip("Слышно ли бота с других этажей: действия, шаги и голос.")]
        [SerializeField] private FloorHearingSettings m_FloorHearing = new();

        private Dictionary<string, NpcActionSound[]> m_Lookup;

        public bool FootstepsFromAnimation => m_FootstepsFromAnimation;
        public AudioClip[] WalkSteps => m_WalkSteps ?? Array.Empty<AudioClip>();
        public AudioClip[] RunSteps => m_RunSteps != null && m_RunSteps.Length > 0 ? m_RunSteps : WalkSteps;
        public float RunSpeedThreshold => m_RunSpeedThreshold;
        public float StepVolume => m_StepVolume;
        public float RunStepVolume => m_RunStepVolume > 0f ? m_RunStepVolume : m_StepVolume;
        public float MinDistance => m_MinDistance;
        public float MaxDistance => Mathf.Max(m_MaxDistance, m_MinDistance + 0.1f);
        public FloorHearingSettings FloorHearing => m_FloorHearing;

        private void OnEnable()
        {
            // Ассет мог поменяться в инспекторе - таблицу ключей собираем заново.
            m_Lookup = null;
        }

        private void OnValidate()
        {
            m_Lookup = null;
        }

        /// <summary>
        /// Дорожки действия по ключу. False - звука у этого ключа нет.
        /// </summary>
        public bool TryGetAction(string key, out NpcActionSound[] sounds)
        {
            EnsureLookup();

            if (string.IsNullOrEmpty(key))
            {
                sounds = null;
                return false;
            }

            return m_Lookup.TryGetValue(key, out sounds);
        }

        /// <summary>Сколько метров от шага до шага на этой скорости.</summary>
        public float GetStepDistance(float speed)
        {
            if (speed >= m_RunSpeedThreshold)
            {
                return m_RunStepDistance;
            }

            if (m_WalkStepLengths == null || m_WalkStepLengths.Length == 0)
            {
                return m_WalkStepDistance;
            }

            // Ближайшие к скорости точки списка: снизу и сверху.
            int slower = -1;
            int faster = -1;

            for (int i = 0; i < m_WalkStepLengths.Length; i++)
            {
                float pointSpeed = m_WalkStepLengths[i].Speed;

                if (pointSpeed <= speed && (slower < 0 || pointSpeed > m_WalkStepLengths[slower].Speed))
                {
                    slower = i;
                }

                if (pointSpeed >= speed && (faster < 0 || pointSpeed < m_WalkStepLengths[faster].Speed))
                {
                    faster = i;
                }
            }

            var from = m_WalkStepLengths[slower >= 0 ? slower : faster];
            var to = m_WalkStepLengths[faster >= 0 ? faster : slower];
            return Mathf.Max(0.1f, Mathf.Lerp(from.Distance, to.Distance, Mathf.InverseLerp(from.Speed, to.Speed, speed)));
        }

        public bool TryGetVoice(NpcStateId state, out NpcVoiceEntry voice)
        {
            if (m_Voices != null)
            {
                for (int i = 0; i < m_Voices.Length; i++)
                {
                    if (m_Voices[i].State == state && m_Voices[i].Clips != null && m_Voices[i].Clips.Length > 0)
                    {
                        voice = m_Voices[i];
                        return true;
                    }
                }
            }

            voice = default;
            return false;
        }

        private void EnsureLookup()
        {
            if (m_Lookup != null)
            {
                return;
            }

            m_Lookup = new Dictionary<string, NpcActionSound[]>(m_Actions?.Length ?? 0);

            if (m_Actions == null)
            {
                return;
            }

            foreach (var entry in m_Actions)
            {
                if (!string.IsNullOrEmpty(entry.Key))
                {
                    m_Lookup[entry.Key] = entry.Sounds;
                }
            }
        }
    }
}
