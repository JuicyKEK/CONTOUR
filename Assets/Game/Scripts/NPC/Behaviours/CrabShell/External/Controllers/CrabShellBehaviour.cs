using Game.Scripts.Audio.Footsteps;
using Game.Scripts.Contracts;
using Game.Scripts.NPC.Behaviours.Common;
using Game.Scripts.NPC.Behaviours.Common.Controllers;
using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.CrabShell.Controllers
{
    /// <summary>
    /// CrabShell, охотник рабочего цеха (схема владельца 29.12: «Лежит как глыба бетона (ShellHide). Услышал шаги или увидел
    /// игрока рядом - встаёт (StandUp), гонится, потерял - возвращается и ложится, не всегда на то же место. Вприсядку мимо можно
    /// пройти. От него прячутся в шкафы и уходят за углы»):
    ///  1. Лежит глыбой там, где стоит в сцене (CrabShellRestState). Глыба молчит.
    ///  2. Видит стоящего игрока рядом (Near Sight Distance, в любую сторону, если между ними пусто) или слышит его шаги (обычный
    ///     шаг - Walk Hear Distance, бег - шум игрока) - встаёт: голова выглядывает (предупреждение игроку), выбирается из-под
    ///     панциря, встаёт во весь рост (можно выключить) и гонится. Сколько секунд от «заметил» до погони - в настройках.
    ///     Присевшего лёжа не видит и не слышит.
    ///  3. Погоня штатная (скорость - Chase Speed типа бота), догнал - убийство клипом Kill_CrabShell; перед ним бот переходит
    ///     вокруг игрока к свободному полу (CrabShellKillRoom).
    ///  4. Игрок в шкафу не виден и не слышен; шкафы бот не осматривает. Потерял из виду - бежит, где видел последним,
    ///     осматривается и идёт шагом ложиться на случайное место лёжки (Rest Points и место в сцене), не туда, где лежал.
    ///  5. Из своего места (Area) не выходит: игрок вне его - бот за ним не идёт.
    ///  6. Пока игрока держит другой монстр или у него отнято управление (осмотр, рычаг), глыба его не замечает.
    /// Тип бота - агрессия «Фиксированное значение», агрессивный на старте; начальное и спокойное состояние - Patrol.
    /// В аниматоре нужны состояния ShellHide и StandUp с Motion Time по параметрам ShellTime и StandTime (CrabShellShell).
    /// </summary>
    [JDIMonoController]
    public class CrabShellBehaviour : NpcBehaviourModule, IUpdateSequence
    {
        [Tooltip("Числа глыбы: лёжка, что замечает лёжа, подъём, потеря игрока, место под убийство, звуки.")]
        [SerializeField] private CrabShellSettingsSO m_Settings;
        [Tooltip("Места лёжки (кроме места, где он стоит в сцене, - оно тоже место лёжки): положение и синяя ось - куда смотрит " +
                 "голова. Потеряв игрока, идёт на случайное, но не туда, где лежал. Ставить не ближе 0,9 м от стен и ящиков и так, " +
                 "чтобы перед головой было 2,6 м свободного пола. Пусто - всегда возвращается на место в сцене.")]
        [SerializeField] private Transform[] m_RestPoints = new Transform[0];
        [Tooltip("Его место: коллайдеры-триггеры NpcSearchArea. Игрок вне его - бот за ним не идёт, шагов и бега оттуда не слышит. " +
                 "Пусто - область поиска бота (NpcController); нет и её - границы нет.")]
        [SerializeField] private NpcSearchArea m_Area;
        [Tooltip("Аниматор модели (состояния ShellHide, StandUp, Idle). Пусто - первый Animator в детях.")]
        [SerializeField] private Animator m_Animator;
        [Tooltip("Источник звуков глыбы (ложится, выглядывает, встаёт) - свой, не голос бота. Пусто - глыба без этих звуков.")]
        [SerializeField] private AudioSource m_ShellAudio;

        [Inject(IsOptional = true)] private IPlayerNoise m_Noise;
        [Inject(IsOptional = true)] private IPlayerSteps m_Steps;
        [Inject(IsOptional = true)] private IPlayerHiding m_Hiding;
        [Inject(IsOptional = true)] private IPlayerCapture m_Capture;
        [Inject(IsOptional = true)] private IItemInspection m_ItemInspection;

        private readonly CompositeDisposable m_Disposables = new();
        private CrabShellSenses m_Senses;
        private CrabShellShellSound m_Sound;
        private CrabShellRestState m_Rest;
        private bool m_WasCaptured;

        /// <summary>Что делает глыба сейчас (для отладки): идёт ложиться, лежит, встаёт.</summary>
        public string RestStep => m_Rest != null && Npc.CurrentState == NpcStateId.Patrol ? m_Rest.StepName : "-";

        protected override void RegisterOwnStates(NpcStateMachine stateMachine, NpcBlackboard blackboard)
        {
            if (m_Settings == null)
            {
                Debug.LogError($"[NPC] '{name}': у CrabShell не заданы настройки (CrabShellSettingsSO) - он ведёт себя как обычный бот.", this);
                return;
            }

            if (m_Animator == null)
            {
                m_Animator = GetComponentInChildren<Animator>(true);
            }

            if (m_Hiding == null)
            {
                Debug.LogWarning($"[NPC] '{name}': в сцене нет шкафов-укрытий (IPlayerHiding) - CrabShell видит игрока и в шкафу.", this);
            }

            var area = m_Area != null ? m_Area : Npc.SearchArea;
            var controlTaken = new PlayerControlTakenCheck(() => Blackboard.PlayerTransform, m_ItemInspection);
            m_Senses = new CrabShellSenses(m_Settings, transform, m_Hiding, m_Capture, CreateNoiseHearing(), m_Steps, area, controlTaken)
                .AddTo(m_Disposables);
            m_Sound = new CrabShellShellSound(m_ShellAudio, m_Settings.SoundFade);
            var shell = new CrabShellShell(m_Animator, m_Settings, m_Sound);
            var places = new CrabShellRestPlaces(m_RestPoints, transform);
            m_Rest = new CrabShellRestState(m_Settings, m_Senses, shell, places);

            stateMachine.Register(m_Rest);
            stateMachine.Register(new CrabShellChaseState(m_Senses, m_Settings));
            stateMachine.Register(new CrabShellGoToLastSeenState(m_Senses, m_Settings));
            stateMachine.Register(new CrabShellPerformState(m_Senses, m_Settings));
            stateMachine.Register(new CrabShellSearchState());
            stateMachine.Register(new CrabShellAttackState(new CrabShellKillRoom(m_Settings, transform), KillDistance(blackboard)));
            Npc.SetCalmState(NpcStateId.Patrol);
            Npc.LogDebug($"CrabShell: мест лёжки {places.Count}, своё место {(area != null ? area.name : "не задано")}, " +
                         $"от «заметил» до погони {m_Settings.WakeSeconds:0.##} с");
        }

        public void CustomUpdate()
        {
            if (m_Sound == null)
            {
                return;
            }

            // Игрока схватили - звуки глыбы стихают сразу.
            bool isCaptured = m_Capture != null && m_Capture.IsCaptured;

            if (isCaptured && !m_WasCaptured)
            {
                m_Sound.Stop();
            }

            m_WasCaptured = isCaptured;
            m_Sound.Tick();
        }

        protected override void OnDestroy()
        {
            m_Disposables.Dispose();
            base.OnDestroy();
        }

        private INpcHearing CreateNoiseHearing()
        {
            if (m_Noise == null)
            {
                Debug.LogWarning($"[NPC] '{name}': в сцене нет шума игрока (IPlayerNoise) - CrabShell не слышит бег.", this);
                return null;
            }

            return new NpcHearing(m_Noise, transform, m_Settings.FloorHeight).AddTo(m_Disposables);
        }

        // На каком расстоянии от игрока бот хватает: Distance первой включённой анимации убийства, иначе Catch Distance типа.
        private static float KillDistance(NpcBlackboard blackboard)
        {
            var definition = blackboard.Definition;
            var profile = definition != null ? definition.AnimationProfile : null;

            if (profile != null)
            {
                foreach (var clip in profile.KillClips)
                {
                    if (clip.IsUsed && clip.Distance > 0f)
                    {
                        return clip.Distance;
                    }
                }
            }

            return definition != null ? definition.CatchDistance : 1.35f;
        }
    }
}
