using Game.Scripts.LocationFloors.External.View;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace Game.Scripts.LocationFloors.EditorTools
{
    /// <summary>
    /// Ручки объёмов выделенной зоны видимости в окне Scene. Поправили руками - включите у зоны Is Manual, иначе
    /// повторное построение зон вернёт объёмы по комнате.
    /// </summary>
    [CustomEditor(typeof(LocationZone))]
    [CanEditMultipleObjects]
    public class LocationZoneEditor : UnityEditor.Editor
    {
        private readonly BoxBoundsHandle m_Handle = new();

        private void OnSceneGUI()
        {
            var serialized = new SerializedObject(target);
            var boxes = serialized.FindProperty("m_Boxes");
            m_Handle.SetColor(new Color(0.2f, 1f, 0.4f));

            using (new Handles.DrawingScope(Matrix4x4.identity))
            {
                for (int i = 0; i < boxes.arraySize; i++)
                {
                    var box = boxes.GetArrayElementAtIndex(i);
                    var bounds = box.boundsValue;
                    m_Handle.center = bounds.center;
                    m_Handle.size = bounds.size;

                    EditorGUI.BeginChangeCheck();
                    m_Handle.DrawHandle();

                    if (EditorGUI.EndChangeCheck())
                    {
                        box.boundsValue = new Bounds(m_Handle.center, m_Handle.size);
                        serialized.ApplyModifiedProperties();
                    }
                }
            }
        }
    }
}
