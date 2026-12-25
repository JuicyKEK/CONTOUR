using Game.Scripts.Player.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Scripts.Player.View
{
    /// <summary>
    /// Точка в центре экрана: не видна, пока игрок держит объект, который ведёт (<see cref="IPlayerGrabState"/>). Прячется
    /// компонентом, а не объектом: сам объект выключает и включает камера убийства (PlayerKillCameraView).
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(115)]
    public class PlayerReticleView : MonoBehaviour, ISequence
    {
        [Inject] private IPlayerGrabState m_GrabState;

        [Tooltip("Точка в центре экрана (Reticle).")]
        [SerializeField] private Graphic m_Reticle;

        private readonly CompositeDisposable m_Disposables = new();

        public void MethodInit()
        {
            m_GrabState.IsGrabbing
                .Subscribe(isGrabbing => m_Reticle.enabled = !isGrabbing)
                .AddTo(m_Disposables);
        }

        public void MethodStart()
        {
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
