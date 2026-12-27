using System.Collections.Generic;
using Game.Scripts.LocationScene.External.Data;
using Game.Scripts.LocationScene.Story;
using Game.Scripts.StoryTestPoints.Data;
using Game.Scripts.Utilities.Save.Story;
using GBS;
using GBS.Data;
using GBS.Runtime;
using GBS.Save;
using GBS.Steps;

namespace Game.Scripts.StoryTestPoints.Core
{
    /// <summary>
    /// Собирает точки загрузки из графов сюжета: точка - сюжетная нода, среди действий которой есть <see cref="SaveGame"/>.
    /// Порядок - по графам, внутри графа - по удалённости от Start-ноды (недостижимые от неё - в конце).
    /// </summary>
    public class StoryTestPointCollector
    {
        private readonly StoryTestPointsSO m_Settings;
        private readonly List<SaveNode> m_SaveNodes = new();
        private readonly List<GBSNodeData> m_PassedNodes = new();

        public StoryTestPointCollector(StoryTestPointsSO settings)
        {
            m_Settings = settings;
        }

        public List<StoryTestPoint> Collect()
        {
            var points = new List<StoryTestPoint>();
            var graphs = m_Settings.Graphs;

            // Локация из последнего встреченного снимка - для чекпоинтов переходных сцен: в списках локаций их нет.
            string snapshotLocationId = string.Empty;

            for (int i = 0; i < graphs.Count; i++)
            {
                if (graphs[i] == null)
                {
                    continue;
                }

                CollectSaveNodes(graphs[i]);

                for (int j = 0; j < m_SaveNodes.Count; j++)
                {
                    var node = m_SaveNodes[j].Node;
                    string checkpointId = m_SaveNodes[j].CheckpointId;

                    if (TryFindSnapshot(checkpointId, out var snapshot, out string savedLocationId))
                    {
                        snapshotLocationId = savedLocationId;
                    }

                    string locationId = FindLocationId(checkpointId) ?? snapshotLocationId;

                    points.Add(new StoryTestPoint(graphs[i], i, node.Id, node.NodeName, checkpointId, locationId, snapshot,
                        FindItems(checkpointId)));
                }
            }

            return points;
        }

        private void CollectSaveNodes(GBSGraphSO graph)
        {
            m_SaveNodes.Clear();

            // Перемотка здесь нужна только ради пути до ноды - состояние сюжета у неё пустое, своё.
            var fastForward = new GBSGraphFastForward(graph, new StoryState());

            for (int i = 0; i < graph.Nodes.Count; i++)
            {
                if (graph.Nodes[i] is not GBSStoryNodeData node || !TryFindSave(node.GetActions(), out string checkpointId))
                {
                    continue;
                }

                m_PassedNodes.Clear();
                bool isReachable = fastForward.TryMoveTo(new GBSGraphProgressData(), node.Id, m_PassedNodes);
                int distance = isReachable ? m_PassedNodes.Count : int.MaxValue;

                InsertByDistance(new SaveNode(node, checkpointId ?? FindPassedCheckpoint(), distance));
            }
        }

        private void InsertByDistance(SaveNode saveNode)
        {
            int index = m_SaveNodes.Count;

            while (index > 0 && m_SaveNodes[index - 1].Distance > saveNode.Distance)
            {
                index--;
            }

            m_SaveNodes.Insert(index, saveNode);
        }

        /// <summary>
        /// Есть ли среди действий сохранение игры, и какой чекпоинт назначен перед ним в этой же ноде (null - никакой).
        /// </summary>
        private static bool TryFindSave(IReadOnlyList<GBSAction> actions, out string checkpointId)
        {
            checkpointId = null;

            for (int i = 0; i < actions.Count; i++)
            {
                if (actions[i] is SetPlayerCheckpoint setCheckpoint)
                {
                    checkpointId = setCheckpoint.CheckpointId;
                }
                else if (actions[i] is SaveGame)
                {
                    return true;
                }
            }

            return false;
        }

        // Последний чекпоинт, назначенный по пути к ноде.
        private string FindPassedCheckpoint()
        {
            for (int i = m_PassedNodes.Count - 1; i >= 0; i--)
            {
                if (m_PassedNodes[i] is not GBSStoryNodeData node)
                {
                    continue;
                }

                for (int j = node.Actions.Count - 1; j >= 0; j--)
                {
                    if (node.Actions[j] is SetPlayerCheckpoint setCheckpoint)
                    {
                        return setCheckpoint.CheckpointId;
                    }
                }
            }

            return string.Empty;
        }

        // Снимок, сделанный на этом чекпоинте, и локация, записанная в нём.
        private bool TryFindSnapshot(string checkpointId, out StoryTestSnapshot snapshot, out string locationId)
        {
            snapshot = null;
            locationId = string.Empty;

            if (string.IsNullOrEmpty(checkpointId))
            {
                return false;
            }

            var snapshots = m_Settings.Snapshots;

            for (int i = 0; i < snapshots.Count; i++)
            {
                if (snapshots[i].TryRead(m_Settings.PlayerLocationFileName, out PlayerCheckpointSaveData playerLocation)
                    && playerLocation.CheckpointId == checkpointId)
                {
                    snapshot = snapshots[i];
                    locationId = playerLocation.LocationId;
                    return true;
                }
            }

            return false;
        }

        private List<StoryTestItem> FindItems(string checkpointId)
        {
            var items = new List<StoryTestItem>();
            var pointItems = m_Settings.PointItems;

            for (int i = 0; i < pointItems.Count; i++)
            {
                if (!string.IsNullOrEmpty(checkpointId) && pointItems[i].CheckpointId == checkpointId)
                {
                    items.AddRange(pointItems[i].Items);
                }
            }

            return items;
        }

        private string FindLocationId(string checkpointId)
        {
            var location = m_Settings.Catalog != null ? m_Settings.Catalog.FindLocationByCheckpoint(checkpointId) : null;
            return location != null ? location.LocationId : null;
        }

        private readonly struct SaveNode
        {
            public readonly GBSStoryNodeData Node;
            public readonly string CheckpointId;
            public readonly int Distance;

            public SaveNode(GBSStoryNodeData node, string checkpointId, int distance)
            {
                Node = node;
                CheckpointId = checkpointId;
                Distance = distance;
            }
        }
    }
}
