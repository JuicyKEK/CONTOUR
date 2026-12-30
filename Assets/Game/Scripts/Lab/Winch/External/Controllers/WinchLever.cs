using System;
using Game.Scripts.Contracts;
using UnityEngine;

namespace Game.Scripts.Lab.Controllers
{
    /// <summary>
    /// Рычаг лебёдки: игрок нажал E на коллайдере рычага - лебёдка (WinchController) стреляет зажимом. Сам ничего не решает: когда
    /// рычаг можно дёрнуть, решает лебёдка (включает и выключает его коллайдер). Вешается на объект рычага рядом с коллайдером.
    /// В отличие от PoweredSwitch, срабатывает сколько угодно раз.
    /// </summary>
    public class WinchLever : MonoBehaviour, IInteraction
    {
        /// <summary>Рычаг дёрнули.</summary>
        public event Action Pulled;

        public void Interact()
        {
            Pulled?.Invoke();
        }
    }
}
