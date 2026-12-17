using JuicyDI;
using UnityEngine;

namespace Game.Scripts.Utilities.Injection
{
    /// <summary>
    /// Зависимости JuicyDI для объекта, созданного во время игры (Instantiate): всем его MonoBehaviour, в том числе
    /// выключенным и дочерним, - как предметам, лежащим в сцене. Общий код для всех, кто создаёт объекты на ходу
    /// (запасы бота - NpcSupplyDrop, букеты мини-игры - ShopBouquetSpawner).
    /// </summary>
    public static class RuntimeInjection
    {
        public static void InjectHierarchy(GameObject root)
        {
            var container = BinController.GetContext();

            if (container == null || root == null)
            {
                return;
            }

            foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour != null)
                {
                    container.LateInjection(behaviour);
                }
            }
        }
    }
}
