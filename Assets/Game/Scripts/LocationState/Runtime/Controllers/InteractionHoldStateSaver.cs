using System;
using System.Collections.Generic;
using Game.Scripts.InteractionObjects.Controllers;
using Game.Scripts.InteractionObjects.View;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.LocationState.Runtime.Controllers
{
    /// <summary>
    /// Сохраняет, выполнено ли действие удержанием E (<see cref="InteractionHold"/>): например, опрокинут ли стеллаж.
    /// После загрузки локации стеллаж сразу лежит - без падения, звука и движения камеры (это решают его виды по
    /// InteractionHold.IsRestoringState). Вещи, которые сорвались с него при падении (InteractionHoldDropItemsView), лежат
    /// там, где лежали. Недоделанное действие (прогресс удержания) не сохраняется.
    /// </summary>
    [JDIMonoController]
    public class InteractionHoldStateSaver : LocationStateSaver
    {
        [Serializable]
        private class State
        {
            public bool IsCompleted;

            // Где лежат сорвавшиеся вещи. Пусто - вещей нет, они ещё не сорвались или сохранение старое.
            public List<InteractionHoldDropItemsView.ItemPlace> Items = new();
        }

        [Tooltip("Действие удержанием (InteractionHold). Пусто - на этом же объекте.")]
        [SerializeField] private InteractionHold m_Hold;

        [Tooltip("Вещи, которые срываются с предмета, когда он падает (InteractionHoldDropItemsView). Пусто - на этом же " +
                 "объекте; нет и там - сохраняется только само действие.")]
        [SerializeField] private InteractionHoldDropItemsView m_DropItems;

        private bool m_IsCompletedInScene;

        private InteractionHold Hold => m_Hold != null ? m_Hold : (m_Hold = GetComponent<InteractionHold>());

        private InteractionHoldDropItemsView DropItems =>
            m_DropItems != null ? m_DropItems : (m_DropItems = GetComponent<InteractionHoldDropItemsView>());

        public override string CaptureState()
        {
            if (!HasHold())
            {
                return null;
            }

            bool isCompleted = IsCompleted();

            if (isCompleted == m_IsCompletedInScene)
            {
                return null;
            }

            var state = new State { IsCompleted = isCompleted };

            if (isCompleted && DropItems != null)
            {
                state.Items = DropItems.CaptureItems();
            }

            return JsonUtility.ToJson(state);
        }

        public override void ApplySavedState(string state)
        {
            if (!HasHold())
            {
                return;
            }

            var saved = JsonUtility.FromJson<State>(state);

            // Раньше самого действия: когда виды узнают, что оно выполнено, вещи уже на местах.
            if (saved.IsCompleted && DropItems != null)
            {
                DropItems.RestoreItems(saved.Items);
            }

            Hold.RestoreState(saved.IsCompleted);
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
