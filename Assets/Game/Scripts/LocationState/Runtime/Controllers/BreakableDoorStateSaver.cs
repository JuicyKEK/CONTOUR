using System;
using Game.Scripts.InteractionObjects.Interfaces;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.LocationState.Runtime.Controllers
{
    /// <summary>
    /// Сохраняет, что дверь выбита (<see cref="IBreakableDoor"/>, BreakableDoor), и где лежит вылетевшее полотно. После
    /// загрузки локации полотно сразу лежит там же - без полёта и звука (неподвижным его держит BreakableDoorView).
    /// Целая дверь не сохраняется - она стоит, как в сцене.
    /// </summary>
    [JDIMonoController]
    public class BreakableDoorStateSaver : LocationStateSaver
    {
        [Serializable]
        private class State
        {
            public bool IsBroken;
            // Где лежит полотно - в осях его родителя.
            public Vector3 Position;
            public Quaternion Rotation;
        }

        [Tooltip("Выбиваемая дверь (BreakableDoor). Пусто - дверь на этом же объекте.")]
        [SerializeField] private MonoBehaviour m_Door;

        [Tooltip("Полотно, которое вылетает, - его положение сохраняется. Пусто - этот объект.")]
        [SerializeField] private Transform m_Leaf;

        private IBreakableDoor m_BreakableDoor;

        private IBreakableDoor Door => m_BreakableDoor ??= m_Door as IBreakableDoor ?? GetComponent<IBreakableDoor>();
        private Transform Leaf => m_Leaf != null ? m_Leaf : transform;

        public override string CaptureState()
        {
            if (!HasDoor() || !Door.IsBroken.CurrentValue)
            {
                return null;
            }

            Leaf.GetLocalPositionAndRotation(out Vector3 position, out Quaternion rotation);
            return JsonUtility.ToJson(new State { IsBroken = true, Position = position, Rotation = rotation });
        }

        public override void ApplySavedState(string state)
        {
            if (!HasDoor())
            {
                return;
            }

            var saved = JsonUtility.FromJson<State>(state);

            if (saved.IsBroken)
            {
                Leaf.SetLocalPositionAndRotation(saved.Position, saved.Rotation);
            }

            Door.RestoreState(saved.IsBroken);
        }

        private bool HasDoor()
        {
            if (Door != null)
            {
                return true;
            }

            Debug.LogError($"[LocationState] BreakableDoorStateSaver '{name}': не найдена выбиваемая дверь (BreakableDoor) - " +
                           "назначьте её в поле Door или повесьте компонент на объект двери.", this);
            return false;
        }
    }
}
