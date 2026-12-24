using System;
using Cysharp.Threading.Tasks;
using Game.Scripts.Inventory;
using R3;
using UnityEngine;

namespace Game.Scripts.Pickup.Controllers
{
    /// <summary>
    /// Подбираемый предмет: игрок взаимодействует - предмет попадает туда, куда решает наследник (TryReceive: инвентарь,
    /// кассеты), и IsPickedUp становится true. Как предмет прячется и звучит, решают виды на том же объекте
    /// (PickupHideView, PickupSoundView), подписанные на IsPickedUp; что он подобран, запоминает PickupStateSaver. Со сцены
    /// подобранный предмет убирает сам PickupObject - когда виду уже не нужен (<see cref="IPickupRemoval"/>).
    /// </summary>
    public abstract class PickupObject : MonoBehaviour, IInteraction, IPickupObject
    {
        public ReadOnlyReactiveProperty<bool> IsPickedUp => m_IsPickedUp;

        private readonly ReactiveProperty<bool> m_IsPickedUp = new(false);

        public virtual void Interact()
        {
            if (m_IsPickedUp.Value || !TryReceive())
            {
                return;
            }

            m_IsPickedUp.Value = true;
            RemoveAsync().Forget();
        }

        /// <summary>
        /// Отдать предмет туда, куда он подбирается. false - подобрать не получилось, предмет остаётся на месте.
        /// </summary>
        protected abstract bool TryReceive();

        private async UniTaskVoid RemoveAsync()
        {
            if (!TryGetComponent(out IPickupRemoval removal))
            {
                return;
            }

            if (removal.RemoveDelay > 0f)
            {
                bool isCanceled = await UniTask.Delay(TimeSpan.FromSeconds(removal.RemoveDelay),
                        cancellationToken: this.GetCancellationTokenOnDestroy())
                    .SuppressCancellationThrow();

                if (isCanceled)
                {
                    return;
                }
            }

            if (removal.IsDestroyOnRemove)
            {
                Destroy(gameObject);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }
    }
}
