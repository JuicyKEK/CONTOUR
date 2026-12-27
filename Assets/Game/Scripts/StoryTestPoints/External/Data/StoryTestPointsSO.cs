using System.Collections.Generic;
using Game.Scripts.LocationScene.Runtime.Data;
using GBS.Data;
using UnityEngine;

namespace Game.Scripts.StoryTestPoints.Data
{
    /// <summary>
    /// Настройки тестовых точек загрузки: из каких графов их собирать, снимки сохранений и папка, в которую пишется
    /// сохранение выбранной точки. Сами точки не настраиваются: это сюжетные ноды графов с действием "Save/Save Game".
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Story/Test Points", fileName = "StoryTestPoints")]
    public class StoryTestPointsSO : ScriptableObject
    {
        [Tooltip("Каталог локаций: сцена ядра игры и локации чекпоинтов.")]
        [SerializeField] private LocationCatalogSO m_Catalog;

        [Tooltip("Графы сюжета по порядку прохождения - те же, что в GBSStarter ядра. Графы до выбранной точки считаются " +
                 "пройденными.")]
        [SerializeField] private List<GBSGraphSO> m_Graphs = new();

        [Tooltip("Снимки настоящих сохранений. У точки нет своего - берётся ближайший снимок предыдущих точек, а сюжет " +
                 "перематывается до неё по графу.")]
        [SerializeField] private List<StoryTestSnapshot> m_Snapshots = new();

        [Tooltip("Предметы, которые при загрузке точки добавляются в инвентарь к лежащим в снимке. Каждая запись действует " +
                 "только на свою точку: у следующих точек предмет надо указать ещё раз.")]
        [SerializeField] private List<StoryTestPointItems> m_PointItems = new();

        [Tooltip("Папка сохранений тестовых запусков (рядом с обычной, в Application.persistentDataPath). Перед загрузкой " +
                 "точки очищается. Обычную папку Saves указать нельзя.")]
        [SerializeField] private string m_SavesFolderName = "Saves_Test";

        [Tooltip("Имя файла местоположения игрока - то же, что в PlayerCheckpointController ядра.")]
        [SerializeField] private string m_PlayerLocationFileName = "player_location.json";

        [Tooltip("Имя файла инвентаря - то же, что в InventorySaveController ядра.")]
        [SerializeField] private string m_InventoryFileName = "inventory.json";

        public LocationCatalogSO Catalog => m_Catalog;
        public IReadOnlyList<GBSGraphSO> Graphs => m_Graphs;
        public IReadOnlyList<StoryTestSnapshot> Snapshots => m_Snapshots;
        public IReadOnlyList<StoryTestPointItems> PointItems => m_PointItems;
        public string SavesFolderName => m_SavesFolderName;
        public string PlayerLocationFileName => m_PlayerLocationFileName;
        public string InventoryFileName => m_InventoryFileName;
    }
}
