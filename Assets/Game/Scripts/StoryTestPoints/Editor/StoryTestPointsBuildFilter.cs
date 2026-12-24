using System.Collections.Generic;
using Game.Scripts.StoryTestPoints.Controllers;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Scripts.StoryTestPoints.EditorTools
{
    /// <summary>
    /// При сборке билда убирает из сцены список тестовых точек загрузки, если в его контроллере выключен Include In Build.
    /// Меняется только обрабатываемая копия сцены: сцена проекта остаётся как есть. На вход в Play не влияет.
    /// </summary>
    public class StoryTestPointsBuildFilter : IProcessSceneWithReport
    {
        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            // Сцену обрабатывают и при входе в Play - там отчёта о сборке нет.
            if (report == null && !BuildPipeline.isBuildingPlayer)
            {
                return;
            }

            RemoveExcluded(scene);
        }

        /// <summary>
        /// Удаляет из сцены объекты контроллеров с выключенным Include In Build. Возвращает, сколько удалено.
        /// </summary>
        public static int RemoveExcluded(Scene scene)
        {
            var controllers = new List<StoryTestPointsController>();

            foreach (var root in scene.GetRootGameObjects())
            {
                controllers.AddRange(root.GetComponentsInChildren<StoryTestPointsController>(true));
            }

            if (controllers.Count == 0)
            {
                return 0;
            }

            int removedCount = 0;

            foreach (var controller in controllers)
            {
                // Уже удалён вместе с родительским объектом или должен остаться.
                if (controller == null || controller.IncludeInBuild)
                {
                    continue;
                }

                Object.DestroyImmediate(controller.gameObject);
                removedCount++;
            }

            Debug.Log($"[StoryTestPoints] Сцена '{scene.name}': список тестовых точек " +
                      $"{(removedCount > 0 ? "удалён из билда" : "оставлен в билде")} (Include In Build).");
            return removedCount;
        }
    }
}
