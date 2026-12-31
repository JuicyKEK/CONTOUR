using Game.Scripts.Audio.Interfaces;
using Game.Scripts.Houses.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Houses.View
{
    /// <summary>
    /// Игрок оттолкнулся - звук прыжка (на IsPlaySound подписан SoundPlayer на этом же объекте). Приземление звучит само:
    /// PlayerFootsteps.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(153)]
    public class HousesJumpSoundView : MonoBehaviour, ISoundPlay, ISequence
    {
        [Inject] private IHousesJump m_Jump;

        private readonly CompositeDisposable m_Disposables = new();
        private readonly Subject<Unit> m_IsPlaySound = new();

        public Subject<Unit> IsPlaySound => m_IsPlaySound;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_Jump.Jumped.Subscribe(_ => m_IsPlaySound.OnNext(Unit.Default)).AddTo(m_Disposables);
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
            m_IsPlaySound.Dispose();
        }
    }
}
