using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using Game.Scripts.LocationFloors.External.Controllers;
using Game.Scripts.LocationFloors.External.View;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace Game.Scripts.LocationFloors.EditorTools
{
    /// <summary>
    /// Готовит сцену с LocationFloorsController к включению этажей по частям - при сборке билда и при загрузке сцены в
    /// Play. Меняется только обрабатываемая копия сцены: открытая в редакторе сцена остаётся как есть.
    ///  - Находит части этажей. Объект этажа, в котором больше Max Objects Per Part объектов, делится на дочерние, если
    ///    он пустая группа (только Transform) и его дочерние объекты можно включать и выключать: на них не ссылается ни
    ///    один скрипт сцены, на них самих нет скриптов игры (фоновые эффекты этажей, LocationFloorEffectView, не в
    ///    счёт - они только прячут свои частицы; ссылки зон видимости - LocationZonesController, LocationZone,
    ///    LocationZonePassage - тоже: они ничего не включают и не выключают) и эффектов, которые выключают сами себя.
    ///    Иначе он - одна часть.
    ///    Объект, внутри которого есть Kept Objects этажа, делится так же, даже если объектов в нём меньше: Kept Objects
    ///    становятся отдельными частями и включаются без остального. Не поделить - включается вся часть (пишется в консоль).
    ///  - Запоминает в контроллере части и их нижнюю и верхнюю точки.
    ///  - Собирает статические батчи сцены (Batching Static) тем же методом, что и Unity, пока части ещё включены: Unity
    ///    собирает их после этой обработки и только из включённых объектов - выключенные части остались бы без батчинга.
    ///  - Выключает части: локация загружается без этажей, нужные включит контроллер.
    /// Выключенные в сцене объекты не трогаются. В билде копия сцены обрабатывается до её загрузки, а в Play - уже после
    /// того, как объекты сцены включились (Awake): там части выключаются сразу после загрузки.
    /// </summary>
    public class LocationFloorsSceneProcessor : IProcessSceneWithReport
    {
        // Объекты, которые может включить и выключить кто-то ещё, и почему: на них ссылаются скрипты, на них есть скрипты игры.
        private readonly Dictionary<GameObject, string> m_LockedObjects = new();
        private readonly List<MonoBehaviour> m_Behaviours = new();
        private readonly List<string> m_Warnings = new();
        // Большие части, которые не удалось поделить, и почему - для строки в консоль.
        private readonly List<string> m_BigParts = new();
        // Kept Objects всех этажей контроллера и части, в которых они остались не одни (не удалось поделить), - для консоли.
        private readonly HashSet<Transform> m_KeptObjects = new();
        private readonly List<string> m_KeptInBigParts = new();

        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            var controllers = new List<LocationFloorsController>();

            foreach (var root in scene.GetRootGameObjects())
            {
                controllers.AddRange(root.GetComponentsInChildren<LocationFloorsController>(true));
            }

            if (controllers.Count == 0)
            {
                return;
            }

            var watch = Stopwatch.StartNew();
            CollectLockedObjects(scene);
            double scanMs = watch.Elapsed.TotalMilliseconds;
            var platform = report != null ? report.summary.platform : EditorUserBuildSettings.activeBuildTarget;
            bool isStaticBatching = PlayerSettings.GetStaticBatchingForPlatform(platform);

            foreach (var controller in controllers)
            {
                Prepare(controller, isStaticBatching, scanMs);
            }

            m_LockedObjects.Clear();
        }

        private void Prepare(LocationFloorsController controller, bool isStaticBatching, double scanMs)
        {
            var watch = Stopwatch.StartNew();
            var serializedController = new SerializedObject(controller);

            // Копия сцены уже обработана (так бывает только при проверке: обработанную сцену загрузили ещё раз).
            if (serializedController.FindProperty("m_IsPrepared").boolValue)
            {
                return;
            }

            var floors = serializedController.FindProperty("m_Floors");
            int maxObjects = Mathf.Max(1, serializedController.FindProperty("m_MaxObjectsPerPart").intValue);
            var roots = new List<GameObject>();
            var parts = new List<GameObject>();
            var summary = new StringBuilder();
            m_Warnings.Clear();
            m_BigParts.Clear();
            CollectKeptObjects(floors);

            for (int i = 0; i < floors.arraySize; i++)
            {
                var root = floors.GetArrayElementAtIndex(i).FindPropertyRelative("Root").objectReferenceValue as GameObject;

                if (root == null || !root.activeSelf)
                {
                    continue;
                }

                roots.Add(root);
                int before = parts.Count;
                CollectFloorParts(root, maxObjects, parts);
                summary.Append(summary.Length > 0 ? ", " : string.Empty).Append(root.name).Append(": ").Append(parts.Count - before);
            }

            // Высоты - до батчинга: он подменяет меши объектов общими.
            var partsProperty = serializedController.FindProperty("m_Parts");
            partsProperty.arraySize = parts.Count;

            for (int i = 0; i < parts.Count; i++)
            {
                GetHeights(parts[i].transform, out float minY, out float maxY);
                var element = partsProperty.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("Part").objectReferenceValue = parts[i];
                element.FindPropertyRelative("MinY").floatValue = minY;
                element.FindPropertyRelative("MaxY").floatValue = maxY;
            }

            double partsMs = watch.Elapsed.TotalMilliseconds;
            string batching = "статический батчинг выключен в Player Settings";

            if (isStaticBatching)
            {
                int batchedCount = CombineStaticBatches(controller.gameObject.scene, roots, out int staticCount, out string method);
                batching = $"в статических батчах {batchedCount} из {staticCount} объектов этажей с Batching Static ({method})";
            }

            double batchingMs = watch.Elapsed.TotalMilliseconds - partsMs;

            serializedController.FindProperty("m_IsPrepared").boolValue = true;
            serializedController.ApplyModifiedPropertiesWithoutUndo();

            foreach (var part in parts)
            {
                part.SetActive(false);
            }

            double totalMs = watch.Elapsed.TotalMilliseconds;

            if (serializedController.FindProperty("m_LogSwitches").boolValue)
            {
                Debug.Log($"[LocationFloors] Сцена '{controller.gameObject.scene.name}' подготовлена: частей этажей " +
                          $"{parts.Count} ({summary}), все выключены до включения контроллером; {batching}. Время: поиск " +
                          $"ссылок {scanMs:F0} мс, части {partsMs:F0} мс, батчи {batchingMs:F0} мс, выключение " +
                          $"{totalMs - partsMs - batchingMs:F0} мс" +
                          (m_BigParts.Count > 0 ? $". Не поделены (больше {maxObjects} объектов): {string.Join("; ", m_BigParts)}" : string.Empty) +
                          (m_KeptInBigParts.Count > 0 ? $". Kept Objects внутри частей, которые не поделить, - включаются " +
                                                        $"целиком: {string.Join("; ", m_KeptInBigParts)}" : string.Empty),
                    controller);
            }

            foreach (string warning in m_Warnings)
            {
                Debug.LogWarning($"[LocationFloors] {warning}", controller);
            }

            m_KeptObjects.Clear();
            m_KeptInBigParts.Clear();
        }

        /// <summary>
        /// Kept Objects всех этажей контроллера: объекты, внутри которых они, делятся на части, пока это возможно.
        /// </summary>
        private void CollectKeptObjects(SerializedProperty floors)
        {
            m_KeptObjects.Clear();
            m_KeptInBigParts.Clear();

            for (int i = 0; i < floors.arraySize; i++)
            {
                var keptObjects = floors.GetArrayElementAtIndex(i).FindPropertyRelative("KeptObjects");

                for (int j = 0; j < keptObjects.arraySize; j++)
                {
                    if (keptObjects.GetArrayElementAtIndex(j).objectReferenceValue is GameObject kept)
                    {
                        m_KeptObjects.Add(kept.transform);
                    }
                }
            }
        }

        private void CollectFloorParts(GameObject root, int maxObjects, List<GameObject> parts)
        {
            if (!CanSplit(root.transform, out string reason))
            {
                m_Warnings.Add($"этаж '{root.name}' включается целиком, за один кадр: {reason}");
                parts.Add(root);

                if (HasKeptObjectInside(root.transform))
                {
                    m_KeptInBigParts.Add($"весь этаж {root.name}: {reason}");
                }

                return;
            }

            Split(root.transform, maxObjects, parts);
        }

        private void Split(Transform group, int maxObjects, List<GameObject> parts)
        {
            foreach (Transform child in group)
            {
                // Выключенное в сцене не трогаем: его никто не включает (иначе группу не стали бы делить).
                if (!child.gameObject.activeSelf)
                {
                    continue;
                }

                int count = CountObjects(child);
                bool hasKeptInside = HasKeptObjectInside(child);

                if (count <= maxObjects && !hasKeptInside)
                {
                    parts.Add(child.gameObject);
                }
                else if (CanSplit(child, out string reason))
                {
                    Split(child, maxObjects, parts);
                }
                else
                {
                    parts.Add(child.gameObject);

                    if (count > maxObjects)
                    {
                        m_BigParts.Add($"{child.name} ({count}): {reason}");
                    }

                    if (hasKeptInside)
                    {
                        m_KeptInBigParts.Add($"{GetKeptNamesInside(child)} - в '{child.name}' ({count} объектов): {reason}");
                    }
                }
            }
        }

        /// <summary>
        /// Внутри объекта (не он сам) есть Kept Objects какого-нибудь этажа.
        /// </summary>
        private bool HasKeptObjectInside(Transform group)
        {
            foreach (var kept in m_KeptObjects)
            {
                if (kept != group && kept.IsChildOf(group))
                {
                    return true;
                }
            }

            return false;
        }

        private string GetKeptNamesInside(Transform group)
        {
            var names = new List<string>();

            foreach (var kept in m_KeptObjects)
            {
                if (kept != group && kept.IsChildOf(group))
                {
                    names.Add($"'{kept.name}'");
                }
            }

            return string.Join(", ", names);
        }

        /// <summary>
        /// Группу можно не включать самой, а включать её дочерние объекты по отдельности: на ней ничего нет, кроме
        /// Transform, а дочерние объекты больше никто не включает и не выключает.
        /// </summary>
        private bool CanSplit(Transform group, out string reason)
        {
            if (group.GetComponents<Component>().Length > 1)
            {
                reason = $"на '{group.name}' есть компоненты";
                return false;
            }

            foreach (Transform child in group)
            {
                if (m_LockedObjects.TryGetValue(child.gameObject, out string lockReason))
                {
                    reason = $"'{child.name}' может включить или выключить кто-то ещё ({lockReason})";
                    return false;
                }
            }

            reason = null;
            return true;
        }

        /// <summary>
        /// Статические батчи сцены (объекты с флагом Batching Static) - пока части этажей ещё включены: Unity собирает
        /// батчи после этой обработки и только из включённых объектов. Возвращает, сколько объектов этажей в батчах.
        /// </summary>
        private static int CombineStaticBatches(Scene scene, List<GameObject> roots, out int staticCount, out string method)
        {
            var renderers = new List<MeshRenderer>();

            foreach (var root in roots)
            {
                foreach (var meshRenderer in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (GameObjectUtility.AreStaticEditorFlagsSet(meshRenderer.gameObject, StaticEditorFlags.BatchingStatic))
                    {
                        renderers.Add(meshRenderer);
                    }
                }
            }

            staticCount = renderers.Count;

            // Тем же методом, которым Unity собирает батчи сцены сама (он внутренний - через reflection). Нет его (другая
            // версия Unity) - открытый StaticBatchingUtility.Combine, но он берёт только меши с Read/Write.
            var combineScene = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.StaticBatchingEditorHelper")?.GetMethod(
                "CombineAllStaticMeshesForScenePostProcessing", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

            if (combineScene != null)
            {
                method = "как это делает Unity";
                combineScene.Invoke(null, new object[] { GetSceneHash(scene), scene });
            }
            else
            {
                method = "StaticBatchingUtility.Combine, только меши с Read/Write";
                var objects = new List<GameObject>();

                foreach (var meshRenderer in renderers)
                {
                    if (meshRenderer.enabled && !meshRenderer.isPartOfStaticBatch)
                    {
                        objects.Add(meshRenderer.gameObject);
                    }
                }

                if (objects.Count > 0)
                {
                    StaticBatchingUtility.Combine(objects.ToArray(), null);
                }
            }

            int batchedCount = 0;

            foreach (var meshRenderer in renderers)
            {
                if (meshRenderer.isPartOfStaticBatch)
                {
                    batchedCount++;
                }
            }

            return batchedCount;
        }

        private static ulong GetSceneHash(Scene scene)
        {
            // FNV-1a по пути сцены: у одной сцены всегда одно число.
            ulong hash = 14695981039346656037UL;

            foreach (char symbol in scene.path)
            {
                hash = (hash ^ symbol) * 1099511628211UL;
            }

            return hash;
        }

        private void CollectLockedObjects(Scene scene)
        {
            m_LockedObjects.Clear();

            foreach (var root in scene.GetRootGameObjects())
            {
                root.GetComponentsInChildren(true, m_Behaviours);

                foreach (var behaviour in m_Behaviours)
                {
                    // Ссылки контроллера этажей - его настройки (этажи, Kept Objects): их включает он сам, по частям.
                    // Фоновый эффект этажа объекты не включает и не выключает - только прячет свои частицы. Зоны
                    // видимости ссылаются на оболочки комнат, двери и эффекты, но тоже ничего не включают.
                    if (behaviour == null || IsEngineType(behaviour) || behaviour is LocationFloorsController
                        || behaviour is LocationFloorEffectView || behaviour is LocationZonesController
                        || behaviour is LocationZone || behaviour is LocationZonePassage)
                    {
                        continue;
                    }

                    m_LockedObjects.TryAdd(behaviour.gameObject, $"на нём {behaviour.GetType().Name}");
                    CollectReferences(behaviour);
                }

                // Эффект, который по окончании выключает или удаляет свой объект.
                foreach (var particles in root.GetComponentsInChildren<ParticleSystem>(true))
                {
                    if (particles.main.stopAction != ParticleSystemStopAction.None)
                    {
                        m_LockedObjects.TryAdd(particles.gameObject, "эффект выключает себя сам (Stop Action)");
                    }
                }
            }

            m_Behaviours.Clear();
        }

        private void CollectReferences(MonoBehaviour behaviour)
        {
            var serializedObject = new SerializedObject(behaviour);
            var property = serializedObject.GetIterator();
            bool isEnterChildren = true;

            while (property.Next(isEnterChildren))
            {
                isEnterChildren = property.propertyType == SerializedPropertyType.Generic
                                  || property.propertyType == SerializedPropertyType.ManagedReference;

                if (property.propertyType != SerializedPropertyType.ObjectReference)
                {
                    continue;
                }

                var target = property.objectReferenceValue;
                var targetObject = target as GameObject;

                if (targetObject == null && target is Component component)
                {
                    targetObject = component.gameObject;
                }

                if (targetObject != null && targetObject != behaviour.gameObject)
                {
                    m_LockedObjects.TryAdd(targetObject, $"на него ссылается {behaviour.GetType().Name} на '{behaviour.name}'");
                }
            }
        }

        /// <summary>
        /// Компоненты Unity и её пакетов (NavMeshModifier, декали, ProBuilder) сами объекты не включают и не выключают.
        /// </summary>
        private static bool IsEngineType(MonoBehaviour behaviour)
        {
            string assembly = behaviour.GetType().Assembly.GetName().Name;
            return assembly.StartsWith("Unity.") || assembly.StartsWith("UnityEngine.");
        }

        private static int CountObjects(Transform group)
        {
            int count = 1;

            foreach (Transform child in group)
            {
                count += CountObjects(child);
            }

            return count;
        }

        /// <summary>
        /// Нижняя и верхняя точки объекта вместе со всеми дочерними, выключенными тоже: позиция самой части, меши, а у
        /// объектов без меша (группы, свет, эффекты, декали) - их позиции. Позиция дочернего объекта с мешем не
        /// считается: у осколков и обломков она бывает на несколько этажей выше или ниже самого меша.
        /// </summary>
        private static void GetHeights(Transform part, out float minY, out float maxY)
        {
            minY = part.position.y;
            maxY = part.position.y;

            foreach (var target in part.GetComponentsInChildren<Transform>(true))
            {
                Mesh mesh = null;

                if (target.TryGetComponent(out MeshFilter filter))
                {
                    mesh = filter.sharedMesh;
                }
                else if (target.TryGetComponent(out SkinnedMeshRenderer skinned))
                {
                    mesh = skinned.sharedMesh;
                }

                if (mesh == null)
                {
                    float y = target.position.y;
                    minY = Mathf.Min(minY, y);
                    maxY = Mathf.Max(maxY, y);
                    continue;
                }

                var bounds = mesh.bounds;
                var matrix = target.localToWorldMatrix;

                for (int corner = 0; corner < 8; corner++)
                {
                    var local = new Vector3(
                        (corner & 1) == 0 ? bounds.min.x : bounds.max.x,
                        (corner & 2) == 0 ? bounds.min.y : bounds.max.y,
                        (corner & 4) == 0 ? bounds.min.z : bounds.max.z);
                    float cornerY = matrix.MultiplyPoint3x4(local).y;
                    minY = Mathf.Min(minY, cornerY);
                    maxY = Mathf.Max(maxY, cornerY);
                }
            }
        }
    }
}
