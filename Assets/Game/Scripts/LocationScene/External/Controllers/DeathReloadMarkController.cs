using Game.Scripts.LocationScene.Runtime.Interfaces;
using JuicyDI.Attributes;
using JuicyDI.Context;
using UnityEngine;

namespace Game.Scripts.LocationScene.External.Controllers
{
    /// <summary>
    /// Отметка "игра загружается после смерти игрока" (<see cref="IDeathReloadMark"/>). Глобальный бин JuicyDI: живёт
    /// между загрузками ядра (DontDestroyOnLoad), поэтому отметка, поставленная перед перезагрузкой, видна новому ядру.
    /// Лежит в корне сцены ядра.
    /// </summary>
    [JDIMonoController(Context = typeof(GlobalBean))]
    public class DeathReloadMarkController : MonoBehaviour, IDeathReloadMark
    {
        public bool IsDeathReload { get; private set; }

        public void SetDeathReload(bool isDeathReload)
        {
            IsDeathReload = isDeathReload;
        }
    }
}
