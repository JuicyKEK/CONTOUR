using System;
using System.Collections.Generic;
using Game.Scripts.InteractionObjects.Interfaces;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.LocationState.Runtime.Controllers
{
    /// <summary>
    /// Сохраняет, где лежат куски доски, расколотой при выбивании двери (DoorPlankBreakView). После загрузки локации куски
    /// сразу лежат там же, доски нет - это показывает DoorPlankBreakView по выбитой двери (саму дверь сохраняет
    /// BreakableDoorStateSaver). Дверь не выбита - ничего не сохраняется: доска цела, как в сцене.
    /// </summary>
    [JDIMonoController]
    public class DoorPlankStateSaver : LocationStateSaver
    {
        [Serializable]
        private class State
        {
            // Где лежат куски - в осях их родителей, в порядке поля Pieces.
            public List<Vector3> Positions = new();
            public List<Quaternion> Rotations = new();
        }

        [Tooltip("Выбиваемая дверь (IBreakableDoor), поперёк которой прибита доска. Пусто - ищется в родителях.")]
        [SerializeField] private MonoBehaviour m_Door;

        [Tooltip("Куски доски - их положение сохраняется (те же, что у DoorPlankBreakView).")]
        [SerializeField] private Transform[] m_Pieces;

        private IBreakableDoor m_BreakableDoor;

        private IBreakableDoor Door => m_BreakableDoor ??= m_Door as IBreakableDoor ?? GetComponentInParent<IBreakableDoor>();

        public override string CaptureState()
        {
            if (!HasDoor() || !Door.IsBroken.CurrentValue)
            {
                return null;
            }

            var state = new State();

            foreach (var piece in m_Pieces)
            {
                var position = Vector3.zero;
                var rotation = Quaternion.identity;

                if (piece != null)
                {
                    piece.GetLocalPositionAndRotation(out position, out rotation);
                }

                state.Positions.Add(position);
                state.Rotations.Add(rotation);
            }

            return JsonUtility.ToJson(state);
        }

        public override void ApplySavedState(string state)
        {
            var saved = JsonUtility.FromJson<State>(state);

            if (saved == null)
            {
                return;
            }

            for (int i = 0; i < m_Pieces.Length && i < saved.Positions.Count && i < saved.Rotations.Count; i++)
            {
                if (m_Pieces[i] != null)
                {
                    m_Pieces[i].SetLocalPositionAndRotation(saved.Positions[i], saved.Rotations[i]);
                }
            }
        }

        private bool HasDoor()
        {
            if (Door != null)
            {
                return true;
            }

            Debug.LogError($"[LocationState] DoorPlankStateSaver '{name}': не найдена выбиваемая дверь (IBreakableDoor) - " +
                           "назначьте её в поле Door.", this);
            return false;
        }
    }
}
