using DG.Tweening;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.ShopMiniGame.View
{
    /// <summary>
    /// Гул нагнетания: на Suspense звук Suspense Clip играет один раз (не по кругу); если нагнетание кончилось раньше
    /// звука - плавно затихает. Пустой звук - тишина.
    /// </summary>
    [JDIMonoController]
    public class ShopSuspenseSoundView : MonoBehaviour, ISequence
    {
        [SerializeField] private AudioSource m_AudioSource;

        [Tooltip("Гул нагнетания, играет один раз. Пусто - без звука.")]
        [SerializeField] private AudioClip m_SuspenseClip;

        [Tooltip("За сколько секунд гул затихает, когда нагнетание кончилось, а звук ещё играет. 0 - обрывается сразу.")]
        [SerializeField, Min(0f)] private float m_FadeOutDuration = 0.5f;

        [Inject] private IShopMiniGame m_MiniGame;

        private readonly CompositeDisposable m_Disposables = new();
        private Tween m_FadeTween;
        private float m_Volume = 1f;

        public void MethodInit()
        {
            if (m_AudioSource != null)
            {
                m_Volume = m_AudioSource.volume;
            }
        }

        public void MethodStart()
        {
            m_MiniGame.Phase
                .Skip(1)
                .Subscribe(OnPhaseChanged)
                .AddTo(m_Disposables);
        }

        private void OnPhaseChanged(ShopMiniGamePhase phase)
        {
            if (m_AudioSource == null)
            {
                return;
            }

            if (phase == ShopMiniGamePhase.Suspense)
            {
                if (m_SuspenseClip == null)
                {
                    return;
                }

                m_FadeTween?.Kill();
                m_AudioSource.clip = m_SuspenseClip;
                m_AudioSource.loop = false;
                m_AudioSource.volume = m_Volume;
                m_AudioSource.Play();
                return;
            }

            if (m_AudioSource.isPlaying && m_AudioSource.clip == m_SuspenseClip)
            {
                FadeOut();
            }
        }

        private void FadeOut()
        {
            m_FadeTween?.Kill();
            m_FadeTween = DOTween.To(() => m_AudioSource.volume, volume => m_AudioSource.volume = volume, 0f, m_FadeOutDuration)
                .OnComplete(() =>
                {
                    m_AudioSource.Stop();
                    m_AudioSource.volume = m_Volume;
                });
        }

        private void OnDestroy()
        {
            m_FadeTween?.Kill();
            m_Disposables.Dispose();
        }
    }
}
