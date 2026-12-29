using Game.Scripts.Basement.Runtime.Interfaces;
using JuicyDI.Attributes;
using R3;

namespace Game.Scripts.Basement.Controllers
{
    /// <summary>
    /// Рычаг в насосной: переключается только под током (<see cref="IPowerGrid"/>) и сообщает об этом сюжету
    /// (BasementStoryFlags). Струи меняет граф 5_MainStory.
    /// </summary>
    [JDIMonoController]
    public class PumpLeverController : PoweredSwitch, IPumpSwitch
    {
        [Inject(IsOptional = true)] private IPowerGrid m_Grid;

        public ReadOnlyReactiveProperty<bool> IsSwitched => IsOn;

        protected override bool HasPower => m_Grid != null && m_Grid.IsOn.CurrentValue;
    }
}
