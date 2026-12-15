using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Game.Scripts.HandsBouquet.Core
{
    /// <summary>
    /// Мягкий переход от окна осмотра к миру: снимок последнего кадра окна лежит поверх экрана и растворяется. Поза букета
    /// и камеры там и там одна, но в окне у предмета свой свет, и картинка целиком другого оттенка.
    /// </summary>
    public sealed class HandsBouquetSeam : IDisposable
    {
        // Над виньеткой (NpcScreenFade): на снимке она уже есть.
        private const int SortingOrder = short.MaxValue;

        private RenderTexture m_Frame;
        private GameObject m_Canvas;

        /// <summary>
        /// Снимок сделан, окно можно закрывать.
        /// </summary>
        public bool IsCaptured { get; private set; }

        /// <summary>
        /// Снимает кадр, который рисуется сейчас.
        /// </summary>
        public async UniTaskVoid CaptureAsync(MonoBehaviour runner, CancellationToken token)
        {
            if (await UniTask.WaitForEndOfFrame(runner, token).SuppressCancellationThrow())
            {
                return;
            }

            m_Frame = new RenderTexture(Screen.width, Screen.height, 0);
            // Снимок берётся с активной текстуры, а не с экрана, если её в этом кадре кто-то оставил.
            var active = RenderTexture.active;
            RenderTexture.active = null;
            ScreenCapture.CaptureScreenshotIntoRenderTexture(m_Frame);
            RenderTexture.active = active;
            IsCaptured = true;
        }

        /// <summary>
        /// Показывает снимок и растворяет его за duration секунд.
        /// </summary>
        public async UniTaskVoid DissolveAsync(float duration, CancellationToken token)
        {
            if (!IsCaptured)
            {
                return;
            }

            var image = CreateImage();
            float time = 0f;

            while (time < duration && image != null)
            {
                image.color = new Color(1f, 1f, 1f, 1f - Mathf.SmoothStep(0f, 1f, time / duration));

                if (await UniTask.Yield(PlayerLoopTiming.Update, token).SuppressCancellationThrow())
                {
                    break;
                }

                time += Time.deltaTime;
            }

            Dispose();
        }

        public void Dispose()
        {
            IsCaptured = false;

            if (m_Canvas != null)
            {
                Object.Destroy(m_Canvas);
            }

            if (m_Frame != null)
            {
                m_Frame.Release();
                Object.Destroy(m_Frame);
                m_Frame = null;
            }
        }

        private RawImage CreateImage()
        {
            m_Canvas = new GameObject(nameof(HandsBouquetSeam), typeof(Canvas), typeof(RawImage));
            var canvas = m_Canvas.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;

            var image = m_Canvas.GetComponent<RawImage>();
            image.texture = m_Frame;
            image.raycastTarget = false;
            // Снимок экрана в RenderTexture там, где у текстур верх сверху (Direct3D, Vulkan, Metal), перевёрнут.
            image.uvRect = SystemInfo.graphicsUVStartsAtTop ? new Rect(0f, 1f, 1f, -1f) : new Rect(0f, 0f, 1f, 1f);
            return image;
        }
    }
}
