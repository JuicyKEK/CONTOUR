using Game.Scripts.SettingsMenu.Data;

namespace Game.Scripts.SettingsMenu.Core
{
    public class AutotuneResult
    {
        public AutotuneResult(string title, VideoSettingsData settings, FrameTime forecast, bool isTargetReached)
        {
            Title = title;
            Settings = settings;
            Forecast = forecast;
            IsTargetReached = isTargetReached;
        }

        public string Title { get; }
        public VideoSettingsData Settings { get; }
        public FrameTime Forecast { get; }
        public bool IsTargetReached { get; }
    }
}
