using Game.Scripts.InfectionZone.Runtime.Interfaces;
using Game.Scripts.LocationScene.Runtime.Interfaces;
using Game.Scripts.ShopMiniGame.Core;
using Game.Scripts.ShopMiniGame.Data;
using Game.Scripts.Utilities.Save;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.ShopMiniGame.Controllers
{
    /// <summary>
    /// Мини-игра в магазине (VM в MVVM): держит модель (ShopMiniGameModel), отдаёт её вьюхам и режиссёру монстров
    /// (IShopMiniGame) и принимает команды триггера старта и стола (IShopMiniGameCommands). Она же решает, когда на столе
    /// лежит ключ - награда за выигрыш (IShopRewardKey).
    ///
    /// Время на игру - по проценту заражения жилого комплекса (IInfectionLevelQuery, пороги в конфиге); процент
    /// неизвестен - Seconds If Unknown и предупреждение в консоль. На старте дверь входа захлопывается и запирается
    /// (InteractionDoor.SlamShutAndLock), назначается чекпоинт (если задан в конфиге), игра сохраняется
    /// (IGameSaveService), время идёт, сюжет получает сигнал старта; в конце - сигнал победы или поражения.
    /// Выигранную игру запоминает ShopMiniGameStateSaver на этом же объекте (IRestorableShopMiniGame): после загрузки и
    /// при возвращении в магазин она не начинается снова.
    /// Время идёт по времени игры (CustomUpdate, Time.deltaTime): на паузе стоит.
    /// </summary>
    [JDIMonoController]
    public class ShopMiniGameController : MonoBehaviour, IShopMiniGame, IShopMiniGameCommands, IRestorableShopMiniGame,
        IShopRewardKey, ISequence, IUpdateSequence
    {
        [SerializeField] private ShopMiniGameConfigSO m_Config;
        [SerializeField] private BouquetCatalogSO m_Catalog;

        [Tooltip("Дверь, через которую игрок вошёл: на старте захлопывается и запирается. Пусто - дверь не трогается.")]
        [SerializeField] private InteractionDoor m_EntranceDoor;

        [Tooltip("Писать в консоль ход игры: время на игру, старт, букеты, стадии.")]
        [SerializeField] private bool m_LogChanges = true;

        [Inject] private IInfectionLevelQuery m_InfectionLevel;
        [Inject] private IStoryState m_StoryState;
        [Inject] private IGameSaveService m_GameSave;
        [Inject] private IPlayerCheckpointService m_Checkpoints;

        private readonly CompositeDisposable m_Disposables = new();
        private ShopMiniGameModel m_Model;

        public ReadOnlyReactiveProperty<ShopMiniGamePhase> Phase => Model.Phase;
        public ReadOnlyReactiveProperty<ShopMiniGameOutcome> Outcome => Model.Outcome;
        public ReadOnlyReactiveProperty<float> RemainingSeconds => Model.RemainingSeconds;
        public ReadOnlyReactiveProperty<int> DeliveredCount => Model.DeliveredCount;
        public float DurationSeconds => Model.DurationSeconds;
        public float EndClockSeconds => Config.EndClockSeconds;
        public IItemCategory Bouquets => m_Catalog;
        public Observable<ShopBouquetDelivery> Delivered => Model.Delivered;
        public Observable<Unit> TimeUp => Model.TimeUp;

        public bool IsWon => Model.Phase.CurrentValue == ShopMiniGamePhase.Won;

        ReadOnlyReactiveProperty<bool> IShopRewardKey.IsShown => Model.IsRewardKeyShown;

        // Модель создаётся при первом обращении: вьюхи могут подписаться раньше MethodInit этого контроллера.
        private ShopMiniGameModel Model =>
            m_Model ??= new ShopMiniGameModel(Config.BouquetsToDeliver, Config.SuspenseSeconds, Config.BlackoutSeconds,
                Config.IsRewardKeyShownOnWin, Config.RewardKeyDelay);

        private ShopMiniGameConfigSO Config
        {
            get
            {
                if (m_Config == null)
                {
                    Debug.LogError($"[ShopMiniGame] '{name}': не задан конфиг - взяты значения по умолчанию.", this);
                    m_Config = ScriptableObject.CreateInstance<ShopMiniGameConfigSO>();
                }

                return m_Config;
            }
        }

        public void MethodInit()
        {
            if (m_Catalog == null)
            {
                Debug.LogError($"[ShopMiniGame] '{name}': не задан каталог букетов - класть на стол будет нечего.", this);
            }
        }

        public void MethodStart()
        {
            // Текущую стадию пропускаем: сигналы - только о том, что случилось в этой игре.
            Model.Phase
                .Skip(1)
                .Subscribe(OnPhaseChanged)
                .AddTo(m_Disposables);
        }

        public void CustomUpdate()
        {
            Model.Tick(Time.deltaTime);
        }

        public bool StartGame()
        {
            if (Model.Phase.CurrentValue != ShopMiniGamePhase.Waiting)
            {
                return false;
            }

            float duration = ResolveDurationSeconds();

            if (m_EntranceDoor != null)
            {
                m_EntranceDoor.SlamShutAndLock();
            }

            if (!string.IsNullOrEmpty(Config.StartCheckpointId))
            {
                m_Checkpoints?.SetCheckpoint(Config.StartCheckpointId);
            }
            
            Model.Start(duration);
            m_StoryState?.RaiseSignal(Config.StartedSignal);
            Log($"старт: {duration:F0} с, конец на часах {FormatClock(Config.EndClockSeconds)}");
            return true;
        }

        public bool CanDeliver(string objectKey)
        {
            return Model.Phase.CurrentValue == ShopMiniGamePhase.Running && m_Catalog != null && m_Catalog.Contains(objectKey);
        }

        public bool TryDeliver(string objectKey)
        {
            if (!CanDeliver(objectKey))
            {
                return false;
            }

            bool isCorrect = m_Catalog.IsCorrect(objectKey);

            if (!Model.Deliver(objectKey, isCorrect))
            {
                return false;
            }

            Log($"букет '{objectKey}' на столе ({Model.DeliveredCount.CurrentValue}/{Config.BouquetsToDeliver}, " +
                $"{(isCorrect ? "правильный" : "неправильный")}), осталось {Model.RemainingSeconds.CurrentValue:F1} с");
            return true;
        }

        /// <summary>
        /// Сколько секунд дать на игру по текущему проценту заражения зоны из конфига; неизвестен - Seconds If Unknown и
        /// предупреждение в консоль.
        /// </summary>
        public float ResolveDurationSeconds()
        {
            string zoneId = Config.InfectionZoneId;

            if (m_InfectionLevel != null && m_InfectionLevel.TryGetLevel(zoneId, out float level))
            {
                float seconds = Config.GetDurationSeconds(level);
                Log($"заражение '{zoneId}' {level:F1}% - на игру {seconds:F0} с");
                return seconds;
            }

            Debug.LogWarning($"[ShopMiniGame] Процент заражения зоны '{zoneId}' неизвестен - на игру " +
                             $"{Config.SecondsIfUnknown:F0} с.", this);
            return Config.SecondsIfUnknown;
        }

        public void RestoreWon()
        {
            if (Model.Phase.CurrentValue == ShopMiniGamePhase.Waiting)
            {
                Model.RestoreWon();
                Log("мини-игра уже выиграна (из сохранения)");
            }
        }

        void IShopRewardKey.Show()
        {
            Model.ShowRewardKey();
        }

        private void OnPhaseChanged(ShopMiniGamePhase phase)
        {
            Log($"стадия {phase}, исход {Model.Outcome.CurrentValue}, осталось {Model.RemainingSeconds.CurrentValue:F1} с");

            switch (phase)
            {
                case ShopMiniGamePhase.Won:
                    m_StoryState?.RaiseSignal(Config.WonSignal);
                    break;

                case ShopMiniGamePhase.Lost:
                    m_StoryState?.RaiseSignal(Config.LostSignal);
                    break;
            }
        }

        private void Log(string message)
        {
            if (m_LogChanges)
            {
                Debug.Log($"[ShopMiniGame] {message}", this);
            }
        }

        private static string FormatClock(float clockSeconds)
        {
            int total = Mathf.FloorToInt(clockSeconds);
            return $"{total / 3600 % 24}:{total / 60 % 60:00}";
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
            m_Model?.Dispose();
        }
    }
}
