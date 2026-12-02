using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Scripts.InfectionZone.External.View;
using Game.Scripts.ShaderPrewarm.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace Game.Scripts.ShaderPrewarm.External.Controllers
{
    /// <summary>
    /// Показ эффектов заражения скрытой камере - страховка от фризов при первом показе эффекта. Видеодрайвер собирает
    /// шейдер и состояние конвейера (PSO) под материал, меш и проход, когда их впервые рисуют: на D3D12 первое
    /// плавление аномалии или разрастание гнезда давало фриз 100-600 мс. Материалы эффектов готовятся заранее
    /// (<see cref="InfectionEffectPreparation"/>), но не рисуются - поэтому каждый подготовленный эффект один раз
    /// рисуется камерой прогрева (<see cref="ShaderPrewarmContext"/>) в невидимую картинку. Игрок ничего не видит:
    /// камера видит только слой прогрева, а копии эффекта живут на нём один вызов. Сами эффекты не запускаются.
    ///
    /// Эффекты сами встают в очередь (<see cref="IShaderPrewarmService.Enqueue"/>), когда готовы: плавление - когда
    /// подготовлены его материалы, разрастание - когда подготовлены материалы декалей, появление объектов
    /// (InfectionRangeObject) - когда запустилась его сцена. Очередь разбирается в CustomUpdate:
    ///  - пока виден экран загрузки (<see cref="PrewarmStartAsync"/>) - сколько успеет за Loading Frame Budget Ms в кадр;
    ///    LocationGameStarter убирает экран загрузки, когда подготовка эффектов стартовых сцен закончилась и все они
    ///    показаны (но не дольше Start Timeout Seconds);
    ///  - в игре (локация, догруженная по ходу игры; часть этажа, которая включилась позже) - не больше одного эффекта
    ///    за кадр.
    /// Это дополнение к прогреву записанных наборов (ShaderWarmupController): тот прогревает то, что попало в запись.
    /// В консоль - одна строка за экран загрузки и одна строка на каждую серию показов в игре.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(350)]
    public class ShaderPrewarmController : MonoBehaviour, IShaderPrewarmService, ISequence, IUpdateSequence
    {
        private const string LogPrefix = "[ShaderPrewarm] ";

        [Header("Камера прогрева")]
        [Tooltip("Слой, который видит только камера прогрева: на нём на один показ появляются временные копии эффекта. " +
                 "На этом слое не должно быть никаких других объектов.")]
        [SerializeField] private string m_LayerName = "ShaderPrewarm";
        [Tooltip("Размер картинки камеры прогрева, пиксели. Картинку никто не видит - чем она меньше, тем дешевле показ.")]
        [SerializeField, Min(16)] private int m_TextureSize = 256;

        [Header("Очередь")]
        [Tooltip("Сколько миллисекунд за кадр тратить на показ эффектов, пока виден экран загрузки (хотя бы один эффект " +
                 "за кадр). В игре эффекты показываются по одному за кадр.")]
        [SerializeField, Min(1f)] private float m_LoadingFrameBudgetMs = 30f;
        [Tooltip("Дольше этого (секунд) экран загрузки показа эффектов не ждёт: игра начинается, в консоли предупреждение, " +
                 "а оставшиеся эффекты показываются уже в игре, по одному за кадр.")]
        [SerializeField, Min(0.5f)] private float m_StartTimeoutSeconds = 10f;

        [Header("Отладка")]
        [Tooltip("Писать в консоль, сколько эффектов показано и за сколько: за экраном загрузки - одной строкой, в игре - " +
                 "одной строкой на серию показов.")]
        [SerializeField] private bool m_LogPrewarm = true;
        [Tooltip("Серия показов в игре закончилась, когда очередь пуста и столько секунд ничего не показывалось, - тогда " +
                 "строка в консоль. Эффекты догруженной локации готовятся по одному за кадр, а на включившихся по ходу " +
                 "игры частях этажей - позже, поэтому пауза не короткая.")]
        [SerializeField, Min(0.5f)] private float m_SeriesPauseSeconds = 10f;

        private readonly Queue<IShaderPrewarmSource> m_Queue = new();
        private readonly HashSet<IShaderPrewarmSource> m_Queued = new();
        private readonly List<string> m_Labels = new();
        private readonly List<int> m_LabelCounts = new();
        private readonly StringBuilder m_Builder = new(256);
        private readonly Stopwatch m_FrameWatch = new();
        private readonly Stopwatch m_EffectWatch = new();

        private ShaderPrewarmContext m_Context;
        private bool m_IsLoading;

        // Идущая серия показов - для строки в консоль, когда она закончится.
        private int m_SeriesShown;
        private int m_SeriesSkippedParts;
        private int m_SeriesNotReady;
        private int m_SeriesFrames;
        private double m_SeriesMs;
        private double m_SeriesMaxFrameMs;
        private double m_SeriesMaxEffectMs;
        private string m_SeriesMaxEffectName;
        private float m_LastShowTime;

        public void Enqueue(IShaderPrewarmSource source)
        {
            if (source == null || !m_Queued.Add(source))
            {
                return;
            }

            m_Queue.Enqueue(source);
        }

        public void MethodInit()
        {
            int layer = LayerMask.NameToLayer(m_LayerName);

            if (layer < 0)
            {
                Debug.LogError($"{LogPrefix}нет слоя '{m_LayerName}' (Project Settings > Tags and Layers) - эффекты камере " +
                               "прогрева не показываются.", this);
                return;
            }

            m_Context = new ShaderPrewarmContext(gameObject.scene, layer, m_TextureSize);
        }

        public void MethodStart()
        {
        }

        public void CustomUpdate()
        {
            if (m_Context == null)
            {
                m_Queue.Clear();
                m_Queued.Clear();
                return;
            }

            if (m_Queue.Count == 0)
            {
                if (!m_IsLoading && m_SeriesShown + m_SeriesNotReady > 0
                    && Time.realtimeSinceStartup - m_LastShowTime >= m_SeriesPauseSeconds)
                {
                    LogSeries("в игре", null);
                }

                return;
            }

            // Без основной камеры не с чего взять настройки - эффекты ждут её в очереди.
            Camera main = Camera.main;

            if (main == null)
            {
                return;
            }

            m_FrameWatch.Restart();
            int shown = 0;

            // За экраном загрузки - пока не потрачен лимит кадра, в игре - один показанный эффект за кадр.
            while (m_Queue.Count > 0
                   && (shown == 0 || m_IsLoading && m_FrameWatch.Elapsed.TotalMilliseconds < m_LoadingFrameBudgetMs))
            {
                IShaderPrewarmSource source = m_Queue.Dequeue();
                m_Queued.Remove(source);

                if (Show(source, main))
                {
                    shown++;
                }
            }

            m_LastShowTime = Time.realtimeSinceStartup;

            if (shown > 0)
            {
                double frameMs = m_FrameWatch.Elapsed.TotalMilliseconds;
                m_SeriesFrames++;
                m_SeriesMs += frameMs;
                m_SeriesMaxFrameMs = Math.Max(m_SeriesMaxFrameMs, frameMs);
            }
        }

        /// <summary>
        /// За экраном загрузки: ждёт, пока эффекты стартовых сцен подготовятся (<see cref="InfectionEffectPreparation"/>)
        /// и все покажутся камере прогрева, - их показывает CustomUpdate, сколько успеет за кадр. Дольше
        /// Start Timeout Seconds не ждёт: тогда предупреждение в консоль, а остальное показывается уже в игре.
        /// </summary>
        public async UniTask PrewarmStartAsync(CancellationToken token)
        {
            if (m_Context == null)
            {
                return;
            }

            m_IsLoading = true;
            var watch = Stopwatch.StartNew();
            int startFrame = Time.frameCount;
            int waitedFrames = 0;
            float maxFrameMs = 0f;
            bool isTimedOut = false;

            try
            {
                // Хотя бы два кадра: объекты стартовых сцен занимают кадры подготовки и в своём Start.
                while (waitedFrames < 2 || IsStartPending())
                {
                    if (watch.Elapsed.TotalSeconds >= m_StartTimeoutSeconds)
                    {
                        isTimedOut = true;
                        break;
                    }

                    await UniTask.Yield(PlayerLoopTiming.Update, token);
                    waitedFrames++;
                    maxFrameMs = Mathf.Max(maxFrameMs, Time.unscaledDeltaTime * 1000f);
                }
            }
            finally
            {
                m_IsLoading = false;
            }

            if (isTimedOut)
            {
                Debug.LogFormat(LogType.Warning, LogOption.NoStacktrace, this, "{0}",
                    $"{LogPrefix}экран загрузки не дождался показа эффектов за {m_StartTimeoutSeconds:F0} с: в очереди ещё " +
                    $"{m_Queue.Count}, подготовка занята до кадра {InfectionEffectPreparation.LastReservedFrame} (сейчас " +
                    $"{Time.frameCount}) - остальное покажется в игре, по одному за кадр");
            }

            LogSeries("за экраном загрузки",
                $"экран загрузки ждал {watch.Elapsed.TotalSeconds:F2} с, кадров {Time.frameCount - startFrame}, самый " +
                $"долгий кадр {maxFrameMs:F0} мс");
        }

        private void OnDestroy()
        {
            m_Context?.Dispose();
            m_Context = null;
        }

        /// <summary>
        /// Ещё есть что показать за экраном загрузки: очередь не пуста или кто-то из объектов ждёт своего кадра
        /// подготовки (подготовившись, он сразу встаёт в очередь).
        /// </summary>
        private bool IsStartPending()
        {
            return m_Queue.Count > 0 || Time.frameCount <= InfectionEffectPreparation.LastReservedFrame + 1;
        }

        private bool Show(IShaderPrewarmSource source, Camera main)
        {
            // Сцену источника могли выгрузить, пока он ждал очереди.
            if (source is Object unityObject && unityObject == null
                || !source.IsPrewarmReady || !source.TryGetPrewarmBounds(out Bounds bounds))
            {
                m_SeriesNotReady++;
                return false;
            }

            m_EffectWatch.Restart();
            int renderCount = m_Context.RenderCount;

            try
            {
                m_Context.Begin(bounds, main);
                source.Prewarm(m_Context);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
            finally
            {
                m_Context.End();
            }

            double effectMs = m_EffectWatch.Elapsed.TotalMilliseconds;
            m_SeriesSkippedParts += m_Context.TakeSkipped();

            // Нечего было рисовать (например, у появляющихся объектов только SkinnedMeshRenderer).
            if (m_Context.RenderCount == renderCount)
            {
                m_SeriesNotReady++;
                return false;
            }

            m_SeriesShown++;
            CountLabel(source.PrewarmLabel);

            if (effectMs > m_SeriesMaxEffectMs)
            {
                m_SeriesMaxEffectMs = effectMs;
                m_SeriesMaxEffectName = source is Object named ? named.name : source.GetType().Name;
            }

            return true;
        }

        private void CountLabel(string label)
        {
            int index = m_Labels.IndexOf(label);

            if (index < 0)
            {
                m_Labels.Add(label);
                m_LabelCounts.Add(1);
            }
            else
            {
                m_LabelCounts[index]++;
            }
        }

        private void LogSeries(string where, string details)
        {
            if (m_LogPrewarm)
            {
                m_Builder.Clear();
                m_Builder.Append(LogPrefix).Append(where).Append(" показано эффектов: ").Append(m_SeriesShown);

                if (m_Labels.Count > 0)
                {
                    m_Builder.Append(" (");

                    for (int i = 0; i < m_Labels.Count; i++)
                    {
                        m_Builder.Append(i > 0 ? ", " : string.Empty).Append(m_Labels[i]).Append(' ').Append(m_LabelCounts[i]);
                    }

                    m_Builder.Append(')');
                }

                m_Builder.Append(", пропущено частей (скин-меши, частицы со скриптами): ").Append(m_SeriesSkippedParts)
                    .Append(", не готовы, выгружены или нечего рисовать: ").Append(m_SeriesNotReady)
                    .Append("; показ ").Append(m_SeriesMs.ToString("F1")).Append(" мс за кадров ").Append(m_SeriesFrames)
                    .Append(", самый долгий кадр показа ").Append(m_SeriesMaxFrameMs.ToString("F1")).Append(" мс");

                if (m_SeriesMaxEffectName != null)
                {
                    m_Builder.Append(", самый долгий эффект ").Append(m_SeriesMaxEffectMs.ToString("F1")).Append(" мс (")
                        .Append(m_SeriesMaxEffectName).Append(')');
                }

                if (details != null)
                {
                    m_Builder.Append("; ").Append(details);
                }

                // Без стека вызовов: в Player.log каждая строка - одна строка.
                Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, this, "{0}", m_Builder.ToString());
            }

            m_SeriesShown = 0;
            m_SeriesSkippedParts = 0;
            m_SeriesNotReady = 0;
            m_SeriesFrames = 0;
            m_SeriesMs = 0d;
            m_SeriesMaxFrameMs = 0d;
            m_SeriesMaxEffectMs = 0d;
            m_SeriesMaxEffectName = null;
            m_Labels.Clear();
            m_LabelCounts.Clear();
        }
    }
}
