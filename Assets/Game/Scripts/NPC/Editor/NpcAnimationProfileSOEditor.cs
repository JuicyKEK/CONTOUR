using System.Collections.Generic;
using Game.Scripts.NPC.Runtime.Data;
using UnityEditor;
using UnityEngine;

namespace Game.Scripts.NPC.Editor
{
    /// <summary>
    /// Инспектор профиля анимаций (и всех его наследников): предупреждает о ключе, состояния которого нет в аниматоре, и об
    /// анимации, для которой в аниматоре нет состояния с именем клипа или оно играет не её или не со скоростью 1.
    /// </summary>
    [CustomEditor(typeof(NpcAnimationProfileSO), true)]
    public class NpcAnimationProfileSOEditor : NpcProfileEditor
    {
        private int m_KillCount;

        protected override void OnEnable()
        {
            base.OnEnable();
            m_KillCount = Kills.arraySize;
        }

        private SerializedProperty Kills => serializedObject.FindProperty("m_KillClips");

        protected override void OnFieldsDrawn()
        {
            // Новая анимация убийства в списке: галочка "использовать" включена.
            for (int i = m_KillCount; i < Kills.arraySize; i++)
            {
                Kills.GetArrayElementAtIndex(i).FindPropertyRelative("Use").boolValue = true;
            }

            m_KillCount = Kills.arraySize;
        }

        protected override void Check(List<string> problems)
        {
            var controller = serializedObject.FindProperty("m_Controller").objectReferenceValue as RuntimeAnimatorController;

            if (controller == null)
            {
                problems.Add("Не задан аниматор (Controller) - состояния с именами из профиля не проверить.");
                return;
            }

            var animator = new NpcAnimatorIndex(controller);
            var property = serializedObject.GetIterator();

            while (property.NextVisible(true))
            {
                if (property.propertyType == SerializedPropertyType.ObjectReference && property.type == "PPtr<$AnimationClip>")
                {
                    CheckClip(property, animator, problems);
                }
                else if (property.propertyType == SerializedPropertyType.String)
                {
                    CheckName(property, animator, problems);
                }
            }
        }

        private void CheckClip(SerializedProperty property, NpcAnimatorIndex animator, List<string> problems)
        {
            var clip = property.objectReferenceValue as AnimationClip;

            if (clip == null)
            {
                // Одиночная анимация без клипа - "анимации нет", в списке пустое место - забыли.
                if (property.propertyPath.Contains("["))
                {
                    problems.Add($"{Place(property)}: не задана анимация.");
                }

                return;
            }

            if (!animator.TryGetState(clip.name, out var state))
            {
                problems.Add($"{Place(property)}: в аниматоре нет состояния '{clip.name}' - бот эту анимацию не сыграет.");
            }
            else if (state.motion != clip)
            {
                problems.Add($"{Place(property)}: состояние '{clip.name}' в аниматоре играет другую анимацию " +
                             $"({(state.motion != null ? state.motion.name : "пусто")}).");
            }
            else if (state.speedParameterActive || !Mathf.Approximately(state.speed, 1f))
            {
                problems.Add($"{Place(property)}: у состояния '{clip.name}' скорость не 1 - времена в профиле не совпадут с картинкой.");
            }
        }

        private void CheckName(SerializedProperty property, NpcAnimatorIndex animator, List<string> problems)
        {
            string value = property.stringValue;

            if (string.IsNullOrEmpty(value))
            {
                return;
            }

            if (property.name == "AnimatorState")
            {
                if (!animator.CanPlay(value))
                {
                    string entry = property.propertyPath.Substring(0, property.propertyPath.LastIndexOf('.'));
                    string key = serializedObject.FindProperty(entry + ".Key").stringValue;
                    problems.Add($"{Place(property)}: в аниматоре нет ни триггера, ни состояния '{value}' - ключ '{key}' ничего не сыграет.");
                }

                return;
            }

            bool isState = property.name == "ExitState" || property.propertyPath.Contains(".From.") || property.propertyPath.Contains(".To.");

            if (isState && !animator.TryGetState(value, out _))
            {
                problems.Add($"{Place(property)}: в аниматоре нет состояния '{value}'.");
            }
        }
    }
}
