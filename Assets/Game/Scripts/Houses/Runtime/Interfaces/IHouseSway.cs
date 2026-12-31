using UnityEngine;

namespace Game.Scripts.Houses.Runtime.Interfaces
{
    /// <summary>
    /// Качка дома, в котором игрок. Сам дом не двигается: на обратный поворот качается всё, что снаружи.
    /// Даёт HouseSwayController.
    /// </summary>
    public interface IHouseSway
    {
        /// <summary>Игрок в этой локации. Нет - камера, тяжесть и всё остальное такие, как везде.</summary>
        bool IsActive { get; }

        /// <summary>Поворот всего, что снаружи дома, вокруг точки подвеса.</summary>
        Quaternion OutsideRotation { get; }

        /// <summary>Настоящая вертикаль относительно дома: на столько наклонены тяжесть и голова игрока.</summary>
        Quaternion Upright { get; }

        /// <summary>Размах от ударов сейчас, градусы.</summary>
        float Degrees { get; }

        /// <summary>Размах от ударов сейчас, 0..1 от наибольшего.</summary>
        float Strength { get; }

        /// <summary>Скорость качания, 0..1: в крайних точках 0, в середине хода больше всего.</summary>
        float SpeedShare { get; }
    }
}
