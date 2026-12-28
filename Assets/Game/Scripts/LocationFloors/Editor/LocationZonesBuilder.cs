using System.Collections.Generic;
using System.Linq;
using System.Text;
using Game.Scripts.InteractionObjects;
using Game.Scripts.InteractionObjects.Interfaces;
using Game.Scripts.LocationFloors.External.Controllers;
using Game.Scripts.LocationFloors.External.View;
using Game.Scripts.NPC.Runtime.Controllers;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Scripts.LocationFloors.EditorTools
{
    /// <summary>
    /// Строит по сцене зоны видимости фоновых эффектов (LocationZone) и проходы между ними (LocationZonePassage) -
    /// кнопка в инспекторе LocationZonesController - и проверяет их.
    ///  - Зона - оболочка комнаты (MeshRenderer с именем из Zone Geometry Names) или несколько оболочек (Merges).
    ///    Объёмы зоны - пол оболочки (её нижние треугольники, смотрящие вверх, вместе с потолком), разбитый на
    ///    прямоугольники, от пола до верха оболочки; дыры внутри пола входят в зону.
    ///  - Фоновый эффект (LocationFloorEffectView) - в зону, в которой середина области, где рождаются его частицы, и
    ///    в зоны, в которых четверть этой области и больше (облако на две комнаты); ни в одной - в ближайшую не дальше
    ///    0.75 м.
    ///  - Проходы с дверью и проёмы без двери - по дверным проёмам (NpcDoorway; дверь - заданная в нём или стоящая
    ///    внутри него) и дверям без проёма: какие зоны по обе стороны. Проём без двери - и там, где дверь
    ///    есть, но объект её выключен или створка в сцене стоит распахнутой или сорвана: "закрыто" для двери - то
    ///    положение, в котором створка стоит в сцене, поэтому закрыть проём такая дверь не может.
    ///  - На проход с дверью - портал отсечения (OcclusionPortal). Он попадает в запечённые данные, поэтому после
    ///    построения отсечение нужно запечь заново.
    ///  - Дыры, проломы, снесённые стены, обвалы - лучами сквозь стену или перекрытие между соседними зонами: где лучи
    ///    проходят, ничего не задев (не в дверном проёме), там проход, открытый всегда. Двигающиеся и исчезающие
    ///    объекты (на которых или над которыми скрипты игры: двери, заражённые стены, толкаемые шкафы) лучи не
    ///    задерживают.
    /// Зоны и проходы с Is Manual не меняются и не удаляются. Повторное построение оставляет зоны с теми же оболочками
    /// теми же объектами, поэтому ссылки на них (Entry Zone) не теряются.
    /// </summary>
    public static class LocationZonesBuilder
    {
        private const string ZonesFolder = "Zones";
        private const string PassagesFolder = "Passages";
        // Треугольники пола (потолка) - на одной высоте с точностью до этого.
        private const float LevelTolerance = 0.05f;
        private const float EffectShareMin = 0.25f;
        private const float EffectNearestMax = 0.75f;
        private const float EffectMinSize = 0.1f;
        // Точки по обе стороны проёма: на столько от его середины поперёк и не выше этого над полом.
        private const float DoorProbeDepth = 0.4f;
        private const float DoorProbeHeight = 1.2f;
        // Соседние зоны: между объёмами стена (до WallGapMax) или перекрытие (до SlabGapMax), общая грань не уже
        // FaceOverlapMin.
        private const float GapMin = -0.15f;
        private const float WallGapMax = 0.5f;
        private const float SlabGapMax = 0.8f;
        private const float FaceOverlapMin = 0.3f;
        // Лучи - сеткой с шагом SampleStep, не ближе SampleMargin к краю грани (у стены - выше пола на WallSampleBottom
        // и ниже потолка на WallSampleTop), заходят в каждую зону на RayReach.
        private const float SampleStep = 0.2f;
        private const float SampleMargin = 0.15f;
        private const float WallSampleBottom = 0.3f;
        private const float WallSampleTop = 0.2f;
        private const float RayReach = 0.12f;
        private const int OpenSamplesMin = 3;
        // Лучи в дверном проёме (с запасом) не в счёт: проход там - сам проём.
        private const float DoorwayMargin = 0.25f;
        private const float DoorwayDepth = 0.6f;
        // Сквозные места одной пары зон ближе этого - один проход.
        private const float OpeningMergeDistance = 0.5f;
        // Портал двери шире проёма (с каждой стороны), выше и ниже на столько. Иначе между дверью и стеной остаётся щель в
        // клетках запекания, и комната за закрытой дверью считается видимой.
        private const float PortalSideMargin = 0.12f;
        private const float PortalTopMargin = 0.15f;
        private const float PortalBottomMargin = 0.06f;
        // Портал тонкий и стоит внутри створки: она толще него и видна с обеих сторон. Портал толще створки прятал бы и саму
        // закрытую дверь, и доски на ней.
        private const float PortalThickness = 0.04f;
        // Створка на месте: закрывает не меньше этой доли ширины проёма и поперёк него не толще этого.
        private const float LeafCoverMin = 0.8f;
        private const float LeafThicknessMax = 0.45f;
        // Проверка: объект-проём касается зоны, если ближе этого.
        private const float OpeningCheckMargin = 0.3f;
        private const float OverlapWarningVolume = 0.05f;

        private sealed class ZoneData
        {
            public readonly List<Renderer> Geometry = new();
            public readonly List<Bounds> Boxes = new();
            public readonly List<LocationFloorEffectView> Effects = new();
            public string Name;
            public string Floor;
            public LocationZone Zone;
            public bool IsManual;

            public bool Contains(Vector3 point)
            {
                foreach (var box in Boxes)
                {
                    if (box.Contains(point))
                    {
                        return true;
                    }
                }

                return false;
            }

            public float GetDistance(Vector3 point)
            {
                float best = float.MaxValue;

                foreach (var box in Boxes)
                {
                    best = Mathf.Min(best, box.SqrDistance(point));
                }

                return Mathf.Sqrt(best);
            }
        }

        private sealed class PassageData
        {
            public ZoneData A;
            public ZoneData B;
            public MonoBehaviour Door;
            public Bounds Opening;
            public string Label;
            public string Source;
        }

        private struct Doorway
        {
            public NpcDoorway View;
            public MonoBehaviour Door;
            public Vector3 Centre;
            public Vector3 Normal;
            public Vector3 Right;
            public float Width;
            public float Height;
        }

        private struct Face
        {
            public int ZoneA;
            public int ZoneB;
            public int Axis;
            public float Plane;
            public float Gap;
            public float Direction;
            public Vector3 Min;
            public Vector3 Max;
        }

        private struct Sample
        {
            public int Face;
            public Vector3 Origin;
            public Vector3 Direction;
            public float Length;
        }

        /// <summary>
        /// Строит зоны и проходы (с Undo) и возвращает отчёт: что построено, что не так, и проверку.
        /// </summary>
        public static string Build(LocationZonesController controller)
        {
            var root = controller.LevelRoot;

            if (root == null)
            {
                return "[LocationZones] Не задан Level Root - зоны не построены.";
            }

            var report = new StringBuilder("[LocationZones] Построение зон видимости\n");
            Undo.SetCurrentGroupName("Построение зон видимости");
            int undoGroup = Undo.GetCurrentGroup();

            var oldZones = controller.GetComponentsInChildren<LocationZone>(true);
            var zones = new List<ZoneData>();
            var manualGeometry = new HashSet<Renderer>();
            var manualEffects = new HashSet<LocationFloorEffectView>();

            foreach (var zone in oldZones)
            {
                if (!zone.IsManual)
                {
                    continue;
                }

                var data = ReadZone(zone);
                data.Floor = zone.transform.parent != null && zone.transform.parent.name != ZonesFolder
                    ? zone.transform.parent.name
                    : string.Empty;
                manualGeometry.UnionWith(data.Geometry);
                manualEffects.UnionWith(data.Effects);
                zones.Add(data);
            }

            CollectGeometryZones(controller, root, zones, manualGeometry, report);
            zones.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            AssignEffects(controller.gameObject.scene, root, zones, manualEffects, report);

            var passages = new List<PassageData>();
            var doorways = CollectDoorways(root);
            BuildDoorPassages(root, zones, doorways, passages, report);
            BuildOpenings(root, zones, doorways, passages, report);

            WriteZones(controller, zones, oldZones);
            WritePassages(controller, passages);
            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
            report.AppendLine($"Порталы отсечения созданы заново: {passages.Count(p => p.Door != null)}. Сохраните сцену и " +
                              "запеките отсечение (Occlusion Culling): 1_LoacationMain, Transition_1_2_Stairwell и " +
                              "2_HousingComplex открыты вместе, активная - 1_LoacationMain. Размер порталов и ссылки на них " +
                              "хранятся в запечённых данных.");

            report.Append('\n').Append(Validate(controller));
            return report.ToString();
        }

        /// <summary>
        /// Проверяет записанные в сцене зоны и проходы: эффекты без зоны и в нескольких зонах, проёмы и двери без
        /// прохода, двери без портала, двери, которые не закрывают проём, объекты-проёмы (дыры, проломы) без прохода рядом,
        /// пересечения зон, комнаты без зоны.
        /// </summary>
        public static string Validate(LocationZonesController controller)
        {
            var report = new StringBuilder();
            var details = new StringBuilder();
            var root = controller.LevelRoot;
            var zoneComponents = controller.GetComponentsInChildren<LocationZone>(true);
            var passages = controller.GetComponentsInChildren<LocationZonePassage>(true);
            var zones = zoneComponents.Select(zone => ReadZone(zone)).ToList();
            int problems = 0;
            int warnings = 0;

            foreach (var zone in zones)
            {
                if (zone.Boxes.Count == 0)
                {
                    problems++;
                    details.AppendLine($"  ! зона '{zone.Name}' без объёмов - камера в неё не попадёт");
                }
            }

            foreach (var passage in passages)
            {
                if (passage.ZoneA == null || passage.ZoneB == null || passage.ZoneA == passage.ZoneB)
                {
                    problems++;
                    details.AppendLine($"  ! проход '{passage.name}' не соединяет две разные зоны");
                }

                if (passage.Door == null)
                {
                    continue;
                }

                if (passage.Portal == null)
                {
                    problems++;
                    details.AppendLine($"  ! проход '{passage.name}' с дверью, но без портала отсечения - комната за " +
                                       "закрытой дверью рисуется");
                }

                if (IsOpenAlways(passage.Door, passage.Opening, root))
                {
                    problems++;
                    details.AppendLine($"  ! проход '{passage.name}': дверь выключена или в сцене стоит распахнутой - " +
                                       "это проём без двери");
                }
            }

            // Эффекты.
            var effectZones = new Dictionary<LocationFloorEffectView, List<string>>();

            foreach (var zone in zoneComponents)
            {
                foreach (var effect in zone.Effects)
                {
                    if (effect == null)
                    {
                        problems++;
                        details.AppendLine($"  ! в зоне '{zone.name}' пустая ссылка на эффект");
                        continue;
                    }

                    if (!effectZones.TryGetValue(effect, out var names))
                    {
                        names = new List<string>();
                        effectZones[effect] = names;
                    }

                    names.Add(zone.name);
                }
            }

            int effectCount = 0;
            int sharedEffectCount = 0;

            foreach (var effect in CollectEffects(controller.gameObject.scene))
            {
                effectCount++;

                if (!effectZones.TryGetValue(effect, out var names))
                {
                    problems++;
                    details.AppendLine($"  ! эффект '{GetPath(effect.transform, root)}' ни в одной зоне - рисуется всегда");
                }
                else if (names.Count > 1)
                {
                    sharedEffectCount++;
                    details.AppendLine($"  эффект '{GetPath(effect.transform, root)}' в нескольких зонах: {string.Join(", ", names)}");
                }
            }

            int doorwayCount = 0;
            int outsideCount = 0;
            int insideCount = 0;
            var outside = new List<string>();

            if (root != null)
            {
                // Дверные проёмы и двери.
                var doorways = CollectDoorways(root);
                var doorsInDoorways = new HashSet<MonoBehaviour>();

                foreach (var doorway in doorways)
                {
                    doorwayCount++;

                    if (doorway.Door != null)
                    {
                        doorsInDoorways.Add(doorway.Door);
                    }

                    GetDoorwayZones(zones, doorway, out var a, out var b);

                    if (a == null || b == null)
                    {
                        outsideCount++;
                        outside.Add(GetPath(doorway.View.transform, root));
                        continue;
                    }

                    if (a == b)
                    {
                        insideCount++;
                        continue;
                    }

                    if (!passages.Any(p => IsLinking(p, a.Zone, b.Zone) && (p.Door == null || p.Door == doorway.Door)))
                    {
                        problems++;
                        details.AppendLine($"  ! проём '{GetPath(doorway.View.transform, root)}' между '{a.Name}' и '{b.Name}' - " +
                                           "прохода нет");
                    }
                }

                foreach (var door in CollectDoors(root))
                {
                    if (doorsInDoorways.Contains(door) || !TryGetDoorZones(zones, door, out var a, out var b))
                    {
                        continue;
                    }

                    if (!passages.Any(p => IsLinking(p, a.Zone, b.Zone) && (p.Door == null || p.Door == door)))
                    {
                        problems++;
                        details.AppendLine($"  ! дверь '{GetPath(door.transform, root)}' между '{a.Name}' и '{b.Name}' - " +
                                           "прохода нет");
                    }
                }

                // Объекты-проёмы: дыры, проломы, снесённые стены, обвалы.
                foreach (var opening in CollectOpeningObjects(root))
                {
                    var bounds = GetObjectBounds(opening);
                    bounds.Expand(OpeningCheckMargin * 2f);
                    var touched = zones.Where(z => z.Boxes.Any(box => box.Intersects(bounds))).ToList();
                    string path = GetPath(opening, root);

                    if (touched.Count < 2)
                    {
                        details.AppendLine($"  объект-проём '{path}' касается зон: " +
                                           $"{(touched.Count == 0 ? "ни одной" : touched[0].Name)} - не между зонами");
                        continue;
                    }

                    var linked = passages.Where(p => p.Door == null && p.ZoneA != null && p.ZoneB != null
                                                     && p.Opening.Intersects(bounds)
                                                     && touched.Any(z => z.Zone == p.ZoneA)
                                                     && touched.Any(z => z.Zone == p.ZoneB)).ToList();

                    if (linked.Count == 0)
                    {
                        warnings++;
                        details.AppendLine($"  ? объект-проём '{path}' касается зон {string.Join(", ", touched.Select(z => z.Name))}, " +
                                           "но открытого прохода рядом нет: сквозь него не видно или его надо добавить вручную");
                    }
                    else
                    {
                        details.AppendLine($"  объект-проём '{path}': {string.Join("; ", linked.Select(p => p.name))}");
                    }
                }

                // Оболочки комнат без зоны.
                var zoneGeometry = new HashSet<Renderer>(zones.SelectMany(z => z.Geometry));

                foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(false))
                {
                    if (renderer.enabled && IsZoneGeometry(renderer.name, controller.ZoneGeometryNames)
                        && !zoneGeometry.Contains(renderer))
                    {
                        problems++;
                        details.AppendLine($"  ! комната '{GetPath(renderer.transform, root)}' без зоны");
                    }
                }
            }

            // Пересечения зон.
            for (int i = 0; i < zones.Count; i++)
            {
                for (int j = i + 1; j < zones.Count; j++)
                {
                    float volume = 0f;

                    foreach (var a in zones[i].Boxes)
                    {
                        foreach (var b in zones[j].Boxes)
                        {
                            volume += GetOverlapVolume(a, b);
                        }
                    }

                    if (volume > OverlapWarningVolume)
                    {
                        warnings++;
                        details.AppendLine($"  ? зоны '{zones[i].Name}' и '{zones[j].Name}' пересекаются ({volume:F2} м3)");
                    }
                }
            }

            int doorPassages = passages.Count(p => p.Door != null);
            int portalPassages = passages.Count(p => p.Door != null && p.Portal != null);
            report.AppendLine("[LocationZones] Проверка зон видимости");
            report.AppendLine($"Ошибок: {problems}, проверить: {warnings}. Зон {zones.Count} (объёмов " +
                              $"{zones.Sum(z => z.Boxes.Count)}), проходов {passages.Length}: с дверью {doorPassages} " +
                              $"(с порталом {portalPassages}), " +
                              $"открытых всегда {passages.Length - doorPassages}. Эффектов {effectCount} (в нескольких зонах " +
                              $"{sharedEffectCount}). Дверных проёмов {doorwayCount}: внутри одной зоны {insideCount}, " +
                              $"наружу или вне зон {outsideCount}.");

            if (outside.Count > 0)
            {
                details.AppendLine($"  проёмы наружу или вне зон: {string.Join(", ", outside)}");
            }

            report.Append(details);
            report.AppendLine("Эффекты по зонам:");

            foreach (var zone in zones)
            {
                if (zone.Effects.Count > 0)
                {
                    report.AppendLine($"  {zone.Name}: {string.Join(", ", zone.Effects.Where(e => e != null).Select(e => e.name))}");
                }
            }

            report.AppendLine("Проходы, открытые всегда:");

            foreach (var passage in passages)
            {
                if (passage.Door == null)
                {
                    report.AppendLine($"  {passage.name} - {passage.Opening.center:F2}");
                }
            }

            return report.ToString();
        }

        private static ZoneData ReadZone(LocationZone zone)
        {
            var data = new ZoneData { Name = zone.name, Zone = zone, IsManual = zone.IsManual };
            data.Boxes.AddRange(zone.Boxes);
            data.Effects.AddRange(zone.Effects.Where(e => e != null));
            data.Geometry.AddRange(zone.Geometry.Where(r => r != null));
            return data;
        }

        private static void CollectGeometryZones(LocationZonesController controller, Transform root, List<ZoneData> zones,
            HashSet<Renderer> manualGeometry, StringBuilder report)
        {
            var merged = new HashSet<Renderer>();
            var generated = new List<ZoneData>();

            foreach (var merge in controller.Merges)
            {
                if (merge?.Geometry == null)
                {
                    continue;
                }

                var geometry = merge.Geometry.Where(r => r != null && !manualGeometry.Contains(r)).Distinct().ToList();

                if (geometry.Count == 0)
                {
                    continue;
                }

                var data = new ZoneData
                {
                    Name = string.IsNullOrEmpty(merge.Name) ? GetZoneName(geometry[0], root) : merge.Name,
                    Floor = GetFloorName(geometry[0].transform, root)
                };
                data.Geometry.AddRange(geometry);
                merged.UnionWith(geometry);
                generated.Add(data);
            }

            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (!renderer.enabled || manualGeometry.Contains(renderer) || merged.Contains(renderer)
                    || !IsZoneGeometry(renderer.name, controller.ZoneGeometryNames))
                {
                    continue;
                }

                var data = new ZoneData { Name = GetZoneName(renderer, root), Floor = GetFloorName(renderer.transform, root) };
                data.Geometry.Add(renderer);
                generated.Add(data);
            }

            foreach (var data in generated)
            {
                foreach (var renderer in data.Geometry)
                {
                    AddRoomBoxes(renderer, data.Boxes, root, report);
                }
            }

            // Одинаковые имена - с номером.
            foreach (var group in generated.Concat(zones).GroupBy(z => z.Name).Where(g => g.Count() > 1))
            {
                int index = 1;

                foreach (var data in group.Where(z => !z.IsManual))
                {
                    data.Name = $"{data.Name} ({index++})";
                }
            }

            zones.AddRange(generated);
            report.AppendLine($"Зон по комнатам: {generated.Count} (из них общих на несколько комнат {controller.Merges.Count}), " +
                              $"заданных вручную: {zones.Count - generated.Count}.");
        }

        /// <summary>
        /// Объёмы комнаты: её пол (самые нижние треугольники, смотрящие вверх) и потолок (самые верхние, смотрящие
        /// вниз) на сетке по их вершинам, дыры внутри заполнены, клетки собраны в прямоугольники.
        /// </summary>
        private static void AddRoomBoxes(Renderer renderer, List<Bounds> boxes, Transform root, StringBuilder report)
        {
            var filter = renderer.GetComponent<MeshFilter>();
            var mesh = filter != null ? filter.sharedMesh : null;
            var bounds = renderer.bounds;

            if (mesh == null)
            {
                boxes.Add(bounds);
                report.AppendLine($"  комната '{GetPath(renderer.transform, root)}' без меша - зона по её границам");
                return;
            }

            var matrix = renderer.transform.localToWorldMatrix;
            bool isMirrored = matrix.determinant < 0f;
            var vertices = mesh.vertices;
            var triangles = mesh.triangles;
            var world = new Vector3[vertices.Length];

            for (int i = 0; i < vertices.Length; i++)
            {
                world[i] = matrix.MultiplyPoint3x4(vertices[i]);
            }

            var up = new List<int>();
            var down = new List<int>();
            float floorY = float.MaxValue;

            for (int i = 0; i < triangles.Length; i += 3)
            {
                var a = world[triangles[i]];
                var b = world[triangles[i + 1]];
                var c = world[triangles[i + 2]];
                var normal = Vector3.Cross(b - a, c - a);

                if (normal.sqrMagnitude < 1e-10f)
                {
                    continue;
                }

                float normalY = normal.normalized.y * (isMirrored ? -1f : 1f);

                if (normalY > 0.9f)
                {
                    up.Add(i);
                    floorY = Mathf.Min(floorY, (a.y + b.y + c.y) / 3f);
                }
                else if (normalY < -0.9f)
                {
                    down.Add(i);
                }
            }

            float topY = bounds.max.y;
            var footprint = new List<Vector3>();
            AddLevelTriangles(up, floorY, triangles, world, footprint);
            AddLevelTriangles(down, topY, triangles, world, footprint);

            if (footprint.Count == 0 || topY - floorY < 1f)
            {
                boxes.Add(bounds);
                report.AppendLine($"  у комнаты '{GetPath(renderer.transform, root)}' не найден пол - зона по её границам");
                return;
            }

            var xs = GetGridLines(footprint.Select(p => p.x));
            var zs = GetGridLines(footprint.Select(p => p.z));
            int nx = xs.Count - 1;
            int nz = zs.Count - 1;

            if (nx <= 0 || nz <= 0)
            {
                boxes.Add(bounds);
                return;
            }

            var filled = new bool[nx, nz];

            for (int ix = 0; ix < nx; ix++)
            {
                for (int iz = 0; iz < nz; iz++)
                {
                    var centre = new Vector2((xs[ix] + xs[ix + 1]) * 0.5f, (zs[iz] + zs[iz + 1]) * 0.5f);

                    for (int t = 0; t < footprint.Count && !filled[ix, iz]; t += 3)
                    {
                        filled[ix, iz] = IsInTriangle(centre, footprint[t], footprint[t + 1], footprint[t + 2]);
                    }
                }
            }

            FillInnerHoles(filled, nx, nz);
            var used = new bool[nx, nz];

            for (int ix = 0; ix < nx; ix++)
            {
                for (int iz = 0; iz < nz; iz++)
                {
                    if (!filled[ix, iz] || used[ix, iz])
                    {
                        continue;
                    }

                    int endZ = iz;

                    while (endZ + 1 < nz && filled[ix, endZ + 1] && !used[ix, endZ + 1])
                    {
                        endZ++;
                    }

                    int endX = ix;

                    while (endX + 1 < nx && IsColumnFree(filled, used, endX + 1, iz, endZ))
                    {
                        endX++;
                    }

                    for (int x = ix; x <= endX; x++)
                    {
                        for (int z = iz; z <= endZ; z++)
                        {
                            used[x, z] = true;
                        }
                    }

                    var box = new Bounds();
                    box.SetMinMax(new Vector3(xs[ix], floorY, zs[iz]), new Vector3(xs[endX + 1], topY, zs[endZ + 1]));
                    boxes.Add(box);
                }
            }
        }

        private static void AddLevelTriangles(List<int> starts, float level, int[] triangles, Vector3[] world,
            List<Vector3> footprint)
        {
            foreach (int i in starts)
            {
                var a = world[triangles[i]];
                var b = world[triangles[i + 1]];
                var c = world[triangles[i + 2]];

                if (Mathf.Abs((a.y + b.y + c.y) / 3f - level) <= LevelTolerance)
                {
                    footprint.Add(a);
                    footprint.Add(b);
                    footprint.Add(c);
                }
            }
        }

        private static List<float> GetGridLines(IEnumerable<float> values)
        {
            var lines = new List<float>();

            foreach (float value in values.OrderBy(v => v))
            {
                if (lines.Count == 0 || value - lines[lines.Count - 1] > 0.005f)
                {
                    lines.Add(value);
                }
            }

            return lines;
        }

        private static bool IsInTriangle(Vector2 p, Vector3 a, Vector3 b, Vector3 c)
        {
            float d1 = Cross(p, a, b);
            float d2 = Cross(p, b, c);
            float d3 = Cross(p, c, a);
            bool hasNegative = d1 < -1e-6f || d2 < -1e-6f || d3 < -1e-6f;
            bool hasPositive = d1 > 1e-6f || d2 > 1e-6f || d3 > 1e-6f;
            return !(hasNegative && hasPositive);
        }

        private static float Cross(Vector2 p, Vector3 a, Vector3 b)
        {
            return (p.x - b.x) * (a.z - b.z) - (a.x - b.x) * (p.y - b.z);
        }

        /// <summary>
        /// Пустые клетки, до которых нельзя дойти от края сетки (дыра в полу посреди комнаты), - тоже комната.
        /// </summary>
        private static void FillInnerHoles(bool[,] filled, int nx, int nz)
        {
            var outside = new bool[nx, nz];
            var queue = new Queue<Vector2Int>();

            for (int x = 0; x < nx; x++)
            {
                for (int z = 0; z < nz; z++)
                {
                    if ((x == 0 || z == 0 || x == nx - 1 || z == nz - 1) && !filled[x, z])
                    {
                        outside[x, z] = true;
                        queue.Enqueue(new Vector2Int(x, z));
                    }
                }
            }

            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();

                foreach (var step in new[] { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down })
                {
                    var next = cell + step;

                    if (next.x >= 0 && next.y >= 0 && next.x < nx && next.y < nz && !filled[next.x, next.y]
                        && !outside[next.x, next.y])
                    {
                        outside[next.x, next.y] = true;
                        queue.Enqueue(next);
                    }
                }
            }

            for (int x = 0; x < nx; x++)
            {
                for (int z = 0; z < nz; z++)
                {
                    filled[x, z] |= !outside[x, z];
                }
            }
        }

        private static bool IsColumnFree(bool[,] filled, bool[,] used, int x, int fromZ, int toZ)
        {
            for (int z = fromZ; z <= toZ; z++)
            {
                if (!filled[x, z] || used[x, z])
                {
                    return false;
                }
            }

            return true;
        }

        private static void AssignEffects(Scene scene, Transform root, List<ZoneData> zones,
            HashSet<LocationFloorEffectView> manualEffects, StringBuilder report)
        {
            int count = 0;

            foreach (var effect in CollectEffects(scene))
            {
                if (manualEffects.Contains(effect))
                {
                    continue;
                }

                count++;
                var bounds = GetEffectBounds(effect);
                float volume = bounds.size.x * bounds.size.y * bounds.size.z;
                bool isAssigned = false;

                foreach (var zone in zones)
                {
                    if (zone.IsManual)
                    {
                        continue;
                    }

                    float overlap = 0f;

                    foreach (var box in zone.Boxes)
                    {
                        overlap += GetOverlapVolume(box, bounds);
                    }

                    if (overlap >= volume * EffectShareMin || zone.Contains(bounds.center))
                    {
                        zone.Effects.Add(effect);
                        isAssigned = true;
                    }
                }

                if (isAssigned)
                {
                    continue;
                }

                ZoneData nearest = null;
                float nearestDistance = EffectNearestMax;

                foreach (var zone in zones)
                {
                    float distance = zone.IsManual ? float.MaxValue : zone.GetDistance(bounds.center);

                    if (distance <= nearestDistance)
                    {
                        nearest = zone;
                        nearestDistance = distance;
                    }
                }

                if (nearest != null)
                {
                    nearest.Effects.Add(effect);
                    report.AppendLine($"  эффект '{GetPath(effect.transform, root)}' вне зон - в ближайшей: '{nearest.Name}' " +
                                      $"({nearestDistance:F2} м)");
                }
                else
                {
                    report.AppendLine($"  ! эффект '{GetPath(effect.transform, root)}' (частицы около {bounds.center:F2}) " +
                                      "ни в одной зоне - будет рисоваться всегда");
                }
            }

            report.AppendLine($"Фоновых эффектов разложено по зонам: {count} (в зонах, заданных вручную: {manualEffects.Count}).");
        }

        private static List<LocationFloorEffectView> CollectEffects(Scene scene)
        {
            var effects = new List<LocationFloorEffectView>();

            foreach (var root in scene.GetRootGameObjects())
            {
                effects.AddRange(root.GetComponentsInChildren<LocationFloorEffectView>(true));
            }

            return effects;
        }

        /// <summary>
        /// Где рождаются частицы эффекта (его собственные системы частиц, без вложенных эффектов): по форме Shape.
        /// </summary>
        private static Bounds GetEffectBounds(LocationFloorEffectView effect)
        {
            bool hasBounds = false;
            var result = new Bounds(effect.transform.position, Vector3.zero);

            foreach (var particles in effect.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (particles.GetComponentInParent<LocationFloorEffectView>(true) != effect)
                {
                    continue;
                }

                var bounds = GetEmitterBounds(particles);

                if (hasBounds)
                {
                    result.Encapsulate(bounds);
                }
                else
                {
                    result = bounds;
                    hasBounds = true;
                }
            }

            result.size = Vector3.Max(result.size, Vector3.one * EffectMinSize);
            return result;
        }

        private static Bounds GetEmitterBounds(ParticleSystem particles)
        {
            var shape = particles.shape;

            if (!shape.enabled)
            {
                return new Bounds(particles.transform.position, Vector3.zero);
            }

            float radius = shape.radius;
            var centre = Vector3.zero;
            Vector3 extents;

            switch (shape.shapeType)
            {
                case ParticleSystemShapeType.Box:
                case ParticleSystemShapeType.BoxShell:
                case ParticleSystemShapeType.BoxEdge:
                case ParticleSystemShapeType.Rectangle:
                    extents = shape.shapeType == ParticleSystemShapeType.Rectangle
                        ? new Vector3(0.5f, 0.5f, 0f)
                        : Vector3.one * 0.5f;
                    break;
                case ParticleSystemShapeType.Cone:
                    extents = new Vector3(radius, radius, 0f);
                    break;
                case ParticleSystemShapeType.ConeVolume:
                    float endRadius = radius + shape.length * Mathf.Tan(shape.angle * Mathf.Deg2Rad);
                    extents = new Vector3(endRadius, endRadius, shape.length * 0.5f);
                    centre = new Vector3(0f, 0f, shape.length * 0.5f);
                    break;
                case ParticleSystemShapeType.Circle:
                    extents = new Vector3(radius, radius, 0f);
                    break;
                case ParticleSystemShapeType.SingleSidedEdge:
                    extents = new Vector3(radius, 0f, 0f);
                    break;
                case ParticleSystemShapeType.Donut:
                    extents = new Vector3(radius + shape.donutRadius, radius + shape.donutRadius, shape.donutRadius);
                    break;
                case ParticleSystemShapeType.MeshRenderer when shape.meshRenderer != null:
                    return shape.meshRenderer.bounds;
                case ParticleSystemShapeType.SkinnedMeshRenderer when shape.skinnedMeshRenderer != null:
                    return shape.skinnedMeshRenderer.bounds;
                case ParticleSystemShapeType.Mesh when shape.mesh != null:
                    centre = shape.mesh.bounds.center;
                    extents = shape.mesh.bounds.extents;
                    break;
                default:
                    extents = Vector3.one * radius;
                    break;
            }

            var matrix = particles.transform.localToWorldMatrix
                         * Matrix4x4.TRS(shape.position, Quaternion.Euler(shape.rotation), shape.scale);
            var result = new Bounds(matrix.MultiplyPoint3x4(centre), Vector3.zero);

            for (int i = 0; i < 8; i++)
            {
                var corner = centre + new Vector3((i & 1) == 0 ? -extents.x : extents.x,
                    (i & 2) == 0 ? -extents.y : extents.y, (i & 4) == 0 ? -extents.z : extents.z);
                result.Encapsulate(matrix.MultiplyPoint3x4(corner));
            }

            return result;
        }

        private static List<Doorway> CollectDoorways(Transform root)
        {
            var doorways = new List<Doorway>();

            foreach (var view in root.GetComponentsInChildren<NpcDoorway>(true))
            {
                // Дверь не задана в проёме, но стоит в нём - проход всё равно с этой дверью.
                var door = new SerializedObject(view).FindProperty("m_Door")?.objectReferenceValue as MonoBehaviour;

                if (door == null)
                {
                    door = view.GetComponentsInChildren<MonoBehaviour>(true)
                        .FirstOrDefault(b => b is IInteractionDoor || b is IInteractionSimpleDoor);
                }

                var normal = view.Normal;
                doorways.Add(new Doorway
                {
                    View = view,
                    Door = door,
                    Centre = view.Centre,
                    Normal = normal,
                    Right = Vector3.Cross(Vector3.up, normal),
                    Width = view.Width,
                    Height = view.Height
                });
            }

            return doorways;
        }

        private static List<MonoBehaviour> CollectDoors(Transform root)
        {
            return root.GetComponentsInChildren<MonoBehaviour>(true)
                .Where(b => b is IInteractionDoor || b is IInteractionSimpleDoor)
                .ToList();
        }

        private static void GetDoorwayZones(List<ZoneData> zones, Doorway doorway, out ZoneData a, out ZoneData b)
        {
            var probe = doorway.Centre + Vector3.up * Mathf.Min(DoorProbeHeight, doorway.Height * 0.5f);
            a = FindZone(zones, probe + doorway.Normal * DoorProbeDepth);
            b = FindZone(zones, probe - doorway.Normal * DoorProbeDepth);
        }

        /// <summary>
        /// Дверь без дверного проёма (NpcDoorway): зоны по обе стороны её створки; false - не между двумя зонами.
        /// </summary>
        private static bool TryGetDoorZones(List<ZoneData> zones, MonoBehaviour door, out ZoneData a, out ZoneData b)
        {
            var leaf = GetLeafBounds(door.transform);
            var normal = DoorSwing.GetLeafNormal(door.transform);
            normal.y = 0f;
            a = null;
            b = null;

            if (normal.sqrMagnitude < 1e-4f)
            {
                return false;
            }

            normal.Normalize();
            a = FindZone(zones, leaf.center + normal * DoorProbeDepth);
            b = FindZone(zones, leaf.center - normal * DoorProbeDepth);
            return a != null && b != null && a != b;
        }

        private static void BuildDoorPassages(Transform root, List<ZoneData> zones, List<Doorway> doorways,
            List<PassageData> passages, StringBuilder report)
        {
            var doorsInDoorways = new HashSet<MonoBehaviour>();
            var outside = new List<string>();
            var openDoors = new List<string>();
            int inside = 0;

            foreach (var doorway in doorways)
            {
                if (doorway.Door != null)
                {
                    doorsInDoorways.Add(doorway.Door);
                }

                GetDoorwayZones(zones, doorway, out var a, out var b);

                if (a == null || b == null)
                {
                    outside.Add(GetPath(doorway.View.transform, root));
                    continue;
                }

                if (a == b)
                {
                    inside++;
                    continue;
                }

                var centre = doorway.Centre + Vector3.up * (doorway.Height * 0.5f);
                var size = Abs(doorway.Right) * doorway.Width + Abs(doorway.Normal) * 0.3f + Vector3.up * doorway.Height;
                AddDoorPassage(new PassageData
                {
                    A = a,
                    B = b,
                    Door = doorway.Door,
                    Opening = new Bounds(centre, size),
                    Source = GetPath(doorway.View.transform, root)
                }, doorway.View.name, root, passages, openDoors);
            }

            int doorCount = passages.Count(p => p.Door != null);
            report.AppendLine($"Дверных проёмов {doorways.Count}: проходов с дверью {doorCount}, без двери {passages.Count - doorCount}, " +
                              $"внутри одной зоны {inside}, наружу или вне зон {outside.Count}" +
                              (outside.Count > 0 ? $" ({string.Join(", ", outside)})" : string.Empty) + ".");

            foreach (var door in CollectDoors(root))
            {
                if (doorsInDoorways.Contains(door))
                {
                    continue;
                }

                if (TryGetDoorZones(zones, door, out var a, out var b))
                {
                    AddDoorPassage(new PassageData
                    {
                        A = a,
                        B = b,
                        Door = door,
                        Opening = GetLeafBounds(door.transform),
                        Source = GetPath(door.transform, root)
                    }, door.name, root, passages, openDoors);
                    report.AppendLine($"  дверь без NpcDoorway '{GetPath(door.transform, root)}' - проход '{a.Name}' - '{b.Name}'");
                }
                else
                {
                    report.AppendLine($"  дверь без NpcDoorway '{GetPath(door.transform, root)}' не между двумя зонами - не проход");
                }
            }

            if (openDoors.Count > 0)
            {
                report.AppendLine("Дверей, которые не закрывают проём (выключены или в сцене стоят распахнутыми), " +
                                  $"{openDoors.Count} - это проёмы без двери: " +
                                  $"{string.Join(", ", openDoors)}.");
            }
        }

        private static void AddDoorPassage(PassageData passage, string name, Transform root, List<PassageData> passages,
            List<string> openDoors)
        {
            if (passage.Door != null && IsOpenAlways(passage.Door, passage.Opening, root))
            {
                passage.Door = null;
                openDoors.Add(passage.Source);
            }

            passage.Label = passage.Door != null ? name : $"проём {name}";
            passages.Add(passage);
        }

        /// <summary>
        /// Дверь есть, но проёма не закрывает: выключен её объект (или его родитель до корня уровня) или створка (видимые
        /// меши) стоит в сцене не на месте - распахнута или сорвана. Включён ли компонент двери, не важно: положение из
        /// сцены виды двери берут за закрытое.
        /// </summary>
        private static bool IsOpenAlways(MonoBehaviour door, Bounds opening, Transform root)
        {
            if (!IsActiveInLevel(door.transform, root))
            {
                return true;
            }

            // Выключен сам уровень - видимых мешей нет, где створка, не узнать.
            if (!door.gameObject.activeInHierarchy)
            {
                return false;
            }

            var leaf = GetObjectBounds(door.transform);
            int along = GetWidthAxis(opening);
            int across = 2 - along;
            float covered = Mathf.Min(leaf.max[along], opening.max[along]) - Mathf.Max(leaf.min[along], opening.min[along]);
            return covered < opening.size[along] * LeafCoverMin || leaf.size[across] > LeafThicknessMax;
        }

        private static bool IsActiveInLevel(Transform transform, Transform root)
        {
            for (var current = transform; current != null && current != root; current = current.parent)
            {
                if (!current.gameObject.activeSelf)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Вдоль какой оси мира ширина проёма: 0 - x, 2 - z. Поперёк - другая из них.
        /// </summary>
        private static int GetWidthAxis(Bounds opening)
        {
            return opening.size.x < opening.size.z ? 2 : 0;
        }

        /// <summary>
        /// Сквозные места между соседними зонами: лучи сквозь стену или перекрытие в отдельной сцене предпросмотра с
        /// коллайдерами по мешам сцены (открытая сцена и её физика не меняются).
        /// </summary>
        private static void BuildOpenings(Transform root, List<ZoneData> zones, List<Doorway> doorways,
            List<PassageData> passages, StringBuilder report)
        {
            var faces = new List<Face>();

            for (int i = 0; i < zones.Count; i++)
            {
                for (int j = i + 1; j < zones.Count; j++)
                {
                    foreach (var a in zones[i].Boxes)
                    {
                        foreach (var b in zones[j].Boxes)
                        {
                            if (TryGetFace(a, b, out var face))
                            {
                                face.ZoneA = i;
                                face.ZoneB = j;
                                faces.Add(face);
                            }
                        }
                    }
                }
            }

            if (faces.Count == 0)
            {
                report.AppendLine("Соседних зон нет - сквозные проходы не искались.");
                return;
            }

            var regions = faces.Select(GetFaceRegion).ToList();
            var samples = new List<Sample>();

            for (int i = 0; i < faces.Count; i++)
            {
                AddSamples(i, faces[i], doorways, samples);
            }

            var openCounts = new int[faces.Count];
            var totalCounts = new int[faces.Count];
            var openBounds = new Bounds[faces.Count];
            var preview = EditorSceneManager.NewPreviewScene();
            int colliderCount;

            try
            {
                colliderCount = AddColliders(root, regions, preview);
                Physics.SyncTransforms();
                var physicsScene = preview.GetPhysicsScene();
                var commands = new NativeArray<RaycastCommand>(samples.Count, Allocator.TempJob);
                var results = new NativeArray<RaycastHit>(samples.Count, Allocator.TempJob);

                try
                {
                    var query = new QueryParameters(~0, false, QueryTriggerInteraction.Collide, true);

                    for (int i = 0; i < samples.Count; i++)
                    {
                        commands[i] = new RaycastCommand(physicsScene, samples[i].Origin, samples[i].Direction, query,
                            samples[i].Length);
                    }

                    RaycastCommand.ScheduleBatch(commands, results, 64, 1).Complete();

                    for (int i = 0; i < samples.Count; i++)
                    {
                        int face = samples[i].Face;
                        totalCounts[face]++;

                        if (results[i].collider != null)
                        {
                            continue;
                        }

                        var end = samples[i].Origin + samples[i].Direction * samples[i].Length;

                        if (openCounts[face] == 0)
                        {
                            openBounds[face] = new Bounds(samples[i].Origin, Vector3.zero);
                        }

                        openBounds[face].Encapsulate(samples[i].Origin);
                        openBounds[face].Encapsulate(end);
                        openCounts[face]++;
                    }
                }
                finally
                {
                    commands.Dispose();
                    results.Dispose();
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
            }

            // Сквозные места одной пары зон рядом друг с другом - один проход.
            var found = new List<PassageData>();
            var openFound = new List<int>();

            for (int i = 0; i < faces.Count; i++)
            {
                if (openCounts[i] < OpenSamplesMin)
                {
                    continue;
                }

                var a = zones[faces[i].ZoneA];
                var b = zones[faces[i].ZoneB];
                int index = found.FindIndex(p => p.A == a && p.B == b && Expanded(p.Opening, OpeningMergeDistance).Intersects(openBounds[i]));

                if (index >= 0)
                {
                    found[index].Opening.Encapsulate(openBounds[i]);
                    openFound[index] += openCounts[i];
                    continue;
                }

                found.Add(new PassageData { A = a, B = b, Opening = openBounds[i], Label = "сквозной проём" });
                openFound.Add(openCounts[i]);
            }

            for (int i = 0; i < found.Count; i++)
            {
                found[i].Source = $"сквозь стену или перекрытие прошли {openFound[i]} лучей";
                passages.Add(found[i]);
            }

            report.AppendLine($"Соседних граней зон {faces.Count}, лучей {samples.Count}, коллайдеров для лучей {colliderCount}: " +
                              $"сквозных проходов {found.Count}.");
        }

        private static bool TryGetFace(Bounds a, Bounds b, out Face face)
        {
            face = default;
            bool isFound = false;
            float bestGap = float.MinValue;

            for (int axis = 0; axis < 3; axis++)
            {
                int u = (axis + 1) % 3;
                int v = (axis + 2) % 3;
                float overlapU = Mathf.Min(a.max[u], b.max[u]) - Mathf.Max(a.min[u], b.min[u]);
                float overlapV = Mathf.Min(a.max[v], b.max[v]) - Mathf.Max(a.min[v], b.min[v]);

                if (overlapU < FaceOverlapMin || overlapV < FaceOverlapMin)
                {
                    continue;
                }

                float gapAB = b.min[axis] - a.max[axis];
                float gapBA = a.min[axis] - b.max[axis];
                float gap = Mathf.Max(gapAB, gapBA);
                float gapMax = axis == 1 ? SlabGapMax : WallGapMax;

                if (gap < GapMin || gap > gapMax || gap <= bestGap)
                {
                    continue;
                }

                bool isForward = gapAB >= gapBA;
                var min = Vector3.Max(a.min, b.min);
                var max = Vector3.Min(a.max, b.max);
                float plane = isForward ? (a.max[axis] + b.min[axis]) * 0.5f : (a.min[axis] + b.max[axis]) * 0.5f;
                min[axis] = plane;
                max[axis] = plane;
                face = new Face { Axis = axis, Plane = plane, Gap = gap, Direction = isForward ? 1f : -1f, Min = min, Max = max };
                bestGap = gap;
                isFound = true;
            }

            return isFound;
        }

        private static Bounds GetFaceRegion(Face face)
        {
            var size = face.Max - face.Min;
            size[face.Axis] = Mathf.Max(face.Gap, 0f) + RayReach * 2f + 0.1f;
            return new Bounds((face.Min + face.Max) * 0.5f, size);
        }

        private static void AddSamples(int faceIndex, Face face, List<Doorway> doorways, List<Sample> samples)
        {
            int u = (face.Axis + 1) % 3;
            int v = (face.Axis + 2) % 3;
            GetSampleRange(face, u, out float uMin, out float uMax);
            GetSampleRange(face, v, out float vMin, out float vMax);
            int countU = Mathf.Max(1, Mathf.FloorToInt((uMax - uMin) / SampleStep) + 1);
            int countV = Mathf.Max(1, Mathf.FloorToInt((vMax - vMin) / SampleStep) + 1);
            float half = Mathf.Max(face.Gap, 0f) * 0.5f + RayReach;
            var direction = Vector3.zero;
            direction[face.Axis] = face.Direction;
            var region = GetFaceRegion(face);
            region.Expand(2f);
            var nearDoorways = doorways.Where(d => region.Contains(d.Centre)).ToList();

            for (int iu = 0; iu < countU; iu++)
            {
                for (int iv = 0; iv < countV; iv++)
                {
                    var point = Vector3.zero;
                    point[face.Axis] = face.Plane;
                    point[u] = countU > 1 ? Mathf.Lerp(uMin, uMax, iu / (countU - 1f)) : (uMin + uMax) * 0.5f;
                    point[v] = countV > 1 ? Mathf.Lerp(vMin, vMax, iv / (countV - 1f)) : (vMin + vMax) * 0.5f;

                    if (face.Axis != 1 && IsInDoorway(point, nearDoorways))
                    {
                        continue;
                    }

                    samples.Add(new Sample
                    {
                        Face = faceIndex,
                        Origin = point - direction * half,
                        Direction = direction,
                        Length = half * 2f
                    });
                }
            }
        }

        private static void GetSampleRange(Face face, int axis, out float min, out float max)
        {
            bool isWallHeight = axis == 1 && face.Axis != 1;
            min = face.Min[axis] + (isWallHeight ? WallSampleBottom : SampleMargin);
            max = face.Max[axis] - (isWallHeight ? WallSampleTop : SampleMargin);

            if (max < min)
            {
                min = max = (face.Min[axis] + face.Max[axis]) * 0.5f;
            }
        }

        private static bool IsInDoorway(Vector3 point, List<Doorway> doorways)
        {
            foreach (var doorway in doorways)
            {
                var offset = point - doorway.Centre;

                if (Mathf.Abs(Vector3.Dot(offset, doorway.Normal)) <= DoorwayDepth
                    && Mathf.Abs(Vector3.Dot(offset, doorway.Right)) <= doorway.Width * 0.5f + DoorwayMargin
                    && offset.y >= -DoorwayMargin && offset.y <= doorway.Height + DoorwayMargin)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Коллайдеры по мешам уровня рядом с гранями между зонами - в сцене предпросмотра. Двигающиеся и исчезающие
        /// объекты (скрипт игры на них или над ними: двери, заражённые стены, предметы) не мешают лучам.
        /// </summary>
        private static int AddColliders(Transform root, List<Bounds> regions, Scene preview)
        {
            int count = 0;

            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (!renderer.enabled || HasGameScript(renderer.transform, root))
                {
                    continue;
                }

                var filter = renderer.GetComponent<MeshFilter>();
                var mesh = filter != null ? filter.sharedMesh : null;

                if (mesh == null)
                {
                    continue;
                }

                var bounds = renderer.bounds;

                if (!regions.Any(region => region.Intersects(bounds)))
                {
                    continue;
                }

                var copy = new GameObject(renderer.name);
                SceneManager.MoveGameObjectToScene(copy, preview);
                copy.transform.SetPositionAndRotation(renderer.transform.position, renderer.transform.rotation);
                copy.transform.localScale = renderer.transform.lossyScale;
                copy.AddComponent<MeshCollider>().sharedMesh = mesh;
                count++;
            }

            return count;
        }

        private static bool HasGameScript(Transform transform, Transform root)
        {
            for (var current = transform; current != null && current != root; current = current.parent)
            {
                foreach (var behaviour in current.GetComponents<MonoBehaviour>())
                {
                    if (behaviour != null && !IsEngineType(behaviour))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool IsEngineType(MonoBehaviour behaviour)
        {
            string assembly = behaviour.GetType().Assembly.GetName().Name;
            return assembly.StartsWith("Unity.") || assembly.StartsWith("UnityEngine.");
        }

        private static void WriteZones(LocationZonesController controller, List<ZoneData> zones, LocationZone[] oldZones)
        {
            var zonesRoot = GetFolder(controller.transform, ZonesFolder);
            var reused = new HashSet<LocationZone>();

            foreach (var data in zones)
            {
                if (data.IsManual)
                {
                    continue;
                }

                var zone = oldZones.FirstOrDefault(z => z != null && !z.IsManual && !reused.Contains(z)
                                                        && new HashSet<Renderer>(z.Geometry).SetEquals(data.Geometry));

                if (zone == null)
                {
                    var zoneObject = new GameObject(data.Name);
                    zoneObject.transform.SetParent(GetFolder(zonesRoot, GetFolderName(data.Floor)), false);
                    zone = zoneObject.AddComponent<LocationZone>();
                    Undo.RegisterCreatedObjectUndo(zoneObject, "Зона видимости");
                }
                else
                {
                    var folder = GetFolder(zonesRoot, GetFolderName(data.Floor));

                    if (zone.transform.parent != folder)
                    {
                        Undo.SetTransformParent(zone.transform, folder, "Зона видимости");
                    }

                    if (zone.name != data.Name)
                    {
                        Undo.RecordObject(zone.gameObject, "Зона видимости");
                        zone.name = data.Name;
                    }
                }

                reused.Add(zone);
                Undo.RecordObject(zone.transform, "Зона видимости");
                zone.transform.SetPositionAndRotation(GetLargestBoxCentre(data.Boxes), Quaternion.identity);
                zone.transform.localScale = Vector3.one;

                var serialized = new SerializedObject(zone);
                WriteList(serialized.FindProperty("m_Boxes"), data.Boxes, (property, box) => property.boundsValue = box);
                WriteList(serialized.FindProperty("m_Effects"), data.Effects.Distinct().ToList(),
                    (property, effect) => property.objectReferenceValue = effect);
                WriteList(serialized.FindProperty("m_Geometry"), data.Geometry,
                    (property, renderer) => property.objectReferenceValue = renderer);
                serialized.ApplyModifiedProperties();
                data.Zone = zone;
            }

            foreach (var zone in oldZones)
            {
                if (zone != null && !zone.IsManual && !reused.Contains(zone))
                {
                    Undo.DestroyObjectImmediate(zone.gameObject);
                }
            }

            RemoveEmptyFolders(zonesRoot);
        }

        private static void WritePassages(LocationZonesController controller, List<PassageData> passages)
        {
            var passagesRoot = GetFolder(controller.transform, PassagesFolder);

            foreach (var passage in controller.GetComponentsInChildren<LocationZonePassage>(true))
            {
                if (!passage.IsManual)
                {
                    Undo.DestroyObjectImmediate(passage.gameObject);
                }
            }

            foreach (var data in passages)
            {
                if (string.CompareOrdinal(data.A.Name, data.B.Name) > 0)
                {
                    (data.A, data.B) = (data.B, data.A);
                }
            }

            foreach (var data in passages.OrderBy(p => p.A.Name, System.StringComparer.Ordinal)
                         .ThenBy(p => p.B.Name, System.StringComparer.Ordinal)
                         .ThenBy(p => p.Label, System.StringComparer.Ordinal))
            {
                var passageObject = new GameObject($"{data.A.Name} - {data.B.Name} ({data.Label})");
                passageObject.transform.SetParent(GetFolder(passagesRoot, GetFolderName(data.A.Floor)), false);
                passageObject.transform.position = data.Opening.center;
                var passage = passageObject.AddComponent<LocationZonePassage>();
                var serialized = new SerializedObject(passage);
                serialized.FindProperty("m_ZoneA").objectReferenceValue = data.A.Zone;
                serialized.FindProperty("m_ZoneB").objectReferenceValue = data.B.Zone;
                serialized.FindProperty("m_Door").objectReferenceValue = data.Door;
                serialized.FindProperty("m_Portal").objectReferenceValue =
                    data.Door != null ? AddPortal(passageObject, data.Door, data.Opening) : null;
                serialized.FindProperty("m_Opening").boundsValue = data.Opening;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                Undo.RegisterCreatedObjectUndo(passageObject, "Проход между зонами");
            }

            RemoveEmptyFolders(passagesRoot);
        }

        private static OcclusionPortal AddPortal(GameObject passageObject, MonoBehaviour door, Bounds opening)
        {
            int along = GetWidthAxis(opening);
            int across = 2 - along;
            var min = opening.min - Vector3.up * PortalBottomMargin;
            var max = opening.max + Vector3.up * PortalTopMargin;
            min[along] -= PortalSideMargin;
            max[along] += PortalSideMargin;

            // Меши - вместе с выключенными (засов, накладка): они тоже часть двери.
            float middle = GetObjectBounds(door.transform, true).center[across];
            min[across] = middle - PortalThickness * 0.5f;
            max[across] = middle + PortalThickness * 0.5f;

            var volume = new Bounds();
            volume.SetMinMax(min, max);

            var portal = passageObject.AddComponent<OcclusionPortal>();
            var serialized = new SerializedObject(portal);
            serialized.FindProperty("m_Center").vector3Value = passageObject.transform.InverseTransformPoint(volume.center);
            serialized.FindProperty("m_Size").vector3Value = volume.size;
            serialized.FindProperty("m_Open").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return portal;
        }

        private static void WriteList<T>(SerializedProperty list, List<T> values, System.Action<SerializedProperty, T> write)
        {
            list.arraySize = values.Count;

            for (int i = 0; i < values.Count; i++)
            {
                write(list.GetArrayElementAtIndex(i), values[i]);
            }
        }

        private static Transform GetFolder(Transform parent, string name)
        {
            var folder = parent.Find(name);

            if (folder != null)
            {
                return folder;
            }

            var folderObject = new GameObject(name);
            folderObject.transform.SetParent(parent, false);
            Undo.RegisterCreatedObjectUndo(folderObject, "Папка зон");
            return folderObject.transform;
        }

        private static void RemoveEmptyFolders(Transform root)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                var child = root.GetChild(i);

                if (child.childCount == 0 && child.GetComponents<Component>().Length == 1)
                {
                    Undo.DestroyObjectImmediate(child.gameObject);
                }
            }
        }

        private static string GetFolderName(string floor)
        {
            return string.IsNullOrEmpty(floor) ? "Other" : floor;
        }

        private static Vector3 GetLargestBoxCentre(List<Bounds> boxes)
        {
            var centre = Vector3.zero;
            float biggest = -1f;

            foreach (var box in boxes)
            {
                float volume = box.size.x * box.size.y * box.size.z;

                if (volume > biggest)
                {
                    biggest = volume;
                    centre = box.center;
                }
            }

            return centre;
        }

        private static ZoneData FindZone(List<ZoneData> zones, Vector3 point)
        {
            foreach (var zone in zones)
            {
                if (zone.Contains(point))
                {
                    return zone;
                }
            }

            return null;
        }

        private static bool IsLinking(LocationZonePassage passage, LocationZone a, LocationZone b)
        {
            return (passage.ZoneA == a && passage.ZoneB == b) || (passage.ZoneA == b && passage.ZoneB == a);
        }

        private static bool IsZoneGeometry(string name, IReadOnlyList<string> patterns)
        {
            foreach (string pattern in patterns)
            {
                if (string.IsNullOrEmpty(pattern))
                {
                    continue;
                }

                if (pattern.EndsWith("*") ? name.StartsWith(pattern.Substring(0, pattern.Length - 1)) : name == pattern)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// "F4 W2 LivingRoom": этаж (Floor_4), квартира (Apartment_W2; комната прямо в этаже - квартира, внутри
        /// которой она стоит) и комната (Room_LivingRoom).
        /// </summary>
        private static string GetZoneName(Renderer renderer, Transform root)
        {
            var floor = FindAncestor(renderer.transform, root, "Floor_");
            var apartment = FindAncestor(renderer.transform, root, "Apartment_");
            bool isRoom = renderer.name.StartsWith("Room_");
            string apartmentName = apartment != null
                ? apartment.name.Substring("Apartment_".Length)
                : isRoom ? FindApartmentAround(floor, renderer.bounds.center) : null;
            string room = isRoom ? renderer.name.Substring("Room_".Length) : renderer.name;
            var parts = new List<string>();

            if (floor != null)
            {
                parts.Add(GetFloorName(renderer.transform, root));
            }

            if (!string.IsNullOrEmpty(apartmentName))
            {
                parts.Add(apartmentName);
            }

            parts.Add(room);
            return string.Join(" ", parts);
        }

        private static string GetFloorName(Transform transform, Transform root)
        {
            var floor = FindAncestor(transform, root, "Floor_");
            return floor != null ? "F" + floor.name.Substring("Floor_".Length) : string.Empty;
        }

        private static Transform FindAncestor(Transform transform, Transform root, string prefix)
        {
            for (var current = transform.parent; current != null && current != root; current = current.parent)
            {
                if (current.name.StartsWith(prefix))
                {
                    return current;
                }
            }

            return null;
        }

        /// <summary>
        /// Квартира этажа, в границах комнат которой (Room_...) стоит точка.
        /// </summary>
        private static string FindApartmentAround(Transform floor, Vector3 point)
        {
            if (floor == null)
            {
                return null;
            }

            string best = null;
            float bestArea = float.MaxValue;

            foreach (var child in floor.GetComponentsInChildren<Transform>(true))
            {
                if (!child.name.StartsWith("Apartment_"))
                {
                    continue;
                }

                var renderers = child.GetComponentsInChildren<MeshRenderer>(false).Where(r => r.name.StartsWith("Room_")).ToArray();

                if (renderers.Length == 0)
                {
                    continue;
                }

                var bounds = renderers[0].bounds;

                foreach (var renderer in renderers)
                {
                    bounds.Encapsulate(renderer.bounds);
                }

                float area = bounds.size.x * bounds.size.z;

                if (point.x >= bounds.min.x && point.x <= bounds.max.x && point.z >= bounds.min.z && point.z <= bounds.max.z
                    && area < bestArea)
                {
                    best = child.name.Substring("Apartment_".Length);
                    bestArea = area;
                }
            }

            return best;
        }

        private static List<Transform> CollectOpeningObjects(Transform root)
        {
            var result = new List<Transform>();

            foreach (var transform in root.GetComponentsInChildren<Transform>(false))
            {
                if (IsOpeningName(transform.name) && !HasOpeningAncestor(transform, root))
                {
                    result.Add(transform);
                }
            }

            return result;
        }

        /// <summary>
        /// Дыра (Hole_..., CeilingHole_..., Corridor_Hole), снесённая стена (WallRemoved_...), пролом (Breach), обвал
        /// (Collapse), трещина (Crack_...). Не группы (Holes) и не грибок у дыр (HoleFungus).
        /// </summary>
        private static bool IsOpeningName(string name)
        {
            return name.Contains("Hole_") || name.EndsWith("Hole") || name.StartsWith("WallRemoved") || name.Contains("Breach")
                   || name.Contains("Collapse") || name.StartsWith("Crack_");
        }

        private static bool HasOpeningAncestor(Transform transform, Transform root)
        {
            for (var current = transform.parent; current != null && current != root; current = current.parent)
            {
                if (IsOpeningName(current.name))
                {
                    return true;
                }
            }

            return false;
        }

        private static Bounds GetObjectBounds(Transform transform, bool includeInactive = false)
        {
            var renderers = transform.GetComponentsInChildren<Renderer>(includeInactive);

            if (renderers.Length == 0)
            {
                return new Bounds(transform.position, Vector3.one * 0.1f);
            }

            var bounds = renderers[0].bounds;

            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
            }

            return bounds;
        }

        private static Bounds GetLeafBounds(Transform hinge)
        {
            var collider = hinge.GetComponent<Collider>();

            if (collider != null && collider.enabled && collider.bounds.size.sqrMagnitude > 0f)
            {
                return collider.bounds;
            }

            var renderers = hinge.GetComponentsInChildren<Renderer>(false);

            if (renderers.Length == 0)
            {
                return new Bounds(hinge.position, Vector3.one * 0.1f);
            }

            var bounds = renderers[0].bounds;

            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
            }

            return bounds;
        }

        private static float GetOverlapVolume(Bounds a, Bounds b)
        {
            float x = Mathf.Min(a.max.x, b.max.x) - Mathf.Max(a.min.x, b.min.x);
            float y = Mathf.Min(a.max.y, b.max.y) - Mathf.Max(a.min.y, b.min.y);
            float z = Mathf.Min(a.max.z, b.max.z) - Mathf.Max(a.min.z, b.min.z);
            return x > 0f && y > 0f && z > 0f ? x * y * z : 0f;
        }

        private static Bounds Expanded(Bounds bounds, float amount)
        {
            bounds.Expand(amount * 2f);
            return bounds;
        }

        private static Vector3 Abs(Vector3 value)
        {
            return new Vector3(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));
        }

        private static string GetPath(Transform transform, Transform root)
        {
            var names = new List<string>();

            for (var current = transform; current != null && current != root; current = current.parent)
            {
                names.Add(current.name);
            }

            names.Reverse();
            return string.Join("/", names);
        }
    }
}
