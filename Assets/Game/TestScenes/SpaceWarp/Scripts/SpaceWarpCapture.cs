using System;
using UnityEngine;
#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#endif

namespace Game.TestScenes.SpaceWarp
{
    /// <summary>
    /// Прогон для ролика: ведёт камеру и меняет наборы изгиба по списку шагов, пишет каждый кадр в папку. Только в редакторе, в режиме Play.
    /// Запуск одной строкой: SpaceWarpCapture.Run("C:/папка/кадров"); как идёт - SpaceWarpCapture.Status.
    /// Кадр рисуется отдельным запросом по одному на обновление игры, поэтому окно Game может быть закрыто, а кадры не теряются.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class SpaceWarpCapture : MonoBehaviour
    {
        [Serializable]
        private struct Step
        {
            [Tooltip("Время от начала ролика, с.")]
            public float Time;
            [Tooltip("Где камера: поперёк коридора и вдоль него, м. Между шагами едет плавно.")]
            public float X;
            public float Z;
            [Tooltip("Поворот взгляда: 0 - вдоль коридора, 180 - назад.")]
            public float Yaw;
            [Tooltip("Наклон взгляда, вверх - плюс.")]
            public float Pitch;
            [Tooltip("Набор изгиба с этого момента: 1-4, как на клавишах.")]
            public int Preset;
            [Tooltip("За сколько секунд перейти к набору.")]
            public float Blend;
            public bool Flashlight;

            public Step(float time, float x, float z, float yaw, float pitch, int preset, float blend, bool flashlight = false)
            {
                Time = time;
                X = x;
                Z = z;
                Yaw = yaw;
                Pitch = pitch;
                Preset = preset;
                Blend = blend;
                Flashlight = flashlight;
            }
        }

        [SerializeField] private SpaceWarpTrialPlayer m_Player;
        [Tooltip("Что начинается сначала вместе с роликом.")]
        [SerializeField] private SpaceWarpWalker[] m_Walkers = { };
        [Tooltip("Ролик кончается на времени последнего шага.")]
        [SerializeField] private Step[] m_Steps =
        {
            new(0f, 0.35f, 1.2f, 0f, 0f, 1, 0f),
            new(4f, 0.35f, 1.2f, 0f, 0f, 2, 3f),
            new(9f, 0.35f, 1.2f, 0f, 0f, 3, 4f),
            new(14f, 0.35f, 1.2f, 0f, 0f, 3, 0f),
            new(20f, 0.35f, 6.5f, -4f, 0f, 3, 0f),
            new(26f, 0.35f, 12f, 3f, 0f, 3, 0f),
            new(30f, 0.35f, 15.5f, 0f, 0f, 4, 4f),
            new(35f, 0.35f, 15.5f, 0f, 0f, 4, 0f),
            new(38f, 0.35f, 15.5f, -180f, 0f, 4, 0f),
            new(43f, 0.35f, 15.5f, -180f, 0f, 1, 4f),
            new(48f, 0.35f, 15.5f, -180f, 0f, 1, 0f)
        };

#if UNITY_EDITOR
        private const int FrameRate = 30;
        private const int Width = 1920;
        private const int Height = 1080;
        private const int Quality = 95;
        /// <summary>Кадры до начала записи: материалы, тени и сетки монстров успевают подготовиться.</summary>
        private const int WarmupFrames = 10;

        private string m_Folder;
        private Camera m_Camera;
        private RenderTexture m_Target;
        private Texture2D m_Picture;
        private int m_Frame;
        private int m_StepIndex;
        private bool m_WasAsyncCompilation;

        /// <summary>Как идёт прогон, одной строкой.</summary>
        public static string Status { get; private set; } = "не запускался";

        /// <summary>Начать прогон. Папка создаётся; если в ней уже есть кадры, прогон не начнётся.</summary>
        public static string Run(string folder)
        {
            var capture = FindAnyObjectByType<SpaceWarpCapture>();

            if (!Application.isPlaying || capture == null)
            {
                return "не запущен: нужна пробная сцена в режиме Play";
            }

            if (capture.m_Folder != null)
            {
                return "уже идёт: " + Status;
            }

            Directory.CreateDirectory(folder);

            if (Directory.GetFiles(folder, "frame_*.jpg").Length > 0)
            {
                return "не запущен: в папке уже есть кадры " + folder;
            }

            capture.Begin(folder);

            return $"запущен: {capture.FrameCount} кадров, {FrameRate} в секунду, {folder}";
        }

        private int FrameCount => Mathf.RoundToInt(m_Steps[^1].Time * FrameRate) + 1;

        private void Begin(string folder)
        {
            // Пока шейдер собирается, редактор рисует голубую заглушку: на время прогона он ждёт сборку.
            m_WasAsyncCompilation = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            Time.captureFramerate = FrameRate;

            m_Player.enabled = false;
            m_Camera = CreateCamera(m_Player.Camera);
            m_Target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            m_Picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            m_Folder = folder;
            m_Frame = -WarmupFrames;
            m_StepIndex = -1;
            Status = "готовится";
        }

        private void Update()
        {
            if (m_Folder == null)
            {
                return;
            }

            if (m_Frame == 0)
            {
                foreach (var walker in m_Walkers)
                {
                    walker.Restart();
                }

                m_Player.Zone.RestartWaves();
            }

            Pose(Mathf.Max(0, m_Frame) / (float)FrameRate);
        }

        private void LateUpdate()
        {
            if (m_Folder == null)
            {
                return;
            }

            m_Camera.transform.SetPositionAndRotation(m_Player.Camera.transform.position, m_Player.Camera.transform.rotation);
            RenderPipeline.SubmitRenderRequest(m_Camera, new RenderPipeline.StandardRequest { destination = m_Target });

            if (m_Frame >= 0)
            {
                Write(Path.Combine(m_Folder, $"frame_{m_Frame:00000}.jpg"));
                Status = $"кадр {m_Frame + 1} из {FrameCount}";
            }

            m_Frame++;

            if (m_Frame >= FrameCount)
            {
                Status = $"готово: {FrameCount} кадров в {m_Folder}";
                Debug.Log("[SpaceWarp] Прогон: " + Status);
                Finish();
            }
        }

        private void OnDestroy()
        {
            if (m_Folder != null)
            {
                Status = $"прерван на кадре {m_Frame}";
                Finish();
            }
        }

        private void Pose(float time)
        {
            while (m_StepIndex + 1 < m_Steps.Length && m_Steps[m_StepIndex + 1].Time <= time)
            {
                m_StepIndex++;
                var step = m_Steps[m_StepIndex];
                m_Player.SetFlashlight(step.Flashlight);

                if (m_StepIndex == 0 || step.Preset != m_Steps[m_StepIndex - 1].Preset)
                {
                    m_Player.SetProfile(step.Preset, step.Blend);
                }
            }

            m_Player.SetPose(
                new Vector3(Evaluate(time, step => step.X), 0f, Evaluate(time, step => step.Z)),
                Evaluate(time, step => step.Yaw),
                Evaluate(time, step => step.Pitch));
        }

        /// <summary>Плавная кривая через значения шагов: без рывков скорости и без перелёта там, где шаги стоят на месте.</summary>
        private float Evaluate(float time, Func<Step, float> get)
        {
            int i = Mathf.Clamp(m_StepIndex, 0, m_Steps.Length - 2);
            float length = m_Steps[i + 1].Time - m_Steps[i].Time;

            return Hermite(
                get(m_Steps[i]), get(m_Steps[i + 1]), GetSlope(i, get) * length, GetSlope(i + 1, get) * length, Mathf.Clamp01((time - m_Steps[i].Time) / length));
        }

        private float GetSlope(int i, Func<Step, float> get)
        {
            if (i == 0 || i == m_Steps.Length - 1)
            {
                return 0f;
            }

            float before = (get(m_Steps[i]) - get(m_Steps[i - 1])) / (m_Steps[i].Time - m_Steps[i - 1].Time);
            float after = (get(m_Steps[i + 1]) - get(m_Steps[i])) / (m_Steps[i + 1].Time - m_Steps[i].Time);

            return before * after <= 0f ? 0f : 2f * before * after / (before + after);
        }

        private static float Hermite(float from, float to, float fromSlope, float toSlope, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;

            return (2f * t3 - 3f * t2 + 1f) * from + (t3 - 2f * t2 + t) * fromSlope + (3f * t2 - 2f * t3) * to + (t3 - t2) * toSlope;
        }

        private static Camera CreateCamera(Camera source)
        {
            var camera = new GameObject("CaptureCamera").AddComponent<Camera>();
            camera.CopyFrom(source);
            camera.enabled = false;
            var from = source.GetUniversalAdditionalCameraData();
            var to = camera.GetUniversalAdditionalCameraData();
            to.renderPostProcessing = from.renderPostProcessing;
            to.antialiasing = from.antialiasing;
            to.antialiasingQuality = from.antialiasingQuality;
            to.dithering = from.dithering;
            to.stopNaN = from.stopNaN;
            to.volumeLayerMask = from.volumeLayerMask;

            return camera;
        }

        private void Write(string path)
        {
            var active = RenderTexture.active;
            RenderTexture.active = m_Target;
            m_Picture.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0, false);
            RenderTexture.active = active;
            File.WriteAllBytes(path, m_Picture.EncodeToJPG(Quality));
        }

        private void Finish()
        {
            Time.captureFramerate = 0;
            ShaderUtil.allowAsyncCompilation = m_WasAsyncCompilation;
            m_Folder = null;

            if (m_Camera != null)
            {
                Destroy(m_Camera.gameObject);
            }

            m_Target.Release();
            Destroy(m_Target);
            Destroy(m_Picture);

            if (m_Player != null)
            {
                m_Player.enabled = true;
            }
        }
#endif
    }
}
