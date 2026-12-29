using Game.Scripts.InteractionObjects.Interfaces;
using UnityEngine;

namespace Game.Scripts.InteractionHints.Controllers
{
    /// <summary>
    /// Подсказка видна, только пока дверь, которую открывает этот объект (кнопка решётки и т.п.), заперта и закрыта: дверь без
    /// взаимодействия (NonInteractionDoor) или любая другая IRestorableDoor, назначенная в поле. Как LockedDoorHintCondition,
    /// только дверь не на этом же объекте и не обязательно InteractionDoor.
    /// Открытая дверь, даже запертая (сюжет держит её открытой), подсказки не даёт: кнопка её открыла, «заперто» было бы неправдой.
    /// </summary>
    public class SimpleDoorLockedHintCondition : MonoBehaviour, IInteractionHintCondition
    {
        [Tooltip("Дверь, которую открывает этот объект (NonInteractionDoor или другая IRestorableDoor).")]
        [SerializeField] private MonoBehaviour m_Door;

        public bool CanShowHint()
        {
            if (m_Door is not IRestorableDoor door)
            {
                return false;
            }

            door.GetState(out bool isOpen, out bool isLocked);
            return isLocked && !isOpen;
        }
    }
}
