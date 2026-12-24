using System;
using System.Collections.Generic;
using Game.Scripts.LocationScene.External.Data;
using Game.Scripts.StoryTestPoints.Data;
using GBS;
using GBS.Data;
using GBS.Runtime;
using GBS.Save;
using UnityEngine;

namespace Game.Scripts.StoryTestPoints.Core
{
    /// <summary>
    /// Считает сохранение тестовой точки - такое, будто игрок прошёл сюжет до неё; в файлы ничего не пишет
    /// (<see cref="StoryTestSaveWriter"/>). Основа - снимок самой точки, а если его нет - ближайший снимок предыдущих точек
    /// (нет и их - пустое сохранение). Графы до графа точки перематываются до конца, граф точки - до её ноды. Прогресс
    /// остальных графов (следующих и NPC) остаётся как в снимке.
    /// </summary>
    public class StoryTestSaveBuilder
    {
        private readonly IReadOnlyList<GBSGraphSO> m_Graphs;
        private readonly IReadOnlyList<StoryTestPoint> m_Points;

        public StoryTestSaveBuilder(IReadOnlyList<GBSGraphSO> graphs, IReadOnlyList<StoryTestPoint> points)
        {
            m_Graphs = graphs;
            m_Points = points;
        }

        public StoryTestSave Build(StoryTestPoint point)
        {
            var snapshot = FindBaseSnapshot(point);
            GBSSaveData story = null;
            bool hasStory = snapshot != null && snapshot.TryRead(GBSSaveSystem.FileName, out story);
            story ??= new GBSSaveData();

            var state = new StoryState();
            state.Restore(story.GetStateValues());

            CompletePreviousGraphs(point, story, state);

            var progress = GetProgress(story, point.Graph);

            if (hasStory && point.Snapshot != null)
            {
                // Снимок сделан на этой точке: состояние сюжета уже такое, как нужно.
                SetNode(progress, point.NodeId);
            }
            else
            {
                FastForwardToPoint(point, progress, state);
            }

            WriteState(story, state);

            if (string.IsNullOrEmpty(point.LocationId))
            {
                Debug.LogWarning($"[StoryTestPoints] Точка '{point.NodeName}': локация чекпоинта '{point.CheckpointId}' " +
                                 "неизвестна - игра начнётся со стартовой локации.");
            }

            return new StoryTestSave(
                snapshot != null ? snapshot.Files : Array.Empty<TextAsset>(),
                story,
                new PlayerCheckpointSaveData { LocationId = point.LocationId, CheckpointId = point.CheckpointId });
        }

        private StoryTestSnapshot FindBaseSnapshot(StoryTestPoint point)
        {
            StoryTestSnapshot snapshot = null;

            for (int i = 0; i < m_Points.Count; i++)
            {
                snapshot = m_Points[i].Snapshot ?? snapshot;

                if (m_Points[i] == point)
                {
                    break;
                }
            }

            return snapshot;
        }

        private void CompletePreviousGraphs(StoryTestPoint point, GBSSaveData story, StoryState state)
        {
            for (int i = 0; i < point.GraphIndex; i++)
            {
                if (m_Graphs[i] != null)
                {
                    new GBSGraphFastForward(m_Graphs[i], state).MoveToEnd(GetProgress(story, m_Graphs[i]));
                }
            }
        }

        private static void FastForwardToPoint(StoryTestPoint point, GBSGraphProgressData progress, StoryState state)
        {
            var fastForward = new GBSGraphFastForward(point.Graph, state);

            if (fastForward.TryMoveTo(progress, point.NodeId))
            {
                return;
            }

            Debug.LogWarning($"[StoryTestPoints] Граф '{point.Graph.GraphName}': из места снимка нет пути до ноды " +
                             $"'{point.NodeName}' - граф перемотан с начала.");
            progress.CurrentNodeId = string.Empty;

            if (fastForward.TryMoveTo(progress, point.NodeId))
            {
                return;
            }

            Debug.LogWarning($"[StoryTestPoints] Граф '{point.Graph.GraphName}': до ноды '{point.NodeName}' нет пути и от " +
                             "Start-ноды - граф просто поставлен на неё, состояние сюжета не перематывалось.");
            SetNode(progress, point.NodeId);
        }

        private static void SetNode(GBSGraphProgressData progress, string nodeId)
        {
            progress.CurrentNodeId = nodeId;
            progress.IsCompleted = false;
            progress.Outcome = string.Empty;
        }

        private static GBSGraphProgressData GetProgress(GBSSaveData story, GBSGraphSO graph)
        {
            var progress = story.FindGraph(graph.GraphId);

            if (progress == null)
            {
                progress = new GBSGraphProgressData { GraphId = graph.GraphId, GraphName = graph.GraphName };
                story.Graphs.Add(progress);
            }

            return progress;
        }

        private static void WriteState(GBSSaveData story, StoryState state)
        {
            story.Version = GBSSaveData.CurrentVersion;
            story.StateKeys.Clear();
            story.StateValues.Clear();
            story.FlagKeys.Clear();
            story.FlagValues.Clear();

            foreach (var pair in state.Values)
            {
                story.StateKeys.Add(pair.Key);
                story.StateValues.Add(pair.Value);
            }
        }
    }
}
