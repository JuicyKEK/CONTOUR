using Game.Scripts.LocationState.Runtime.Controllers;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Basement.Controllers
{
    /// <summary>
    /// Сохраняет, что игрок поставил кнопку в гнездо на панели лифта (<see cref="LiftButtonSocket"/>).
    /// </summary>
    [JDIMonoController]
    [RequireComponent(typeof(LiftButtonSocket))]
    public class LiftButtonStateSaver : LocationStateSaver
    {
        private const string InstalledState = "installed";

        private LiftButtonSocket m_Socket;

        private LiftButtonSocket Socket => m_Socket != null ? m_Socket : m_Socket = GetComponent<LiftButtonSocket>();

        public override string CaptureState()
        {
            return Socket.IsInstalled.CurrentValue && !Socket.IsInstalledInScene ? InstalledState : null;
        }

        public override void ApplySavedState(string state)
        {
            if (state == InstalledState)
            {
                Socket.RestoreInstalled();
            }
        }
    }
}
