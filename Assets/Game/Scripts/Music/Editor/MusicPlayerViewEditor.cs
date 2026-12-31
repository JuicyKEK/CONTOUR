using Game.Scripts.Music.View;
using UnityEditor;
using UnityEngine;

namespace Game.Scripts.Music.EditorTools
{
    /// <summary>
    /// В Play - какой набор звучит, какие слои слышны и когда следующий переход.
    /// </summary>
    [CustomEditor(typeof(MusicPlayerView))]
    public class MusicPlayerViewEditor : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint()
        {
            return Application.isPlaying;
        }

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            if (Application.isPlaying)
            {
                EditorGUILayout.HelpBox(((MusicPlayerView)target).GetDebugText(), MessageType.Info);
            }
        }
    }
}
