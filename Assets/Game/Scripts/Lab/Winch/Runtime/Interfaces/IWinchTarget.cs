using Game.Scripts.Lab.Runtime.Data;
using UnityEngine;

namespace Game.Scripts.Lab.Runtime.Interfaces
{
    /// <summary>
    /// Кого берут лебёдки (WinchController) - ChainedSuit. Лебёдка решает, в круге ли цель, и стреляет зажимом; что можно
    /// взять (шею - только когда обе руки скованы) и что из этого выходит, решает цель.
    /// </summary>
    public interface IWinchTarget
    {
        /// <summary>Где стоит цель (корень): по нему лебёдка решает, в круге ли она.</summary>
        Vector3 Position { get; }

        /// <summary>
        /// Скована навсегда (на коленях, в том числе сразу после загрузки): каждая лебёдка, которая ещё не держит её, берёт её
        /// сама, без рывка и сигналов (TryRestore).
        /// </summary>
        bool IsBoundForever { get; }

        /// <summary>
        /// Куда полетит зажим лебёдки, которая берёт what, с выхода цепи from: точка на теле. Null - взять сейчас нечего
        /// (шея при нескованных руках, обе руки уже взяты) - промах.
        /// </summary>
        Transform GetSnarePoint(WinchCatch what, Vector3 from);

        /// <summary>Зажим долетел: взять. Удалось - point, точка на теле, за которую держит цепь; нет - промах.</summary>
        bool TrySnare(WinchCatch what, IWinchHold hold, out Transform point);

        /// <summary>Цель скована навсегда (IsBoundForever): лебёдка держит её сразу, без рывка и сигналов.</summary>
        bool TryRestore(WinchCatch what, IWinchHold hold, out Transform point);

        /// <summary>
        /// Цепь этой лебёдки сейчас тугая (цель скована и растянута или её только что дёрнуло): лебёдка выбирает слабину, цепь
        /// прямая. Нет - лебёдка отпускает цепь, она провисает (на привязи одной рукой).
        /// </summary>
        bool IsTaut(IWinchHold hold);

        /// <summary>
        /// Как повернуть зажим этой лебёдки, пока он держит цель (манжета на запястье стоит по предплечью, а не по цепи). Нет - зажим
        /// по линии цепи, как раньше.
        /// </summary>
        bool TryGetGripRotation(IWinchHold hold, out Quaternion rotation);
    }
}
