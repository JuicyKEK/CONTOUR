using Game.Scripts.SettingsMenu.Core;
using UnityEngine;

namespace Game.Scripts.SettingsMenu.View
{
    public class AudioSettingsTabView : SettingsTabView
    {
        [SerializeField] private VolumeRowView m_MasterVolume;
        [SerializeField] private VolumeRowView m_MusicVolume;
        [SerializeField] private VolumeRowView m_SfxVolume;

        public void Bind(AudioSettingsTabViewModel viewModel)
        {
            BindTab(viewModel);
            m_MasterVolume.Bind(viewModel.MasterVolume);
            m_MusicVolume.Bind(viewModel.MusicVolume);
            m_SfxVolume.Bind(viewModel.SfxVolume);
        }
    }
}
