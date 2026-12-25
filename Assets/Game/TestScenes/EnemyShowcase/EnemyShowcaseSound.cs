using System;
using System.Collections.Generic;
using System.Linq;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Data;
using UnityEngine;

namespace Game.TestScenes.EnemyShowcase
{
    /// <summary>
    /// Сцена просмотра противников: звук ряда. Те же профили и тот же NpcAudioPlayer, что у бота в игре: действие по ключу
    /// (с задержками и петлями), голос состояния, шаги по пройденному пути, звук убийства. Звучит только ряд, выбранный в
    /// EnemyShowcaseKillView. Предложенные звуки (варианты) - такие же профили, но только с заменами: чего в варианте нет,
    /// звучит как в игре. Порядок выполнения - после EnemyShowcaseDoorway (ведёт монстра через проём) и камеры.
    /// Только для показа.
    /// </summary>
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(EnemyShowcaseClip))]
    public class EnemyShowcaseSound : MonoBehaviour
    {
        [Tooltip("Тип монстра: из него профили звуков и анимаций - те же, что у бота в игре.")]
        [SerializeField] private NpcTypeDefinitionSO m_Type;

        [Tooltip("Профиль звуков монстра без типа (он в игре не бот, например DevourerOfSilence). С типом не нужен.")]
        [SerializeField] private NpcSoundProfileSO m_SoundProfile;

        [Tooltip("Ключ, по которому игра играет звук этой анимации ('Roar' для Scream, 'Knock' для Door_Bash). Пусто - имя " +
                 "состояния ряда.")]
        [SerializeField] private string m_ActionKey;

        [Tooltip("У этой анимации звучит голос состояния поведения.")]
        [SerializeField] private bool m_HasVoice;

        [Tooltip("Состояние поведения, чей голос звучит (если отмечен Has Voice).")]
        [SerializeField] private NpcStateId m_VoiceState;

        [Tooltip("Скорость для шагов (м/с). 0 - скорость ряда (Speed у EnemyShowcaseClip).")]
        [SerializeField, Min(0f)] private float m_StepSpeed;

        [Tooltip("Предложенные звуки: профили, в которых есть только замены. Переключаются клавишей B.")]
        [SerializeField] private NpcSoundProfileSO[] m_Variants = Array.Empty<NpcSoundProfileSO>();

        private EnemyShowcaseClip m_Clip;
        private AudioSource m_ActionSource;
        private NpcAudioPlayer m_Audio;
        private NpcKillClip m_Kill;
        private bool m_IsKill;
        private NpcDoorwayClip m_Doorway;
        private bool m_IsDoorway;
        private int m_VariantNumber; // 0 - как в игре, дальше - варианты с первого
        private bool m_IsListening;
        private bool m_IsReplayed; // состояние ряда запущено заново - действие звучит с начала
        private Vector3 m_LastPosition;
        private float m_Path; // сколько метров ряд прошёл бы в игре: клипы ходьбы и бега на витрине на месте

        public bool HasVariants => m_Variants.Length > 0;

        /// <summary>Чей звук сейчас: "как в игре" или "вариант 1 из 2".</summary>
        public string Source => m_VariantNumber > 0 ? $"вариант {m_VariantNumber} из {m_Variants.Length}" : "как в игре";

        /// <summary>Что слышно у ряда - для строки витрины.</summary>
        public string Status { get; private set; }

        private NpcSoundProfileSO GameProfile => m_Type != null ? m_Type.SoundProfile : m_SoundProfile;
        private NpcSoundProfileSO Variant => m_VariantNumber > 0 ? m_Variants[m_VariantNumber - 1] : null;

        private void Awake()
        {
            m_Clip = GetComponent<EnemyShowcaseClip>();
            var animations = m_Type != null ? m_Type.AnimationProfile : null;
            m_IsKill = EnemyShowcaseKillStandIn.TryFindKill(animations, m_Clip.State, out m_Kill);
            m_IsDoorway = TryFindDoorway(animations, false) || TryFindDoorway(animations, true);
        }

        private void OnDisable()
        {
            Stop();
        }

        private void LateUpdate()
        {
            if (!m_IsListening)
            {
                return;
            }

            var position = transform.position;

            if (m_IsReplayed)
            {
                m_IsReplayed = false;
                m_LastPosition = position;
                PlayActions();
            }

            float speed = StepSpeed(m_Audio.Profile);
            var moved = position - m_LastPosition;
            moved.y = 0f;
            m_LastPosition = position;
            m_Path += m_IsDoorway ? moved.magnitude : speed * Time.deltaTime;
            m_Audio.Tick(Vector3.forward * m_Path, speed, Time.deltaTime);
        }

        /// <summary>
        /// Слушать ряд с начала: голос - сразу, действие - вместе с запуском состояния (EnemyShowcaseClip.Replayed) и заново при
        /// каждом следующем.
        /// </summary>
        public void Begin()
        {
            EnsureAudio();
            Silence();

            if (!m_IsListening)
            {
                m_IsListening = true;
                m_Clip.Replayed += OnReplayed;
            }

            // Голос игрок звуков запоминает при смене состояния, шаги берёт из текущего профиля - вариант может заменить что-то одно.
            if (m_HasVoice)
            {
                m_Audio.SetProfile(Choose(HasVoice));
                m_Audio.OnStateChanged(m_VoiceState);
            }

            m_Audio.SetProfile(Choose(HasSteps));
            Status = DescribeSound();
        }

        /// <summary>Замолчать сразу; в следующий раз ряд снова звучит как в игре.</summary>
        public void Stop()
        {
            m_VariantNumber = 0;

            if (!m_IsListening)
            {
                return;
            }

            m_IsListening = false;
            m_IsReplayed = false;
            m_Clip.Replayed -= OnReplayed;
            Silence();
        }

        /// <summary>Следующий вариант по кругу (после последнего - как в игре). Слышно его с нового <see cref="Begin"/>.</summary>
        public void NextVariant()
        {
            m_VariantNumber = (m_VariantNumber + 1) % (m_Variants.Length + 1);
        }

        private void OnReplayed()
        {
            m_IsReplayed = true;
        }

        private void PlayActions()
        {
            // Разовые звуки прошлого повтора не накладываются на новые.
            m_ActionSource.Stop();

            foreach (var sounds in Actions())
            {
                m_Audio.PlayAction(sounds);
            }
        }

        /// <summary>
        /// Что звучит при запуске ряда, в том же порядке, что в игре: действие по ключу, а у убийства ещё и дорожки его анимации,
        /// их нет - общее действие 'Kill' (NpcPlayerKill). Вариант с ключом убийства заменяет их.
        /// </summary>
        private IEnumerable<NpcActionSound[]> Actions()
        {
            string key = string.IsNullOrEmpty(m_ActionKey) ? m_Clip.State : m_ActionKey;

            if (TryGetAction(key, out var action))
            {
                yield return action;
            }

            if (!m_IsKill || (Variant != null && Variant.TryGetAction(key, out _)))
            {
                yield break;
            }

            if (NpcActionSound.HasAny(m_Kill.Sounds))
            {
                yield return m_Kill.Sounds;
            }
            else if (TryGetAction(NpcPlayerKill.EatKey, out var eating))
            {
                yield return eating;
            }
        }

        private bool TryGetAction(string key, out NpcActionSound[] sounds)
        {
            sounds = null;
            return (Variant != null && Variant.TryGetAction(key, out sounds)) ||
                   (GameProfile != null && GameProfile.TryGetAction(key, out sounds));
        }

        // Вариант - если замена в нём есть, иначе профиль игры.
        private NpcSoundProfileSO Choose(Func<NpcSoundProfileSO, bool> has)
        {
            return has(Variant) ? Variant : GameProfile;
        }

        private bool HasVoice(NpcSoundProfileSO profile)
        {
            return m_HasVoice && profile != null && profile.TryGetVoice(m_VoiceState, out _);
        }

        private bool HasSteps(NpcSoundProfileSO profile)
        {
            if (profile == null || profile.FootstepsFromAnimation || (!m_IsDoorway && StepSpeed(profile) <= 0f))
            {
                return false;
            }

            bool isRunning = StepSpeed(profile) >= profile.RunSpeedThreshold;
            return (isRunning ? profile.RunSteps : profile.WalkSteps).Length > 0;
        }

        // В проёме - как в игре (NpcController.FootstepSpeed): беговому клипу порог бега, шаговому - 0 (шаг).
        private float StepSpeed(NpcSoundProfileSO profile)
        {
            if (m_IsDoorway)
            {
                return m_Doorway.Run && profile != null ? profile.RunSpeedThreshold : 0f;
            }

            return m_StepSpeed > 0f ? m_StepSpeed : m_Clip.Speed;
        }

        private bool TryFindDoorway(NpcAnimationProfileSO profile, bool isRun)
        {
            return profile != null && profile.TryGetDoorwayClip(isRun, out m_Doorway) && m_Doorway.AnimatorState == m_Clip.State;
        }

        private string DescribeSound()
        {
            bool isHeard = Actions().Any(NpcActionSound.HasAny) || HasVoice(Choose(HasVoice)) || HasSteps(Choose(HasSteps));
            string sound = isHeard ? $"звук: {Source}" : "звука нет";
            return HasVariants && m_VariantNumber == 0 ? $"{sound} (вариантов: {m_Variants.Length})" : sound;
        }

        private void EnsureAudio()
        {
            if (m_Audio != null)
            {
                return;
            }

            m_ActionSource = CreateSource("Actions");
            m_Audio = new NpcAudioPlayer(m_ActionSource, CreateSource("Footsteps"), CreateSource("Voice"));
        }

        private AudioSource CreateSource(string objectName)
        {
            var source = NpcAudioPlayer.CreateSource(transform, objectName, null, GameProfile);
            // Камера перескакивает между рядами: от эффекта Доплера начало звука плыло бы по высоте.
            source.dopplerLevel = 0f;
            return source;
        }

        private void Silence()
        {
            m_Audio.StopAll();

            if (m_ActionSource != null)
            {
                m_ActionSource.Stop();
            }
        }
    }
}
