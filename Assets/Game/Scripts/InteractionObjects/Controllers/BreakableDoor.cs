using Game.Scripts.InteractionObjects.Interfaces;
using R3;
using UnityEngine;

namespace Game.Scripts.InteractionObjects.Controllers
{
    /// <summary>
    /// Выбиваемая дверь: только состояние - выбита или нет. Выбивает её сюжет: Break() из UnityEvent (например, реакция
    /// в StorySceneReactions). Как полотно вылетает и звучит, решает вид (BreakableDoorView).
    /// </summary>
    public class BreakableDoor : MonoBehaviour, IBreakableDoor
    {
        public ReadOnlyReactiveProperty<bool> IsBroken
        {
            get
            {
                EnsureState();
                return m_IsBroken;
            }
        }

        public bool IsRestoringState => m_IsRestoringState;

        private ReactiveProperty<bool> m_IsBroken;
        private bool m_IsRestoringState;

        private void Awake()
        {
            EnsureState();
        }

        // Состояние создаётся один раз: сохранённое состояние может прийти раньше Awake (дверь на выключенном объекте),
        // и Awake не должен затереть его.
        private void EnsureState()
        {
            m_IsBroken ??= new ReactiveProperty<bool>(false);
        }

        public void Break()
        {
            EnsureState();
            m_IsBroken.Value = true;
        }

        public void RestoreState(bool isBroken)
        {
            EnsureState();
            m_IsRestoringState = true;

            try
            {
                m_IsBroken.Value = isBroken;
            }
            finally
            {
                m_IsRestoringState = false;
            }
        }
    }
}
