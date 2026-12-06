using Cysharp.Threading.Tasks;
using Game.Scripts.InteractionObjects.Interfaces;
using R3;
using UnityEngine;

namespace Game.Scripts.InteractionObjects.View
{
    /// <summary>
    /// Родительский класс для view интеракции с объектом
    /// </summary>
    public abstract class InteractWithKeyView : MonoBehaviour
    {
        private readonly CompositeDisposable m_Disposables = new();
        
        private IInteractWithKey _interactWithKey;
        
        private void Start()
        {
            if (!TryGetComponent(out IInteractWithKey interactWithKey))
            {
                Debug.LogWarning($"[{nameof(interactWithKey)}] {name}: не имеет на себе скрипта интеракции", this);
                return;
            }

            interactWithKey.InteractAction
                .Subscribe(_ => OnActionView())
                .AddTo(m_Disposables);
        }

        public abstract void OnActionView();

        protected virtual void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}