using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Scripts.LocationScene.External.Data;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering.Universal;
using Debug = UnityEngine.Debug;

namespace Game.Scripts.LocationScene.External.Controllers
{
    /// <summary>
    /// Прогрев шейдеров за экраном загрузки. Без него видеодрайвер на машине игрока при первом показе
    /// каждого нового материала (новая локация, новый объект в кадре) собирает под него шейдер и состояние
    /// конвейера (PSO) - на D3D12 это заметный фриз прямо в игре, на тестовой машине около секунды при
    /// первом появлении второй локации. Драйвер кэширует результат на диск, поэтому фриз бывает только при
    /// первом запуске после установки или обновления игры (или драйвера).
    ///
    /// Прогрев: LocationGameStarter перед тем, как убрать экран загрузки, ждёт <see cref="WarmUpAsync"/> - тот
    /// прогревает записанные наборы состояний (GraphicsStateCollection, файлы .graphicsstate) для текущего
    /// графического API и текущего рендерера. Наборов два: с SSAO ("Затенение углов" в настройках) и без него игру
    /// рисуют разные рендереры, и большинство состояний шейдеров у них разные, а игроку нужны только свои. Каждый набор
    /// прогревается один раз за запуск игры: возврат к сохранению прогрев не повторяет, а если в меню сменили уровень
    /// графики, следующая загрузка догревает другой набор. Если подходящий набор есть, но пустой (0 состояний), - в логе
    /// предупреждение: запись надо сделать заново.
    ///
    /// Запись наборов (после того как в игре появились новые локации или материалы) - одной командой, но два раза: на
    /// уровне графики с SSAO (Высокое или Максимальное) и без него (Среднее или Низкое). Уровень выбирается заранее, в
    /// настройках обычного запуска игры:
    ///  1) собрать именно Development Build (галочка Development Build в Build Profiles; в обычном билде запись, и
    ///     обходом, и руками, всегда пустая) и запустить его с аргументами -traceShaders -warmupTour, например из папки
    ///     билда:
    ///     CONTOUR.exe -traceShaders -warmupTour
    ///     Игра сама начнётся из главного меню, ShaderWarmupTourController обойдёт все локации каталога (точки обзора
    ///     по всей локации, появление, плавление и разрастание заражения). Сохранения игрока при этом не трогаются:
    ///     на время обхода у игры своя папка сохранений. Ход обхода - строки [ShaderWarmupTour] в логе, после каждой
    ///     локации - сколько состояний шейдеров уже записано;
    ///  2) закончив обход (или прервавшись на ошибке), обход сам сохраняет запись в
    ///     Application.persistentDataPath/ShaderWarmup (путь пишется в лог) и закрывает игру. Пустая запись
    ///     (0 состояний) не сохраняется: прежний файл там не перезаписывается, в логе ошибка;
    ///  3) забрать файл до второго обхода: имя у записи всегда одно (Locations_(API).graphicsstate), второй обход её
    ///     перезапишет. Положить его в проект (Assets/Game/Shaders/Warmup) вместо прежнего: запись с SSAO - под тем же
    ///     именем, запись без SSAO - под именем Locations_NoSSAO_(API).graphicsstate. Новый файл добавить в Sets этого
    ///     компонента вместе с его рендерером.
    /// Без -warmupTour запись идёт во время обычной игры: пройти все локации руками и выйти из игры - запись
    /// сохранится при выходе. Пока идёт запись, прогрев не делается: запись начинается с чистого листа. В редакторе
    /// запись не идёт (там шейдеры собирает сам редактор), а сам обход можно проверить меню UnityDev/Shaders/Warmup Tour.
    /// Для каждого графического API (D3D12, Vulkan...) нужны свои два файла. API GraphicsStateCollection в Unity 6
    /// помечен как экспериментальный.
    /// </summary>
    public class ShaderWarmupController : MonoBehaviour
    {
        private const string TraceArgument = "-traceShaders";

        [Tooltip("Записанные наборы состояний шейдеров. Прогреваются те, что записаны на текущем графическом API и " +
                 "для рендерера, которым сейчас рисует игра (его меняет уровень графики в настройках).")]
        [SerializeField] private ShaderWarmupSet[] m_Sets = Array.Empty<ShaderWarmupSet>();
        [Tooltip("Писать в консоль, что и за сколько прогрето.")]
        [SerializeField] private bool m_LogWarmup = true;

