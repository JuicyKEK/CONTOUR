using System;
using System.Collections.Generic;
using R3;

namespace Game.Scripts.StoryTestPoints.Core
{
    /// <summary>
    /// Список тестовых точек загрузки (VM в MVVM), чистый C#: подписи точек, выбранная точка и команда загрузки. Саму
    /// загрузку делает <see cref="IStoryTestPointLoader"/>.
    /// </summary>
    public class StoryTestPointsViewModel : IDisposable
    {
        private readonly IReadOnlyList<StoryTestPoint> m_Points;
        private readonly IStoryTestPointLoader m_Loader;
        private readonly List<string> m_Labels = new();

        private readonly ReactiveProperty<int> m_SelectedIndex = new(0);
        private readonly ReactiveProperty<bool> m_IsLoading = new(false);
        private readonly ReadOnlyReactiveProperty<bool> m_CanLoad;

        public StoryTestPointsViewModel(IReadOnlyList<StoryTestPoint> points, IStoryTestPointLoader loader)
        {
            m_Points = points;
            m_Loader = loader;

            for (int i = 0; i < points.Count; i++)
            {
                m_Labels.Add(GetLabel(points[i]));
            }

            m_CanLoad = m_SelectedIndex
                .CombineLatest(m_IsLoading, (index, isLoading) => !isLoading && HasPoint(index))
                .ToReadOnlyReactiveProperty();
        }

        public IReadOnlyList<string> Labels => m_Labels;
        public ReactiveProperty<int> SelectedIndex => m_SelectedIndex;
        public ReadOnlyReactiveProperty<bool> CanLoad => m_CanLoad;

        public void Load()
        {
            if (!m_CanLoad.CurrentValue)
            {
                return;
            }

            m_IsLoading.Value = true;

            // Загрузка не началась - список снова доступен, можно выбрать другую точку.
            m_IsLoading.Value = m_Loader.Load(m_Points[m_SelectedIndex.Value]);
        }

        public void Dispose()
        {
            m_CanLoad.Dispose();
            m_IsLoading.Dispose();
            m_SelectedIndex.Dispose();
        }

        private static string GetLabel(StoryTestPoint point)
        {
            return string.IsNullOrEmpty(point.LocationId) ? point.NodeName : $"{point.LocationId}: {point.NodeName}";
        }

        private bool HasPoint(int index)
        {
            return index >= 0 && index < m_Points.Count;
        }
    }
}
