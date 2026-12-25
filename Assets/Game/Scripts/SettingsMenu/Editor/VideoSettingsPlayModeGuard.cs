using System;
using Game.Scripts.SettingsMenu.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Scripts.SettingsMenu.EditorTools
{
    /// <summary>
    /// В редакторе QualitySettings, изменённые в Play, остаются изменёнными и после него. Запоминает их перед Play и
    /// возвращает после, чтобы настройки игрока не попали в настройки проекта.
    /// </summary>
    [InitializeOnLoad]
    public static class VideoSettingsPlayModeGuard
    {
        private const string SnapshotKey = "SettingsMenu.ProjectQuality";

        static VideoSettingsPlayModeGuard()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode)
            {
                SessionState.SetString(SnapshotKey, JsonUtility.ToJson(Snapshot.Take()));
            }
            else if (change == PlayModeStateChange.ExitingPlayMode)
            {
                // Игра запускалась не из меню и ничего не меняла - правки, сделанные руками во время Play, не откатываем.
                if (GameSettingsSession.Current == null && EditorUtility.IsPersistent(QualitySettings.renderPipeline))
                {
                    SessionState.EraseString(SnapshotKey);
                }
            }
            else if (change == PlayModeStateChange.EnteredEditMode)
            {
                string json = SessionState.GetString(SnapshotKey, string.Empty);
                SessionState.EraseString(SnapshotKey);

                if (!string.IsNullOrEmpty(json))
                {
                    JsonUtility.FromJson<Snapshot>(json).Restore();
                }
            }
        }

        [Serializable]
        private class Snapshot
        {
            public int QualityLevel;
            public string PipelinePath;
            public int VSyncCount;
            public float LodBias;
            public int MipmapLimit;

            public static Snapshot Take()
            {
                return new Snapshot
                {
                    QualityLevel = QualitySettings.GetQualityLevel(),
                    PipelinePath = AssetDatabase.GetAssetPath(QualitySettings.renderPipeline),
                    VSyncCount = QualitySettings.vSyncCount,
                    LodBias = QualitySettings.lodBias,
                    MipmapLimit = QualitySettings.globalTextureMipmapLimit
                };
            }

            public void Restore()
            {
                // Другой уровень качества выбрали руками - его значения чужие.
                if (QualitySettings.GetQualityLevel() != QualityLevel)
                {
                    return;
                }

                var pipeline = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(PipelinePath);

                if (QualitySettings.renderPipeline != pipeline)
                {
                    QualitySettings.renderPipeline = pipeline;
                }

                QualitySettings.vSyncCount = VSyncCount;
                QualitySettings.lodBias = LodBias;
                QualitySettings.globalTextureMipmapLimit = MipmapLimit;
            }
        }
    }
}
