using System.Collections.Generic;
using Game.Scripts.SettingsMenu.Data;

namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Набор уровней графики, который пробует автоподбор.
    /// </summary>
    public class AutotuneCandidate
    {
        public AutotuneCandidate(string title, bool isRenderScaleStep, IReadOnlyList<VideoParameterValue> parameters)
        {
            Title = title;
            IsRenderScaleStep = isRenderScaleStep;
            Parameters = parameters;
        }

        public string Title { get; }

        /// <summary>
        /// От предыдущего набора отличается только меньшим масштабом рендера.
        /// </summary>
        public bool IsRenderScaleStep { get; }

        public IReadOnlyList<VideoParameterValue> Parameters { get; }
    }
}
