using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Basement.Controllers
{
    /// <summary>
    /// Группа струй (<see cref="SteamJetController"/>), когда в сцене их несколько и меняются они не разом. Струи группы - дочерние
    /// этого объекта:
    /// граф вызывает реакцию сцены (<see cref="Switch"/>) и рядом ставит флаг. По флагу струи сразу стоят как надо, когда
    /// локацию загрузили заново.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(120)]
    public class SteamJetSwitch : MonoBehaviour, ISequence
    {
        [Tooltip("Флаг графа: эти струи сменились.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_SwitchedFlag;

        // В сцене без ядра игры сюжета нет.
        [Inject(IsOptional = true)] private IStoryState m_State;

        private readonly ReactiveProperty<bool> m_IsSwitched = new(false);

        public ReadOnlyReactiveProperty<bool> IsSwitched => m_IsSwitched;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            // Раньше струй (их номер больше): они при запуске уже видят, что было сделано.
            m_IsSwitched.Value = m_State != null && m_State.GetFlag(m_SwitchedFlag);
        }

        /// <summary>Сменить струи (реакция сцены).</summary>
        public void Switch()
        {
            m_IsSwitched.Value = true;
        }

        private void OnDestroy()
        {
            m_IsSwitched.Dispose();
        }
    }
}
