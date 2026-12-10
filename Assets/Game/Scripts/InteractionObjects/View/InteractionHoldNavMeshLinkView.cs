using System;
using Cysharp.Threading.Tasks;
using Game.Scripts.InteractionObjects.Controllers;
using R3;
using Unity.AI.Navigation;
using UnityEngine;

namespace Game.Scripts.InteractionObjects.View
{
    /// <summary>
    /// Связь NavMesh (NavMeshLink), которая открывается действием удержанием E (InteractionHold): например пролом за
    /// стеллажом - пока стеллаж стоит, связь выключена и боты по ней не ходят; когда он лёг, связь включается. Выполнено
    /// уже на старте или пришло из сохранения - сразу. Снова не выполнено - связь снова выключена.
    /// В сцене связь (компонент NavMeshLink) выключена - её включает этот вид.
    /// </summary>
    public class InteractionHoldNavMeshLinkView : MonoBehaviour
    {
        [SerializeField] private InteractionHold m_Hold;

        [Tooltip("Связь NavMesh, которая включается, когда действие выполнено.")]
        [SerializeField] private NavMeshLink m_Link;

        [Tooltip("Через сколько секунд от выполнения связь включается - когда предмет лёг (обычно как время опрокидывания " +
                 "в InteractionHoldFallView).")]
        [SerializeField, Min(0f)] private float m_Delay = 0.9f;

        private readonly CompositeDisposable m_Disposables = new();

        private void Start()
        {
            if (m_Hold == null || m_Link == null)
            {
                Debug.LogWarning($"[{nameof(InteractionHoldNavMeshLinkView)}] {name}: не назначены действие или связь.", this);
                return;
            }

            SetOpen(m_Hold.IsCompleted.CurrentValue);

            m_Hold.IsCompleted
                .Skip(1)
                .Subscribe(OnCompletedChanged)
                .AddTo(m_Disposables);
        }

        private void OnCompletedChanged(bool isCompleted)
        {
            // Состояние пришло из сохранения или предмет снова стоит - сразу.
            if (!isCompleted || m_Hold.IsRestoringState)
            {
                SetOpen(isCompleted);
                return;
            }

            OpenAsync().Forget();
        }

        private async UniTaskVoid OpenAsync()
        {
            bool isCancelled = await UniTask
                .Delay(TimeSpan.FromSeconds(m_Delay), cancellationToken: destroyCancellationToken)
                .SuppressCancellationThrow();

            if (!isCancelled && m_Hold.IsCompleted.CurrentValue)
            {
                SetOpen(true);
            }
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
