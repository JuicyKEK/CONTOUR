using System;
using System.Collections.Generic;
using System.Linq;
using Game.Scripts.SpaceWarp.Data;
using Game.Scripts.SpaceWarp.EditorTools;
using Game.Scripts.SpaceWarp.View;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.TestScenes.SpaceWarp.EditorTools
{
    /// <summary>
    /// Собирает пробную сцену искажения пространства. Повторный запуск собирает её заново: правки, сделанные в самой сцене, пропадут.
    /// Другие открытые сцены не трогает и не закрывает. Модели и материалы берёт из проекта, исходные ассеты не меняет.
    /// </summary>
    public static class SpaceWarpSceneBuilder
    {
        private const string MenuPath = "Tools/CONTOUR/Space Warp/Собрать пробную сцену";
        private const string TrialFolder = "Assets/Game/TestScenes/SpaceWarp/";
        private const string ScenePath = TrialFolder + "SpaceWarp.unity";
        private const string MeshesPath = TrialFolder + "SpaceWarp_Meshes.asset";
        private const string ShaderPath = "Assets/Game/Shaders/SpaceWarp/SpaceWarpLit.shader";
        private const string HousingFolder = "Assets/Game/Prefabs/LocationProbs/HousingComplex/";
        private const string TenementFolder = HousingFolder + "Tenement/Props/";
        private const string InteriorFolder = "Assets/Models/Probs/soviet-interior-props-residential-commercial/source/sketch/Meshes_fbx/";
        private const string MonstersFolder = "Assets/Models/Horror/Monsters/";

        /// <summary>Материалы коридора жилого комплекса: панель, штукатурка, пол, потолок.</summary>
        private static readonly string[] s_CorridorMaterials =
        {
            "Assets/Game/Materials/Stairwell/Stairwell_WallPaint.mat",
            "Assets/Models/BigProbs/abandoned-building-modular-environment-kit/source/Modular_asset/Modular_asset/MaterialWallUp.mat",
            "Assets/Build01/TiledMaterials&Textures/Material/Tiled/Plitka03_PBR_Final.mat",
            "Assets/Game/Materials/HousingComplex/Housing_Whitewash.mat"
        };

        private static readonly string[] s_Profiles =
        {
            TrialFolder + "Profiles/SpaceWarp_1_Straight.asset",
            TrialFolder + "Profiles/SpaceWarp_2_Breath.asset",
            TrialFolder + "Profiles/SpaceWarp_3_Spiral.asset",
            TrialFolder + "Profiles/SpaceWarp_4_Strong.asset"
        };

        private static readonly Vector3 s_Size = new(2.2f, 2.8f, 30f);
        private static readonly float[] s_WestDoors = { 4f, 10f, 16f, 22f };
        private static readonly float[] s_EastDoors = { 7f, 13f, 19f, 25f };
        private static readonly float[] s_LitLamps = { 3f, 8.4f, 13.8f, 19.2f };
        /// <summary>Перегоревшая лампа: дальний конец коридора уходит в темноту.</summary>
        private static readonly float[] s_DeadLamps = { 24.6f };

        private const float PanelHeight = 1.2f;
        private const float MaxEdge = 0.2f;
        /// <summary>Рама двери 1,32 на 2,65 м закрывает края проёма.</summary>
        private static readonly Vector2 s_DoorOpening = new(1.24f, 2.6f);
        /// <summary>Середина двери за стеной: рама выступает из стены на сантиметр, как в жилом комплексе.</summary>
        private const float DoorDepth = 0.076f;
        private const float LampDrop = 0.56f;
        private static readonly Color s_LampColor = new(1f, 0.84f, 0.62f);

        [MenuItem(MenuPath)]
        private static void BuildFromMenu()
        {
            Debug.Log("[SpaceWarp] " + Build());

            if (!Application.isPlaying && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
        }

        [MenuItem(MenuPath, true)]
        private static bool CanBuildFromMenu()
        {
            return !Application.isPlaying;
        }

        /// <summary>Собрать сцену и сохранить. Возвращает строку с итогом.</summary>
        public static string Build()
        {
            if (Application.isPlaying)
            {
                return "сцена не собрана: сначала остановите Play";
            }

            // Всё, что нужно, загружается до первой правки: если чего-то нет, старая сцена остаётся целой.
            var shader = Load<Shader>(ShaderPath);
            var materials = s_CorridorMaterials.Select(Load<Material>).ToArray();
            var profiles = s_Profiles.Select(Load<SpaceWarpProfile>).ToArray();

            var active = SceneManager.GetActiveScene();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool wasOpen = scene.isLoaded;

            if (!wasOpen)
            {
                scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null
                    ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive)
                    : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            }

            SceneManager.SetActiveScene(scene);

            try
            {
                foreach (var root in scene.GetRootGameObjects())
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }

                var meshes = new SubdividedMeshes(MeshesPath, MaxEdge);
                SetEnvironment();
                var zone = CreateZone(profiles[0]);
                var world = CreateWorld(shader, materials, meshes);
                var walkers = CreateMonsters(world);
                CreateColliders();
                var player = CreatePlayer(zone, profiles, CreateHint());
                CreateCapture(player, walkers);

                meshes.SaveAsset();

                if (!EditorSceneManager.SaveScene(scene, ScenePath))
                {
                    return "сцена собрана, но не сохранилась: " + ScenePath;
                }

                return $"собрано: {ScenePath}, раздробленных сеток {meshes.MeshCount}, вершин в них {meshes.VertexCount}";
            }
            finally
            {
                if (!wasOpen)
                {
                    if (active.IsValid() && active.isLoaded)
                    {
                        SceneManager.SetActiveScene(active);
                    }

                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        /// <summary>
        /// Туман и отражения - как в игре. Окружающий свет в жилом комплексе чёрный, а отскок ламп запечён в карты света;
        /// здесь запекания нет, вместо отскока - слабый ровный свет.
        /// </summary>
        private static void SetEnvironment()
        {
            RenderSettings.skybox = null;
            RenderSettings.sun = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.1f, 0.09f, 0.08f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = null;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.02f, 0.026f, 0.032f);
            RenderSettings.fogDensity = 0.04f;
        }

        private static SpaceWarpZone CreateZone(SpaceWarpProfile profile)
        {
            var zone = new GameObject("SpaceWarpZone").AddComponent<SpaceWarpZone>();
            Set(zone, "m_Profile", profile);

            return zone;
        }

        private static Transform CreateWorld(Shader shader, Material[] materials, SubdividedMeshes meshes)
        {
            var world = new GameObject("World").transform;
            Set(world.gameObject.AddComponent<SpaceWarpMaterials>(), "m_Shader", shader);

            var corridor = new GameObject("Corridor");
            corridor.transform.SetParent(world);
            var surface = SpaceWarpCorridorSurface.Build(s_Size, PanelHeight, s_DoorOpening, s_WestDoors, s_EastDoors);
            corridor.AddComponent<MeshFilter>().sharedMesh = meshes.Add("SpaceWarp_Corridor", surface);
            corridor.AddComponent<MeshRenderer>().sharedMaterials = materials;

            CreateDoors(CreateGroup("Doors", world), meshes);
            CreateLamps(CreateGroup("Lamps", world), meshes);
            CreateProps(CreateGroup("Props", world), meshes);

            return world;
        }

        private static void CreateDoors(Transform parent, SubdividedMeshes meshes)
        {
            foreach (bool isWest in new[] { true, false })
            {
                foreach (float z in isWest ? s_WestDoors : s_EastDoors)
                {
                    var door = CreateLook(HousingFolder + "HousingDoor.prefab", parent, meshes);
                    door.transform.SetPositionAndRotation(
                        new Vector3((s_Size.x * 0.5f + DoorDepth) * (isWest ? -1f : 1f), 0f, z), GetWallRotation(isWest));
                }
            }
        }

        private static void CreateLamps(Transform parent, SubdividedMeshes meshes)
        {
            foreach (float z in s_LitLamps.Concat(s_DeadLamps))
            {
                var lamp = CreateLook(InteriorFolder + "Lamp02.fbx", parent, meshes);
                lamp.transform.position = new Vector3(0f, s_Size.y - LampDrop, z);

                if (s_DeadLamps.Contains(z))
                {
                    continue;
                }

                // Свет стоит внутри колбы, тень от неё закрыла бы его целиком.
                foreach (var renderer in lamp.GetComponentsInChildren<Renderer>())
                {
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                }

                var position = lamp.transform.position + Vector3.up * 0.054f;
                // Пара источников, как у ламп жилого комплекса: точечный на потолок и стены и широкий вниз с тенями.
                CreateLight("Light", parent, position, LightType.Point, 5.5f, 1f, s_LampColor);
                var down = CreateLight("Light_Down", parent, position, LightType.Spot, 9.08f, 1f, s_LampColor);
                down.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
                down.spotAngle = 179f;
                down.innerSpotAngle = 112.87f;
                down.shadows = LightShadows.Soft;
            }
        }

        private static void CreateProps(Transform parent, SubdividedMeshes meshes)
        {
            // Поворот приводит предмет лицом к -z, дальше его разворачивает стена.
            PlaceAtWall(InteriorFolder + "Closet01.fbx", 180f, true, 0.75f, 0f, parent, meshes, true);
            PlaceAtWall(TenementFolder + "Noticeboard.prefab", 0f, true, 2.4f, 1.2f, parent, meshes);
            PlaceAtWall(TenementFolder + "Mailboxes_5.prefab", 0f, true, 6.4f, 1.15f, parent, meshes);
            PlaceAtWall(TenementFolder + "FireNotice.prefab", 0f, true, 8.6f, 1.5f, parent, meshes);
            PlaceAtWall(TenementFolder + "Cable.prefab", 0f, true, 13f, 2.1f, parent, meshes);
            PlaceAtWall(InteriorFolder + "Radiator02.fbx", -90f, true, 13.2f, 0.1f, parent, meshes);
            PlaceAtWall(InteriorFolder + "Closet01.fbx", 180f, true, 20.4f, 0f, parent, meshes, true);

            PlaceAtWall(InteriorFolder + "Radiator02.fbx", -90f, false, 2.6f, 0.1f, parent, meshes);
            PlaceAtWall(InteriorFolder + "Chair05.fbx", 180f, false, 5.2f, 0f, parent, meshes, true);
            PlaceAtWall(TenementFolder + "Cable.prefab", 0f, false, 10f, 2.1f, parent, meshes);
            PlaceAtWall(TenementFolder + "Mailboxes_5.prefab", 0f, false, 10f, 1.15f, parent, meshes);
            PlaceAtWall(TenementFolder + "Noticeboard.prefab", 0f, false, 16f, 1.2f, parent, meshes);
            PlaceAtWall(InteriorFolder + "Chair05.fbx", 165f, false, 21f, 0f, parent, meshes, true);
            PlaceAtWall(InteriorFolder + "Radiator02.fbx", -90f, false, 27.5f, 0.1f, parent, meshes);
        }

        private static SpaceWarpWalker[] CreateMonsters(Transform world)
        {
            var parent = CreateGroup("Monsters", world);

            return new[]
            {
                CreateMonster("Faceless", "Walk", 0.75f, new Vector3(-0.35f, 0f, 18.9f), new Vector3(-0.35f, 0f, 8f), parent),
                CreateMonster("ChestFaceGuard", "Idle", 0f, new Vector3(0.25f, 0f, 22.8f), new Vector3(0.25f, 0f, 0f), parent)
            };
        }

        private static SpaceWarpWalker CreateMonster(string name, string clipName, float speed, Vector3 from, Vector3 to, Transform parent)
        {
            string folder = $"{MonstersFolder}{name}/Rigged/{name}";
            var clip = AssetDatabase.LoadAllAssetsAtPath(folder + "_Rigged.fbx")
                .OfType<AnimationClip>()
                .FirstOrDefault(item => item.name == clipName || item.name.EndsWith("|" + clipName, StringComparison.Ordinal));

            if (clip == null)
            {
                throw new InvalidOperationException($"нет клипа {clipName} в {folder}_Rigged.fbx");
            }

            var walker = new GameObject("Monster_" + name).AddComponent<SpaceWarpWalker>();
            walker.transform.SetParent(parent);
            walker.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
            Set(walker, "m_ModelPrefab", Load<GameObject>(folder + ".prefab"));
            Set(walker, "m_Clip", clip);
            Set(walker, "m_Speed", speed);
            Set(walker, "m_From", from);
            Set(walker, "m_To", to);

            return walker;
        }

        private static void CreateColliders()
        {
            var parent = new GameObject("Colliders").transform;
            const float thickness = 0.5f;
            var middle = s_Size * 0.5f;
            var side = new Vector3(thickness, s_Size.y, s_Size.z + thickness * 2f);
            var end = new Vector3(s_Size.x, s_Size.y, thickness);
            var flat = new Vector3(s_Size.x, thickness, s_Size.z);

            CreateCollider("Floor", parent, new Vector3(0f, -thickness * 0.5f, middle.z), flat);
            CreateCollider("Ceiling", parent, new Vector3(0f, s_Size.y + thickness * 0.5f, middle.z), flat);
            CreateCollider("Wall_West", parent, new Vector3(-middle.x - thickness * 0.5f, middle.y, middle.z), side);
            CreateCollider("Wall_East", parent, new Vector3(middle.x + thickness * 0.5f, middle.y, middle.z), side);
            CreateCollider("End_Near", parent, new Vector3(0f, middle.y, -thickness * 0.5f), end);
            CreateCollider("End_Far", parent, new Vector3(0f, middle.y, s_Size.z + thickness * 0.5f), end);
        }

        /// <summary>Размеры тела, камера и фонарь - числа из Player.prefab и Latern.prefab.</summary>
        private static SpaceWarpTrialPlayer CreatePlayer(SpaceWarpZone zone, SpaceWarpProfile[] profiles, GameObject hint)
        {
            var root = new GameObject("TrialPlayer") { tag = "Player" };
            root.transform.position = new Vector3(0.35f, 0f, 1.2f);
            var controller = root.AddComponent<CharacterController>();
            controller.height = 1.7f;
            controller.radius = 0.3f;
            controller.center = new Vector3(0f, 0.85f, 0f);
            controller.stepOffset = 0.3f;
            controller.skinWidth = 0.08f;

            var camera = new GameObject("Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            camera.transform.SetParent(root.transform, false);
            camera.transform.localPosition = new Vector3(0f, 1.55f, 0f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.fieldOfView = 60f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 1000f;
            camera.allowHDR = true;
            camera.gameObject.AddComponent<AudioListener>();
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;

            var flashlight = CreateLight("Flashlight", camera.transform, Vector3.zero, LightType.Spot, 10f, 15f, Color.white);
            flashlight.transform.SetLocalPositionAndRotation(new Vector3(0.2f, -0.2f, 0.2f), Quaternion.identity);
            flashlight.spotAngle = 61.116f;
            flashlight.innerSpotAngle = 39.813f;
            flashlight.enabled = false;

            var player = root.AddComponent<SpaceWarpTrialPlayer>();
            Set(player, "m_Zone", zone);
            Set(player, "m_Camera", camera);
            Set(player, "m_Flashlight", flashlight);
            Set(player, "m_Hint", hint);
            Set(player, "m_Profiles", profiles);

            return player;
        }

        private static GameObject CreateHint()
        {
            var canvas = new GameObject("Hint").AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            var text = new GameObject("Text").AddComponent<Text>();
            text.transform.SetParent(canvas.transform, false);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 26;
            text.lineSpacing = 1.15f;
            text.color = new Color(0.85f, 0.85f, 0.8f, 0.9f);
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.text = "1 - прямой коридор\n2 - лёгкое дыхание\n3 - спираль\n4 - сильное искажение\n\n"
                + "WASD и мышь - идти и смотреть\nShift - бег\nF - фонарь\nF1 - спрятать подсказку\nEsc - отпустить мышь";
            text.gameObject.AddComponent<Shadow>();

            var rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(24f, -20f);
            rect.sizeDelta = new Vector2(600f, 400f);

            return canvas.gameObject;
        }

        private static void CreateCapture(SpaceWarpTrialPlayer player, SpaceWarpWalker[] walkers)
        {
            var capture = new GameObject("Capture").AddComponent<SpaceWarpCapture>();
            Set(capture, "m_Player", player);
            Set(capture, "m_Walkers", walkers);
        }

        private static Transform CreateGroup(string name, Transform parent)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent);

            return group;
        }

        /// <summary>У дверей, почтовых ящиков и щитов жилого комплекса спина на z = 0, лицо к -z.</summary>
        private static Quaternion GetWallRotation(bool isWest)
        {
            return Quaternion.Euler(0f, isWest ? -90f : 90f, 0f);
        }

        /// <summary>Прислонить предмет спиной к стене; bottom - высота его нижнего края над полом.</summary>
        private static void PlaceAtWall(
            string path, float turn, bool isWest, float z, float bottom, Transform parent, SubdividedMeshes meshes, bool isSolid = false)
        {
            var item = CreateLook(path, parent, meshes, GetWallRotation(isWest) * Quaternion.Euler(0f, turn, 0f));
            var bounds = GetBounds(item);
            const float gap = 0.005f;
            float side = s_Size.x * 0.5f - gap;

            item.transform.position += new Vector3(
                isWest ? -side - bounds.min.x : side - bounds.max.x, bottom - bounds.min.y, z - bounds.center.z);

            if (isSolid)
            {
                bounds = GetBounds(item);
                CreateCollider("Collider_" + item.name, parent, bounds.center, bounds.size);
            }
        }

        private static Bounds GetBounds(GameObject item)
        {
            var renderers = item.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;

            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
            }

            return bounds;
        }

        private static GameObject CreateLook(string path, Transform parent, SubdividedMeshes meshes)
        {
            return CreateLook(path, parent, meshes, Quaternion.identity);
        }

        /// <summary>Копия предмета проекта, от которой оставлен только вид, с раздробленными сетками.</summary>
        private static GameObject CreateLook(string path, Transform parent, SubdividedMeshes meshes, Quaternion rotation)
        {
            var prefab = Load<GameObject>(path);
            var item = UnityEngine.Object.Instantiate(prefab, Vector3.zero, rotation * prefab.transform.rotation, parent);
            item.name = prefab.name;
            RemoveBehaviour(item);

            foreach (var child in item.GetComponentsInChildren<Transform>(true))
            {
                GameObjectUtility.SetStaticEditorFlags(child.gameObject, 0);
            }

            meshes.Replace(item);

            return item;
        }

        private static void RemoveBehaviour(GameObject item)
        {
            // С конца и в несколько проходов: одни компоненты требуют другие и держат их, пока не удалены сами.
            for (int pass = 0; pass < 4; pass++)
            {
                foreach (var component in item.GetComponentsInChildren<Component>(true).Reverse())
                {
                    if (component != null && component is not (Transform or MeshFilter or Renderer) && !IsRequired(component))
                    {
                        UnityEngine.Object.DestroyImmediate(component);
                    }
                }
            }
        }

        private static bool IsRequired(Component component)
        {
            var type = component.GetType();

            foreach (var other in component.GetComponents<Component>())
            {
                if (other == null || other == component)
                {
                    continue;
                }

                foreach (RequireComponent require in other.GetType().GetCustomAttributes(typeof(RequireComponent), true))
                {
                    if (IsType(require.m_Type0, type) || IsType(require.m_Type1, type) || IsType(require.m_Type2, type))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool IsType(Type required, Type type)
        {
            return required != null && required.IsAssignableFrom(type);
        }

        private static Light CreateLight(string name, Transform parent, Vector3 position, LightType type, float range, float intensity, Color color)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.position = position;
            light.type = type;
            light.range = range;
            light.intensity = intensity;
            light.color = color;
            light.shadows = LightShadows.None;
            light.lightmapBakeType = LightmapBakeType.Realtime;
            light.GetUniversalAdditionalLightData();

            return light;
        }

        private static void CreateCollider(string name, Transform parent, Vector3 center, Vector3 size)
        {
            var collider = new GameObject(name).AddComponent<BoxCollider>();
            collider.transform.SetParent(parent);
            collider.transform.position = center;
            collider.size = size;
        }

        private static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);

            return asset != null ? asset : throw new InvalidOperationException($"нет ассета {typeof(T).Name}: {path}");
        }

        private static void Set(Component component, string field, object value)
        {
            var target = new SerializedObject(component);
            var property = target.FindProperty(field) ?? throw new InvalidOperationException($"нет поля {field} у {component.GetType().Name}");

            if (value is IReadOnlyList<UnityEngine.Object> items)
            {
                property.arraySize = items.Count;

                for (int i = 0; i < items.Count; i++)
                {
                    property.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
                }
            }
            else
            {
                property.boxedValue = value;
            }

            target.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
