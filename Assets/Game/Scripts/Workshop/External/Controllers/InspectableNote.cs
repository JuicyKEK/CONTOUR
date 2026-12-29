using Game.Scripts.Contracts;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Workshop.Controllers
{
    /// <summary>
    /// Записка, которую читают на месте: E - она подлетает к камере, как предмет при осмотре (<see cref="IItemInspection"/>),
    /// и возвращается, где висела. В инвентарь не попадает, перечитать можно сколько угодно раз.
    /// Насколько крупно её показать - ItemInspectionSize на этом же объекте.
    /// </summary>
    [JDIMonoController]
    public class InspectableNote : MonoBehaviour, IInteraction
    {
        [Tooltip("Подпись под запиской при осмотре.")]
        [SerializeField] private string m_DisplayName = "Записка";
        [Tooltip("Флаг сюжета: записку прочитали. Необязательно.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_ReadFlag;

        [Inject] private IItemInspection m_Inspection;
        // В сцене без ядра игры сюжета нет.
        [Inject(IsOptional = true)] private IStoryState m_State;

        public void Interact()
        {
            m_Inspection.TryInspectAndReturn(gameObject, m_DisplayName, OnRead);
        }

        private void OnRead()
        {
            if (!string.IsNullOrEmpty(m_ReadFlag))
            {
                m_State?.SetFlag(m_ReadFlag, true);
            }
        }
    }
}
