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
    /// Анимация "выбить дверь с разбега" (шаг графа "NPC/Break Door"): бот встаёт в StartDistance метров перед дверью
    /// лицом к ней, клип идёт с первого кадра, в BreakTime дверь вылетает, в конце бот стоит там, где кончился клип.
    /// </summary>
    [Serializable]
    public struct NpcDoorBreakClip
    {
        [Tooltip("Состояние аниматора с анимацией (например 'Door_Break'). Пусто - анимации нет.")]
        public string AnimatorState;

        [Tooltip("Длительность анимации (с).")]
        [Min(0f)] public float Duration;

        [Tooltip("За сколько метров до двери (по полу) начинается разбег - так сделана анимация.")]
        [Min(0f)] public float StartDistance;

        [Tooltip("Через сколько секунд от начала анимации дверь вылетает (удар плечом).")]
        [Min(0f)] public float BreakTime;

        [Tooltip("Где бот стоит в конце анимации от места начала разбега (м; x - вправо, y - вперёд, к двери).")]
        public Vector2 EndOffset;

        [Tooltip("Состояние аниматора после анимации (сразу, без перехода: тело уже там, где кончился клип).")]
        public string ExitState;
    }

    /// <summary>
    /// Анимация "схватить и бросить игрока" (шаг графа "NPC/Grab And Throw Player"): как убийство от первого лица - бот
    /// встаёт к игроку лицом на Distance, камера игрока в кости глаз игрока; в ReleaseTime игрока отпускают, дальше он
    /// летит сам (IPlayerThrow) с этой скоростью.
    /// Бросок по точке (у шага графа задан ключ точки): бот не встаёт к игроку, а хватает его с места - сам делает не
    /// больше одного шага (StepLength), а игрока плавно подтягивает к себе к GrabTime.
    /// </summary>
    [Serializable]
    public struct NpcThrowClip
    {
        [Tooltip("Состояние аниматора с анимацией (например 'Grab_Throw'). Пусто - анимации нет.")]
        public string AnimatorState;

        [Tooltip("Длительность анимации (с).")]
        [Min(0f)] public float Duration;

        [Tooltip("На каком расстоянии от игрока (м, по полу) бот встаёт к нему лицом в начале анимации.")]
        [Min(0f)] public float Distance;

        [Tooltip("Через сколько секунд от начала анимации игрока отпускают (бросок).")]
        [Min(0f)] public float ReleaseTime;

        [Tooltip("Где глаза игрока в момент броска, в осях бота (м; x - вправо, y - вверх, z - вперёд). Нужно, только " +
                 "если аниматор не играет эту анимацию (её ещё нет в контроллере) - иначе берётся кость глаз.")]
        public Vector3 ReleaseEye;

        [Tooltip("Скорость игрока в момент броска, в осях бота (м/с; z - вперёд, куда бросает).")]
        public Vector3 ReleaseVelocity;

        [Tooltip("Где бот стоит в конце анимации от места, где она началась (м; x - вправо, y - вперёд).")]
        public Vector2 EndOffset;

        [Tooltip("Состояние аниматора после анимации (сразу, без перехода).")]
        public string ExitState;

        [Tooltip("Бросок по точке: через сколько секунд от начала анимации руки бота берут игрока. К этому времени вид и " +
                 "тело игрока плавно переезжают туда, где игрок в анимации (кость глаз в кадре 0). 0 - вид переносится сразу.")]
        [Min(0f)] public float GrabTime;

        [Tooltip("Бросок по точке: когда бот делает свой единственный шаг (с от начала анимации, от - до; в анимации это " +
                 "шаги разворота).")]
        public Vector2 StepTime;

        [Tooltip("Бросок по точке: самый длинный шаг бота, м (не длиннее шага его ходьбы). 0 - бот не шагает, игрока " +
                 "только подтягивает.")]
        [Min(0f)] public float StepLength;

        [Tooltip("Бросок по точке: бот шагает вперёд, к игроку, только если иначе подтягивать игрока пришлось бы дальше " +
                 "этого (м, по полу).")]
        [Min(0f)] public float StepFromDistance;
    }

    /// <summary>
    /// Анимация перелезания по связи NavMesh (NpcClimbLink): бот стоит в начале связи лицом туда, откуда анимация
    /// начинается, клип идёт с первого кадра, тело уходит так, как в клипе (корень объекта стоит на месте начала), в конце
    /// бот сразу стоит там, где его оставила анимация (EndOffset, EndTurn), аниматор - в ExitState без перехода.
    /// </summary>
    [Serializable]
    public struct NpcClimbClip
    {
        [Tooltip("Состояние аниматора с анимацией (например 'Table_Climb_Over'). По этому имени связь (NpcClimbLink) " +
                 "выбирает анимацию.")]
        public string AnimatorState;

        [Tooltip("Длительность анимации (с).")]
        [Min(0f)] public float Duration;

        [Tooltip("Где бот стоит в конце анимации от места, где она началась (м; x - вправо, y - вперёд).")]
        public Vector2 EndOffset;

        [Tooltip("На сколько метров бот в конце анимации выше (+) или ниже (-), чем в начале (подъём на другой этаж). " +
                 "0 - тот же пол.")]
        public float EndHeight;

        [Tooltip("На сколько градусов бот повёрнут в конце анимации от того, как стоял в начале (по часовой, вид сверху).")]
        public float EndTurn;

        [Tooltip("Состояние аниматора после анимации (сразу, без перехода: тело уже в его кадре 0).")]
        public string ExitState;

        [Tooltip("Кость тела (например 'Hips'): пока идёт анимация, капсула бота идёт за ней по полу, к концу - точно " +
                 "туда, где бот встанет. Пусто - капсула стоит на месте начала до конца анимации.")]
        public string BodyBone;
    }

    /// <summary>
    /// Анимация "захлопнуть дверь рукой" (NpcController.SlamDoorShut): бот на своём месте тянется к двери, в SlamTime
    /// дверь захлопывается и запирается, в конце анимации бот снова в спокойном поведении.
    /// </summary>
    [Serializable]
    public struct NpcDoorSlamClip
    {
        [Tooltip("Состояние аниматора с анимацией (например 'Door_Slam_Reach'). Пусто - анимации нет.")]
        public string AnimatorState;

        [Tooltip("Длительность анимации (с).")]
        [Min(0f)] public float Duration;

        [Tooltip("Через сколько секунд от начала анимации рука толкает створку и дверь захлопывается.")]
        [Min(0f)] public float SlamTime;
    }

    /// <summary>
    /// Промежуточная анимация между состояниями аниматора (встаёт из-за стола, садится за стол): бот переходит из одного
    /// состояния в другое не сразу, а через неё (NpcAnimatorDriver).
    /// </summary>
    [Serializable]
    public struct NpcTransitionClip
    {
        [Tooltip("Из каких состояний аниматора (например 'Eat_Soup', 'Drink_Tea').")]
        public string[] From;

        [Tooltip("В какие состояния аниматора (например 'Idle').")]
        public string[] To;

        [Tooltip("Состояние аниматора с промежуточной анимацией (например 'Table_Stand_Up').")]
        public string AnimatorState;

        [Tooltip("Длительность анимации (с): потом - то состояние, куда бот шёл.")]
        [Min(0f)] public float Duration;
    }

    /// <summary>
    /// Анимации и звуки одного типа бота (или одного его облика - см. NpcAppearance):
    ///  - действия по логическому ключу ("Chase", "Attack", "Transform"...) - триггер аниматора и звук;
    ///  - шаги: свои для спокойного шага и для бега;
    ///  - голос по состояниям поведения (в покое сопит, в погоне рычит и т.д.).
    /// Код состояний запрашивает всё только по ключу/состоянию - набор анимаций и звуков меняется данными.
    ///
    /// Параметры аниматора, которые бот выставляет сам каждый кадр, если они есть в контроллере:
    /// Speed (float, м/с), State (int, NpcStateId), IsAggressive (bool), Anger (float 0..1),
    /// RunSpeedMultiplier (float, множитель скорости бега - только если задана скорость клипа бега).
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

        [Header("Скорость анимации бега")]
        [Tooltip("Скорость клипа бега, м/с при масштабе бота 1 (сколько модель проходит за секунду клипа). Задано - бот " +
                 "каждый кадр выставляет параметр аниматора RunSpeedMultiplier = скорость бота / (эта скорость × масштаб бота); " +
                 "в контроллере он - множитель скорости состояния бега, и бег ускоряется или замедляется под скорость. " +
                 "0 - параметр не выставляется, бег играет как есть.")]
        [SerializeField, Min(0f)] private float m_RunClipSpeed;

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

        [Header("Выбить дверь с разбега")]
        [SerializeField] private NpcDoorBreakClip m_DoorBreak;

        [Header("Схватить и бросить игрока")]
        [Tooltip("Камера игрока до броска - в кости глаз игрока (поле выше).")]
        [SerializeField] private NpcThrowClip m_Throw;

        [Header("Перелезание по связи NavMesh (NpcClimbLink)")]
        [Tooltip("Анимации перелезания (через стол, завал). Пусто - бот связи перелезания не проходит: они вне его пути.")]
        [SerializeField] private NpcClimbClip[] m_ClimbClips = Array.Empty<NpcClimbClip>();

        [Header("Промежуточные анимации")]
        [Tooltip("Встаёт из-за стола, садится за стол: из каких состояний аниматора в какие - через какую анимацию. Новая " +
                 "команда или движение бота её прерывает. Пусто - бот переходит сразу.")]
        [SerializeField] private NpcTransitionClip[] m_TransitionClips = Array.Empty<NpcTransitionClip>();

        [Header("Захлопнуть дверь рукой")]
        [SerializeField] private NpcDoorSlamClip m_DoorSlam;

        [Header("Убийство не вставая (монстр в ванне)")]
        [Tooltip("Игрок подошёл к вытянутым рукам (NpcTypeDefinitionSO 'Агрессия не вставая'): бот остаётся на месте, игрока " +
                 "подтягивает к нему - камера в кости глаз игрока (поле выше). В случайный выбор убийств не входит. " +
                 "Distance и EndOffset здесь не используются. Пусто - бот играет действие 'Kill'.")]
        [SerializeField] private NpcKillClip m_ReachKill;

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
        public float RunClipSpeed => m_RunClipSpeed;
        public float WalkStepDistance => m_WalkStepDistance;
        public float RunStepDistance => m_RunStepDistance;
        public float StepVolume => m_StepVolume;
        public float MinDistance => m_MinDistance;
        public float MaxDistance => Mathf.Max(m_MaxDistance, m_MinDistance + 0.1f);

        public bool HasDoorwayClips => m_DoorwayClips != null && m_DoorwayClips.Length > 0;
        public bool HasKillClips => m_KillClips != null && m_KillClips.Length > 0;
        public IReadOnlyList<NpcKillClip> KillClips => m_KillClips ?? Array.Empty<NpcKillClip>();
        public string KillEyeBone => m_KillEyeBone;
        public bool HasDoorBreak => !string.IsNullOrEmpty(m_DoorBreak.AnimatorState);
        public NpcDoorBreakClip DoorBreak => m_DoorBreak;
        public bool HasThrow => !string.IsNullOrEmpty(m_Throw.AnimatorState);
        public NpcThrowClip Throw => m_Throw;
        public bool HasClimbClips => m_ClimbClips != null && m_ClimbClips.Length > 0;
        public IReadOnlyList<NpcTransitionClip> TransitionClips => m_TransitionClips ?? Array.Empty<NpcTransitionClip>();
        public bool HasDoorSlam => !string.IsNullOrEmpty(m_DoorSlam.AnimatorState);
        public NpcDoorSlamClip DoorSlam => m_DoorSlam;
        public bool HasReachKill => !string.IsNullOrEmpty(m_ReachKill.AnimatorState);
        public NpcKillClip ReachKill => m_ReachKill;

        /// <summary>
        /// Анимация перелезания с этим состоянием аниматора. False - такой нет.
        /// </summary>
        public bool TryGetClimbClip(string animatorState, out NpcClimbClip clip)
        {
            clip = default;

            if (!HasClimbClips || string.IsNullOrEmpty(animatorState))
            {
                return false;
            }

            foreach (var c in m_ClimbClips)
            {
                if (c.AnimatorState == animatorState)
                {
                    clip = c;
                    return true;
                }
            }

            return false;
        }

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
