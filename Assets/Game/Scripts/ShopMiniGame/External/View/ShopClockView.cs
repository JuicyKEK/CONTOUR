using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.ShopMiniGame.View
{
    /// <summary>
    /// Часы магазина в мини-игре: стрелки показывают время игры (конец - EndClockSeconds, 7:00), секундная идёт шагами.
    /// На каждый шаг секундной, пока идёт время, играет следующий клип из Tick Clips по кругу (тик, так, тик...); когда
    /// время вышло - Time Up Clip один раз. Пока игра не началась, стрелки стоят как в сцене. Пустые клипы - тишина.
    /// Положение стрелок в сцене считается за 12 часов; стрелки поворачиваются вокруг Hand Axis в своих координатах.
    /// </summary>
    [JDIMonoController]
    public class ShopClockView : MonoBehaviour, ISequence
    {
        private const float SecondsInDial = 12f * 3600f;

        [Header("Стрелки")]
        [SerializeField] private Transform m_HourHand;
        [SerializeField] private Transform m_MinuteHand;
        [SerializeField] private Transform m_SecondHand;

        [Tooltip("Ось поворота стрелок в их локальных координатах; поворот по ней на плюс - по часовой стрелке на циферблате.")]
        [SerializeField] private Vector3 m_HandAxis = Vector3.forward;

        [Header("Звук")]
        [SerializeField] private AudioSource m_AudioSource;

        [Tooltip("Ход секундной стрелки: на каждый шаг - следующий клип по кругу (тик, так). Пусто - без звука.")]
        [SerializeField] private AudioClip[] m_TickClips;

        [Tooltip("Время вышло - играет один раз. Пусто - без звука.")]
        [SerializeField] private AudioClip m_TimeUpClip;

        [Inject] private IShopMiniGame m_MiniGame;

        private readonly CompositeDisposable m_Disposables = new();
        private Quaternion m_HourZero;
        private Quaternion m_MinuteZero;
        private Quaternion m_SecondZero;
        private int m_LastSecond = int.MinValue;
        private int m_TickIndex;

        public void MethodInit()
        {
            m_HourZero = m_HourHand != null ? m_HourHand.localRotation : Quaternion.identity;
            m_MinuteZero = m_MinuteHand != null ? m_MinuteHand.localRotation : Quaternion.identity;
            m_SecondZero = m_SecondHand != null ? m_SecondHand.localRotation : Quaternion.identity;
        }

        public void MethodStart()
        {
            m_MiniGame.Phase
                .Subscribe(_ => UpdateClock())
                .AddTo(m_Disposables);

            m_MiniGame.RemainingSeconds
                .Subscribe(_ => UpdateClock())
                .AddTo(m_Disposables);

            m_MiniGame.TimeUp
                .Subscribe(_ => Play(m_TimeUpClip))
                .AddTo(m_Disposables);
        }

        private void UpdateClock()
        {
            var phase = m_MiniGame.Phase.CurrentValue;

            // До старта стрелки стоят как в сцене; выигранная из сохранения игра часов не двигает.
            if (phase == ShopMiniGamePhase.Waiting || m_MiniGame.DurationSeconds <= 0f)
            {
                return;
            }

            float clock = m_MiniGame.EndClockSeconds - m_MiniGame.RemainingSeconds.CurrentValue;
            int second = Mathf.FloorToInt(clock);

            SetHand(m_HourHand, m_HourZero, Mathf.Repeat(clock, SecondsInDial) / SecondsInDial * 360f);
            SetHand(m_MinuteHand, m_MinuteZero, Mathf.Repeat(clock, 3600f) / 3600f * 360f);
            SetHand(m_SecondHand, m_SecondZero, Mathf.Repeat(second, 60f) * 6f);

            if (second == m_LastSecond)
            {
                return;
            }

            // Первое положение после старта - без звука: стрелка ещё не шагнула. Последний шаг, на 7:00, тоже без тиканья:
            // в этот момент играет "время вышло".
            bool isStep = m_LastSecond != int.MinValue;
            m_LastSecond = second;

            if (isStep && phase == ShopMiniGamePhase.Running && m_MiniGame.RemainingSeconds.CurrentValue > 0f)
            {
                PlayNextTick();
            }
        }

        private void PlayNextTick()
        {
            if (m_TickClips == null || m_TickClips.Length == 0)
            {
                return;
            }

            Play(m_TickClips[m_TickIndex % m_TickClips.Length]);
            m_TickIndex++;
        }

        private void SetHand(Transform hand, Quaternion zero, float angle)
        {
            if (hand != null)
            {
                hand.localRotation = zero * Quaternion.AngleAxis(angle, m_HandAxis);
            }
        }

        private void Play(AudioClip clip)
        {
            if (clip != null && m_AudioSource != null)
            {
                m_AudioSource.PlayOneShot(clip);
            }
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
