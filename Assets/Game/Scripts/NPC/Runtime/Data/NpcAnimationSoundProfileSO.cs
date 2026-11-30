using System;
using System.Collections.Generic;
using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Data
{
    /// <summary>
    /// Одна дорожка звука действия. Дорожек у анимации может быть несколько (например сопение и бряканье тарелками):
    /// все начинаются вместе с анимацией, каждая через свою задержку.
    /// </summary>
    [Serializable]
    public struct NpcActionSound
    {
        [Tooltip("Звук дорожки.")]
        public AudioClip Clip;

        [Tooltip("Через сколько секунд от начала анимации звучит дорожка. 0 - сразу. Если до этого началось другое " +
                 "действие со звуком, дорожка не прозвучит.")]
        [Min(0f)] public float Delay;

        [Tooltip("Громкость. 0 - полная (как 1).")]
        [Range(0f, 1f)] public float Volume;

        [Tooltip("Зациклить (например 'дыхание' в покое или 'бег' в погоне) - звучит, пока не начнётся другое действие " +
                 "с зацикленной дорожкой. Разовые звуки других действий играют поверх.")]
        public bool Loop;

        public float EffectiveVolume => Volume > 0f ? Volume : 1f;
    }

    [Serializable]
    public struct NpcAnimationSoundEntry
    {
        [Tooltip("Логический ключ, по которому код запрашивает анимацию/звук (например 'Patrol', 'Chase', 'Attack', 'Transform', 'Eat').")]
        public string Key;

        [Tooltip("Имя триггера Animator, который срабатывает по этому ключу. Пусто - если в контроллере аниматора есть " +
                 "триггер с именем ключа, сработает он.")]
        public string AnimatorTrigger;

        [Tooltip("Звуки, проигрываемые вместе с анимацией: одна дорожка или несколько (например сопение и бряканье " +
                 "тарелками). Пусто - анимация без звука.")]
        public NpcActionSound[] Sounds;

        /// <summary>Есть хотя бы одна дорожка со звуком.</summary>
        public bool HasSounds
        {
            get
            {
                if (Sounds == null)
                {
                    return false;
                }

                foreach (var sound in Sounds)
                {
                    if (sound.Clip != null)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>Есть хотя бы одна зацикленная дорожка со звуком.</summary>
        public bool HasLoop
        {
            get
            {
                if (Sounds == null)
                {
                    return false;
                }

                foreach (var sound in Sounds)
                {
                    if (sound.Clip != null && sound.Loop)
                    {
                        return true;
                    }
                }

                return false;
            }
        }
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
        public AudioClip[] Clips;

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
    /// Анимация прохода в дверной проём (NpcDoorway): бота ведут через проём по кривой Progress, аниматор играет
    /// состояние AnimatorState. Клип сделан под эту кривую: StartDistance - где перед проёмом клип начинается,
    /// Travel - сколько метров бот проходит за клип.
    /// </summary>
    [Serializable]
    public struct NpcDoorwayClip
    {
        [Tooltip("Состояние аниматора с анимацией прохода (например 'Door_Pass', 'Door_Squeeze').")]
        public string AnimatorState;

        [Tooltip("Включено - этой анимацией бот пробегает проём (когда бежит), выключено - проходит шагом.")]
        public bool Run;

        [Tooltip("За сколько метров до проёма начинается анимация.")]
        [Min(0f)] public float StartDistance;

        [Tooltip("Сколько метров бот проходит за всю анимацию.")]
        [Min(0f)] public float Travel;

        [Tooltip("Длительность анимации (с).")]
        [Min(0f)] public float Duration;

        [Tooltip("Доля пройденного пути (0..1) от доли времени (0..1): по этой кривой бота ведут через проём, " +
                 "под неё в клипе поставлены шаги (где он замедляется, протискиваясь).")]
        public AnimationCurve Progress;
    }

    [Serializable]
    public struct NpcKillClip
    {
        [Tooltip("Состояние аниматора с анимацией убийства (например 'Kill_Pounce').")]
        public string AnimatorState;

        [Tooltip("Длительность анимации (с).")]
        [Min(0f)] public float Duration;

        [Tooltip("Через сколько секунд от начала анимации экран начинает темнеть (дальше - возврат к сохранению).")]
        [Min(0f)] public float FadeAt;

        [Tooltip("На каком расстоянии от игрока (м, по полу) бот встаёт к нему лицом в начале анимации - так она сделана.")]
        [Min(0f)] public float Distance;

        [Tooltip("Куда за анимацию уходит голова игрока от того места, где он стоял (м; x - вправо от него, y - вперёд, " +
                 "к боту; падает назад - y меньше 0). Если на этом пути стена или мебель, анимация не выбирается - " +
                 "иначе камера окажется в стене или за ней. Ноль - не проверять.")]
        public Vector2 EndOffset;

        [Tooltip("Затемнение экрана по ходу анимации до FadeAt (например, игрок задыхается): по горизонтали - секунды от " +
                 "начала анимации, по вертикали - 0 нет, 1 чёрный экран. Пустая кривая - не темнеет.")]
        public AnimationCurve Darkness;

        [Tooltip("Виньетка при удушье до FadeAt: чёрное кольцо сужается от краёв экрана к центру (по горизонтали - секунды " +
                 "от начала анимации, по вертикали - 0 нет, 1 сомкнулась: экран чёрный). Пустая кривая - без виньетки.")]
        public AnimationCurve Vignette;
    }

    /// <summary>
    /// Анимации и звуки одного типа бота (или одного его облика - см. NpcAppearance):
    ///  - действия по логическому ключу ("Chase", "Attack", "Transform"...) - триггер аниматора и звук;
    ///  - шаги: свои для спокойного шага и для бега;
    ///  - голос по состояниям поведения (в покое сопит, в погоне рычит и т.д.).
    /// Код состояний запрашивает всё только по ключу/состоянию - набор анимаций и звуков меняется данными.
    ///
    /// Параметры аниматора, которые бот выставляет сам каждый кадр, если они есть в контроллере:
    /// Speed (float, м/с), State (int, NpcStateId), IsAggressive (bool), Anger (float 0..1).
    /// </summary>
    [CreateAssetMenu(menuName = "NPC/Animation Sound Profile", fileName = "NpcAnimationSoundProfile")]
    public class NpcAnimationSoundProfileSO : ScriptableObject
    {
        [SerializeField] private NpcAnimationSoundEntry[] m_Entries = Array.Empty<NpcAnimationSoundEntry>();

        [Header("Шаги")]
        [Tooltip("Шаги приходят событиями анимации (функция Footstep у NpcAnimationEventRelay на объекте с Animator) - " +
                 "тогда бот сам их не считает. Выключено - бот звучит шагом каждые N метров пройденного пути.")]
        [SerializeField] private bool m_FootstepsFromAnimation;
        [SerializeField] private AudioClip[] m_WalkSteps = Array.Empty<AudioClip>();
        [Tooltip("Шаги при быстром движении (погоня, бег). Пусто - звучат обычные шаги.")]
        [SerializeField] private AudioClip[] m_RunSteps = Array.Empty<AudioClip>();
        [Tooltip("Со скорости (м/с) звучат шаги бега.")]
        [SerializeField, Min(0f)] private float m_RunSpeedThreshold = 3f;
        [Tooltip("Длина шага (метры) спокойным шагом и бегом.")]
        [SerializeField, Min(0.1f)] private float m_WalkStepDistance = 0.7f;
        [SerializeField, Min(0.1f)] private float m_RunStepDistance = 1.3f;
        [SerializeField, Range(0f, 1f)] private float m_StepVolume = 0.8f;

        [Header("Голос по состояниям")]
        [SerializeField] private NpcVoiceEntry[] m_Voices = Array.Empty<NpcVoiceEntry>();

        [Header("Проход в дверной проём (NpcDoorway)")]
        [Tooltip("Анимации прохода в проём: шагом и бегом. Пусто - бот идёт через проём обычной походкой.")]
        [SerializeField] private NpcDoorwayClip[] m_DoorwayClips = Array.Empty<NpcDoorwayClip>();

        [Header("Убийство от первого лица")]
        [Tooltip("Анимации убийства: при поимке берётся случайная, камера игрока идёт за костью глаз игрока в скелете бота. " +
                 "Пусто - бот играет действие 'Kill', как раньше.")]
        [SerializeField] private NpcKillClip[] m_KillClips = Array.Empty<NpcKillClip>();
        [Tooltip("Кость в скелете бота, где в анимациях убийства глаза игрока (ось Y - вверх, Z - куда он смотрит).")]
        [SerializeField] private string m_KillEyeBone = "PlayerEye";

        [Header("Звук в пространстве")]
        [Tooltip("Для источников шагов и голоса, которые бот создаёт сам: ближе этого расстояния звук на полной громкости...")]
        [SerializeField, Min(0.1f)] private float m_MinDistance = 1f;
        [Tooltip("...и затихает к этому расстоянию.")]
        [SerializeField, Min(0.2f)] private float m_MaxDistance = 20f;

        private Dictionary<string, NpcAnimationSoundEntry> m_Lookup;

        public bool FootstepsFromAnimation => m_FootstepsFromAnimation;
        public AudioClip[] WalkSteps => m_WalkSteps ?? Array.Empty<AudioClip>();
        public AudioClip[] RunSteps => m_RunSteps != null && m_RunSteps.Length > 0 ? m_RunSteps : WalkSteps;
        public float RunSpeedThreshold => m_RunSpeedThreshold;
        public float WalkStepDistance => m_WalkStepDistance;
        public float RunStepDistance => m_RunStepDistance;
        public float StepVolume => m_StepVolume;
        public float MinDistance => m_MinDistance;
        public float MaxDistance => Mathf.Max(m_MaxDistance, m_MinDistance + 0.1f);

        public bool HasDoorwayClips => m_DoorwayClips != null && m_DoorwayClips.Length > 0;
        public bool HasKillClips => m_KillClips != null && m_KillClips.Length > 0;
        public string KillEyeBone => m_KillEyeBone;

        /// <summary>
        /// Случайная анимация убийства из тех, для которых fits вернул true (fits null - из всех). False - таких нет.
        /// </summary>
        public bool TryGetRandomKillClip(Predicate<NpcKillClip> fits, out NpcKillClip clip)
        {
            clip = default;

            if (!HasKillClips)
            {
                return false;
            }

            var candidates = new List<NpcKillClip>();

            foreach (var c in m_KillClips)
            {
                if (!string.IsNullOrEmpty(c.AnimatorState) && (fits == null || fits(c)))
                {
                    candidates.Add(c);
                }
            }

            if (candidates.Count == 0)
            {
                return false;
            }

            clip = candidates[UnityEngine.Random.Range(0, candidates.Count)];
            return true;
        }

        /// <summary>
        /// Анимация прохода в проём для бега (run) или шага; нет такой - любая из заданных.
        /// </summary>
        public bool TryGetDoorwayClip(bool run, out NpcDoorwayClip clip)
        {
            clip = default;

            if (!HasDoorwayClips)
            {
                return false;
            }

            foreach (var c in m_DoorwayClips)
            {
                if (c.Run == run && !string.IsNullOrEmpty(c.AnimatorState))
                {
                    clip = c;
                    return true;
                }
            }

            clip = m_DoorwayClips[0];
            return !string.IsNullOrEmpty(clip.AnimatorState);
        }

        private void OnEnable()
        {
            // Ассет мог поменяться в инспекторе - таблицу ключей собираем заново.
            m_Lookup = null;
        }

        private void OnValidate()
        {
            m_Lookup = null;
        }

        private void EnsureLookup()
        {
            if (m_Lookup != null)
            {
                return;
            }

            m_Lookup = new Dictionary<string, NpcAnimationSoundEntry>(m_Entries?.Length ?? 0);

            if (m_Entries == null)
            {
                return;
            }

            foreach (var entry in m_Entries)
            {
                if (!string.IsNullOrEmpty(entry.Key))
                {
                    m_Lookup[entry.Key] = entry;
                }
            }
        }

        public bool TryGet(string key, out NpcAnimationSoundEntry entry)
        {
            EnsureLookup();

            if (string.IsNullOrEmpty(key))
            {
                entry = default;
                return false;
            }

            return m_Lookup.TryGetValue(key, out entry);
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
    }
}
