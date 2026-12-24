using GBS;
using UnityEngine;

namespace Game.Scripts.ShopMiniGame.Data
{
    /// <summary>
    /// Настройки мини-игры в магазине: сколько времени дать по проценту заражения жилого комплекса, во сколько конец
    /// на часах, сколько букетов положить, сколько длятся нагнетание и темнота, как появляется ключ, какие сигналы получает
    /// сюжет.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Shop Mini Game/Config", fileName = "ShopMiniGameConfig")]
    public class ShopMiniGameConfigSO : ScriptableObject
    {
        [Header("Время по заражению")]
        [Tooltip("Id зоны заражения, от процента которой зависит время на игру (жилой комплекс).")]
        [SerializeField] private string m_InfectionZoneId = "HousingComplex";

        [Tooltip("Заражение меньше этого процента - Seconds Below Low.")]
        [SerializeField, Range(0f, 100f)] private float m_LowLevel = 50f;

        [Tooltip("Заражение больше этого процента - Seconds Above High. От Low Level до High Level включительно - Seconds Between.")]
        [SerializeField, Range(0f, 100f)] private float m_HighLevel = 80f;

        [SerializeField, Min(1f)] private float m_SecondsBelowLow = 600f;
        [SerializeField, Min(1f)] private float m_SecondsBetween = 420f;
        [SerializeField, Min(1f)] private float m_SecondsAboveHigh = 300f;

        [Tooltip("Процент заражения неизвестен (зоны нет ни на сцене, ни в сохранении) - столько секунд и предупреждение в консоль.")]
        [SerializeField, Min(1f)] private float m_SecondsIfUnknown = 600f;

        [Header("Часы")]
        [Tooltip("Во сколько на часах время выходит: часы.")]
        [SerializeField, Range(0, 23)] private int m_EndHour = 7;

        [Tooltip("Во сколько на часах время выходит: минуты.")]
        [SerializeField, Range(0, 59)] private int m_EndMinute;

        [Header("Ход игры")]
        [Tooltip("Сколько букетов положить на стол.")]
        [SerializeField, Min(1)] private int m_BouquetsToDeliver = 3;

        [Tooltip("Сколько секунд после последнего букета время стоит и игра нагнетает.")]
        [SerializeField, Min(0f)] private float m_SuspenseSeconds = 5f;

        [Tooltip("Сколько секунд темно перед победой или поражением: в это время режиссёр монстров убирает HoleFace.")]
        [SerializeField, Min(0f)] private float m_BlackoutSeconds = 1.5f;

        [Header("Ключ на столе")]
        [Tooltip("Ключ появляется сам после выигрыша. Выключено - его кладёт продавщица (ShopSellerDirector).")]
        [SerializeField] private bool m_ShowRewardKeyOnWin;

        [Tooltip("Через сколько секунд после выигрыша ключ появляется на столе (если появляется сам).")]
        [SerializeField, Min(0f)] private float m_RewardKeyDelay;

        [Header("Сюжет")]
        [SerializeField, StoryKey(StoryKeyKind.Signal)] private string m_StartedSignal = "Shop/MiniGame/Started";
        [SerializeField, StoryKey(StoryKeyKind.Signal)] private string m_WonSignal = "Shop/MiniGame/Won";
        [SerializeField, StoryKey(StoryKeyKind.Signal)] private string m_LostSignal = "Shop/MiniGame/Lost";

        [Tooltip("Чекпоинт, который назначается на старте перед сохранением. Пусто - чекпоинт не меняется.")]
        [SerializeField, StoryKey(StoryKeyKind.Checkpoint)] private string m_StartCheckpointId;

        public string InfectionZoneId => m_InfectionZoneId;
        public float SecondsIfUnknown => m_SecondsIfUnknown;
        public float EndClockSeconds => m_EndHour * 3600f + m_EndMinute * 60f;
        public int BouquetsToDeliver => m_BouquetsToDeliver;
        public float SuspenseSeconds => m_SuspenseSeconds;
        public float BlackoutSeconds => m_BlackoutSeconds;
        public bool IsRewardKeyShownOnWin => m_ShowRewardKeyOnWin;
        public float RewardKeyDelay => m_RewardKeyDelay;
        public string StartedSignal => m_StartedSignal;
        public string WonSignal => m_WonSignal;
        public string LostSignal => m_LostSignal;
        public string StartCheckpointId => m_StartCheckpointId;

        public float GetDurationSeconds(float infectionLevel)
        {
            if (infectionLevel < m_LowLevel)
            {
                return m_SecondsBelowLow;
            }

            return infectionLevel > m_HighLevel ? m_SecondsAboveHigh : m_SecondsBetween;
        }
    }
}
