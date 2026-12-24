using System.Text;
using Game.Scripts.LocationFloors.Runtime.Data;
using UnityEngine;

namespace Game.Scripts.LocationFloors.Runtime.Core
{
    /// <summary>
    /// Строки для консоли: какие этажи нужны и почему, сколько заняло переключение, состояние этажей по запросу (Log State).
    /// </summary>
    public sealed class LocationFloorsReport
    {
        private readonly LocationFloorMap m_Map;
        private readonly LocationFloorSelector m_Selector;
        private readonly LocationFloorParts m_Parts;
        private readonly LocationFloorHold m_ActiveFloors;
        private readonly LocationFloorHold m_ActiveKeptObjects;
        private readonly StringBuilder m_Builder = new(256);

        public LocationFloorsReport(LocationFloorMap map, LocationFloorSelector selector, LocationFloorParts parts,
            LocationFloorHold activeFloors, LocationFloorHold activeKeptObjects)
        {
            m_Map = map;
            m_Selector = selector;
            m_Parts = parts;
            m_ActiveFloors = activeFloors;
            m_ActiveKeptObjects = activeKeptObjects;
        }

        public string GetWantedFloors(Transform player, bool isSwitchFloors)
        {
            int focusFloor = m_Selector.FocusFloor;
            m_Builder.Clear();

            if (m_Selector.IsAllFloors)
            {
                m_Builder.Append(isSwitchFloors ? "запрошены все этажи" : "переключение этажей выключено (Switch Floors) - нужны все этажи");
            }
            else if (m_Selector.IsOutsideFloors)
            {
                m_Builder.Append(GetOutsideText()).Append(" - этажи из Outside Floors");
            }
            else if (m_Selector.PlayerFloor < 0)
            {
                m_Builder.Append(GetOutsideText()).Append(" - этаж входа ").Append(m_Map.GetName(focusFloor));
            }
            else
            {
                m_Builder.Append("игрок на этаже ").Append(m_Map.GetName(focusFloor));

                if (player != null)
                {
                    m_Builder.Append(" (ноги на высоте ").Append(player.position.y.ToString("F2")).Append(" м)");
                }
            }

            m_Builder.Append(", нужны:");

            for (int i = 0; i < m_Map.Count; i++)
            {
                if (m_Selector.IsWanted(i))
                {
                    m_Builder.Append(' ').Append(m_Map.GetName(i));
                }
            }

            if (focusFloor >= 0 && m_Parts.GetKeptPartCount(focusFloor) > 0)
            {
                m_Builder.Append(" и Kept Objects этажа ").Append(m_Map.GetName(focusFloor))
                    .Append(" (частей ").Append(m_Parts.GetKeptPartCount(focusFloor)).Append(')');
            }

            return m_Builder.ToString();
        }

        public string GetSwitchFinished(in LocationFloorSwitchStats stats)
        {
            m_Builder.Clear();
            m_Builder.Append("переключение закончено: включено частей ").Append(stats.SwitchedOn)
                .Append(", выключено ").Append(stats.SwitchedOff)
                .Append(", кадров ").Append(stats.Frames)
                .Append(", всего ").Append(stats.TotalMs.ToString("F1")).Append(" мс, самый долгий кадр ")
                .Append(stats.MaxFrameMs.ToString("F1")).Append(" мс, самая долгая часть ")
                .Append(stats.MaxPartMs.ToString("F1")).Append(" мс (").Append(stats.MaxPartName).Append("); включены:");

            for (int i = 0; i < m_Map.Count; i++)
            {
                if (m_ActiveFloors.IsOn(i))
                {
                    m_Builder.Append(' ').Append(m_Map.GetName(i));
                }
            }

            for (int i = 0; i < m_Map.Count; i++)
            {
                if (m_ActiveKeptObjects.IsOn(i))
                {
                    m_Builder.Append(" и Kept Objects этажа ").Append(m_Map.GetName(i));
                }
            }

            return m_Builder.ToString();
        }

        /// <summary>
        /// source - откуда взялись части (обработана ли сцена), одной фразой.
        /// </summary>
        public string GetState(int pendingCount, string source)
        {
            m_Builder.Clear();
            m_Builder.AppendLine($"[LocationFloors] Этаж игрока: {m_Map.GetName(m_Selector.PlayerFloor)}, этаж, вокруг которого включены " +
                                 $"этажи: {m_Map.GetName(m_Selector.FocusFloor)}, частей ждут переключения: {pendingCount}, {source}");
            m_Builder.AppendLine($"  игрок в здании: {m_Selector.IsPlayerInside} (объёмов здания: {m_Selector.InsideVolumeCount}; без них - по " +
                                 $"текущей локации), включены этажи вне здания (Outside Floors, {m_Selector.OutsideFloorCount}): " +
                                 $"{m_Selector.IsOutsideFloors}");

            for (int i = 0; i < m_Map.Count; i++)
            {
                AppendFloorState(i);
            }

            return m_Builder.ToString();
        }

        private void AppendFloorState(int floor)
        {
            int total = 0;
            int on = 0;
            int keptOn = 0;

            foreach (var state in m_Parts.States)
            {
                if (state.IsOnFloor(floor))
                {
                    total++;
                    on += state.IsOn ? 1 : 0;
                }

                if (state.KeptBy != null && state.KeptBy[floor] && state.IsOn)
                {
                    keptOn++;
                }
            }

            m_Builder.AppendLine($"  {m_Map.GetName(floor)}: пол на высоте {m_Map.GetLevel(floor):F2} м, нужен: {m_Selector.IsWanted(floor)}, " +
                                 $"включён: {m_ActiveFloors.IsOn(floor)}, частей включено {on} из {total}");

            if (m_Parts.GetKeptPartCount(floor) > 0)
            {
                m_Builder.AppendLine($"    Kept Objects этого этажа: включены: {m_ActiveKeptObjects.IsOn(floor)}, частей включено {keptOn} " +
                                     $"из {m_Parts.GetKeptPartCount(floor)}");
            }
        }

        private string GetOutsideText()
        {
            return m_Selector.InsideVolumeCount > 0 ? "игрок вне здания (Inside Volumes)" : "игрок ещё не в локации";
        }
    }
}
