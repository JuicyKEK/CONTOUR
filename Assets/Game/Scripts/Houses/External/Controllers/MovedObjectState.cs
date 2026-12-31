using Game.Scripts.LocationState.Runtime.Controllers;
using Game.Scripts.LocationState.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Scripts.Houses.Controllers
{
    /// <summary>
    /// Память о предмете, который переехал в другую сцену. Ключ объекта в сохранении начинается с пути его сцены
    /// (LocationStateSaver.StateKey), поэтому в сохранениях, сделанных до переезда, предмет записан под старым ключом. Здесь
    /// состояние читается и пишется ещё и под ним: взятая раньше кнопка второй раз на столе не появится.
    /// </summary>
    [JDIMonoController]
    public class MovedObjectState : MonoBehaviour, ILocationStateObject, ISequence
    {
        [Tooltip("Сцена, в которой предмет лежал раньше: путь от Assets.")]
        [SerializeField] private string m_OldScenePath;
        [Tooltip("Сохранение самого предмета. Его ключ (State Id) при переезде должен остаться прежним.")]
        [SerializeField] private LocationStateSaver m_Saver;

        [Inject(IsOptional = true)] private ILocationStateService m_StateService;

        private bool m_IsRegistered;

        public string StateKey => $"{m_OldScenePath}:{m_Saver.StateId}";
        public Scene Scene => gameObject.scene;

        public void MethodInit()
        {
            if (m_StateService == null)
            {
                return;
            }

            m_IsRegistered = true;
            m_StateService.Register(this);
        }

        public void MethodStart()
        {
        }

        public string CaptureState()
        {
            return m_Saver.CaptureState();
        }

        public void ApplySavedState(string state)
        {
            m_Saver.ApplySavedState(state);
        }

        private void OnDestroy()
        {
            if (m_IsRegistered)
            {
                m_IsRegistered = false;
                m_StateService?.Unregister(this);
            }
        }
    }
}
