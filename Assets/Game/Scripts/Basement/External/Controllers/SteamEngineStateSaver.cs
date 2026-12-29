using Game.Scripts.LocationState.Runtime.Controllers;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Basement.Controllers
{
    /// <summary>
    /// Сохраняет, что паровой двигатель растоплен: после загрузки локации он сразу на полном ходу.
    /// </summary>
    [JDIMonoController]
    [RequireComponent(typeof(SteamEngineController))]
    public class SteamEngineStateSaver : LocationStateSaver
    {
        private const string RunningState = "running";

        private SteamEngineController m_Engine;

        private SteamEngineController Engine => m_Engine != null ? m_Engine : m_Engine = GetComponent<SteamEngineController>();

        public override string CaptureState()
        {
            return Engine.IsRunning.CurrentValue ? RunningState : null;
        }

        public override void ApplySavedState(string state)
        {
            Engine.RestoreState(state == RunningState);
        }
    }
}
