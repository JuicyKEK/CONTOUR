using Game.Scripts.InteractionObjects.Controllers;
using R3;
using Unity.AI.Navigation;
using UnityEngine;

namespace Game.Scripts.InteractionObjects.View
{
    /// <summary>
    /// Связь NavMesh (NavMeshLink), которая открывается действием удержанием E (InteractionHold): например пролом за
    /// стеллажом - пока стеллаж стоит, связь выключена и боты по ней не ходят; когда он лёг (InteractionHold.IsSettled),
    /// связь включается. Снова стоит - связь снова выключена.
    /// В сцене связь (компонент NavMeshLink) выключена - её включает этот вид.
    /// </summary>
    public class InteractionHoldNavMeshLinkView : MonoBehaviour
    {
        [SerializeField] private InteractionHold m_Hold;

        [Tooltip("Связь NavMesh, которая включается, когда действие подействовало (предмет лёг).")]
        [SerializeField] private NavMeshLink m_Link;

        private readonly CompositeDisposable m_Disposables = new();

        private void Start()
        {
            if (m_Hold == null || m_Link == null)
            {
                Debug.LogWarning($"[{nameof(InteractionHoldNavMeshLinkView)}] {name}: не назначены действие или связь.", this);
                return;
            }

            m_Hold.IsSettled
                .Subscribe(SetOpen)
                .AddTo(m_Disposables);
        }

        private void SetOpen(bool isOpen)
        {
            m_Link.enabled = isOpen;
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
