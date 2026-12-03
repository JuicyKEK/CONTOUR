using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Game.Scripts.LocationScene.Runtime.Data;
using Game.Scripts.LocationScene.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Scripts.Diagnostics.External.Controllers
{
    /// <summary>
    /// Журнал подвисаний: пишет в лог (в билде - Player.log, в том числе без Development Build) всё, по чему
    /// потом можно найти причину фриза. Лежит в сцене ядра игры и работает всю игру.
    ///  - [Hitch] - кадр дольше порога: время от запуска игры, номер и длительность кадра, текущая и подгружаемая
    ///    локации, какие сцены сейчас грузятся и выгружаются, какая сцена только что включилась или выгрузилась,
    ///    сколько раз за кадр собирался мусор, сколько занято памяти;
    ///  - [Memory] - память раз в несколько секунд и при каждом событии загрузки: сцена включилась, локация
    ///    загрузилась, начала выгружаться, сцена выгружается и выгружена.
    /// Память - счётчики профайлера (ProfilerRecorder). Счётчиков "Texture Memory" и "Mesh Memory" в обычном
    /// билде нет (только в редакторе и Development Build) - тогда их в строке нет.
    /// Пока ничего не происходит, компонент только сравнивает длительность кадра с порогом и ничего не выделяет.
    /// В редакторе журнал пишется, только если включено "Писать и в редакторе"; в билде - всегда.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(300)]
    public class FrameHitchLogController : MonoBehaviour, ISequence, IUpdateSequence
    {
        private const double BytesInMegabyte = 1024d * 1024d;
        // Событие сцены попадает в строку подвисания, если было в этом или в предыдущем кадре.
        private const int SceneEventFrames = 2;

        [Header("Подвисания")]
        [Tooltip("Писать в лог каждый кадр, который длился дольше порога.")]
        [SerializeField] private bool m_LogHitches = true;
        [Tooltip("Кадр дольше этого (мс) считается подвисанием.")]
        [SerializeField, Min(1f)] private float m_HitchThresholdMs = 50f;

        [Header("Память")]
        [Tooltip("Раз в столько секунд писать в лог, сколько занято памяти. 0 - не писать.")]
        [SerializeField, Min(0f)] private float m_MemoryLogIntervalSeconds = 10f;
        [Tooltip("Писать память, когда сцена локации или перехода включилась, локация загрузилась, начала выгружаться, " +
                 "сцена начала выгружаться и выгрузилась.")]
        [SerializeField] private bool m_LogMemoryOnSceneChanges = true;

        [Header("Редактор")]
        [Tooltip("Писать журнал и при игре в редакторе. Выключено - в редакторе компонент ничего не делает " +
                 "(консоль не засоряется); в билде журнал пишется всегда.")]
        [SerializeField] private bool m_LogInEditor;

        [Inject] private ILocationSceneService m_LocationService;

        private readonly CompositeDisposable m_Disposables = new();
        private readonly List<string> m_LoadingScenes = new();
        private readonly List<string> m_UnloadingScenes = new();
        private readonly StringBuilder m_Builder = new(512);
        private readonly List<(int frame, string reason)> m_PendingMemoryLogs = new();

        private ProfilerRecorder m_TotalUsed;
        private ProfilerRecorder m_TotalReserved;
        private ProfilerRecorder m_GfxUsed;
        private ProfilerRecorder m_GfxReserved;
        private ProfilerRecorder m_GcUsed;
        private ProfilerRecorder m_SystemUsed;
        private ProfilerRecorder m_TextureMemory;
        private ProfilerRecorder m_MeshMemory;

        private bool m_IsStarted;
        private float m_NextMemoryLogTime;
        private int m_LastGcCount;
        private int m_LastSceneEventFrame = int.MinValue;
        private string m_LastSceneEvent;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (Application.isEditor && !m_LogInEditor)
            {
                return;
            }

            m_TotalUsed = StartRecorder("Total Used Memory");
            m_TotalReserved = StartRecorder("Total Reserved Memory");
            m_GfxUsed = StartRecorder("Gfx Used Memory");
            m_GfxReserved = StartRecorder("Gfx Reserved Memory");
            m_GcUsed = StartRecorder("GC Used Memory");
            m_SystemUsed = StartRecorder("System Used Memory");
            m_TextureMemory = StartRecorder("Texture Memory");
            m_MeshMemory = StartRecorder("Mesh Memory");

            m_LastGcCount = GC.CollectionCount(0);
            m_NextMemoryLogTime = Time.realtimeSinceStartup + m_MemoryLogIntervalSeconds;

            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;

            if (m_LocationService != null)
            {
                m_LocationService.LocationLoaded
                    .Subscribe(location => OnSceneEvent($"локация загрузилась: {GetName(location)}"))
                    .AddTo(m_Disposables);
                m_LocationService.LocationUnloaded
                    .Subscribe(location => OnSceneEvent($"локация начала выгружаться: {GetName(location)}"))
                    .AddTo(m_Disposables);
                m_LocationService.SceneUnloading
                    .Subscribe(scene => OnSceneEvent($"сцена начала выгружаться: {scene.name}"))
                    .AddTo(m_Disposables);
            }

            m_IsStarted = true;
            m_PendingMemoryLogs.Add((Time.frameCount, $"журнал подвисаний запущен, порог {m_HitchThresholdMs:F0} мс"));
        }

        public void CustomUpdate()
        {
            if (!m_IsStarted)
            {
                return;
            }

            // Длительность прошлого кадра: подвисание видно в следующем за ним кадре.
            float frameMs = Time.unscaledDeltaTime * 1000f;
            int gcCount = GC.CollectionCount(0);

            if (m_LogHitches && frameMs >= m_HitchThresholdMs)
            {
                LogHitch(frameMs, gcCount - m_LastGcCount);
            }

            m_LastGcCount = gcCount;

            // Строки о событиях сцен - в следующем за событием кадре: счётчики памяти обновляются в конце кадра.
            for (int i = 0; i < m_PendingMemoryLogs.Count; i++)
            {
                if (m_PendingMemoryLogs[i].frame < Time.frameCount)
                {
                    LogMemory($"{m_PendingMemoryLogs[i].reason} (кадр {m_PendingMemoryLogs[i].frame})");
                    m_PendingMemoryLogs.RemoveAt(i);
                    i--;
                }
            }

            if (m_MemoryLogIntervalSeconds > 0f && Time.realtimeSinceStartup >= m_NextMemoryLogTime)
            {
                m_NextMemoryLogTime = Time.realtimeSinceStartup + m_MemoryLogIntervalSeconds;
                LogMemory("плановая запись");
            }
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            m_Disposables.Dispose();

            if (!m_IsStarted)
            {
                return;
            }

            m_TotalUsed.Dispose();
            m_TotalReserved.Dispose();
            m_GfxUsed.Dispose();
            m_GfxReserved.Dispose();
            m_GcUsed.Dispose();
            m_SystemUsed.Dispose();
            m_TextureMemory.Dispose();
            m_MeshMemory.Dispose();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            OnSceneEvent($"включилась сцена {scene.name}");
        }

        private void OnSceneUnloaded(Scene scene)
        {
            OnSceneEvent($"выгружена сцена {scene.name}");
        }

        private void OnSceneEvent(string description)
        {
            m_LastSceneEventFrame = Time.frameCount;
            m_LastSceneEvent = description;

            if (m_IsStarted && m_LogMemoryOnSceneChanges)
            {
                m_PendingMemoryLogs.Add((Time.frameCount, description));
            }
        }

        private void LogHitch(float frameMs, int gcCollections)
        {
            m_Builder.Clear();
            m_Builder.Append("[Hitch] t=").Append(Time.realtimeSinceStartup.ToString("F2")).Append(" с, кадр ")
                .Append(Time.frameCount - 1).Append(" длился ").Append(frameMs.ToString("F0")).Append(" мс");

            if (m_LocationService != null)
            {
                m_Builder.Append(" | локация: ").Append(GetName(m_LocationService.CurrentLocation.CurrentValue))
                    .Append(", подгружается: ").Append(GetName(m_LocationService.PendingLocation));

                m_LocationService.GetSceneOperations(m_LoadingScenes, m_UnloadingScenes);
                AppendScenes(" | грузятся: ", m_LoadingScenes);
                AppendScenes(", выгружаются: ", m_UnloadingScenes);
            }

            if (m_LastSceneEvent != null && Time.frameCount - m_LastSceneEventFrame < SceneEventFrames)
            {
                m_Builder.Append(" | только что ").Append(m_LastSceneEvent);
            }

            m_Builder.Append(" | сборок мусора за кадр: ").Append(gcCollections).Append(" | ");
            AppendMemory();
            Write(m_Builder.ToString());
        }

        private void LogMemory(string reason)
        {
            m_Builder.Clear();
            m_Builder.Append("[Memory] t=").Append(Time.realtimeSinceStartup.ToString("F2")).Append(" с, кадр ")
                .Append(Time.frameCount).Append(": ").Append(reason).Append(" | ");
            AppendMemory();
            Write(m_Builder.ToString());
        }

        private void AppendScenes(string label, List<string> scenePaths)
        {
            m_Builder.Append(label);

            if (scenePaths.Count == 0)
            {
                m_Builder.Append('-');
                return;
            }

            for (int i = 0; i < scenePaths.Count; i++)
            {
                m_Builder.Append(i > 0 ? ", " : string.Empty).Append(Path.GetFileNameWithoutExtension(scenePaths[i]));
            }
        }

        private void AppendMemory()
        {
            m_Builder.Append("память, МБ: всего ").Append(ToMegabytes(m_TotalUsed))
                .Append(" (резерв ").Append(ToMegabytes(m_TotalReserved)).Append("), графика ").Append(ToMegabytes(m_GfxUsed))
                .Append(" (резерв ").Append(ToMegabytes(m_GfxReserved)).Append("), GC ").Append(ToMegabytes(m_GcUsed))
                .Append(", система ").Append(ToMegabytes(m_SystemUsed));

            if (m_TextureMemory.Valid)
            {
                m_Builder.Append(", текстуры ").Append(ToMegabytes(m_TextureMemory));
            }

            if (m_MeshMemory.Valid)
            {
                m_Builder.Append(", меши ").Append(ToMegabytes(m_MeshMemory));
            }
        }

        private void Write(string message)
        {
            // Без стека вызовов: в Player.log каждая строка - одна строка.
            Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, this, "{0}", message);
        }

        private static ProfilerRecorder StartRecorder(string counterName)
        {
            return ProfilerRecorder.StartNew(ProfilerCategory.Memory, counterName);
        }

        private static string ToMegabytes(ProfilerRecorder recorder)
        {
            return recorder.Valid ? (recorder.LastValue / BytesInMegabyte).ToString("F0") : "?";
        }

        private static string GetName(LocationDefinitionSO location)
        {
            return location != null ? location.name : "нет";
        }
    }
}
