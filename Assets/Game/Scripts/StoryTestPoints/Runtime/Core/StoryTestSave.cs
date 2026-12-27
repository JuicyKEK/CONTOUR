using System.Collections.Generic;
using Game.Scripts.Inventory.External.Data;
using Game.Scripts.LocationScene.External.Data;
using GBS.Save;
using UnityEngine;

namespace Game.Scripts.StoryTestPoints.Core
{
    /// <summary>
    /// Готовое сохранение тестовой точки: файлы снимка, поверх которых пишутся сюжет, местоположение игрока и инвентарь.
    /// </summary>
    public class StoryTestSave
    {
        public StoryTestSave(IReadOnlyList<TextAsset> files, GBSSaveData story, PlayerCheckpointSaveData playerLocation,
            InventorySaveData inventory)
        {
            Files = files;
            Story = story;
            PlayerLocation = playerLocation;
            Inventory = inventory;
        }

        public IReadOnlyList<TextAsset> Files { get; }
        public GBSSaveData Story { get; }
        public PlayerCheckpointSaveData PlayerLocation { get; }

        /// <summary>null - предметов у точки не задано, инвентарь остаётся как в файлах снимка.</summary>
        public InventorySaveData Inventory { get; }
    }
}
