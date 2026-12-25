using Game.Scripts.Audio.Interfaces;
using JuicyDI.Attributes;
using R3;

namespace Game.Scripts.Wheelchair.View
{
    /// <summary>
    /// Удар кресла-каталки о препятствие с ходу (на IsPlaySound подписан SoundPlayer на этом же объекте).
    /// </summary>
    [JDIMonoController]
    public class WheelchairBumpSoundView : WheelchairView, ISoundPlay
    {
        private readonly Subject<Unit> m_IsPlaySound = new();

        public Subject<Unit> IsPlaySound => m_IsPlaySound;

        protected override void Bind()
        {
            Wheelchair.Bumped
                .Subscribe(_ => m_IsPlaySound.OnNext(Unit.Default))
                .AddTo(Disposables);
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            m_IsPlaySound.Dispose();
        }
    }
}
