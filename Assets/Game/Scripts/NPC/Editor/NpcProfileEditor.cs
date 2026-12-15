using System.Collections.Generic;
using UnityEditor;

namespace Game.Scripts.NPC.Editor
{
    /// <summary>
    /// Общее у инспекторов профилей бота: обычные поля, а сверху - что в профиле не сходится с аниматором. Проверка идёт,
    /// когда инспектор открыли и когда в профиле что-то поменяли, - не в каждой перерисовке.
    /// </summary>
    public abstract class NpcProfileEditor : UnityEditor.Editor
    {
        private readonly List<string> m_Problems = new();

        protected abstract void Check(List<string> problems);

        /// <summary>Поля нарисованы, изменения ещё не применены.</summary>
        protected virtual void OnFieldsDrawn()
        {
        }

        protected virtual void OnEnable()
        {
            Undo.undoRedoPerformed += Refresh;
            Refresh();
        }

        protected virtual void OnDisable()
        {
            Undo.undoRedoPerformed -= Refresh;
            NpcAudioPreview.Stop();
        }

        public override void OnInspectorGUI()
        {
            if (m_Problems.Count > 0)
            {
                EditorGUILayout.HelpBox(string.Join("\n", m_Problems), MessageType.Warning);
            }

            serializedObject.Update();
            DrawPropertiesExcluding(serializedObject, "m_Script");
            OnFieldsDrawn();

            if (serializedObject.ApplyModifiedProperties())
            {
                Refresh();
            }
        }

        private void Refresh()
        {
            m_Problems.Clear();

            if (target == null)
            {
                return;
            }

            serializedObject.Update();
            Check(m_Problems);
        }

        /// <summary>Где поле в инспекторе: "Kill Clips, 2".</summary>
        protected string Place(SerializedProperty property)
        {
            string path = property.propertyPath;
            int dot = path.IndexOf('.');
            string root = dot < 0 ? path : path.Substring(0, dot);
            string place = serializedObject.FindProperty(root).displayName;
            int open = path.IndexOf('[');

            if (open >= 0 && int.TryParse(path.Substring(open + 1, path.IndexOf(']') - open - 1), out int index))
            {
                place += $", {index + 1}";
            }

            return place;
        }
    }
}
