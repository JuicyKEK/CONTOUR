using Game.Scripts.Audio;
using R3;
using UnityEngine;

namespace Game.Scripts.Wheelchair.View
{
    /// <summary>
    /// Один звук рук на кресле-каталке (взялся, отпустил, скрипнула рама): в какой фазе и на каких секундах её клипа он
    /// играет (TimedSoundView, на IsPlaySound подписан SoundPlayer на этом же объекте). Звуков столько, сколько таких
    /// объектов в кресле.
    /// </summary>
    public class WheelchairPhaseSoundView : TimedSoundView
    {
        [Tooltip("Во время чего звучит: Grabbing - берётся за ручки, Releasing - отпускает.")]
        [SerializeField] private WheelchairPhase m_PlayPhase = WheelchairPhase.Grabbing;

        private readonly CompositeDisposable m_Disposables = new();
        private IWheelchair m_Wheelchair;

        protected override bool IsClipPlaying => m_Wheelchair.Phase.CurrentValue == m_PlayPhase;
        protected override float ClipTime => m_Wheelchair.PhaseTime;

        private void Start()
        {
            m_Wheelchair = GetComponentInParent<IWheelchair>();

            if (m_Wheelchair == null)
            {
                Debug.LogWarning($"[{nameof(WheelchairPhaseSoundView)}] {name}: выше нет кресла-каталки (WheelchairController).", this);
                return;
            }

            m_Wheelchair.Phase
                .Where(phase => phase == m_PlayPhase)
                .Subscribe(_ => PlayAsync(destroyCancellationToken).Forget())
                .AddTo(m_Disposables);
        }

        protected override void OnDestroy()
        {
            m_Disposables.Dispose();
            base.OnDestroy();
        }
    }
}
