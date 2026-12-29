using Game.Scripts.Basement.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Basement.View
{
    /// <summary>
    /// Звук поездки (<see cref="LiftController"/>): пуск, гул, остановка. Гул - зацикленная запись, громкость - ход кабины.
    /// Игрока перенесли в другую кабину - её гул продолжается с того места, где был этот.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(137)]
    public class LiftSoundView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [SerializeField] private LiftController m_Lift;

        [Tooltip("Источник гула: зациклен, клип назначен.")]
        [SerializeField] private AudioSource m_HumSource;
        [SerializeField] private AudioSource m_AudioSource;
        [Tooltip("Кабина тронулась.")]
        [SerializeField] private AudioClip m_StartClip;
        [Tooltip("Кабина останавливается.")]
        [SerializeField] private AudioClip m_StopClip;

        private readonly CompositeDisposable m_Disposables = new();
        private float m_HumVolume;

        public void MethodInit()
        {
            m_HumVolume = m_HumSource.volume;
        }

        public void MethodStart()
        {
            m_Lift.IsRiding.Skip(1).Subscribe(OnRidingChanged).AddTo(m_Disposables);
            m_Lift.Stopping.Subscribe(_ => m_AudioSource.PlayOneShot(m_StopClip)).AddTo(m_Disposables);
        }

        public void CustomUpdate()
        {
            if (!m_HumSource.isPlaying)
            {
                return;
            }

            m_HumSource.volume = m_HumVolume * m_Lift.Power;
            m_Lift.HumTime = m_HumSource.time;

            if (!m_Lift.IsRiding.CurrentValue && m_Lift.Power <= 0f)
            {
                m_HumSource.Stop();
            }
        }

        private void OnRidingChanged(bool isRiding)
        {
            if (!isRiding)
            {
                // Кабина встала сразу: гул подхватила другая. Обычная остановка стихает в CustomUpdate.
                if (m_Lift.Power <= 0f)
                {
                    m_HumSource.Stop();
                }

                return;
            }

            m_HumSource.volume = m_HumVolume * m_Lift.Power;
            m_HumSource.time = m_Lift.HumTime;
            m_HumSource.Play();

            if (m_Lift.RideTime <= 0f)
            {
                m_AudioSource.PlayOneShot(m_StartClip);
            }
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
