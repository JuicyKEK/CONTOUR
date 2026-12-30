using UnityEngine;

namespace Game.Scripts.Lab.Runtime.Data
{
    /// <summary>
    /// Что берёт зажим лебёдки (WinchController): любую свободную руку, только левую, только правую или шею.
    /// </summary>
    public enum WinchCatch
    {
        [InspectorName("Любую свободную руку")]
        AnyHand = 0,

        [InspectorName("Левую руку")]
        LeftHand = 1,

        [InspectorName("Правую руку")]
        RightHand = 2,

        [InspectorName("Шею")]
        Neck = 3
    }
}
