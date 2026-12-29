using System;
using System.Collections.Generic;
using Game.Scripts.Inventory.Controllers;
using Game.Scripts.Inventory.External.Data;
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
    /// (нет и их - пустое сохранение). Сюжет в снимке самой точки уже такой, как нужно: граф точки ставится на её ноду,
    /// остальные графы не меняются - они могут идти вперемешку (подвал проходят посреди графа столовой). Если основа -
    /// чужой снимок, графы до графа точки перематываются до конца, граф точки - до её ноды, а прогресс остальных графов
    /// (следующих и NPC) остаётся как в снимке. Предметы точки добавляются к инвентарю снимка.
    /// </summary>
    public class StoryTestSaveBuilder
    {
        private readonly IReadOnlyList<GBSGraphSO> m_Graphs;
        private readonly IReadOnlyList<StoryTestPoint> m_Points;
        private readonly string m_InventoryFileName;

        public StoryTestSaveBuilder(IReadOnlyList<GBSGraphSO> graphs, IReadOnlyList<StoryTestPoint> points,
            string inventoryFileName)
        {
            m_Graphs = graphs;
            m_Points = points;
            m_InventoryFileName = inventoryFileName;
        }

        public StoryTestSave Build(StoryTestPoint point)
        {
            var snapshot = FindBaseSnapshot(point);
            GBSSaveData story = null;
            bool hasStory = snapshot != null && snapshot.TryRead(GBSSaveSystem.FileName, out story);
            story ??= new GBSSaveData();

            var state = new StoryState();
            state.Restore(story.GetStateValues());

            var progress = GetProgress(story, point.Graph);

            if (hasStory && point.Snapshot != null)
            {
                // Снимок сделан на этой точке: состояние сюжета уже такое, как нужно, в том числе у предыдущих графов.
                SetNode(progress, point.NodeId);
            }
            else
            {
                CompletePreviousGraphs(point, story, state);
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
                new PlayerCheckpointSaveData { LocationId = point.LocationId, CheckpointId = point.CheckpointId },
                BuildInventory(point, snapshot));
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

        private InventorySaveData BuildInventory(StoryTestPoint point, StoryTestSnapshot snapshot)
        {
            if (point.Items.Count == 0)
            {
                return null;
            }

            InventorySaveData inventory = null;
            snapshot?.TryRead(m_InventoryFileName, out inventory);
            inventory ??= new InventorySaveData();

            for (int i = 0; i < point.Items.Count; i++)
            {
                if (point.Items[i].Item == null)
                {
                    Debug.LogWarning($"[StoryTestPoints] Точка '{point.NodeName}': в списке предметов пустая строка - пропущена.");
                    continue;
                }

                AddItem(inventory, point.Items[i].Item, point.Items[i].Count);
            }

            return inventory;
        }

        private static void AddItem(InventorySaveData inventory, InventoryPickup pickup, int count)
        {
            var entry = inventory.Items.Find(item => item.ItemKey == pickup.ObjectKey);

            if (entry != null)
            {
                entry.Amount += count;
                return;
            }

            inventory.Items.Add(new InventorySaveEntry(pickup.ObjectKey, pickup.IconAddress, count));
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
