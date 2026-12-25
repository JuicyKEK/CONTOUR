using Game.Scripts.SettingsMenu.Data;
using R3;

namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Вкладка "Звук". Громкость слышно сразу, ещё до сохранения.
    /// </summary>
    public class AudioSettingsTabViewModel : SettingsTabViewModel<AudioSettingsData>
    {
        private readonly AudioSettingsSection m_Audio;

        public AudioSettingsTabViewModel(AudioSettingsSection audio) : base(audio)
        {
            m_Audio = audio;

            var saved = audio.Saved;
            MasterVolume = new ReactiveProperty<float>(saved.MasterVolume);
            MusicVolume = new ReactiveProperty<float>(saved.MusicVolume);
            SfxVolume = new ReactiveProperty<float>(saved.SfxVolume);

            Observable.Merge(MasterVolume.Skip(1), MusicVolume.Skip(1), SfxVolume.Skip(1))
                .Subscribe(_ => OnVolumeChanged())
                .AddTo(Disposables);
        }

        public ReactiveProperty<float> MasterVolume { get; }
        public ReactiveProperty<float> MusicVolume { get; }
        public ReactiveProperty<float> SfxVolume { get; }

        public override void Dispose()
        {
            base.Dispose();
            MasterVolume.Dispose();
            MusicVolume.Dispose();
            SfxVolume.Dispose();
        }

        protected override AudioSettingsData ReadDraft()
        {
            return new AudioSettingsData
            {
                MasterVolume = MasterVolume.Value,
                MusicVolume = MusicVolume.Value,
                SfxVolume = SfxVolume.Value
            };
        }

        protected override void ShowDraft(AudioSettingsData data)
        {
            MasterVolume.Value = data.MasterVolume;
            MusicVolume.Value = data.MusicVolume;
            SfxVolume.Value = data.SfxVolume;
        }

        private void OnVolumeChanged()
        {
            m_Audio.Apply(ReadDraft());
            RefreshHasChanges();
        }
    }
}
