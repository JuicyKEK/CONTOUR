using DG.Tweening;
using R3;
using UnityEngine;

namespace Game.Scripts.InteractionObjects.View
{
    /// <summary>
    /// Звук льющейся воды, пока поливают цветок (InteractionUsePourView.IsPouring): играет кусок длинной записи с Start
    /// Time секунд (там, где вода уже слышна); перестали лить - быстро затихает. Сама запись не обрезается.
    /// </summary>
    public class InteractionUsePourSound : MonoBehaviour
    {
        [Tooltip("Струя воды. Пусто - на этом же объекте.")]
        [SerializeField] private InteractionUsePourView m_Pour;

        [SerializeField] private AudioSource m_AudioSource;

        [Tooltip("Звук льющейся воды.")]
        [SerializeField] private AudioClip m_PourClip;

        [Tooltip("С какой секунды записи играть (там, где вода уже слышна).")]
        [SerializeField, Min(0f)] private float m_StartTime = 3.5f;

        [SerializeField, Range(0f, 1f)] private float m_Volume = 1f;

        [Tooltip("За сколько секунд звук затихает, когда перестали лить.")]
        [SerializeField, Min(0f)] private float m_FadeOutDuration = 0.4f;

        private readonly CompositeDisposable m_Disposables = new();
        private Tween m_FadeTween;

        private void Start()
        {
            if (m_Pour == null)
            {
                TryGetComponent(out m_Pour);
            }

            if (m_Pour == null || m_AudioSource == null)
            {
                Debug.LogWarning($"[{nameof(InteractionUsePourSound)}] {name}: не назначены струя или источник звука.", this);
                return;
            }

            m_Pour.IsPouring
                .Skip(1)
                .Subscribe(OnPouringChanged)
                .AddTo(m_Disposables);
        }

        private void OnPouringChanged(bool isPouring)
        {
            m_FadeTween?.Kill();

            if (isPouring)
            {
                if (m_PourClip == null)
                {
                    return;
                }

                m_AudioSource.clip = m_PourClip;
                m_AudioSource.loop = false;
                m_AudioSource.volume = m_Volume;
                m_AudioSource.Play();
                m_AudioSource.time = Mathf.Min(m_StartTime, Mathf.Max(0f, m_PourClip.length - 0.1f));
                return;
            }

            if (!m_AudioSource.isPlaying)
            {
                return;
            }

            m_FadeTween = m_AudioSource
                .DOFade(0f, m_FadeOutDuration)
                .OnComplete(m_AudioSource.Stop);
        }

        private void OnDestroy()
        {
            m_FadeTween?.Kill();
            m_Disposables.Dispose();
        }
    }
}
