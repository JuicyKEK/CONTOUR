using Game.Scripts.Audio;
using Game.Scripts.Wheelchair.Core;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Wheelchair.View
{
    /// <summary>
    /// Голос монстра в кресле-каталке: у каждого состояния свои записи (<see cref="VoicePlayer"/>).
    /// </summary>
    [JDIMonoController]
    public class WheelchairVoiceView : WheelchairView, IUpdateSequence
    {
        [Tooltip("Источник звука у головы монстра.")]
        [SerializeField] private AudioSource m_Source;
        [Tooltip("За сколько секунд прежняя запись затихает, когда состояние сменилось.")]
        [SerializeField, Min(0f)] private float m_FadeSeconds = 0.15f;

        [Header("Записи")]
        [Tooltip("Спокоен.")]
        [SerializeField] private VoiceSet m_Calm;
        [Tooltip("Раздражён: игрок рядом.")]
        [SerializeField] private VoiceSet m_Irritated;
        [Tooltip("Кричит.")]
        [SerializeField] private VoiceSet m_Screaming;
        [Tooltip("Игрок берётся за ручки.")]
        [SerializeField] private VoiceSet m_Grabbed;
        [Tooltip("Его катят.")]
        [SerializeField] private VoiceSet m_Pushed;
        [Tooltip("Игрок отпускает ручки.")]
        [SerializeField] private VoiceSet m_Released;

        private VoicePlayer m_Voice;

        protected override void Bind()
        {
            m_Voice = new VoicePlayer(m_Source, m_FadeSeconds);

            Wheelchair.ObserveMonster()
                .Subscribe(state => m_Voice.SetVoice(GetVoice(state)))
                .AddTo(Disposables);
        }

        public void CustomUpdate()
        {
            if (isActiveAndEnabled)
            {
                m_Voice?.Tick(Time.deltaTime);
            }
        }

        private VoiceSet GetVoice(WheelchairMonsterState state)
        {
            switch (state)
            {
                case WheelchairMonsterState.Irritated:
                    return m_Irritated;
                case WheelchairMonsterState.Screaming:
                    return m_Screaming;
                case WheelchairMonsterState.Grabbed:
                    return m_Grabbed;
                case WheelchairMonsterState.Pushed:
                    return m_Pushed;
                case WheelchairMonsterState.Released:
                    return m_Released;
                case WheelchairMonsterState.Calm:
                    return m_Calm;
                default:
                    // Игрок подходит к ручкам - монстр замолкает.
                    return null;
            }
        }

        protected override void OnDestroy()
        {
            m_Voice?.Dispose();
            base.OnDestroy();
        }
    }
}
