using DG.Tweening;
using Game.Scripts.InteractionObjects.Controllers;
using R3;
using UnityEngine;

namespace Game.Scripts.InteractionObjects.View
{
    /// <summary>
    /// Звук, пока действие удержанием (InteractionHold) делается: например скрежет стеллажа, который толкают. Звучит по
    /// кругу, пока держат E; отпустили или действие выполнено - быстро затихает.
    /// </summary>
    public class InteractionHoldSound : MonoBehaviour
    {
        [SerializeField] private InteractionHold m_Hold;
        [SerializeField] private AudioSource m_AudioSource;

        [Tooltip("Звук, пока держат E (звучит по кругу).")]
        [SerializeField] private AudioClip m_HoldClip;

        [SerializeField, Range(0f, 1f)] private float m_Volume = 1f;

        [Tooltip("За сколько секунд звук затихает, когда E отпустили.")]
        [SerializeField, Min(0f)] private float m_FadeOutDuration = 0.15f;

        [Header("Диапазоны рандомизации")]
        [SerializeField] private float m_MinPitch = 0.9f;
        [SerializeField] private float m_MaxPitch = 1.05f;

        private readonly CompositeDisposable m_Disposables = new();
        private Tween m_FadeTween;

        private void Start()
        {
            if (m_Hold == null || m_AudioSource == null)
            {
                Debug.LogWarning($"[{nameof(InteractionHoldSound)}] {name}: не назначены действие или источник звука.", this);
                return;
            }

            m_Hold.IsHolding
                .Skip(1)
                .Subscribe(OnHoldingChanged)
                .AddTo(m_Disposables);
        }

        private void OnHoldingChanged(bool isHolding)
        {
            m_FadeTween?.Kill();

            if (isHolding)
            {
                if (m_HoldClip == null || m_Hold.IsRestoringState)
                {
                    return;
                }

                m_AudioSource.clip = m_HoldClip;
                m_AudioSource.loop = true;
                m_AudioSource.volume = m_Volume;
                m_AudioSource.pitch = Random.Range(m_MinPitch, m_MaxPitch);
                m_AudioSource.Play();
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
