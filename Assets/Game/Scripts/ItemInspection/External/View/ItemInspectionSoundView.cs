using DG.Tweening;
using Game.Scripts.Audio.Interfaces;
using R3;
using UnityEngine;

namespace Game.Scripts.ItemInspection.View
{
    /// <summary>
    /// Звук предмета, когда его берут в окно осмотра: IsPlaySound, на него подписан SoundPlayer на этом же объекте. Окно
    /// закрыли раньше, чем звук доиграл, - он быстро затихает. Лежит на предмете или на его дочернем объекте.
    /// </summary>
    public class ItemInspectionSoundView : MonoBehaviour, ISoundPlay, IItemInspectionListener
    {
        [Tooltip("Источник, на котором играет SoundPlayer.")]
        [SerializeField] private AudioSource m_AudioSource;
        [Tooltip("С какой секунды записи играть (там, где звук уже слышен). Сама запись не обрезается.")]
        [SerializeField, Min(0f)] private float m_StartTime;
        [Tooltip("За сколько секунд звук затихает, если окно закрыли раньше, чем он доиграл.")]
        [SerializeField, Min(0f)] private float m_FadeOutDuration = 0.4f;

        private readonly Subject<Unit> m_IsPlaySound = new();
        private Tween m_FadeTween;
        private float m_Volume;

        public Subject<Unit> IsPlaySound => m_IsPlaySound;

        private void Awake()
        {
            if (m_AudioSource == null)
            {
                Debug.LogWarning($"[{nameof(ItemInspectionSoundView)}] {name}: не назначен источник звука.", this);
                return;
            }

            m_Volume = m_AudioSource.volume;
        }

        public void OnInspectionStarted()
        {
            if (m_AudioSource == null)
            {
                return;
            }

            // Прошлый раз звук могли оборвать на затихании.
            m_FadeTween?.Kill();
            m_AudioSource.volume = m_Volume;
            m_IsPlaySound.OnNext(Unit.Default);

            if (m_StartTime > 0f && m_AudioSource.clip != null)
            {
                m_AudioSource.time = Mathf.Min(m_StartTime, Mathf.Max(0f, m_AudioSource.clip.length - 0.1f));
            }
        }

        public void OnInspectionClosing()
        {
            if (m_AudioSource == null || !m_AudioSource.isPlaying)
            {
                return;
            }

            // По реальному времени: игра при осмотре на паузе.
            m_FadeTween?.Kill();
            m_FadeTween = m_AudioSource
                .DOFade(0f, m_FadeOutDuration)
                .SetUpdate(true)
                .OnComplete(m_AudioSource.Stop);
        }

        private void OnDestroy()
        {
            m_FadeTween?.Kill();
            m_IsPlaySound.Dispose();
        }
    }
}
