using Game.Scripts.Houses.Runtime.Data;
using Game.Scripts.Houses.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using Unity.Cinemachine;
using UnityEngine;

namespace Game.Scripts.Houses.View
{
    /// <summary>
    /// Предвестие удара: пока рука поднимается, камера игрока слабо дрожит, и дрожь растёт до самого касания. Один толчок
    /// Cinemachine Impulse на весь подъём; как он нарастает - кривая в CinemachineImpulseSource. Сам удар - ColossusHitImpulseView.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(153)]
    public class ColossusRiseImpulseView : MonoBehaviour, ISequence
    {
        [SerializeField] private ColossusHandSettingsSO m_Settings;
        [SerializeField] private CinemachineImpulseSource m_Impulse;
        [Tooltip("Сила дрожи перед самым касанием. Для сравнения: удар - 4,5.")]
        [SerializeField, Min(0f)] private float m_Force = 0.25f;

        [Inject] private IColossusHand m_Hand;

        private readonly CompositeDisposable m_Disposables = new();

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_Hand.Stage
                .Where(stage => stage == ColossusStage.Rise)
                .Subscribe(_ => Tremble())
                .AddTo(m_Disposables);
        }

        private void Tremble()
        {
            m_Impulse.ImpulseDefinition.ImpulseDuration = m_Settings.RiseSeconds + m_Settings.ContactSeconds;
            m_Impulse.GenerateImpulseAtPositionWithVelocity(m_Hand.Position, Vector3.down * m_Force);
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
