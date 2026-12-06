using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using Game.Scripts.LocationFloors.External.Data;
using Game.Scripts.LocationFloors.Runtime.Interfaces;
using Game.Scripts.LocationScene.Runtime.Data;
using Game.Scripts.LocationScene.Runtime.Interfaces;
using Game.Scripts.NPC.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;
using Debug = UnityEngine.Debug;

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
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(500)]
    public class LocationFloorsController : MonoBehaviour, ILocationFloorsService, ISequence, IUpdateSequence
    {
        // Ноги чуть ниже пола верхнего этажа - игрок уже на нём (порог, обломки у края дыры).
        private const float UpperFloorTolerance = 0.3f;
        // Часть заходит на этаж ниже или выше, только если глубже этого: перекрытие и трубы под полом этажа и потолок
        // до пола следующего - его.
        private const float PartFloorTolerance = 1f;

        private sealed class PartState
        {
            public GameObject Part;
            public int LowestFloor;
            public int HighestFloor;
            public bool IsOn;
            // Этажи, в Kept Objects которых входит часть (индекс - этаж); null - ни в какие.
            public bool[] KeptBy;
        }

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

        // Этажи снизу вверх.
        private readonly List<LocationFloorSettings> m_SortedFloors = new();
        private readonly List<float> m_Levels = new();
        private readonly List<PartState> m_PartStates = new();
        private readonly List<PartState> m_Pending = new();
        private readonly StringBuilder m_Builder = new(256);
        private readonly Stopwatch m_FrameWatch = new();
        private readonly Stopwatch m_PartWatch = new();

        private bool[] m_IsWanted = Array.Empty<bool>();
        private bool[] m_IsKept = Array.Empty<bool>();
        private float[] m_LastWantedTime = Array.Empty<float>();
        // Kept Objects этажа (индекс - этаж, в настройках которого они заданы): нужны сейчас, включены (с задержкой
        // выключения, как этажи) и сколько в них частей.
        private bool[] m_IsKeepWanted = Array.Empty<bool>();
        private bool[] m_IsKeepOn = Array.Empty<bool>();
        private float[] m_LastKeepWantedTime = Array.Empty<float>();
        private int[] m_KeptPartCount = Array.Empty<int>();
        // Этажи из Outside Floors (индекс - этаж).
        private bool[] m_IsOutsideFloor = Array.Empty<bool>();
        private LocationDefinitionSO m_Location;
        private int m_EntryFloorIndex = -1;
        private int m_OutsideFloorCount;
        private int m_PlayerFloor = -1;
        private int m_FocusFloor = -1;
        private bool m_IsAllFloors;
        // Игрок в здании (на последнем пересчёте нужных этажей).
        private bool m_IsPlayerInside;
        // Включены этажи из Outside Floors: игрок вне здания, и список не пуст.
        private bool m_IsOutsideFloors;
        private bool m_IsAllFloorsRequested;
        private bool m_IsStarted;

        // Идущее переключение - для строки в консоль, когда оно закончится.
        private int m_SwitchFrames;
        private int m_SwitchedOn;
        private int m_SwitchedOff;
        private double m_SwitchMs;
        private double m_SwitchMaxFrameMs;
        private double m_SwitchMaxPartMs;
        private string m_SwitchMaxPartName;

        public bool IsSettled => m_Pending.Count == 0;

        public bool IsAllFloors => !m_SwitchFloors || m_IsAllFloorsRequested;

        public void SetAllFloorsActive(bool isAllActive)
        {
            m_IsAllFloorsRequested = isAllActive;

            if (m_IsStarted)
            {
                UpdateKeptFloors();
            }
        }

        public void MethodInit()
        {
            CollectFloors();
            CollectParts();
        }

        public void MethodStart()
        {
            if (m_SortedFloors.Count == 0)
            {
                Debug.LogError("[LocationFloors] Не назначено ни одного этажа - этажи не переключаются.", this);
                return;
            }

            m_Location = m_LocationService?.Catalog != null
                ? m_LocationService.Catalog.FindLocationByScenePath(gameObject.scene.path)
                : null;
            m_IsStarted = true;
            UpdateKeptFloors();

            if (m_Pending.Count == 0)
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

            m_FrameWatch.Restart();
            SwitchPending(double.MaxValue);
        }

        public void CustomUpdate()
        {
            if (!m_IsStarted)
            {
                return;
            }

            UpdateKeptFloors();

            if (m_Pending.Count == 0)
            {
                return;
            }

            m_FrameWatch.Restart();
            SwitchPlayerFloorNow();
            SwitchPending(m_FrameBudgetMs);
        }

        private void CollectFloors()
        {
            m_SortedFloors.Clear();
            m_Levels.Clear();

            foreach (var floor in m_Floors)
            {
                if (floor == null || floor.Root == null)
                {
                    Debug.LogError("[LocationFloors] В списке этажей есть этаж без корневого объекта - он пропущен.", this);
                    continue;
                }

                m_SortedFloors.Add(floor);
            }

            m_SortedFloors.Sort((a, b) => a.Root.transform.position.y.CompareTo(b.Root.transform.position.y));

            foreach (var floor in m_SortedFloors)
            {
                m_Levels.Add(floor.Root.transform.position.y);
            }

            m_IsWanted = new bool[m_SortedFloors.Count];
            m_IsKept = new bool[m_SortedFloors.Count];
            m_LastWantedTime = new float[m_SortedFloors.Count];
            m_IsKeepWanted = new bool[m_SortedFloors.Count];
            m_IsKeepOn = new bool[m_SortedFloors.Count];
            m_LastKeepWantedTime = new float[m_SortedFloors.Count];
            m_KeptPartCount = new int[m_SortedFloors.Count];
            m_EntryFloorIndex = IndexOfFloor(m_EntryFloor);
            CollectOutsideFloors();
        }

        private void CollectOutsideFloors()
        {
            m_IsOutsideFloor = new bool[m_SortedFloors.Count];
            m_OutsideFloorCount = 0;

            foreach (var floor in m_OutsideFloors)
            {
                int index = IndexOfFloor(floor);

                if (index < 0)
                {
                    Debug.LogError($"[LocationFloors] В Outside Floors есть объект '{(floor != null ? floor.name : "пусто")}', " +
                                   "которого нет среди корневых объектов этажей (Floors) - он пропущен.", this);
                    continue;
                }

                if (!m_IsOutsideFloor[index])
                {
                    m_IsOutsideFloor[index] = true;
                    m_OutsideFloorCount++;
                }
            }
        }

        private void CollectParts()
        {
            m_PartStates.Clear();

            if (m_IsPrepared)
            {
                foreach (var part in m_Parts)
                {
                    if (part == null || part.Part == null)
                    {
                        continue;
                    }

                    int lowest = FindFloorAt(part.MinY + PartFloorTolerance);

                    m_PartStates.Add(new PartState
                    {
                        Part = part.Part,
                        LowestFloor = lowest,
                        HighestFloor = Mathf.Max(lowest, FindFloorAt(part.MaxY - PartFloorTolerance)),
                        IsOn = part.Part.activeSelf
                    });
                }
            }
            else
            {
                // Сцену не обработали (так быть не должно: обработка идёт и в Play, и в билде) - этажи переключаются
                // целиком, и Kept Objects держат включённым весь свой этаж.
                Debug.LogWarning($"[LocationFloors] Сцена '{gameObject.scene.name}' не обработана LocationFloorsSceneProcessor - " +
                                 "этажи включаются и выключаются целиком, за один кадр каждый.", this);

                for (int i = 0; i < m_SortedFloors.Count; i++)
                {
                    var root = m_SortedFloors[i].Root;
                    m_PartStates.Add(new PartState { Part = root, LowestFloor = i, HighestFloor = i, IsOn = root.activeSelf });
                    m_IsKept[i] = root.activeSelf;
                }
            }

            MarkKeptParts();
        }

        /// <summary>
        /// Отмечает части из Kept Objects этажей: часть - сам объект, часть внутри объекта или объект внутри части
        /// (тогда включена вся эта часть).
        /// </summary>
        private void MarkKeptParts()
        {
            var partByTransform = new Dictionary<Transform, PartState>(m_PartStates.Count);
            var keptTransforms = new HashSet<Transform>();
            var foundTransforms = new HashSet<Transform>();

            foreach (var state in m_PartStates)
            {
                if (state.Part != null)
                {
                    partByTransform[state.Part.transform] = state;
                }
            }

            for (int floor = 0; floor < m_SortedFloors.Count; floor++)
            {
                var keptObjects = m_SortedFloors[floor].KeptObjects;

                if (keptObjects == null || keptObjects.Length == 0)
                {
                    continue;
                }

                keptTransforms.Clear();
                foundTransforms.Clear();

                foreach (var kept in keptObjects)
                {
                    if (kept == null)
                    {
                        continue;
                    }

                    keptTransforms.Add(kept.transform);

                    // Объект - сама часть или внутри части.
                    for (var target = kept.transform; target != null; target = target.parent)
                    {
                        if (partByTransform.TryGetValue(target, out var state))
                        {
                            MarkKeptPart(state, floor);
                            foundTransforms.Add(kept.transform);
                            break;
                        }
                    }
                }

                // Части внутри объектов.
                foreach (var state in m_PartStates)
                {
                    if (state.Part == null)
                    {
                        continue;
                    }

                    for (var target = state.Part.transform.parent; target != null; target = target.parent)
                    {
                        if (keptTransforms.Contains(target))
                        {
                            MarkKeptPart(state, floor);
                            foundTransforms.Add(target);
                            break;
                        }
                    }
                }

                foreach (var kept in keptTransforms)
                {
                    if (!foundTransforms.Contains(kept))
                    {
                        Debug.LogWarning($"[LocationFloors] Kept Objects этажа {GetFloorName(floor)}: '{kept.name}' не входит " +
                                         "ни в одну часть этажей (не на этаже или выключен в сцене) - его не держит включённым " +
                                         "этот контроллер.", kept);
                    }
                }
            }
        }

        private void MarkKeptPart(PartState state, int floor)
        {
            state.KeptBy ??= new bool[m_SortedFloors.Count];

            if (!state.KeptBy[floor])
            {
                state.KeptBy[floor] = true;
                m_KeptPartCount[floor]++;
            }
        }

        /// <summary>
        /// Пересчитывает, какие этажи нужны, и, если набор изменился, - какие части включить и выключить.
        /// </summary>
        private void UpdateKeptFloors()
        {
            if (!ResolveWantedFloors())
            {
                return;
            }

            float now = Time.realtimeSinceStartup;
            bool isChanged = false;

            for (int i = 0; i < m_IsKept.Length; i++)
            {
                if (m_IsWanted[i])
                {
                    m_LastWantedTime[i] = now;
                }

                bool isKept = m_IsWanted[i] || m_IsKept[i] && now - m_LastWantedTime[i] < m_TurnOffDelaySeconds;

                if (isKept != m_IsKept[i])
                {
                    m_IsKept[i] = isKept;
                    isChanged = true;
                }

                if (m_IsKeepWanted[i])
                {
                    m_LastKeepWantedTime[i] = now;
                }

                bool isKeepOn = m_IsKeepWanted[i] || m_IsKeepOn[i] && now - m_LastKeepWantedTime[i] < m_TurnOffDelaySeconds;

                if (isKeepOn != m_IsKeepOn[i])
                {
                    m_IsKeepOn[i] = isKeepOn;
                    isChanged = true;
                }
            }

            if (isChanged)
            {
                RebuildPending();
            }
        }

        /// <summary>
        /// Заполняет m_IsWanted. false - нужные этажи сейчас не определить (игрока ещё нет), набор не меняется.
        /// </summary>
        private bool ResolveWantedFloors()
        {
            bool isAll = !m_SwitchFloors || m_IsAllFloorsRequested;
            m_IsPlayerInside = IsPlayerInside();

            // Игрок вне здания, и задан список Outside Floors - включены только этажи из него.
            bool isOutsideFloors = !isAll && !m_IsPlayerInside && m_OutsideFloorCount > 0;
            int focus = isAll || isOutsideFloors ? -1 : ResolveFocusFloor();

            if (!isAll && !isOutsideFloors && focus < 0)
            {
                return false;
            }

            if (isOutsideFloors)
            {
                m_PlayerFloor = -1;
            }

            for (int i = 0; i < m_IsWanted.Length; i++)
            {
                m_IsWanted[i] = isAll || (isOutsideFloors ? m_IsOutsideFloor[i] : Mathf.Abs(i - focus) <= m_NeighbourFloors);
            }

            var settings = focus >= 0 ? m_SortedFloors[focus] : null;

            if (settings?.AlsoActive != null)
            {
                foreach (var floor in settings.AlsoActive)
                {
                    int index = IndexOfFloor(floor);

                    if (index >= 0)
                    {
                        m_IsWanted[index] = true;
                    }
                }
            }

            // Turned Off - сильнее соседних и Also Active. Этаж игрока не выключается.
            if (settings?.TurnedOff != null)
            {
                foreach (var floor in settings.TurnedOff)
                {
                    int index = IndexOfFloor(floor);

                    if (index >= 0 && index != focus)
                    {
                        m_IsWanted[index] = false;
                    }
                }
            }

            for (int i = 0; i < m_IsKeepWanted.Length; i++)
            {
                m_IsKeepWanted[i] = i == focus && m_KeptPartCount[i] > 0;
            }

            if (focus != m_FocusFloor || isAll != m_IsAllFloors || isOutsideFloors != m_IsOutsideFloors)
            {
                m_FocusFloor = focus;
                m_IsAllFloors = isAll;
                m_IsOutsideFloors = isOutsideFloors;
                LogWantedFloors();
            }

            return true;
        }

        /// <summary>
        /// Этаж, вокруг которого включаются этажи: этаж игрока или, пока игрок вне здания, этаж входа. -1 - игрока нет.
        /// </summary>
        private int ResolveFocusFloor()
        {
            if (!m_IsPlayerInside && m_EntryFloorIndex >= 0)
            {
                m_PlayerFloor = -1;
                return m_EntryFloorIndex;
            }

            var player = m_PlayerLocator?.PlayerTransform;

            if (player == null)
            {
                return -1;
            }

            float feetY = player.position.y;
            int floor = FindFloorAt(feetY + UpperFloorTolerance);

            // Вниз - только когда ноги заметно ниже пола своего этажа.
            if (m_PlayerFloor >= 0 && floor < m_PlayerFloor && feetY >= m_Levels[m_PlayerFloor] - m_FloorChangeMargin)
            {
                floor = m_PlayerFloor;
            }

            m_PlayerFloor = floor;
            return floor;
        }

        private void RebuildPending()
        {
            m_Pending.Clear();

            foreach (var state in m_PartStates)
            {
                if (state.Part != null && IsPartNeeded(state) != state.IsOn)
                {
                    m_Pending.Add(state);
                }
            }

            // Сначала включаются части ближе к игроку, выключаются - после того, как всё нужное включено.
            m_Pending.Sort(ComparePending);
        }

        private bool IsPartNeeded(PartState state)
        {
            for (int i = state.LowestFloor; i <= state.HighestFloor; i++)
            {
                if (m_IsKept[i])
                {
                    return true;
                }
            }

            if (state.KeptBy != null)
            {
                for (int i = 0; i < state.KeptBy.Length; i++)
                {
                    if (state.KeptBy[i] && m_IsKeepOn[i])
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private int ComparePending(PartState a, PartState b)
        {
            if (a.IsOn != b.IsOn)
            {
                return a.IsOn ? 1 : -1;
            }

            return DistanceToFocus(a).CompareTo(DistanceToFocus(b));
        }

        private int DistanceToFocus(PartState state)
        {
            if (m_FocusFloor < 0)
            {
                return 0;
            }

            if (m_FocusFloor < state.LowestFloor)
            {
                return state.LowestFloor - m_FocusFloor;
            }

            return m_FocusFloor > state.HighestFloor ? m_FocusFloor - state.HighestFloor : 0;
        }

        /// <summary>
        /// Этаж под ногами игрока должен быть целым, иначе игрок провалится: его невключённые части - сразу, без лимита.
        /// Так же этаж, на который игрок только что вошёл в здание, - сразу, а не по частям: иначе на его месте была бы
        /// видна пустота.
        /// </summary>
        private void SwitchPlayerFloorNow()
        {
            if (m_PlayerFloor < 0 || !m_IsPlayerInside)
            {
                return;
            }

            int count = 0;

            for (int i = m_Pending.Count - 1; i >= 0; i--)
            {
                var state = m_Pending[i];

                if (!state.IsOn && state.LowestFloor <= m_PlayerFloor && m_PlayerFloor <= state.HighestFloor)
                {
                    SwitchPart(state);
                    m_Pending.RemoveAt(i);
                    count++;
                }
            }

            if (count > 0)
            {
                Log($"этаж игрока {GetFloorName(m_PlayerFloor)} был включён не весь - включено сразу частей: {count}, " +
                    $"{m_FrameWatch.Elapsed.TotalMilliseconds:F1} мс");
            }
        }

        /// <summary>
        /// Переключает части по очереди, пока не потрачен лимит кадра (хотя бы одну часть за кадр).
        /// </summary>
        private void SwitchPending(double budgetMs)
        {
            int count = 0;

            while (count < m_Pending.Count && (count == 0 || m_FrameWatch.Elapsed.TotalMilliseconds < budgetMs))
            {
                SwitchPart(m_Pending[count]);
                count++;
            }

            m_Pending.RemoveRange(0, count);

            double frameMs = m_FrameWatch.Elapsed.TotalMilliseconds;
            m_SwitchFrames++;
            m_SwitchMs += frameMs;
            m_SwitchMaxFrameMs = Math.Max(m_SwitchMaxFrameMs, frameMs);

            if (m_Pending.Count == 0)
            {
                LogSwitchFinished();
            }
        }

        private void SwitchPart(PartState state)
        {
            if (state.Part == null)
            {
                return;
            }

            bool isOn = IsPartNeeded(state);

            if (isOn == state.IsOn)
            {
                return;
            }

            m_PartWatch.Restart();
            state.Part.SetActive(isOn);
            state.IsOn = isOn;
            double partMs = m_PartWatch.Elapsed.TotalMilliseconds;

            if (isOn)
            {
                m_SwitchedOn++;
            }
            else
            {
                m_SwitchedOff++;
            }

            if (partMs > m_SwitchMaxPartMs)
            {
                m_SwitchMaxPartMs = partMs;
                m_SwitchMaxPartName = state.Part.name;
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

        /// <summary>
        /// Игрок в здании: его ноги внутри любого из объёмов здания (Inside Volumes). Объёмы не заданы - текущая
        /// локация - эта.
        /// </summary>
        private bool IsPlayerInside()
        {
            if (m_InsideVolumes.Count == 0)
            {
                return IsPlayerInLocation();
            }

            var player = m_PlayerLocator?.PlayerTransform;

            if (player == null)
            {
                return false;
            }

            var feet = player.position;

            for (int i = 0; i < m_InsideVolumes.Count; i++)
            {
                if (m_InsideVolumes[i] != null && IsInside(m_InsideVolumes[i], feet))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Точка внутри коробки коллайдера (с поворотом и масштабом его объекта). Коллайдер может быть выключен.
        /// </summary>
        private static bool IsInside(BoxCollider volume, Vector3 point)
        {
            var local = volume.transform.InverseTransformPoint(point) - volume.center;
            var half = volume.size * 0.5f;

            return Mathf.Abs(local.x) <= Mathf.Abs(half.x)
                   && Mathf.Abs(local.y) <= Mathf.Abs(half.y)
                   && Mathf.Abs(local.z) <= Mathf.Abs(half.z);
        }

        /// <summary>
        /// Самый верхний этаж, пол которого не выше этой высоты (ниже всех - нижний этаж).
        /// </summary>
        private int FindFloorAt(float height)
        {
            int floor = 0;

            for (int i = 1; i < m_Levels.Count; i++)
            {
                if (m_Levels[i] <= height)
                {
                    floor = i;
                }
            }

            return floor;
        }

        private int IndexOfFloor(GameObject root)
        {
            if (root == null)
            {
                return -1;
            }

            for (int i = 0; i < m_SortedFloors.Count; i++)
            {
                if (m_SortedFloors[i].Root == root)
                {
                    return i;
                }
            }

            return -1;
        }

        private string GetFloorName(int floor)
        {
            return floor >= 0 && floor < m_SortedFloors.Count ? m_SortedFloors[floor].Root.name : "нет";
        }

        private void LogWantedFloors()
        {
            if (!m_LogSwitches)
            {
                return;
            }

            m_Builder.Clear();

            if (m_IsAllFloors)
            {
                m_Builder.Append(m_SwitchFloors ? "запрошены все этажи" : "переключение этажей выключено (Switch Floors) - нужны все этажи");
            }
            else if (m_IsOutsideFloors)
            {
                m_Builder.Append(GetOutsideText()).Append(" - этажи из Outside Floors");
            }
            else if (m_PlayerFloor < 0)
            {
                m_Builder.Append(GetOutsideText()).Append(" - этаж входа ").Append(GetFloorName(m_FocusFloor));
            }
            else
            {
                var player = m_PlayerLocator?.PlayerTransform;
                m_Builder.Append("игрок на этаже ").Append(GetFloorName(m_FocusFloor));

                if (player != null)
                {
                    m_Builder.Append(" (ноги на высоте ").Append(player.position.y.ToString("F2")).Append(" м)");
                }
            }

            m_Builder.Append(", нужны:");

            for (int i = 0; i < m_IsWanted.Length; i++)
            {
                if (m_IsWanted[i])
                {
                    m_Builder.Append(' ').Append(GetFloorName(i));
                }
            }

            if (m_FocusFloor >= 0 && m_IsKeepWanted[m_FocusFloor])
            {
                m_Builder.Append(" и Kept Objects этажа ").Append(GetFloorName(m_FocusFloor))
                    .Append(" (частей ").Append(m_KeptPartCount[m_FocusFloor]).Append(')');
            }

            Log(m_Builder.ToString());
        }

        private string GetOutsideText()
        {
            return m_InsideVolumes.Count > 0 ? "игрок вне здания (Inside Volumes)" : "игрок ещё не в локации";
        }

        private void LogSwitchFinished()
        {
            if (m_LogSwitches)
            {
                m_Builder.Clear();
                m_Builder.Append("переключение закончено: включено частей ").Append(m_SwitchedOn)
                    .Append(", выключено ").Append(m_SwitchedOff)
                    .Append(", кадров ").Append(m_SwitchFrames)
                    .Append(", всего ").Append(m_SwitchMs.ToString("F1")).Append(" мс, самый долгий кадр ")
                    .Append(m_SwitchMaxFrameMs.ToString("F1")).Append(" мс, самая долгая часть ")
                    .Append(m_SwitchMaxPartMs.ToString("F1")).Append(" мс (").Append(m_SwitchMaxPartName).Append("); включены:");

                for (int i = 0; i < m_IsKept.Length; i++)
                {
                    if (m_IsKept[i])
                    {
                        m_Builder.Append(' ').Append(GetFloorName(i));
                    }
                }

                for (int i = 0; i < m_IsKeepOn.Length; i++)
                {
                    if (m_IsKeepOn[i])
                    {
                        m_Builder.Append(" и Kept Objects этажа ").Append(GetFloorName(i));
                    }
                }

                Log(m_Builder.ToString());
            }

            m_SwitchFrames = 0;
            m_SwitchedOn = 0;
            m_SwitchedOff = 0;
            m_SwitchMs = 0d;
            m_SwitchMaxFrameMs = 0d;
            m_SwitchMaxPartMs = 0d;
            m_SwitchMaxPartName = null;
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
            var builder = new StringBuilder();
            builder.AppendLine($"[LocationFloors] Этаж игрока: {GetFloorName(m_PlayerFloor)}, этаж, вокруг которого включены " +
                               $"этажи: {GetFloorName(m_FocusFloor)}, частей ждут переключения: {m_Pending.Count}, " +
                               $"сцена обработана: {m_IsPrepared} (части - до {m_MaxObjectsPerPart} объектов)");
            builder.AppendLine($"  игрок в здании: {m_IsPlayerInside} (объёмов здания: {m_InsideVolumes.Count}; без них - по " +
                               $"текущей локации), включены этажи вне здания (Outside Floors, {m_OutsideFloorCount}): {m_IsOutsideFloors}");

            for (int i = 0; i < m_SortedFloors.Count; i++)
            {
                int total = 0;
                int on = 0;

                foreach (var state in m_PartStates)
                {
                    if (state.LowestFloor <= i && i <= state.HighestFloor)
                    {
                        total++;
                        on += state.IsOn ? 1 : 0;
                    }
                }

                builder.AppendLine($"  {GetFloorName(i)}: пол на высоте {m_Levels[i]:F2} м, нужен: {m_IsWanted[i]}, " +
                                   $"включён: {m_IsKept[i]}, частей включено {on} из {total}");

                if (m_KeptPartCount[i] > 0)
                {
                    int keptOn = 0;

                    foreach (var state in m_PartStates)
                    {
                        if (state.KeptBy != null && state.KeptBy[i] && state.IsOn)
                        {
                            keptOn++;
                        }
                    }

                    builder.AppendLine($"    Kept Objects этого этажа: включены: {m_IsKeepOn[i]}, частей включено {keptOn} " +
                                       $"из {m_KeptPartCount[i]}");
                }
            }

            Debug.Log(builder.ToString(), this);
        }
    }
}
