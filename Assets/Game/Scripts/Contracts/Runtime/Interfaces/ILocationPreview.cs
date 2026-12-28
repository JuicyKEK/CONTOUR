using UnityEngine;

namespace Game.Scripts.Contracts
{
    /// <summary>
    /// Локация, которую загрузили без ядра игры: бины сцены не запущены, игрока нет. Нужно, чтобы показать место игры вне
    /// самой игры - например, замерить графику в меню. Реализуют контроллеры сцены, от которых зависит, что рисуется:
    /// этажи (LocationFloorsController), порталы дверей и фоновые эффекты (LocationZonesController).
    /// </summary>
    public interface ILocationPreview
    {
        /// <summary>
        /// Сразу показывает и прячет то, что показала и спрятала бы игра, стой игрок в этой точке.
        /// </summary>
        /// <param name="viewer">Глаза игрока - камера.</param>
        void ShowAround(Transform viewer);
    }
}
