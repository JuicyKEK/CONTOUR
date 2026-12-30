using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Game.Scripts.Localization.EditorTools
{
    public static class LocalizationAssets
    {
        public static IEnumerable<TAsset> FindAll<TAsset>() where TAsset : ScriptableObject
        {
            foreach (string guid in AssetDatabase.FindAssets($"t:{typeof(TAsset).Name}"))
            {
                yield return AssetDatabase.LoadAssetAtPath<TAsset>(AssetDatabase.GUIDToAssetPath(guid));
            }
        }
    }
}
