using System.Collections.Generic;
using UnityEngine;

namespace Game.Scripts.InputController
{
    /// <summary>
    /// Управление игрока целиком: отобрать или вернуть его сразу у всех контроллеров игрока
    /// (<see cref="IPlayerControlHandle"/>). Список - обычный инжект: [Inject] List&lt;IPlayerControlHandle&gt;.
    /// </summary>
    public static class PlayerControlHandles
    {
        public static void SetControlEnabled(this List<IPlayerControlHandle> handles, bool isEnabled)
        {
            if (handles == null)
            {
                return;
            }

            foreach (var handle in handles)
            {
                // Игрока могли уже выгрузить вместе с его сценой.
                if (handle == null || handle is Object handleObject && handleObject == null)
                {
                    continue;
                }

                handle.SetControlEnabled(isEnabled);
            }
        }
    }
}
