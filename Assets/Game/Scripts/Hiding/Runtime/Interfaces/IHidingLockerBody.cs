using System.Collections.Generic;
using UnityEngine;

namespace Game.Scripts.Hiding.Runtime.Interfaces
{
    /// <summary>
    /// Шкаф со стороны игрока (для PlayerHidingController): где глаза внутри и где игрок встаёт снаружи, какие коллайдеры
    /// пропустить тело, дверца для игрока.
    /// </summary>
    public interface IHidingLockerBody
    {
        /// <summary>Где ноги игрока внутри: середина шкафа, на невидимом полу.</summary>
        Vector3 InsideFeet { get; }

        /// <summary>Куда смотрят глаза игрока внутри: над InsideFeet на eyeHeight, лицом к дверце изнутри.</summary>
        Pose GetInsidePose(float eyeHeight);

        /// <summary>Где игрок встаёт, вылезая: перед дверцей, лицом от шкафа.</summary>
        Pose GetOutsidePose(float eyeHeight);

        /// <summary>Коллайдеры корпуса (сплошные): тело игрока проходит сквозь них, пока он внутри.</summary>
        IReadOnlyList<Collider> SolidColliders { get; }

        /// <summary>Невидимые стенки вокруг объёма шкафа: держат игрока внутри. Включены, только пока игрок сидит внутри.</summary>
        void SetWallsEnabled(bool isEnabled);

        bool IsDoorClosed { get; }

        void SetPlayerInside(bool isInside);

        /// <summary>Игрок открывает (true) или закрывает дверцу; ход - по кривой из настроек шкафа.</summary>
        void MoveDoorForPlayer(bool isOpening);
    }
}
