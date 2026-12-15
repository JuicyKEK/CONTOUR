using System.Collections.Generic;
using Game.Scripts.NPC.Runtime.Data;
using UnityEditor;
using UnityEngine;

namespace Game.Scripts.NPC.Editor
{
    /// <summary>
    /// Инспектор профиля звуков: предупреждает о действии с ключом, который никто не знает - ни код бота, ни аниматор и
    /// профиль анимаций типов бота, у которых стоит этот профиль звуков.
    /// </summary>
    [CustomEditor(typeof(NpcSoundProfileSO))]
    public class NpcSoundProfileSOEditor : NpcProfileEditor
    {
        // Ключи, которые называет сам код бота (состояния, NpcController, проверка документов).
        private static readonly string[] s_CodeKeys =
        {
            "Attack", "AttackHit", "Chase", "DocumentsForged", "DocumentsValid", "DoorLockedTry", "Idle", "Kill", "Knock", "Observe",
            "Panic", "Patrol", "Roar", "Search", "SearchLook", "Threaten", "Transform", "Wander"
        };

        private readonly List<NpcAnimatorIndex> m_Animators = new();
        private readonly HashSet<string> m_Keys = new();

        protected override void OnEnable()
        {
            CollectKeys();
            base.OnEnable();
        }

        protected override void Check(List<string> problems)
        {
            if (m_Animators.Count == 0)
            {
                // Аниматор бота неизвестен (у типа нет профиля анимаций) - сверять ключи не с чем.
                return;
            }

            var actions = serializedObject.FindProperty("m_Actions");

            for (int i = 0; i < actions.arraySize; i++)
            {
                var key = actions.GetArrayElementAtIndex(i).FindPropertyRelative("Key");

                if (string.IsNullOrEmpty(key.stringValue))
                {
                    problems.Add($"{Place(key)}: не задан ключ - звук не прозвучит.");
                }
                else if (!IsKnown(key.stringValue))
                {
                    problems.Add($"{Place(key)}: ключа '{key.stringValue}' нет ни в аниматоре, ни в профиле анимаций, ни среди ключей " +
                                 "кода - прозвучит, только если его назовёт граф или точка маршрута.");
                }
            }
        }

        private bool IsKnown(string key)
        {
            return m_Keys.Contains(key) || m_Animators.Exists(animator => animator.CanPlay(key));
        }

        /// <summary>
        /// Ключи кода, типов бота с этим профилем звуков и их профилей анимаций.
        /// </summary>
        private void CollectKeys()
        {
            m_Animators.Clear();
            m_Keys.Clear();
            m_Keys.UnionWith(s_CodeKeys);

            foreach (string guid in AssetDatabase.FindAssets($"t:{nameof(NpcTypeDefinitionSO)}"))
            {
                var definition = AssetDatabase.LoadAssetAtPath<NpcTypeDefinitionSO>(AssetDatabase.GUIDToAssetPath(guid));

                if (definition == null || definition.SoundProfile != target)
                {
                    continue;
                }

                m_Keys.Add(definition.RoarPreludeKey ?? string.Empty);
                m_Keys.Add(definition.ReachKey ?? string.Empty);
                m_Keys.Add(definition.ReachReturnKey ?? string.Empty);
                AddAnimationProfile(definition.AnimationProfile);
            }
        }

        private void AddAnimationProfile(NpcAnimationProfileSO profile)
        {
            if (profile == null)
            {
                return;
            }

            using (var serializedProfile = new SerializedObject(profile))
            {
                var actions = serializedProfile.FindProperty("m_Actions");

                for (int i = 0; i < actions.arraySize; i++)
                {
                    m_Keys.Add(actions.GetArrayElementAtIndex(i).FindPropertyRelative("Key").stringValue);
                }

                if (serializedProfile.FindProperty("m_Controller").objectReferenceValue is RuntimeAnimatorController controller)
                {
                    m_Animators.Add(new NpcAnimatorIndex(controller));
                }
            }
        }
    }
}
