using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game.Scripts.SettingsMenu.Core
{
    public interface IFrameTimeMeter
    {
        /// <summary>
        /// Меряет время кадра при текущей графике. Ограничение кадров и VSync должны быть уже сняты.
        /// </summary>
        UniTask<FrameTime> MeasureAsync(CancellationToken token);
    }
}
