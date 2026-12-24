using Game.Scripts.Player.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Scripts.Player.View
{
    /// <summary>
    /// Значок взаимодействия у прицела: виден, пока прицел наведён на объект, с которым можно взаимодействовать
    /// (<see cref="IPlayerAimState.IsAimingAtInteractable"/>).
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(115)]
    public class PlayerInteractiveView : MonoBehaviour, ISequence
    {
        [Inject] private IPlayerAimState m_AimState;

        [SerializeField] private Image m_InteractiveImage;

        private readonly CompositeDisposable m_Disposables = new();

        public void MethodInit()
        {
            m_AimState.IsAimingAtInteractable
                .Subscribe(ShowInteractiveImage)
                .AddTo(m_Disposables);
        }

        public void MethodStart()
        {
        }

        private void ShowInteractiveImage(bool isCanInteract)
        {
            m_InteractiveImage.gameObject.SetActive(isCanInteract);
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
