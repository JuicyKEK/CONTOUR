using System.Collections.Generic;
using Game.Scripts.NPC.Runtime.Controllers;
using GBS.Data;
using UnityEditor;
using UnityEngine;

namespace Game.Scripts.NPC.Editor
{
    /// <summary>
    /// Старт бота с чекпоинта (NpcGraphRunner.CheckpointStart) в инспекторе: в заголовке - "чекпоинт → нода", нода
    /// выбирается по имени из нод графа бота (поле Graph того же NpcGraphRunner), а не вводится ключом.
    /// </summary>
    [CustomPropertyDrawer(typeof(NpcGraphRunner.CheckpointStart))]
    public class NpcCheckpointStartDrawer : PropertyDrawer
    {
        private const string CheckpointIdProperty = "CheckpointId";
        private const string PointProperty = "Point";
        private const string NodeIdProperty = "NodeId";
        private const int FieldCount = 3;

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            float lineHeight = EditorGUIUtility.singleLineHeight;

            if (!property.isExpanded)
            {
                return lineHeight;
            }

            return lineHeight + FieldCount * (EditorGUIUtility.standardVerticalSpacing + lineHeight);
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var checkpointId = property.FindPropertyRelative(CheckpointIdProperty);
            var point = property.FindPropertyRelative(PointProperty);
            var nodeId = property.FindPropertyRelative(NodeIdProperty);
            var graph = (property.serializedObject.targetObject as NpcGraphRunner)?.Graph;

            EditorGUI.BeginProperty(position, label, property);

            var rect = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
            string title = GetTitle(checkpointId.stringValue, nodeId.stringValue, graph);
            property.isExpanded = EditorGUI.Foldout(rect, property.isExpanded, title, true);

            if (property.isExpanded)
            {
                EditorGUI.indentLevel++;

                rect = NextLine(rect);
                EditorGUI.PropertyField(rect, checkpointId);

                rect = NextLine(rect);
                EditorGUI.PropertyField(rect, point);

                rect = NextLine(rect);
                DrawNodePopup(rect, nodeId, graph);

                EditorGUI.indentLevel--;
            }

            EditorGUI.EndProperty();
        }

        private static Rect NextLine(Rect rect)
        {
            rect.y += rect.height + EditorGUIUtility.standardVerticalSpacing;
            return rect;
        }

        private static string GetTitle(string checkpointId, string nodeId, GBSGraphSO graph)
        {
            string checkpoint = string.IsNullOrEmpty(checkpointId) ? "(чекпоинт не выбран)" : checkpointId;
            string node = string.IsNullOrEmpty(nodeId) ? "(нода не выбрана)" : graph?.GetNode(nodeId)?.NodeName ?? "(ноды нет в графе)";
            return $"{checkpoint} → {node}";
        }

        /// <summary>
        /// Выбор ноды из нод графа, с которых граф может начаться (ноды сюжета). Ключа ноды в графе нет (нода удалена,
        /// граф сменили) - он остаётся в поле и показан в списке как отсутствующий.
        /// </summary>
        private static void DrawNodePopup(Rect rect, SerializedProperty nodeId, GBSGraphSO graph)
        {
            var label = new GUIContent(nodeId.displayName, nodeId.tooltip);

            if (graph == null)
            {
                EditorGUI.LabelField(rect, label, new GUIContent("Сначала назначьте граф бота (Graph)"));
                return;
            }

            var ids = new List<string> { string.Empty };
            var names = new List<GUIContent> { new GUIContent("(не выбрана)") };

            foreach (var node in graph.Nodes)
            {
                if (node is GBSStoryNodeData)
                {
                    ids.Add(node.Id);
                    // "/" в выпадающем списке IMGUI - подменю.
                    names.Add(new GUIContent(string.IsNullOrEmpty(node.NodeName) ? node.Id : node.NodeName.Replace('/', '∕')));
                }
            }

            int index = ids.IndexOf(nodeId.stringValue);

            if (index < 0)
            {
                ids.Add(nodeId.stringValue);
                names.Add(new GUIContent($"(нет в графе) {nodeId.stringValue}"));
                index = ids.Count - 1;
            }

            EditorGUI.BeginProperty(rect, label, nodeId);
            EditorGUI.BeginChangeCheck();
            int selected = EditorGUI.Popup(rect, label, index, names.ToArray());

            if (EditorGUI.EndChangeCheck())
            {
                nodeId.stringValue = ids[selected];
            }

            EditorGUI.EndProperty();
        }
    }
}
