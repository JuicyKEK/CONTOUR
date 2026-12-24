using R3;
using UnityEngine;

namespace Game.Scripts.Pickup.View
{
    /// <summary>
    /// Прячет подобранный предмет (IPickupObject.IsPickedUp на этом же объекте). Если объект убирают с задержкой (например,
    /// пока доигрывает звук подбора), предмет сразу перестаёт быть виден и мешать - выключаются его рендереры и коллайдеры.
    /// Сам объект выключает или удаляет контроллер подбора (PickupObject) - по настройкам отсюда (<see cref="IPickupRemoval"/>).
    /// </summary>
    public class PickupHideView : MonoBehaviour, IPickupRemoval
    {
        [Tooltip("Удалить предмет со сцены. Выключено - объект только выключается.")]
        [SerializeField] private bool m_Destroy = true;
        [Tooltip("Через сколько секунд после подбора выключить или удалить объект (например, пока доигрывает звук), с. " +
                 "До этого предмет уже не виден и не мешает.")]
        [SerializeField, Min(0f)] private float m_Delay;

        private readonly CompositeDisposable m_Disposables = new();

        public float RemoveDelay => m_Delay;
        public bool IsDestroyOnRemove => m_Destroy;

        private void Start()
        {
            if (!TryGetComponent(out IPickupObject pickup))
            {
                Debug.LogWarning($"[{nameof(PickupHideView)}] {name}: на объекте нет подбираемого компонента (IPickupObject).", this);
                return;
            }

            // Без задержки объект уходит сразу - прятать нечего.
            if (m_Delay <= 0f)
            {
                return;
            }

            pickup.IsPickedUp
                .Where(isPickedUp => isPickedUp)
                .Take(1)
                .Subscribe(_ => HideRenderersAndColliders())
                .AddTo(m_Disposables);
        }

        private void HideRenderersAndColliders()
        {
            foreach (var itemRenderer in GetComponentsInChildren<Renderer>())
            {
                itemRenderer.enabled = false;
            }

            foreach (var itemCollider in GetComponentsInChildren<Collider>())
            {
                itemCollider.enabled = false;
            }
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
