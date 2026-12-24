using System.Collections.Generic;
using UnityEngine;

namespace Game.Scripts.LocationFloors.Runtime.Core
{
    /// <summary>
    /// Какие этажи нужны там, где сейчас игрок: его этаж, соседние и Also Active, кроме Turned Off; вне здания - Outside
    /// Floors или этаж входа с соседними; по запросу - все. Помнит этаж игрока, чтобы у края дыры, в прыжке и на наклонном
    /// полу этажи не переключались туда-сюда.
    /// </summary>
    public sealed class LocationFloorSelector
    {
        // Ноги чуть ниже пола верхнего этажа - игрок уже на нём (порог, обломки у края дыры).
        private const float UpperFloorTolerance = 0.3f;

        private readonly LocationFloorMap m_Map;
        private readonly List<BoxCollider> m_InsideVolumes;
        private readonly bool[] m_IsWanted;
        // Этажи из Outside Floors (индекс - этаж).
        private readonly bool[] m_IsOutsideFloor;
        private readonly int m_EntryFloor;

        public LocationFloorSelector(LocationFloorMap map, GameObject entryFloor, List<GameObject> outsideFloors,
            List<BoxCollider> insideVolumes, Object logContext)
        {
            m_Map = map;
            m_InsideVolumes = insideVolumes;
            m_IsWanted = new bool[map.Count];
            m_IsOutsideFloor = new bool[map.Count];
            m_EntryFloor = map.IndexOf(entryFloor);
            CollectOutsideFloors(outsideFloors, logContext);
        }

        /// <summary>
        /// Этаж под ногами игрока. -1 - игрока нет или он вне здания, и этажи включены не вокруг него.
        /// </summary>
        public int PlayerFloor { get; private set; } = -1;

        /// <summary>
        /// Этаж, вокруг которого включены этажи: этаж игрока или, пока он вне здания, этаж входа. -1 - такого нет.
        /// </summary>
        public int FocusFloor { get; private set; } = -1;

        public bool IsAllFloors { get; private set; }

        /// <summary>
        /// Игрок в здании (на последнем пересчёте нужных этажей).
        /// </summary>
        public bool IsPlayerInside { get; private set; }

        /// <summary>
        /// Включены этажи из Outside Floors: игрок вне здания, и список не пуст.
        /// </summary>
        public bool IsOutsideFloors { get; private set; }

        public int OutsideFloorCount { get; private set; }

        public int InsideVolumeCount => m_InsideVolumes.Count;

        public bool IsWanted(int floor)
        {
            return m_IsWanted[floor];
        }

        /// <summary>
        /// Пересчитывает нужные этажи. false - сейчас их не определить (игрока ещё нет), набор не меняется.
        /// isSwitched - этажи включаются теперь вокруг другого этажа или по другому правилу.
        /// </summary>
        public bool TryUpdate(Transform player, bool isAll, bool isPlayerInLocation, int neighbourFloors, float floorChangeMargin,
            out bool isSwitched)
        {
            isSwitched = false;
            IsPlayerInside = IsInsideBuilding(player, isPlayerInLocation);

            // Игрок вне здания, и задан список Outside Floors - включены только этажи из него.
            bool isOutsideFloors = !isAll && !IsPlayerInside && OutsideFloorCount > 0;
            int focus = isAll || isOutsideFloors ? -1 : ResolveFocusFloor(player, floorChangeMargin);

            if (!isAll && !isOutsideFloors && focus < 0)
            {
                return false;
            }

            if (isOutsideFloors)
            {
                PlayerFloor = -1;
            }

            for (int i = 0; i < m_IsWanted.Length; i++)
            {
                m_IsWanted[i] = isAll || (isOutsideFloors ? m_IsOutsideFloor[i] : Mathf.Abs(i - focus) <= neighbourFloors);
            }

            if (focus >= 0)
            {
                ApplyFloorSettings(focus);
            }

            isSwitched = focus != FocusFloor || isAll != IsAllFloors || isOutsideFloors != IsOutsideFloors;
            FocusFloor = focus;
            IsAllFloors = isAll;
            IsOutsideFloors = isOutsideFloors;
            return true;
        }

        private void CollectOutsideFloors(List<GameObject> outsideFloors, Object logContext)
        {
            foreach (var floor in outsideFloors)
            {
                int index = m_Map.IndexOf(floor);

                if (index < 0)
                {
                    Debug.LogError($"[LocationFloors] В Outside Floors есть объект '{(floor != null ? floor.name : "пусто")}', " +
                                   "которого нет среди корневых объектов этажей (Floors) - он пропущен.", logContext);
                    continue;
                }

                if (!m_IsOutsideFloor[index])
                {
                    m_IsOutsideFloor[index] = true;
                    OutsideFloorCount++;
                }
            }
        }

        private void ApplyFloorSettings(int focus)
        {
            var settings = m_Map.GetSettings(focus);

            if (settings.AlsoActive != null)
            {
                foreach (var floor in settings.AlsoActive)
                {
                    int index = m_Map.IndexOf(floor);

                    if (index >= 0)
                    {
                        m_IsWanted[index] = true;
                    }
                }
            }

            // Turned Off - сильнее соседних и Also Active. Этаж игрока не выключается.
            if (settings.TurnedOff != null)
            {
                foreach (var floor in settings.TurnedOff)
                {
                    int index = m_Map.IndexOf(floor);

                    if (index >= 0 && index != focus)
                    {
                        m_IsWanted[index] = false;
                    }
                }
            }
        }

        /// <summary>
        /// Этаж, вокруг которого включаются этажи: этаж игрока или, пока игрок вне здания, этаж входа. -1 - игрока нет.
        /// </summary>
        private int ResolveFocusFloor(Transform player, float floorChangeMargin)
        {
            if (!IsPlayerInside && m_EntryFloor >= 0)
            {
                PlayerFloor = -1;
                return m_EntryFloor;
            }

            if (player == null)
            {
                return -1;
            }

            float feetY = player.position.y;
            int floor = m_Map.FindFloorAt(feetY + UpperFloorTolerance);

            // Вниз - только когда ноги заметно ниже пола своего этажа.
            if (PlayerFloor >= 0 && floor < PlayerFloor && feetY >= m_Map.GetLevel(PlayerFloor) - floorChangeMargin)
            {
                floor = PlayerFloor;
            }

            PlayerFloor = floor;
            return floor;
        }

        /// <summary>
        /// Игрок в здании: его ноги внутри любого из объёмов здания (Inside Volumes). Объёмы не заданы - текущая
        /// локация - эта.
        /// </summary>
        private bool IsInsideBuilding(Transform player, bool isPlayerInLocation)
        {
            if (m_InsideVolumes.Count == 0)
            {
                return isPlayerInLocation;
            }

            if (player == null)
            {
                return false;
            }

            var feet = player.position;

            for (int i = 0; i < m_InsideVolumes.Count; i++)
            {
                if (m_InsideVolumes[i] != null && IsInside(m_InsideVolumes[i], feet))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Точка внутри коробки коллайдера (с поворотом и масштабом его объекта). Коллайдер может быть выключен.
        /// </summary>
        private static bool IsInside(BoxCollider volume, Vector3 point)
        {
            var local = volume.transform.InverseTransformPoint(point) - volume.center;
            var half = volume.size * 0.5f;

            return Mathf.Abs(local.x) <= Mathf.Abs(half.x)
                   && Mathf.Abs(local.y) <= Mathf.Abs(half.y)
                   && Mathf.Abs(local.z) <= Mathf.Abs(half.z);
        }
    }
}
