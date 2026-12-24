using System.Collections.Generic;
using Game.Scripts.LocationScene.External.Data;
using GBS.Save;
using UnityEngine;

namespace Game.Scripts.StoryTestPoints.Core
{
    /// <summary>
    /// Готовое сохранение тестовой точки: файлы снимка, поверх которых пишутся сюжет и местоположение игрока.
    /// </summary>
    public class StoryTestSave
    {
        public StoryTestSave(IReadOnlyList<TextAsset> files, GBSSaveData story, PlayerCheckpointSaveData playerLocation)
        {
            Files = files;
            Story = story;
            PlayerLocation = playerLocation;
        }

        public IReadOnlyList<TextAsset> Files { get; }
        public GBSSaveData Story { get; }
        public PlayerCheckpointSaveData PlayerLocation { get; }
    }
}
