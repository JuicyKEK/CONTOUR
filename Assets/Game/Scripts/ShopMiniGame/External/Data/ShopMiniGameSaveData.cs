using System;

namespace Game.Scripts.ShopMiniGame.Data
{
    /// <summary>
    /// Сохранённое состояние мини-игры в магазине (ShopMiniGameStateSaver, в хранилище состояний локаций): выиграна ли
    /// она - тогда после загрузки не начинается снова.
    /// </summary>
    [Serializable]
    public class ShopMiniGameSaveData
    {
        public int Version = 1;
        public bool IsWon;
    }
}
