using Game.Scripts.LocationScene.Runtime.Controllers;
using Game.Scripts.StoryTestPoints.Core;
using Game.Scripts.StoryTestPoints.Data;
using Game.Scripts.StoryTestPoints.View;
using Game.Scripts.Utilities.Save;
using UnityEngine;

namespace Game.Scripts.StoryTestPoints.Controllers
{
    /// <summary>
    /// Тестовые точки загрузки в главном меню: собирает список точек из графов сюжета и загружает игру с выбранной - будто
    /// игрок прошёл сюжет до неё и нажал "Загрузить игру". Сохранение точки пишется в отдельную папку
    /// (<see cref="StoryTestSaveWriter"/>), обычные сохранения не трогаются.
    /// Компонент ставится на корневой объект списка: при сборке билда, если Include In Build выключен, этот объект
    /// удаляется из сцены целиком, вместе с дочерними (StoryTestPointsBuildFilter).
    /// </summary>
    public class StoryTestPointsController : MonoBehaviour, IStoryTestPointLoader
    {
        [Tooltip("Оставить список в билде. В редакторе он есть всегда, а в билд попадает, только если включено.")]
        [SerializeField] private bool m_IncludeInBuild;

        [SerializeField] private StoryTestPointsSO m_Points;
        [SerializeField] private StoryTestPointsView m_View;

        private StoryTestSaveBuilder m_SaveBuilder;
        private StoryTestSaveWriter m_SaveWriter;
        private StoryTestPointsViewModel m_ViewModel;

        public bool IncludeInBuild => m_IncludeInBuild;

        private void Start()
        {
            if (m_Points == null || m_View == null)
            {
                Debug.LogError($"[StoryTestPoints] '{name}': не назначены настройки точек или список - загружать нечего.", this);
                return;
            }

            var points = new StoryTestPointCollector(m_Points).Collect();
            m_SaveBuilder = new StoryTestSaveBuilder(m_Points.Graphs, points, m_Points.InventoryFileName);
            m_SaveWriter = new StoryTestSaveWriter(m_Points.SavesFolderName, m_Points.PlayerLocationFileName,
                m_Points.InventoryFileName);

            m_ViewModel = new StoryTestPointsViewModel(points, this);
            m_View.Bind(m_ViewModel);
        }

        public bool Load(StoryTestPoint point)
        {
            if (!m_SaveWriter.TryWrite(m_SaveBuilder.Build(point)))
            {
                return false;
            }

            Debug.Log($"[StoryTestPoints] загрузка точки '{point.NodeName}': локация '{point.LocationId}', чекпоинт " +
                      $"'{point.CheckpointId}'. Сохранения до конца запуска - в {JsonSaveFile.FolderPath}", this);
            return LocationGameLauncher.LoadGame(m_Points.Catalog, waitForContinue: true);
        }

        private void OnDestroy()
        {
            m_ViewModel?.Dispose();
        }
    }
}
