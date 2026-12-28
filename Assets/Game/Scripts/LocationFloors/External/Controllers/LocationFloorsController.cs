using System.Collections.Generic;
using Game.Scripts.Contracts;
using Game.Scripts.LocationFloors.Runtime.Core;
using Game.Scripts.LocationFloors.Runtime.Data;
using Game.Scripts.LocationScene.Runtime.Data;
using Game.Scripts.LocationScene.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.LocationFloors.External.Controllers
{
    /// <summary>
    /// Включает этажи локации по мере движения игрока: включены этаж игрока, соседние (Neighbour Floors выше и ниже)
    /// и этажи из Also Active этажа игрока, остальные выключены. Это - пока игрок в здании. Вне здания (на лестнице
    /// рядом, в переходе, пока локация уже загружена) включены только этажи из Outside Floors - без соседних; список
    /// пуст - этаж входа и соседние, как будто игрок на этаже входа.
    ///
    /// Игрок в здании, когда его ноги внутри любого из объёмов здания (Inside Volumes) - по положению, а не по
    /// триггерам перехода. Объёмы не заданы - игрок в здании, когда текущая локация - эта (задел триггер перехода у неё).
    ///
    /// Этажи из Turned Off этажа игрока выключены, даже если они соседние или из Also Active (например, этажи выше,
    /// если отсюда наверх уже не вернуться), кроме Kept Objects этажа игрока - например, комнаты, из которой игрок
    /// провалился сюда: её видно снизу через дыру. Kept Objects выключаются, как и этажи, через Turn Off Delay Seconds
    /// после того, как игрок ушёл с этажа.
    ///
    /// Этаж включается не за один кадр, а по частям (комнаты, квартиры, группы декалей): каждый кадр - пока не потрачено
    /// Frame Budget Ms. Части находит обработка сцены (LocationFloorsSceneProcessor) при сборке билда и при загрузке
    /// сцены в Play - в копии сцены, открытая в редакторе сцена не меняется. Там же части выключаются: локация
    /// загружается без этажей, и кадр её загрузки не включает их все разом. Часть нужна на всех этажах, через которые
    /// проходит по высоте (обломки, упавшие на этаж ниже, включены и вместе с ним).
    ///
    /// Объекты внутри выключенной части живут как обычно: их включают, выключают и сохраняют, как и раньше. Сами
    /// части - только объекты, которые больше никто не включает и не выключает.
    ///
    /// Локация загрузилась на старте игры (в том числе соседняя, если игрок появился в переходе к ней) - нужные этажи
    /// включаются сразу, за экраном загрузки. Этаж под ногами игрока в здании, если он включён не весь (игрок
    /// провалился сразу на два этажа или только что вошёл в здание на этаж не из Outside Floors), тоже включается сразу.
    ///
    /// Какие фоновые эффекты (пыль в воздухе - LocationFloorEffectView) рисуются на включённых этажах, решает
    /// LocationZonesController по зонам видимости; нужны все этажи (IsAllFloors) - он рисует все.
    /// Для проверки в Play Mode: контекстное меню компонента - Log State.
    ///
    /// Локацию могут загрузить и без ядра игры (автоподбор графики меряет её в главном меню): тогда нужные этажи один раз
    /// включает ShowAround.
    ///
    /// Здесь - порядок работы и настройки. Остальное делают: список этажей по высоте - <see cref="LocationFloorMap"/>, какие
    /// из них нужны - <see cref="LocationFloorSelector"/>, задержка выключения - <see cref="LocationFloorHold"/>, части этажей -
    /// <see cref="LocationFloorParts"/>, их включение по лимиту кадра - <see cref="LocationFloorSwitcher"/>, строки в консоль -
    /// <see cref="LocationFloorsReport"/>.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(500)]
    public class LocationFloorsController : MonoBehaviour, ILocationFloorsService, ILocationPreview, ISequence,
        IUpdateSequence
    {
        [Header("Этажи")]
        [Tooltip("Этажи локации в любом порядке: по высоте они сортируются сами.")]
        [SerializeField] private List<LocationFloorSettings> m_Floors = new();
        [Tooltip("Этаж, на который игрок входит в локацию: пока игрок вне здания, а список Outside Floors пуст, включены " +
                 "этот этаж и соседние. Не задан - этаж по высоте игрока.")]
        [SerializeField] private GameObject m_EntryFloor;
        [Tooltip("Этажи, которые включены, пока игрок вне здания (например, видны с лестничной клетки через проёмы): " +
                 "только они, без соседних. Пусто - этаж входа (Entry Floor) и соседние.")]
        [SerializeField] private List<GameObject> m_OutsideFloors = new();

        [Header("Здание")]
        [Tooltip("Объёмы здания (BoxCollider): игрок в здании, когда его ноги внутри любого из них. Важны только размеры " +
                 "коллайдера, его можно выключить - физика не нужна. Пусто - игрок в здании, когда текущая локация - эта " +
                 "(задел триггер перехода у неё).")]
        [SerializeField] private List<BoxCollider> m_InsideVolumes = new();

        [Header("Какие этажи включены")]
        [Tooltip("Включать только этажи рядом с игроком. Выключено - включены все этажи (сравнить, как было, или для " +
                 "отладки). Можно переключать в Play.")]
        [SerializeField] private bool m_SwitchFloors = true;
        [Tooltip("Сколько этажей выше и ниже этажа игрока включено.")]
        [SerializeField, Min(0)] private int m_NeighbourFloors = 1;
        [Tooltip("Игрок спустился на этаж ниже, когда его ноги ниже пола его этажа больше чем на столько метров: у края " +
                 "дыры, в прыжке и на наклонном полу этажи не переключаются туда-сюда. Наверх - как только ноги почти " +
                 "на уровне пола верхнего этажа.")]
        [SerializeField, Min(0f)] private float m_FloorChangeMargin = 1f;
        [Tooltip("Ненужный этаж выключается, только когда он не нужен уже столько секунд: если игрок сразу вернётся, " +
                 "этаж не выключается и не включается заново, а начатое на этаже (плавление, разрастание) успевает доиграть.")]
        [SerializeField, Min(0f)] private float m_TurnOffDelaySeconds = 6f;

        [Header("Включение по частям")]
        [Tooltip("Сколько миллисекунд за кадр тратить на включение и выключение частей этажей. Часть включается " +
                 "целиком, поэтому кадр может выйти дольше на одну часть.")]
        [SerializeField, Min(0.1f)] private float m_FrameBudgetMs = 2f;
        [Tooltip("Объект этажа, в котором больше объектов, чем здесь, делится на части по дочерним объектам (если их " +
                 "больше никто не включает и не выключает). Меньше - короче самые долгие кадры, но частей больше. " +
                 "Применяется при обработке сцены: в Play и при сборке билда.")]
        [SerializeField, Min(1)] private int m_MaxObjectsPerPart = 64;

        [Header("Отладка")]
        [Tooltip("Писать в консоль, на каком этаже игрок, какие этажи нужны и сколько заняло их включение и выключение.")]
        [SerializeField] private bool m_LogSwitches = true;

        // Заполняет обработка сцены (LocationFloorsSceneProcessor).
        [SerializeField, HideInInspector] private bool m_IsPrepared;
        [SerializeField, HideInInspector] private List<LocationFloorPart> m_Parts = new();

        [Inject] private ILocationSceneService m_LocationService;
        [Inject] private IPlayerLocator m_PlayerLocator;

        private LocationFloorMap m_Map;
        private LocationFloorSelector m_Selector;
        private LocationFloorParts m_FloorParts;
        // Включённые этажи и этажи, чьи Kept Objects включены.
        private LocationFloorHold m_ActiveFloors;
        private LocationFloorHold m_ActiveKeptObjects;
        private LocationFloorSwitcher m_Switcher;
        private LocationFloorsReport m_Report;

        private LocationDefinitionSO m_Location;
        // Вместо игрока, когда локация загружена без ядра игры.
        private Transform m_PreviewViewer;
        private bool m_IsAllFloorsRequested;
        private bool m_IsStarted;

        // Спросить могут и до MethodInit: сцена уже загружена, но ещё не запущена.
        public bool IsSettled => m_Switcher == null || m_Switcher.PendingCount == 0;

        public bool IsAllFloors => !m_SwitchFloors || m_IsAllFloorsRequested;

        public void SetAllFloorsActive(bool isAllActive)
        {
            m_IsAllFloorsRequested = isAllActive;

            if (m_IsStarted)
            {
                UpdateKeptFloors();
            }
        }

        public void ShowAround(Transform viewer)
        {
            m_PreviewViewer = viewer;
            MethodInit();
            MethodStart();
        }

        public void MethodInit()
        {
            m_Map = new LocationFloorMap(m_Floors, this);
            m_Selector = new LocationFloorSelector(m_Map, m_EntryFloor, m_OutsideFloors, m_InsideVolumes, this);
            m_ActiveFloors = new LocationFloorHold(m_Map.Count);
            m_ActiveKeptObjects = new LocationFloorHold(m_Map.Count);
            m_FloorParts = CollectParts();
            m_Switcher = new LocationFloorSwitcher(m_FloorParts.States, m_ActiveFloors, m_ActiveKeptObjects);
            m_Report = new LocationFloorsReport(m_Map, m_Selector, m_FloorParts, m_ActiveFloors, m_ActiveKeptObjects);
        }

        public void MethodStart()
        {
            if (m_Map.Count == 0)
            {
                Debug.LogError("[LocationFloors] Не назначено ни одного этажа - этажи не переключаются.", this);
                return;
            }

            m_Location = m_LocationService?.Catalog != null
                ? m_LocationService.Catalog.FindLocationByScenePath(gameObject.scene.path)
                : null;
            m_IsStarted = true;
            UpdateKeptFloors();

            if (m_Switcher.PendingCount == 0)
            {
                return;
            }

            // Игра стартует (локация - текущая или соседняя, если игрок появился в переходе к ней): нужные этажи
            // включаются сразу, пока виден экран загрузки. Так же - если игрок уже в локации, когда она догрузилась.
            if (IsGameStarting())
            {
                Log("игра стартует - нужные этажи включаются сразу, за экраном загрузки");
            }
            else if (IsPlayerInLocation())
            {
                Log("игрок уже в локации - нужные этажи включаются сразу");
            }
            else
            {
                return;
            }

            m_Switcher.StartFrame();
            SwitchPending(double.MaxValue);
        }

        public void CustomUpdate()
        {
            if (!m_IsStarted)
            {
                return;
            }

            UpdateKeptFloors();

            if (m_Switcher.PendingCount == 0)
            {
                return;
            }

            m_Switcher.StartFrame();
            SwitchPlayerFloorNow();
            SwitchPending(m_FrameBudgetMs);
        }

        private LocationFloorParts CollectParts()
        {
            if (m_IsPrepared)
            {
                return LocationFloorParts.FromPrepared(m_Map, m_Parts);
            }

            // Сцену не обработали (так быть не должно: обработка идёт и в Play, и в билде) - этажи переключаются
            // целиком, и Kept Objects держат включённым весь свой этаж.
            Debug.LogWarning($"[LocationFloors] Сцена '{gameObject.scene.name}' не обработана LocationFloorsSceneProcessor - " +
                             "этажи включаются и выключаются целиком, за один кадр каждый.", this);

            for (int i = 0; i < m_Map.Count; i++)
            {
                m_ActiveFloors.SetInitial(i, m_Map.GetSettings(i).Root.activeSelf);
            }

            return LocationFloorParts.FromWholeFloors(m_Map);
        }

        /// <summary>
        /// Пересчитывает, какие этажи нужны, и, если набор изменился, - какие части включить и выключить.
        /// </summary>
        private void UpdateKeptFloors()
        {
            var player = m_PreviewViewer != null ? m_PreviewViewer : m_PlayerLocator?.PlayerTransform;

            if (!m_Selector.TryUpdate(player, IsAllFloors, IsPlayerInLocation(), m_NeighbourFloors, m_FloorChangeMargin,
                    out bool isSwitched))
            {
                return;
            }

            if (isSwitched && m_LogSwitches)
            {
                Log(m_Report.GetWantedFloors(player, m_SwitchFloors));
            }

            float now = Time.realtimeSinceStartup;
            bool isChanged = false;

            for (int i = 0; i < m_Map.Count; i++)
            {
                bool isKeptWanted = i == m_Selector.FocusFloor && m_FloorParts.GetKeptPartCount(i) > 0;
                isChanged |= m_ActiveFloors.Update(i, m_Selector.IsWanted(i), now, m_TurnOffDelaySeconds);
                isChanged |= m_ActiveKeptObjects.Update(i, isKeptWanted, now, m_TurnOffDelaySeconds);
            }

            if (isChanged)
            {
                m_Switcher.RebuildPending(m_Selector.FocusFloor);
            }
        }

        /// <summary>
        /// Этаж под ногами игрока должен быть целым, иначе игрок провалится: его невключённые части - сразу, без лимита.
        /// Так же этаж, на который игрок только что вошёл в здание, - сразу, а не по частям: иначе на его месте была бы
        /// видна пустота.
        /// </summary>
        private void SwitchPlayerFloorNow()
        {
            int floor = m_Selector.PlayerFloor;

            if (floor < 0 || !m_Selector.IsPlayerInside)
            {
                return;
            }

            int count = m_Switcher.SwitchOnFloor(floor);

            if (count > 0)
            {
                Log($"этаж игрока {m_Map.GetName(floor)} был включён не весь - включено сразу частей: {count}, " +
                    $"{m_Switcher.FrameMs:F1} мс");
            }
        }

        private void SwitchPending(double budgetMs)
        {
            if (!m_Switcher.SwitchPending(budgetMs))
            {
                return;
            }

            var stats = m_Switcher.TakeStats();

            if (m_LogSwitches)
            {
                Log(m_Report.GetSwitchFinished(stats));
            }
        }

        private bool IsPlayerInLocation()
        {
            return m_LocationService == null || m_Location == null || m_LocationService.CurrentLocation.CurrentValue == m_Location;
        }

        /// <summary>
        /// Игра ещё стартует - всё происходит за экраном загрузки.
        /// </summary>
        private bool IsGameStarting()
        {
            return m_LocationService != null && !m_LocationService.IsGameStarted;
        }

        private void Log(string message)
        {
            if (m_LogSwitches)
            {
                Debug.Log($"[LocationFloors] {message}", this);
            }
        }

        [ContextMenu("Log State")]
        private void LogState()
        {
            if (m_Report == null)
            {
                Debug.Log("[LocationFloors] Этажи ещё не собраны: их состояние есть только в игре.", this);
                return;
            }

            Debug.Log(m_Report.GetState(m_Switcher.PendingCount,
                $"сцена обработана: {m_IsPrepared} (части - до {m_MaxObjectsPerPart} объектов)"), this);
        }
    }
}