        // Ядро пересоздаётся при возврате к сохранению - прогрев и запись живут весь запуск игры.
        private static readonly HashSet<GraphicsStateCollection> s_WarmedUp = new();
        private static GraphicsStateCollection s_Trace;
        // Запись остановлена и сохранена (или оказалась пустой). s_Trace при этом остаётся - по нему видно, сколько
        // попало в запись.
        private static bool s_IsTraceSaved;

        /// <summary>
        /// Идёт запись состояний шейдеров (игру запустили с аргументом -traceShaders). После <see cref="SaveTrace"/> -
        /// false.
        /// </summary>
        public static bool IsTracing => s_Trace != null && !s_IsTraceSaved;

        /// <summary>
        /// Сколько состояний шейдеров уже записано: пока идёт запись - сколько на этот момент, после
        /// <see cref="SaveTrace"/> - сколько попало в запись. 0, если записи в этом запуске нет.
        /// </summary>
        public static int TracedStateCount => s_Trace != null ? s_Trace.totalGraphicsStateCount : 0;

        /// <summary>
        /// Сколько вариантов шейдеров уже записано - так же, как <see cref="TracedStateCount"/>.
        /// </summary>
        public static int TracedVariantCount => s_Trace != null ? s_Trace.variantCount : 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_WarmedUp.Clear();
            s_Trace = null;
            s_IsTraceSaved = false;
        }

        private void Awake()
        {
            if (s_Trace == null && Array.IndexOf(Environment.GetCommandLineArgs(), TraceArgument) >= 0)
            {
                StartTrace();
            }
        }

        /// <summary>
        /// Прогревает наборы для текущего графического API и текущего рендерера. Набор, который в этом запуске игры уже
        /// прогревался, пропускается.
        /// </summary>
        public async UniTask WarmUpAsync(CancellationToken token)
        {
            // В редакторе шейдеры собирает сам редактор (и на своём графическом API) - прогрев нужен только в билде.
            if (Application.isEditor)
            {
                return;
            }

            // Во время записи не прогреваем: запись должна собрать то, что показывает сама игра, а не прежний набор.
            if (IsTracing)
            {
                if (m_LogWarmup)
                {
                    Debug.Log("[ShaderWarmup] прогрев пропущен: идёт запись состояний шейдеров (-traceShaders) - " +
                              "запись начинается с чистого листа", this);
                }

                return;
            }

            var rendererData = GetDefaultRendererData();
            bool hasSet = false;

            foreach (var set in m_Sets)
            {
                if (!IsSuitable(set, rendererData))
                {
                    continue;
                }

                hasSet = true;

                if (s_WarmedUp.Add(set.Collection))
                {
                    await WarmUpAsync(set.Collection, token);
                }
            }

            if (!hasSet && m_LogWarmup)
            {
                Debug.Log($"[ShaderWarmup] нет набора для {SystemInfo.graphicsDeviceType} и рендерера " +
                          $"{(rendererData != null ? rendererData.name : "(не URP)")} - шейдеры не прогреты", this);
            }
        }

        private async UniTask WarmUpAsync(GraphicsStateCollection collection, CancellationToken token)
        {
            int stateCount = collection.totalGraphicsStateCount;

            if (stateCount == 0)
            {
                // Набор есть, но в нём ничего нет - запись не удалась, прогревать нечего.
                Debug.LogWarning($"[ShaderWarmup] набор {collection.name} пуст (0 состояний) - шейдеры не прогреты. Запись " +
                                 "надо сделать заново, только в Development Build (в обычном билде она пустая): " +
                                 "CONTOUR.exe -traceShaders -warmupTour", this);
                return;
            }

            var watch = Stopwatch.StartNew();
            var handle = collection.WarmUp();

            while (!handle.IsCompleted)
            {
                await UniTask.Yield(token);
            }

            handle.Complete();

            if (m_LogWarmup)
            {
                Debug.Log($"[ShaderWarmup] прогрето состояний шейдеров: {stateCount} " +
                          $"за {watch.Elapsed.TotalMilliseconds:F0} мс ({SystemInfo.graphicsDeviceType}, " +
                          $"набор {collection.name})", this);
            }
        }

