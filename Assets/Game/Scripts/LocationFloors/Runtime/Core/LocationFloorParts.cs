using System.Collections.Generic;
using Game.Scripts.LocationFloors.Runtime.Data;
using UnityEngine;

namespace Game.Scripts.LocationFloors.Runtime.Core
{
    /// <summary>
    /// Части этажей: через какие этажи каждая проходит по высоте и Kept Objects каких этажей в неё входят.
    /// </summary>
    public sealed class LocationFloorParts
    {
        // Часть заходит на этаж ниже или выше, только если глубже этого: перекрытие и трубы под полом этажа и потолок
        // до пола следующего - его.
        private const float PartFloorTolerance = 1f;

        private readonly LocationFloorMap m_Map;
        private readonly List<LocationFloorPartState> m_States = new();
        // Сколько частей в Kept Objects этажа (индекс - этаж, в настройках которого они заданы).
        private readonly int[] m_KeptPartCount;

        private LocationFloorParts(LocationFloorMap map)
        {
            m_Map = map;
            m_KeptPartCount = new int[map.Count];
        }

        public List<LocationFloorPartState> States => m_States;

        /// <summary>
        /// Части, которые нашла обработка сцены.
        /// </summary>
        public static LocationFloorParts FromPrepared(LocationFloorMap map, List<LocationFloorPart> preparedParts)
        {
            var parts = new LocationFloorParts(map);

            foreach (var part in preparedParts)
            {
                if (part == null || part.Part == null)
                {
                    continue;
                }

                int lowest = map.FindFloorAt(part.MinY + PartFloorTolerance);

                parts.m_States.Add(new LocationFloorPartState
                {
                    Part = part.Part,
                    LowestFloor = lowest,
                    HighestFloor = Mathf.Max(lowest, map.FindFloorAt(part.MaxY - PartFloorTolerance)),
                    IsOn = part.Part.activeSelf
                });
            }

            parts.MarkKeptParts();
            return parts;
        }

        /// <summary>
        /// Каждый этаж - одна часть (сцену не обработали).
        /// </summary>
        public static LocationFloorParts FromWholeFloors(LocationFloorMap map)
        {
            var parts = new LocationFloorParts(map);

            for (int i = 0; i < map.Count; i++)
            {
                var root = map.GetSettings(i).Root;
                parts.m_States.Add(new LocationFloorPartState { Part = root, LowestFloor = i, HighestFloor = i, IsOn = root.activeSelf });
            }

            parts.MarkKeptParts();
            return parts;
        }

        public int GetKeptPartCount(int floor)
        {
            return m_KeptPartCount[floor];
        }

        /// <summary>
        /// Отмечает части из Kept Objects этажей: часть - сам объект, часть внутри объекта или объект внутри части
        /// (тогда включена вся эта часть).
        /// </summary>
        private void MarkKeptParts()
        {
            var partByTransform = new Dictionary<Transform, LocationFloorPartState>(m_States.Count);
            var keptTransforms = new HashSet<Transform>();
            var foundTransforms = new HashSet<Transform>();

            foreach (var state in m_States)
            {
                if (state.Part != null)
                {
                    partByTransform[state.Part.transform] = state;
                }
            }

            for (int floor = 0; floor < m_Map.Count; floor++)
            {
                var keptObjects = m_Map.GetSettings(floor).KeptObjects;

                if (keptObjects == null || keptObjects.Length == 0)
                {
                    continue;
                }

                keptTransforms.Clear();
                foundTransforms.Clear();

                foreach (var kept in keptObjects)
                {
                    if (kept == null)
                    {
                        continue;
                    }

                    keptTransforms.Add(kept.transform);

                    // Объект - сама часть или внутри части.
                    for (var target = kept.transform; target != null; target = target.parent)
                    {
                        if (partByTransform.TryGetValue(target, out var state))
                        {
                            MarkKeptPart(state, floor);
                            foundTransforms.Add(kept.transform);
                            break;
                        }
                    }
                }

                // Части внутри объектов.
                foreach (var state in m_States)
                {
                    if (state.Part == null)
                    {
                        continue;
                    }

                    for (var target = state.Part.transform.parent; target != null; target = target.parent)
                    {
                        if (keptTransforms.Contains(target))
                        {
                            MarkKeptPart(state, floor);
                            foundTransforms.Add(target);
                            break;
                        }
                    }
                }

                foreach (var kept in keptTransforms)
                {
                    if (!foundTransforms.Contains(kept))
                    {
                        Debug.LogWarning($"[LocationFloors] Kept Objects этажа {m_Map.GetName(floor)}: '{kept.name}' не входит " +
                                         "ни в одну часть этажей (не на этаже или выключен в сцене) - его не держит включённым " +
                                         "этот контроллер.", kept);
                    }
                }
            }
        }

        private void MarkKeptPart(LocationFloorPartState state, int floor)
        {
            state.KeptBy ??= new bool[m_Map.Count];

            if (!state.KeptBy[floor])
            {
                state.KeptBy[floor] = true;
                m_KeptPartCount[floor]++;
            }
        }
    }
}
