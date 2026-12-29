using DG.Tweening;
using Game.Scripts.Pool.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Pool.View
{
    /// <summary>
    /// Шум слива, пока вода в чаше уходит (<see cref="BasinWaterController"/>).
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(135)]
    public class BasinWaterSoundView : MonoBehaviour, ISequence
    {
        [SerializeField] private BasinWaterController m_Water;
        [Tooltip("Источник у слива (зациклен).")]
        [SerializeField] private AudioSource m_DrainSource;
        [SerializeField, Range(0f, 1f)] private float m_Volume = 0.8f;
        [Tooltip("За сколько секунд шум нарастает и стихает.")]
        [SerializeField, Min(0.01f)] private float m_Fade = 1.5f;

        private readonly CompositeDisposable m_Disposables = new();
        private Tween m_Tween;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_DrainSource.volume = 0f;
            m_Water.IsDraining.Skip(1).Subscribe(OnDrainingChanged).AddTo(m_Disposables);
        }

        private void OnDrainingChanged(bool isDraining)
        {
            if (isDraining && !m_DrainSource.isPlaying)
            {
                m_DrainSource.Play();
            }

            m_Tween?.Kill();
            m_Tween = DOTween.To(() => m_DrainSource.volume, value => m_DrainSource.volume = value, isDraining ? m_Volume : 0f, m_Fade)
                .OnComplete(() =>
                {
                    if (!isDraining)
                    {
                        m_DrainSource.Stop();
                    }
                });
        }

        private void OnDestroy()
        {
            m_Tween?.Kill();
            m_Disposables.Dispose();
        }
    }
}