        private static bool IsSuitable(ShaderWarmupSet set, ScriptableRendererData rendererData)
        {
            return set.Collection != null
                   && set.Collection.graphicsDeviceType == SystemInfo.graphicsDeviceType
                   && (set.Renderer == null || set.Renderer == rendererData);
        }

        /// <summary>
        /// Данные рендерера по умолчанию - того, которым сейчас рисуют камеры игры. null - игра рисует не через URP.
        /// </summary>
        private static ScriptableRendererData GetDefaultRendererData()
        {
            var pipeline = UniversalRenderPipeline.asset;

            if (pipeline == null)
            {
                return null;
            }

            // Какие данные выбраны по умолчанию, URP наружу не отдаёт - только сам рендерер (-1 - "по умолчанию"). Его
            // место в списке рендереров то же, что у данных в списке данных.
            var defaultRenderer = pipeline.GetRenderer(-1);
            var renderers = pipeline.renderers;

            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == defaultRenderer)
                {
                    return pipeline.rendererDataList[i];
                }
            }

            return null;
        }

        private static void StartTrace()
        {
            s_Trace = new GraphicsStateCollection();

            if (!s_Trace.BeginTrace())
            {
                Debug.LogWarning($"[ShaderWarmup] Запись состояний шейдеров на {SystemInfo.graphicsDeviceType} не поддерживается " +
                                 "(нужен SystemInfo.supportsParallelPSOCreation).");
                s_Trace = null;
                return;
            }

            // Обход сохраняет запись сам, когда закончил; выход из игры - для записи руками и на случай, если обход
            // до сохранения не дошёл.
            Application.quitting += SaveTraceOnQuit;
            Debug.Log($"[ShaderWarmup] Идёт запись состояний шейдеров ({SystemInfo.graphicsDeviceType}). Пройдите все локации и выйдите из игры.");

            if (!Debug.isDebugBuild)
            {
                Debug.LogWarning("[ShaderWarmup] Это не Development Build - запись получится пустой (0 состояний). Соберите билд " +
                                 "с галочкой Development Build в Build Profiles.");
            }
        }

        /// <summary>
        /// Останавливает запись и сохраняет её в Application.persistentDataPath/ShaderWarmup. Срабатывает один раз за
        /// запуск игры: обход (ShaderWarmupTourController) сохраняет запись сам, а при выходе из игры повторный вызов
        /// ничего не делает. Пустая запись (0 состояний) в файл не пишется - прежний файл не перезаписывается, в логе
        /// ошибка. После вызова <see cref="IsTracing"/> - false, а <see cref="TracedStateCount"/> показывает, сколько
        /// попало в запись.
        /// </summary>
        /// <returns>true - файл сохранён.</returns>
        public static bool SaveTrace()
        {
            if (s_Trace == null || s_IsTraceSaved)
            {
                return false;
            }

            // Отмечается сразу: если сохранение упадёт, повторный вызов (при выходе из игры) его не повторит.
            s_IsTraceSaved = true;
            int liveStateCount = s_Trace.totalGraphicsStateCount;
            s_Trace.EndTrace();

            if (s_Trace.totalGraphicsStateCount == 0)
            {
                Debug.LogError($"[ShaderWarmup] Запись состояний шейдеров ({SystemInfo.graphicsDeviceType}) пуста: 0 состояний" +
                               (liveStateCount > 0 ? $" (до остановки записи было {liveStateCount})" : "") +
                               ". Файл не сохранён, прежний файл (если был) не перезаписан." +
                               (Debug.isDebugBuild ? "" : " Причина: это не Development Build, запись идёт только в нём."));
                return false;
            }

            string folder = Path.Combine(Application.persistentDataPath, "ShaderWarmup");
            string path = Path.Combine(folder, $"Locations_{SystemInfo.graphicsDeviceType}.graphicsstate");
            bool isSaved = false;

            try
            {
                Directory.CreateDirectory(folder);
                isSaved = s_Trace.SaveToFile(path);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }

            if (isSaved)
            {
                Debug.Log($"[ShaderWarmup] Записано состояний шейдеров: {s_Trace.totalGraphicsStateCount}, вариантов: {s_Trace.variantCount}. Файл: {path}");
            }
            else
            {
                Debug.LogError($"[ShaderWarmup] Не удалось сохранить запись в {path}");
            }

            return isSaved;
        }

        private static void SaveTraceOnQuit()
        {
            SaveTrace();
        }
    }
}
