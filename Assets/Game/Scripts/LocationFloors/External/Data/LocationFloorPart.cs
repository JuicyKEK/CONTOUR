using System;
using UnityEngine;

namespace Game.Scripts.LocationFloors.External.Data
{
    /// <summary>
    /// Часть этажа - объект, который LocationFloorsController включает и выключает за раз. Части и их высоту находит
    /// обработка сцены (LocationFloorsSceneProcessor) в копии сцены для Play и билда; в самой сцене список пуст.
    /// </summary>
    [Serializable]
    public class LocationFloorPart
    {
        public GameObject Part;

        // Нижняя и верхняя точки части вместе с выключенными объектами внутри, метры: часть нужна на всех этажах между ними.
        public float MinY;
        public float MaxY;
    }
}
