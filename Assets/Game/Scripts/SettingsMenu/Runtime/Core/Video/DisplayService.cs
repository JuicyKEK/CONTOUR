using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Game.Scripts.SettingsMenu.Core
{
    /// <inheritdoc cref="IDisplayService"/>
    public class DisplayService : IDisplayService
    {
        private readonly IReadOnlyList<Vector2Int> m_CommonResolutions;
        private readonly List<DisplayInfo> m_Displays = new();

        public DisplayService(IReadOnlyList<Vector2Int> commonResolutions)
        {
            m_CommonResolutions = commonResolutions;
        }

        public IReadOnlyList<DisplayInfo> GetDisplays()
        {
            Screen.GetDisplayLayout(m_Displays);

            if (m_Displays.Count == 0)
            {
                m_Displays.Add(Screen.mainWindowDisplayInfo);
            }

            return m_Displays;
        }

        public DisplayInfo GetCurrentDisplay()
        {
            return Screen.mainWindowDisplayInfo;
        }

        public IReadOnlyList<Vector2Int> GetResolutions(DisplayInfo display)
        {
            var native = new Vector2Int(display.width, display.height);
            var resolutions = new List<Vector2Int> { native };

            // Screen.resolutions знает только монитор, на котором окно.
            if (display.Equals(GetCurrentDisplay()))
            {
                foreach (var resolution in Screen.resolutions)
                {
                    AddIfFits(resolutions, new Vector2Int(resolution.width, resolution.height), native);
                }
            }
            else
            {
                foreach (var resolution in m_CommonResolutions)
                {
                    AddIfFits(resolutions, resolution, native);
                }
            }

            resolutions.Sort((a, b) => a.x != b.x ? b.x.CompareTo(a.x) : b.y.CompareTo(a.y));
            return resolutions;
        }

        public async UniTask ApplyAsync(DisplayInfo display, Vector2Int resolution, FullScreenMode mode,
            CancellationToken token)
        {
            // В редакторе размером игры управляет вкладка Game.
            if (Application.isEditor)
            {
                return;
            }

            bool isAnotherDisplay = !display.Equals(GetCurrentDisplay());

            if (isAnotherDisplay)
            {
                await Screen.MoveMainWindowTo(display, GetWindowPosition(display, resolution, mode))
                    .ToUniTask(cancellationToken: token);
            }

            if (isAnotherDisplay || Screen.width != resolution.x || Screen.height != resolution.y ||
                Screen.fullScreenMode != mode)
            {
                // Разрешение меняется в конце кадра.
                Screen.SetResolution(resolution.x, resolution.y, mode);
                await UniTask.DelayFrame(2, cancellationToken: token);
            }
        }

        private static void AddIfFits(List<Vector2Int> resolutions, Vector2Int resolution, Vector2Int native)
        {
            // Одно разрешение приходит несколько раз - с разной частотой монитора.
            if (resolution.x <= native.x && resolution.y <= native.y && !resolutions.Contains(resolution))
            {
                resolutions.Add(resolution);
            }
        }

        private static Vector2Int GetWindowPosition(DisplayInfo display, Vector2Int resolution, FullScreenMode mode)
        {
            if (mode != FullScreenMode.Windowed)
            {
                return Vector2Int.zero;
            }

            return new Vector2Int(
                Mathf.Max(0, (display.width - resolution.x) / 2),
                Mathf.Max(0, (display.height - resolution.y) / 2));
        }
    }
}
