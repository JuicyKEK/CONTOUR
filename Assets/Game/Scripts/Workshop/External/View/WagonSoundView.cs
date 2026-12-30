using Game.Scripts.Workshop.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Workshop.View
{
    /// <summary>
    /// Звук вагона (<see cref="WagonController"/>): скрежет, когда трогается, качение - громче и выше со скоростью, удар об упор.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(135)]
    public class WagonSoundView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [SerializeField] private WagonController m_Wagon;
        [Tooltip("Качение (зациклен).")]
        [SerializeField] private AudioSource m_RollSource;
        [SerializeField, Range(0f, 1f)] private float m_RollVolume = 0.9f;
        [Tooltip("Высота звука на малом ходу и на полном.")]
        [SerializeField] private Vector2 m_RollPitch = new(0.75f, 1.05f);
        [SerializeField] private AudioSource m_OneShotSource;
        [SerializeField] private AudioClip m_StartClip;
        [Tooltip("Удар в упор. Пусто - вагон встаёт мягко, без удара.")]
        [SerializeField] private AudioClip m_StopClip;

        private readonly CompositeDisposable m_Disposables = new();

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_Wagon.IsRolling.Skip(1).Subscribe(OnRollingChanged).AddTo(m_Disposables);
            m_Wagon.Stopped.Where(_ => m_StopClip != null).Subscribe(_ => m_OneShotSource.PlayOneShot(m_StopClip)).AddTo(m_Disposables);
        }

        public void CustomUpdate()
        {
            if (!m_Wagon.IsRolling.CurrentValue)
            {
                return;
            }

            float speed = m_Wagon.SpeedShare;
            m_RollSource.volume = m_RollVolume * Mathf.Sqrt(speed);
            m_RollSource.pitch = Mathf.Lerp(m_RollPitch.x, m_RollPitch.y, speed);
        }

        private void OnRollingChanged(bool isRolling)
        {
            if (isRolling)
            {
                m_RollSource.volume = 0f;
                m_RollSource.Play();
                m_OneShotSource.PlayOneShot(m_StartClip);
            }
            else
            {
                m_RollSource.Stop();
            }
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
