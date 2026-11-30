using UnityEditor;
using UnityEngine.UIElements;

namespace GBS.Utility
{
    /// <summary>
    /// Стили окна графа. Ищутся по GUID, поэтому модуль можно положить в любую папку проекта.
    /// </summary>
    public static class GBSStyleSheets
    {
        public const string NodeStylesGuid = "c8b12a4897646b14e9b9f2cf40e2fce3";
        public const string ToolbarStylesGuid = "88010610680a88046a720b1b4e4b19e5";
        public const string VariablesStylesGuid = "d941020502d108849ba5687e673e8ccf";
        public const string GraphViewStylesGuid = "3980d83bf3e6b554a9784e3077549448";

        public static StyleSheet Load(string guid)
        {
            return AssetDatabase.LoadAssetAtPath<StyleSheet>(AssetDatabase.GUIDToAssetPath(guid));
        }
    }
}
