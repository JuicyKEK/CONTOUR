using Game.Scripts.Contracts;
using Game.Scripts.LocationScene.External.Controllers;
using Game.Scripts.LocationScene.Runtime.Interfaces;
using Game.Scripts.Player.External.Controllers;

namespace Game.Scripts.PauseMenu.Core
{
    /// <summary>
    /// Можно ли сейчас открыть меню паузы. Игрок должен быть свободен и сейчас, и кадром раньше: то же нажатие Esc могло
    /// только что закрыть осмотр предмета или пропустить вступление - меню оно уже не открывает.
    /// </summary>
    public sealed class PauseMenuGate
    {
        private readonly IItemInspection m_ItemInspection;
        private readonly IPlayerCapture m_PlayerCapture;
        private readonly IDeathReloadMark m_DeathReloadMark;
        private readonly PlayerWindowLock m_PlayerLock;

        private bool m_WasPlayerFree;

        public PauseMenuGate(IItemInspection itemInspection, IPlayerCapture playerCapture, IDeathReloadMark deathReloadMark,
            PlayerWindowLock playerLock)
        {
            m_ItemInspection = itemInspection;
            m_PlayerCapture = playerCapture;
            m_DeathReloadMark = deathReloadMark;
            m_PlayerLock = playerLock;
        }

        /// <summary>
        /// Игра не загружается, предмет не осматривают, игрока никто не держит, другой панели с курсором нет.
        /// </summary>
        private bool IsPlayerFree =>
            !LocationGameStarter.IsLoading &&
            !m_DeathReloadMark.IsDeathReload &&
            !m_ItemInspection.IsInspecting &&
            !m_PlayerCapture.IsCaptured &&
            !m_PlayerLock.IsPlayerBusy;

        /// <summary>
        /// Вызывать раз в кадр.
        /// </summary>
        public bool UpdateCanOpen()
        {
            bool wasPlayerFree = m_WasPlayerFree;
            m_WasPlayerFree = IsPlayerFree;
            return wasPlayerFree && m_WasPlayerFree;
        }
    }
}
