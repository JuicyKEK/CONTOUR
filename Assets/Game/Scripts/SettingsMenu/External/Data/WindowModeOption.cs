using System;
using UnityEngine;

namespace Game.Scripts.SettingsMenu.Data
{
    [Serializable]
    public class WindowModeOption
    {
        [SerializeField] private string m_Title;
        [SerializeField] private FullScreenMode m_Mode = FullScreenMode.FullScreenWindow;

        public string Title => m_Title;
        public FullScreenMode Mode => m_Mode;
    }
}
