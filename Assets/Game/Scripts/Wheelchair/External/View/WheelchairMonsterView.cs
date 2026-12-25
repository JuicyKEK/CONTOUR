using Game.Scripts.Wheelchair.Core;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Wheelchair.View
{
    /// <summary>
    /// Анимации монстра в кресле-каталке. Катание (Push) после Grab аниматор включает сам, поэтому здесь его нет.
    /// </summary>
    [JDIMonoController]
    public class WheelchairMonsterView : WheelchairView
    {
        [Tooltip("Аниматор монстра.")]
        [SerializeField] private Animator m_Animator;

        [Header("Состояния аниматора")]
        [Tooltip("Спокоен. В нём же стоит, пока игрока подтягивает к ручкам.")]
        [SerializeField] private string m_CalmState = "Idle_Calm";
        [Tooltip("Раздражён: игрок рядом.")]
        [SerializeField] private string m_IrritatedState = "Idle_Irritated";
        [Tooltip("Кричит.")]
        [SerializeField] private string m_ScreamState = "Scream";
        [Tooltip("Игрок берётся за ручки.")]
        [SerializeField] private string m_GrabState = "Grab";
        [Tooltip("Игрок отпускает ручки.")]
        [SerializeField] private string m_ReleaseState = "Release";

        [Header("Плавность")]
        [Tooltip("За сколько секунд сменяется настроение.")]
        [SerializeField, Min(0f)] private float m_MoodFade = 0.35f;
        [Tooltip("За сколько секунд начинаются Grab и Release.")]
        [SerializeField, Min(0f)] private float m_HandsFade = 0.12f;

        protected override void Bind()
        {
            Wheelchair.ObserveMonster()
                .Subscribe(Show)
                .AddTo(Disposables);
        }

        private void Show(WheelchairMonsterState state)
        {
            switch (state)
            {
                case WheelchairMonsterState.Calm:
                // Клип Grab начинается с позы спокойного.
                case WheelchairMonsterState.Approached:
                    Play(m_CalmState, m_MoodFade);
                    break;
                case WheelchairMonsterState.Irritated:
                    Play(m_IrritatedState, m_MoodFade);
                    break;
                case WheelchairMonsterState.Screaming:
                    Play(m_ScreamState, m_MoodFade);
                    break;
                case WheelchairMonsterState.Grabbed:
                    Play(m_GrabState, m_HandsFade);
                    break;
                case WheelchairMonsterState.Released:
                    Play(m_ReleaseState, m_HandsFade);
                    break;
            }
        }

        private void Play(string state, float fade)
        {
            m_Animator.CrossFadeInFixedTime(state, fade, 0, 0f);
        }
    }
}
