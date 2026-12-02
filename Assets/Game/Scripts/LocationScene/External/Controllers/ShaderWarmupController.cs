using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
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
    /// графического API. Один раз за запуск игры: возврат к сохранению прогрев не повторяет. Если набор для текущего
    /// API есть, но пустой (0 состояний), - в логе предупреждение: запись надо сделать заново.
    ///
    /// Запись набора (после того как в игре появились новые локации или материалы) - одной командой:
    ///  1) собрать билд и запустить его с аргументами -traceShaders -warmupTour, например из папки билда:
    ///     CONTOUR.exe -traceShaders -warmupTour
    ///     Игра сама начнётся из главного меню, ShaderWarmupTourController обойдёт все локации каталога (точки обзора
    ///     по всей локации, появление, плавление и разрастание заражения). Сохранения игрока при этом не трогаются:
    ///     на время обхода у игры своя папка сохранений. Ход обхода - строки [ShaderWarmupTour] в логе, после каждой
    ///     локации - сколько состояний шейдеров уже записано;
    ///  2) закончив обход (или прервавшись на ошибке), обход сам сохраняет запись в
    ///     Application.persistentDataPath/ShaderWarmup (путь пишется в лог) и закрывает игру. Пустая запись
    ///     (0 состояний) не сохраняется: прежний файл там не перезаписывается, в логе ошибка;
    ///  3) положить файл в проект (Assets/Game/Shaders/Warmup) вместо прежнего и, если он новый, добавить его в
    ///     Collections этого компонента.
    /// Без -warmupTour запись идёт во время обычной игры: пройти все локации руками и выйти из игры - запись
    /// сохранится при выходе. Пока идёт запись, прогрев не делается: запись начинается с чистого листа. В редакторе
    /// запись не идёт (там шейдеры собирает сам редактор), а сам обход можно проверить меню UnityDev/Shaders/Warmup Tour.
    /// Для каждого графического API (D3D12, Vulkan...) нужен свой файл. API GraphicsStateCollection в Unity 6
    /// помечен как экспериментальный.
    /// </summary>
    public class ShaderWarmupController : MonoBehaviour
    {
        private const string TraceArgument = "-traceShaders";

        [Tooltip("Записанные наборы состояний шейдеров (.graphicsstate). Прогреваются те, что записаны на " +
                 "текущем графическом API.")]
        [SerializeField] private GraphicsStateCollection[] m_Collections = Array.Empty<GraphicsStateCollection>();
        [Tooltip("Писать в консоль, что и за сколько прогрето.")]
        [SerializeField] private bool m_LogWarmup = true;

        // Ядро пересоздаётся при возврате к сохранению - прогрев и запись живут весь запуск игры.
        private static bool s_IsWarmedUp;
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
            s_IsWarmedUp = false;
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
        /// Прогревает наборы для текущего графического API. Повторный вызов за тот же запуск игры ничего не делает.
        /// </summary>
        public async UniTask WarmUpAsync(CancellationToken token)
        {
            if (s_IsWarmedUp)
            {
                return;
            }

            s_IsWarmedUp = true;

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

            var watch = Stopwatch.StartNew();
            int warmedCount = 0;
            bool hasCollection = false;

            foreach (var collection in m_Collections)
            {
                if (collection == null || collection.graphicsDeviceType != SystemInfo.graphicsDeviceType)
                {
                    continue;
                }

                hasCollection = true;
                var handle = collection.WarmUp();

                while (!handle.IsCompleted)
                {
                    await UniTask.Yield(token);
                }

                handle.Complete();
                warmedCount += collection.totalGraphicsStateCount;
            }

            if (hasCollection && warmedCount == 0)
            {
                // Набор для этого API есть, но в нём ничего нет - запись не удалась, прогревать нечего.
                Debug.LogWarning($"[ShaderWarmup] набор для {SystemInfo.graphicsDeviceType} пуст (0 состояний) - шейдеры " +
                                 "не прогреты. Запись надо сделать заново: CONTOUR.exe -traceShaders -warmupTour", this);
            }
            else if (m_LogWarmup)
            {
                Debug.Log(warmedCount > 0
                    ? $"[ShaderWarmup] прогрето состояний шейдеров: {warmedCount} за {watch.Elapsed.TotalMilliseconds:F0} мс ({SystemInfo.graphicsDeviceType})"
                    : $"[ShaderWarmup] нет набора для {SystemInfo.graphicsDeviceType} - шейдеры не прогреты", this);
            }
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
                               ". Файл не сохранён, прежний файл (если был) не перезаписан.");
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
