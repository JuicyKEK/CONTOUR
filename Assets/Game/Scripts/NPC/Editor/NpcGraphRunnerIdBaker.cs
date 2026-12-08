using System;
using System.Collections.Generic;
using Game.Scripts.NPC.Runtime.Controllers;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Scripts.NPC.Editor
{
    /// <summary>
    /// Проставляет ключи ботам с графом (NpcGraphRunner, поле m_StateId) при каждом сохранении сцены - как
    /// LocationStateIdBaker объектам локации: тем, у кого ключа нет (новый бот, новый экземпляр префаба), и тем, у кого
    /// ключ совпал с другим ботом сцены (копия через Ctrl+D). По ключу граф бота продолжает шаг после возврата на
    /// выгруженную сцену, а старт с чекпоинта срабатывает один раз; уже проставленные уникальные ключи не меняются.
    /// Проставить в открытых сценах вручную: UnityDev/NPC/Assign Graph Save Ids.
    /// </summary>
    [InitializeOnLoad]
    public static class NpcGraphRunnerIdBaker
    {
        private const string StateIdProperty = "m_StateId";

        static NpcGraphRunnerIdBaker()
        {
            EditorSceneManager.sceneSaving += OnSceneSaving;
        }

        [MenuItem("UnityDev/NPC/Assign Graph Save Ids")]
        public static void AssignIdsInOpenScenes()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);

                if (scene.isLoaded && AssignIds(scene) > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                }
            }
        }

        private static void OnSceneSaving(Scene scene, string path)
        {
            AssignIds(scene);
        }

        /// <summary>
        /// Возвращает, скольким ботам сцены присвоены новые ключи.
        /// </summary>
        public static int AssignIds(Scene scene)
        {
            var usedIds = new HashSet<string>();
            int assignedCount = 0;

            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var runner in root.GetComponentsInChildren<NpcGraphRunner>(true))
                {
                    var serializedObject = new SerializedObject(runner);
                    var property = serializedObject.FindProperty(StateIdProperty);

                    if (!string.IsNullOrEmpty(property.stringValue) && usedIds.Add(property.stringValue))
                    {
                        continue;
                    }

                    property.stringValue = Guid.NewGuid().ToString("N");
                    serializedObject.ApplyModifiedPropertiesWithoutUndo();
                    usedIds.Add(property.stringValue);
                    assignedCount++;
                }
            }

            if (assignedCount > 0)
            {
                Debug.Log($"[NPC] Сцена '{scene.name}': ключи сохранения присвоены ботам с графом - {assignedCount}.");
            }

            return assignedCount;
        }
    }
}
