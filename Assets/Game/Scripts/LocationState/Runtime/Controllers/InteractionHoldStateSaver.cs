using System;
using Game.Scripts.InteractionObjects.Controllers;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.LocationState.Runtime.Controllers
{
    /// <summary>
    /// Сохраняет, выполнено ли действие удержанием E (<see cref="InteractionHold"/>): например, опрокинут ли стеллаж.
    /// После загрузки локации стеллаж сразу лежит - без падения, звука и движения камеры (это решают его виды по
    /// InteractionHold.IsRestoringState). Недоделанное действие (прогресс удержания) не сохраняется.
    /// </summary>
    [JDIMonoController]
    public class InteractionHoldStateSaver : LocationStateSaver
    {
        [Serializable]
        private class State
        {
            public bool IsCompleted;
        }

        [Tooltip("Действие удержанием (InteractionHold). Пусто - на этом же объекте.")]
        [SerializeField] private InteractionHold m_Hold;

        private bool m_IsCompletedInScene;

        private InteractionHold Hold => m_Hold != null ? m_Hold : (m_Hold = GetComponent<InteractionHold>());

        public override string CaptureState()
        {
            if (!HasHold())
            {
                return null;
            }

            bool isCompleted = IsCompleted();
            return isCompleted == m_IsCompletedInScene ? null : JsonUtility.ToJson(new State { IsCompleted = isCompleted });
        }

        public override void ApplySavedState(string state)
        {
            if (HasHold())
            {
                Hold.RestoreState(JsonUtility.FromJson<State>(state).IsCompleted);
            }
        }

        protected override void RememberSceneState()
        {
            if (HasHold())
            {
                m_IsCompletedInScene = IsCompleted();
            }
        }

        // До Awake (объект выключен) у InteractionHold ещё нет состояния - действие не выполнено.
        private bool IsCompleted()
        {
            return Hold.IsCompleted?.CurrentValue ?? false;
        }

        private bool HasHold()
        {
            if (Hold != null)
            {
                return true;
            }

            Debug.LogError($"[LocationState] InteractionHoldStateSaver '{name}': не найдено действие удержанием (InteractionHold) - " +
                           "назначьте его в поле Hold или повесьте компонент на объект действия.", this);
            return false;
        }
    }
}
