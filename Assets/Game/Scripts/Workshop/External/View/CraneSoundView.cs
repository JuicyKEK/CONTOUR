using DG.Tweening;
using Game.Scripts.Workshop.Controllers;
using Game.Scripts.Workshop.Runtime.Data;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Workshop.View
{
    /// <summary>
    /// Звук крана (<see cref="CraneController"/>): мост гудит, пока едет, лебёдка - пока опускает и поднимает, крюк лязгает о
    /// петлю, плита отрывается от пола. Источники стоят на своих частях крана.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(135)]
    public class CraneSoundView : MonoBehaviour, ISequence
    {
        [SerializeField] private CraneController m_Crane;

        [Tooltip("Ход моста (зациклен), источник на мосту.")]
        [SerializeField] private AudioSource m_TravelSource;
        [Tooltip("Лебёдка (зациклен), источник на тележке.")]
        [SerializeField] private AudioSource m_WinchSource;
        [SerializeField, Range(0f, 1f)] private float m_LoopVolume = 0.8f;
        [SerializeField, Min(0.01f)] private float m_Fade = 0.4f;

        [Tooltip("Разовые звуки, источник на крюке.")]
        [SerializeField] private AudioSource m_OneShotSource;
        [Tooltip("Кран тронулся, встал, сменил движение.")]
        [SerializeField] private AudioClip m_ClunkClip;
        [Tooltip("Крюк зацепил плиту.")]
        [SerializeField] private AudioClip m_HitchClip;
        [Tooltip("Плита отрывается от пола.")]
        [SerializeField] private AudioClip m_LiftClip;

        private readonly CompositeDisposable m_Disposables = new();

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_TravelSource.volume = 0f;
            m_WinchSource.volume = 0f;
            m_Crane.Stage.Skip(1).Subscribe(OnStageChanged).AddTo(m_Disposables);
        }

        private void OnStageChanged(CraneStage stage)
        {
            Fade(m_TravelSource, stage is CraneStage.Travel or CraneStage.Approach);
            Fade(m_WinchSource, stage is CraneStage.Lower or CraneStage.Lift);

            var clip = stage switch
            {
                CraneStage.Hitch => m_HitchClip,
                CraneStage.Lift => m_LiftClip,
                _ => m_ClunkClip
            };

            m_OneShotSource.PlayOneShot(clip);
        }

        private void Fade(AudioSource source, bool isOn)
        {
            source.DOKill();

            if (isOn)
            {
                source.Play();
                source.DOFade(m_LoopVolume, m_Fade);
            }
            else if (source.isPlaying)
            {
                source.DOFade(0f, m_Fade).OnComplete(source.Stop);
            }
        }

        private void OnDestroy()
        {
            m_TravelSource.DOKill();
            m_WinchSource.DOKill();
            m_Disposables.Dispose();
        }
    }
}
