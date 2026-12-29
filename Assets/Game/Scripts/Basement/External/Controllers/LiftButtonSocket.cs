using Game.Scripts.InteractionHints;
using Game.Scripts.InteractionObjects.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Basement.Controllers
{
    /// <summary>
    /// Гнездо кнопки на панели лифта. Кнопки нет - игрок ставит её из рук (InteractWithKey на этом же объекте: какой нужен
    /// предмет и забрать ли его), без неё появляется подсказка (InteractionHint там же). Кнопка на месте - гнездо больше
    /// не нажимается, нажимается сама кнопка (LiftButton). Поставленную кнопку помнит LiftButtonStateSaver.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(130)]
    [RequireComponent(typeof(InteractWithKey))]
    public class LiftButtonSocket : MonoBehaviour, IInteractionHintCondition, ISequence
    {
        [Tooltip("Кнопка на месте с самого начала - ставить ничего не нужно.")]
        [SerializeField] private bool m_IsInstalledInScene;

        [Tooltip("Куда нажимают, чтобы поставить кнопку: работает, пока её нет.")]
        [SerializeField] private Collider m_SocketCollider;
        [Tooltip("Куда нажимают саму кнопку: работает, когда она на месте.")]
        [SerializeField] private Collider m_ButtonCollider;

        private readonly ReactiveProperty<bool> m_IsInstalled = new(false);
        private readonly CompositeDisposable m_Disposables = new();

        /// <summary>Кнопка на месте.</summary>
        public ReadOnlyReactiveProperty<bool> IsInstalled => m_IsInstalled;

        public bool IsInstalledInScene => m_IsInstalledInScene;

        public void MethodInit()
        {
            if (m_IsInstalledInScene)
            {
                m_IsInstalled.Value = true;
            }
        }

        public void MethodStart()
        {
            GetComponent<InteractWithKey>().InteractAction.Subscribe(_ => m_IsInstalled.Value = true).AddTo(m_Disposables);
            m_IsInstalled.Subscribe(UpdateColliders).AddTo(m_Disposables);
        }

        /// <summary>Кнопка уже стояла, когда игру сохранили.</summary>
        public void RestoreInstalled()
        {
            m_IsInstalled.Value = true;
        }

        public bool CanShowHint()
        {
            return !m_IsInstalled.Value;
        }

        private void UpdateColliders(bool isInstalled)
        {
            m_SocketCollider.enabled = !isInstalled;
            m_ButtonCollider.enabled = isInstalled;
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
            m_IsInstalled.Dispose();
        }
    }
}
