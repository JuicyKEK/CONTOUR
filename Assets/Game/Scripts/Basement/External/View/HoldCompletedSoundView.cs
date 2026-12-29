using DG.Tweening;
using Game.Scripts.InteractionObjects.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Basement.View
{
    /// <summary>
    /// Звук после того, как действие удержанием (InteractionHold) выполнено: вентиль открыт - по трубе пошла вода и идёт
    /// дальше. После загрузки вода уже идёт.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(136)]
    public class HoldCompletedSoundView : MonoBehaviour, ISequence
    {
        [SerializeField] private InteractionHold m_Hold;
        [Tooltip("Источник разового звука. Необязательно.")]
        [SerializeField] private AudioSource m_OneShotSource;
        [Tooltip("Источник, который звучит дальше (зациклен).")]
        [SerializeField] private AudioSource m_LoopSource;
        [SerializeField, Range(0f, 1f)] private float m_LoopVolume = 0.6f;
        [Tooltip("За сколько секунд он набирает громкость.")]
        [SerializeField, Min(0f)] private float m_Rise = 2f;

        private readonly CompositeDisposable m_Disposables = new();
        private Tween m_Tween;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_Hold == null || m_Hold.IsCompleted == null)
            {
                return;
            }

            if (m_Hold.IsCompleted.CurrentValue)
            {
                StartLoop(0f);
            }

            m_Hold.IsCompleted.Skip(1).Where(isCompleted => isCompleted).Subscribe(_ => OnCompleted()).AddTo(m_Disposables);
        }

        private void OnCompleted()
        {
            bool isAtOnce = m_Hold.IsRestoringState;

            if (!isAtOnce && m_OneShotSource != null)
            {
                m_OneShotSource.Play();
            }

            StartLoop(isAtOnce ? 0f : m_Rise);
        }

        private void StartLoop(float rise)
        {
            if (m_LoopSource == null)
            {
                return;
            }

            m_Tween?.Kill();
            m_LoopSource.volume = rise > 0f ? 0f : m_LoopVolume;
            m_LoopSource.Play();

            if (rise > 0f)
            {
                m_Tween = DOTween.To(() => m_LoopSource.volume, value => m_LoopSource.volume = value, m_LoopVolume, rise);
            }
        }

        private void OnDestroy()
        {
            m_Tween?.Kill();
            m_Disposables.Dispose();
        }
    }
}
