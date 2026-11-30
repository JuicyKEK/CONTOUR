using System.IO;
using UnityEditor;
using UnityEngine;

namespace GBS.EditorTools
{
    /// <summary>
    /// Экспорт модуля GBS в .unitypackage для установки в другие проекты.
    /// В пакет попадает только папка модуля (там, где лежит этот скрипт), данные проекта - нет.
    /// Зависимости (JuicyDI, UniTask, TextMeshPro) ставятся в проект отдельно, см. README_GBS.md.
    /// </summary>
    public static class GBSPackageExporter
    {
        [MenuItem("UnityDev/GBS/Export Package...")]
        public static void ExportWithDialog()
        {
            var path = EditorUtility.SaveFilePanel("Экспорт GBS", "", $"GBS_{Windows.GBSEditorWindow.Version}", "unitypackage");

            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            Export(path);
            EditorUtility.RevealInFinder(path);
        }

        public static void Export(string packagePath)
        {
            var moduleFolder = GetModuleFolder();

            if (string.IsNullOrEmpty(moduleFolder))
            {
                Debug.LogError("[GBS] Не найдена папка модуля - экспорт отменён.");
                return;
            }

            AssetDatabase.ExportPackage(moduleFolder, packagePath, ExportPackageOptions.Recurse);
            Debug.Log($"[GBS] Модуль '{moduleFolder}' экспортирован в {packagePath}");
        }

        /// <summary>
        /// Корень модуля: Editor/Export/GBSPackageExporter.cs -> на три уровня выше.
        /// </summary>
        public static string GetModuleFolder()
        {
            foreach (var guid in AssetDatabase.FindAssets("GBSPackageExporter t:MonoScript"))
            {
                var scriptPath = AssetDatabase.GUIDToAssetPath(guid);

                if (Path.GetFileName(scriptPath) != "GBSPackageExporter.cs")
                {
                    continue;
                }

                var exportFolder = Path.GetDirectoryName(scriptPath);
                var editorFolder = Path.GetDirectoryName(exportFolder);
                return Path.GetDirectoryName(editorFolder)?.Replace('\\', '/');
            }

            return null;
        }
    }
}
