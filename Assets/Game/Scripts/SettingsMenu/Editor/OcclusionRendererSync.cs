using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Game.Scripts.SettingsMenu.EditorTools
{
    /// <summary>
    /// Держит рендерер без затенения углов точной копией основного: отличается только выключенным SSAO. Перед сборкой билда
    /// обновляет его сам, потому что URP оставляет в билде только те шейдеры, которые нужны рендерерам из списка URP-ассета.
    /// </summary>
    public class OcclusionRendererSync : IPreprocessBuildWithReport
    {
        public const string PipelinePath = "Assets/Settings/PC_RPAsset.asset";
        public const string SourcePath = "Assets/Settings/PC_Renderer.asset";
        public const string TargetPath = "Assets/Settings/PC_Renderer_NoSSAO.asset";

        // Раньше, чем URP соберёт список нужных шейдеров.
        public int callbackOrder => int.MinValue;

        public void OnPreprocessBuild(BuildReport report)
        {
            SyncAndCheck();

            if (!PlayerSettings.enableFrameTimingStats)
            {
                Debug.LogWarning("[SettingsMenu] В Player Settings выключен Frame Timing Stats: автоподбор графики будет мерить " +
                                 "полное время кадра, без разделения на процессор и видеокарту.");
            }
        }

        [MenuItem("UnityDev/Settings/Sync Renderer Without SSAO")]
        public static void SyncAndCheck()
        {
            if (Sync())
            {
                Debug.Log($"[SettingsMenu] '{TargetPath}' обновлён по '{SourcePath}'.");
            }

            CheckPipeline();
        }

        /// <summary>
        /// Создаёт или обновляет рендерер без затенения. Ссылки на него сохраняются. Возвращает, изменился ли он.
        /// </summary>
        public static bool Sync()
        {
            string before = File.Exists(TargetPath) ? ReadText(TargetPath) : string.Empty;
            string after = CreateCopyText();

            if (after == null)
            {
                return false;
            }

            if (before == after)
            {
                return false;
            }

            File.WriteAllText(TargetPath, after);
            AssetDatabase.ImportAsset(TargetPath, ImportAssetOptions.ForceUpdate);
            return true;
        }

        // Ссылки внутри файла - по номерам объектов, поэтому копия текста остаётся целой.
        private static string CreateCopyText()
        {
            var occlusion = AssetDatabase.LoadAllAssetsAtPath(SourcePath).FirstOrDefault(IsOcclusion);

            if (occlusion == null || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(occlusion, out _, out long id))
            {
                Debug.LogError($"[SettingsMenu] В '{SourcePath}' не найдено затенение углов (SSAO).");
                return null;
            }

            AssetDatabase.SaveAssetIfDirty(AssetDatabase.LoadMainAssetAtPath(SourcePath));

            string[] blocks = ReadText(SourcePath).Split("--- ");
            string sourceName = $"  m_Name: {Path.GetFileNameWithoutExtension(SourcePath)}\n";
            string targetName = $"  m_Name: {Path.GetFileNameWithoutExtension(TargetPath)}\n";

            for (int i = 0; i < blocks.Length; i++)
            {
                blocks[i] = blocks[i].Replace(sourceName, targetName);

                if (blocks[i].Contains($"&{id}\n"))
                {
                    blocks[i] = blocks[i].Replace("  m_Active: 1\n", "  m_Active: 0\n");
                }
            }

            return string.Join("--- ", blocks);
        }

        private static string ReadText(string path)
        {
            return File.ReadAllText(path).Replace("\r\n", "\n");
        }

        private static void CheckPipeline()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            var target = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(TargetPath);

            if (pipeline == null || !pipeline.rendererDataList.ToArray().Contains(target))
            {
                Debug.LogError($"[SettingsMenu] '{TargetPath}' нет в списке рендереров '{PipelinePath}': в билде выключение " +
                               "затенения углов сломает картинку.", pipeline);
            }
        }

        // Тип SSAO в части версий URP закрыт, поэтому ищем по имени.
        private static bool IsOcclusion(Object asset)
        {
            return asset != null && asset.GetType().Name == "ScreenSpaceAmbientOcclusion";
        }
    }
}
