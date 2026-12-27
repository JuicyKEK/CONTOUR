using System;
using System.Collections.Generic;
using GBS;
using Game.Scripts.Inventory.Controllers;
using UnityEngine;

namespace Game.Scripts.StoryTestPoints.Data
{
    /// <summary>
    /// Предметы одной точки загрузки: при загрузке точки добавляются в инвентарь к тому, что лежит в её снимке. Точка
    /// узнаётся по чекпоинту, как и у снимка.
    /// </summary>
    [Serializable]
    public class StoryTestPointItems
    {
        [Tooltip("Чекпоинт точки: на нём игрок появляется, когда загружает её.")]
        [SerializeField, StoryKey(StoryKeyKind.Checkpoint)] private string m_CheckpointId;

        [SerializeField] private List<StoryTestItem> m_Items = new();

        public string CheckpointId => m_CheckpointId;
        public IReadOnlyList<StoryTestItem> Items => m_Items;
    }

    [Serializable]
    public class StoryTestItem
    {
        [Tooltip("Префаб предмета, который подбирают в игре (Assets/Game/Prefabs/Keys): ключ и иконка берутся с него.")]
        [SerializeField] private InventoryPickup m_Item;

        [SerializeField, Min(1)] private int m_Count = 1;

        public InventoryPickup Item => m_Item;
        public int Count => m_Count;
    }
}
