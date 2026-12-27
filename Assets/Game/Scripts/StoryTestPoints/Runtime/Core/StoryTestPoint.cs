using System.Collections.Generic;
using Game.Scripts.StoryTestPoints.Data;
using GBS.Data;

namespace Game.Scripts.StoryTestPoints.Core
{
    /// <summary>
    /// Тестовая точка загрузки: сюжетная нода, на которой игра сохраняется, и место, где игрок появится.
    /// </summary>
    public class StoryTestPoint
    {
        public StoryTestPoint(GBSGraphSO graph, int graphIndex, string nodeId, string nodeName, string checkpointId,
            string locationId, StoryTestSnapshot snapshot, IReadOnlyList<StoryTestItem> items)
        {
            Graph = graph;
            GraphIndex = graphIndex;
            NodeId = nodeId;
            NodeName = nodeName;
            CheckpointId = checkpointId;
            LocationId = locationId;
            Snapshot = snapshot;
            Items = items;
        }

        public GBSGraphSO Graph { get; }

        /// <summary>Место графа в списке графов сюжета: графы до него к этой точке пройдены.</summary>
        public int GraphIndex { get; }

        public string NodeId { get; }
        public string NodeName { get; }

        /// <summary>Пусто - сюжет чекпоинт не назначал, игрок появится на чекпоинте локации по умолчанию.</summary>
        public string CheckpointId { get; }

        /// <summary>Пусто - локация неизвестна: чекпоинта нет в списках локаций, и снимков до этой точки нет.</summary>
        public string LocationId { get; }

        /// <summary>Свой снимок сохранения; null - своего нет.</summary>
        public StoryTestSnapshot Snapshot { get; }

        /// <summary>Предметы, которые добавляются в инвентарь к лежащим в снимке.</summary>
        public IReadOnlyList<StoryTestItem> Items { get; }
    }
}
