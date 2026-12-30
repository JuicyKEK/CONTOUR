using System;
using System.Collections.Generic;
using System.Linq;
using Game.Scripts.Localization.Data;
using Game.Scripts.SettingsMenu.Core;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Game.Scripts.Localization.EditorTools
{
    /// <summary>
    /// В Play у шрифтов игры меняется порядок запасных, а в редакторе изменённый ассет таким и остаётся. Запоминает порядок
    /// перед Play и возвращает после.
    /// </summary>
    [InitializeOnLoad]
    public static class LocalizedFontsPlayModeGuard
    {
        private const string SnapshotKey = "Localization.ProjectFallbacks";

        static LocalizedFontsPlayModeGuard()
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
                // Игра запускалась не из меню и языка не ставила - правки, сделанные руками во время Play, не откатываем.
                if (GameSettingsSession.Current == null)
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
            public List<FontFallbacks> Fonts = new();

            public static Snapshot Take()
            {
                var snapshot = new Snapshot();

                foreach (var config in LocalizationAssets.FindAll<LocalizationConfig>())
                {
                    snapshot.Fonts.AddRange(config.BaseFonts.Select(FontFallbacks.Take));
                }

                return snapshot;
            }

            public void Restore()
            {
                Fonts.ForEach(font => font.Restore());
            }
        }

        [Serializable]
        private class FontFallbacks
        {
            public string FontPath;
            public List<string> FallbackPaths;

            public static FontFallbacks Take(TMP_FontAsset font)
            {
                return new FontFallbacks
                {
                    FontPath = AssetDatabase.GetAssetPath(font),
                    FallbackPaths = font.fallbackFontAssetTable.Select(AssetDatabase.GetAssetPath).ToList()
                };
            }

            public void Restore()
            {
                var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
                var fallbacks = FallbackPaths.Select(AssetDatabase.LoadAssetAtPath<TMP_FontAsset>).ToList();

                if (!font.fallbackFontAssetTable.SequenceEqual(fallbacks))
                {
                    font.fallbackFontAssetTable = fallbacks;
                    font.ReadFontAssetDefinition();
                }
            }
        }
    }
}
