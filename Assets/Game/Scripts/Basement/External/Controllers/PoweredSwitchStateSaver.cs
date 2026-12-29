using Game.Scripts.LocationState.Runtime.Controllers;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Basement.Controllers
{
    /// <summary>
    /// Сохраняет, что рубильник или рычаг (<see cref="PoweredSwitch"/>) переключён: после загрузки локации он сразу стоит
    /// переключённым.
    /// </summary>
    [JDIMonoController]
    [RequireComponent(typeof(PoweredSwitch))]
    public class PoweredSwitchStateSaver : LocationStateSaver
    {
        private const string OnState = "on";

        private PoweredSwitch m_Switch;

        private PoweredSwitch Switch => m_Switch != null ? m_Switch : m_Switch = GetComponent<PoweredSwitch>();

        public override string CaptureState()
        {
            return Switch.IsOn.CurrentValue ? OnState : null;
        }

        public override void ApplySavedState(string state)
        {
            Switch.RestoreState(state == OnState);
        }
    }
}
