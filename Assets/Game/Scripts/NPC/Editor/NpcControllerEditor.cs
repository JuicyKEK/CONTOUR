using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Data;
using UnityEditor;
using UnityEngine;

namespace Game.Scripts.NPC.Editor
{
    /// <summary>
    /// Инспектор бота: поля самого бота, а ниже - настройки его типа (NpcTypeDefinitionSO) прямо здесь, без перехода
    /// в ассет. Тип общий для всех ботов с ним - об этом предупреждение и кнопка "сделать отдельный тип для этого бота".
    /// В Play Mode сверху - текущее состояние бота и кнопки команд для отладки.
    /// Анимации убийства игрока - галочками из профилей анимаций, которые бот может взять при поимке.
    /// </summary>
    [CustomEditor(typeof(NpcController))]
    [CanEditMultipleObjects]
    public class NpcControllerEditor : UnityEditor.Editor
    {
        private UnityEditor.Editor m_DefinitionEditor;
        private UnityEditor.Editor m_AnimationProfileEditor;
        private UnityEditor.Editor m_SoundProfileEditor;

        public override bool RequiresConstantRepaint()
        {
            return Application.isPlaying;
        }

        public override void OnInspectorGUI()
        {
            var npc = (NpcController)target;

            if (Application.isPlaying && targets.Length == 1)
            {
                DrawRuntime(npc);
            }

            DrawOwnFields(npc);

            if (targets.Length > 1)
            {
                return;
            }

            serializedObject.Update();
            var definitionProperty = serializedObject.FindProperty("m_Definition");
            var definition = definitionProperty.objectReferenceValue as NpcTypeDefinitionSO;
            EditorGUILayout.Space(10f);

            if (definition == null)
            {
                EditorGUILayout.HelpBox("Не назначен тип бота (NpcTypeDefinitionSO) - в нём все настройки поведения: обзор, " +
                                        "агрессия, скорости, атака, поиск, двери.", MessageType.Warning);

                if (GUILayout.Button("Создать новый тип бота"))
                {
                    var created = CreateDefinition(npc);

                    if (created != null)
                    {
                        definitionProperty.objectReferenceValue = created;
                        serializedObject.ApplyModifiedProperties();
                    }
                }

                return;
            }

            if (!Foldout($"Настройки типа бота: {definition.name}", "definition"))
            {
                return;
            }

            int sharedCount = FindObjectsByType<NpcController>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Count(other => other.Definition == definition);
            EditorGUILayout.HelpBox($"Это ассет типа '{definition.name}' - общий для всех ботов этого типа " +
                                    $"(в открытых сценах таких ботов: {sharedCount}). Изменения здесь меняют их всех.", MessageType.Info);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Сделать отдельный тип для этого бота"))
                {
                    var copy = NpcTypeDefinitionTools.CloneForBot(npc);

                    if (copy != null)
                    {
                        GUIUtility.ExitGUI();
                    }
                }

                if (GUILayout.Button("Открыть ассет", GUILayout.Width(110f)))
                {
                    EditorGUIUtility.PingObject(definition);
                    Selection.activeObject = definition;
                }
            }

            CreateCachedEditor(definition, typeof(NpcTypeDefinitionSOEditor), ref m_DefinitionEditor);

            using (new EditorGUI.IndentLevelScope())
            {
                m_DefinitionEditor.OnInspectorGUI();
            }

            DrawProfile("Анимации типа", "animations", definition.AnimationProfile, ref m_AnimationProfileEditor);
            DrawProfile("Звуки типа", "sounds", definition.SoundProfile, ref m_SoundProfileEditor);
        }

        private static void DrawProfile(string title, string key, ScriptableObject profile, ref UnityEditor.Editor editor)
        {
            if (profile == null || !Foldout($"{title}: {profile.name}", key, false))
            {
                return;
            }

            CreateCachedEditor(profile, null, ref editor);

            using (new EditorGUI.IndentLevelScope())
            {
                editor.OnInspectorGUI();
            }
        }

        private static void DrawRuntime(NpcController npc)
        {
            EditorGUILayout.LabelField("Сейчас (Play Mode)", EditorStyles.boldLabel);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (!npc.IsInitialized)
                {
                    EditorGUILayout.LabelField("Бот ещё не запущен.");
                    return;
                }

                EditorGUILayout.LabelField("Состояние", npc.CurrentState + (npc.IsHunting ? " (сюжетная погоня)" : string.Empty));
                EditorGUILayout.LabelField("Агрессивен", npc.IsAggressive ? "да" : "нет");
                EditorGUILayout.LabelField("Видит игрока", npc.CanSeePlayer ? $"да, {npc.DistanceToPlayer:0.0} м" : "нет");

                if (npc.Definition != null && npc.Definition.AggressionMode == NpcAggressionMode.AngerMeter)
                {
                    var rect = EditorGUILayout.GetControlRect(false, 18f);
                    EditorGUI.ProgressBar(rect, npc.Anger, $"Злость {npc.Anger:P0}" + (npc.IsThreatening ? " - шипит" : string.Empty));

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("Злость -10%")) npc.AddAnger(-0.1f);
                        if (GUILayout.Button("Злость +10%")) npc.AddAnger(0.1f);
                        if (GUILayout.Button("Злость 100%")) npc.AddAnger(1f);
                    }
                }

                if (npc.Zone != null)
                {
                    EditorGUILayout.LabelField("Зона", $"{npc.Zone.DisplayName}: заражение {npc.Zone.InfectionLevel.CurrentValue:0}%");
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Обход")) npc.ForcePatrol();
                    if (GUILayout.Button("Стоять")) npc.ForceIdle();
                    if (GUILayout.Button("Погоня")) npc.ForceChase();
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Сюжетная погоня")) npc.ForceHunt();
                    if (GUILayout.Button("Поиск")) npc.ForceSearch();
                    if (GUILayout.Button("Потерять интерес")) npc.LoseInterest();
                }
            }

            EditorGUILayout.Space(6f);
        }

        /// <summary>
        /// Поля самого бота - как в обычном инспекторе, только анимации убийства (m_KillAnimations) списком галочек.
        /// </summary>
        private void DrawOwnFields(NpcController npc)
        {
            serializedObject.Update();
            var property = serializedObject.GetIterator();
            bool enterChildren = true;

            while (property.NextVisible(enterChildren))
            {
                enterChildren = false;

                if (property.name == "m_KillAnimations" && targets.Length == 1)
                {
                    DrawKillAnimations(npc, property.Copy());
                    continue;
                }

                using (new EditorGUI.DisabledScope(property.propertyPath == "m_Script"))
                {
                    EditorGUILayout.PropertyField(property, true);
                }
            }

            serializedObject.ApplyModifiedProperties();
        }

        /// <summary>
        /// Галочки анимаций убийства: все анимации убийства из профилей, которые бот может взять при поимке. Отмеченные,
        /// которых больше нет ни в одном профиле, показаны отдельно - чтобы снять с них галочку.
        /// </summary>
        private static void DrawKillAnimations(NpcController npc, SerializedProperty selected)
        {
            EditorGUILayout.LabelField(new GUIContent(selected.displayName, selected.tooltip));
            var profiles = CollectKillProfiles(npc, selected.serializedObject);
            var known = new List<string>();

            using (new EditorGUI.IndentLevelScope())
            {
                if (profiles.Count == 0)
                {
                    Hint("Нет профиля анимаций ни у типа бота, ни у обликов - при поимке бот играет действие 'Kill'.");
                }

                foreach (var profile in profiles)
                {
                    EditorGUILayout.LabelField(new GUIContent($"{profile.Profile.name}: {string.Join(", ", profile.Users)}",
                        AssetDatabase.GetAssetPath(profile.Profile)), EditorStyles.miniBoldLabel);
                    var kills = GetKillAnimations(profile.Profile);

                    if (kills.Count == 0)
                    {
                        Hint("В профиле нет анимаций убийства - при поимке бот играет действие 'Kill'.");
                        continue;
                    }

                    foreach (var kill in kills)
                    {
                        string state = kill.AnimatorState;
                        KillToggle(selected, state, kill.Use ? state : $"{state} (выключена в профиле)");
                        known.Add(state);
                    }
                }

                var missing = new List<string>();

                for (int i = 0; i < selected.arraySize; i++)
                {
                    string state = selected.GetArrayElementAtIndex(i).stringValue;

                    if (!known.Contains(state) && !missing.Contains(state))
                    {
                        missing.Add(state);
                    }
                }

                if (missing.Count > 0)
                {
                    EditorGUILayout.HelpBox("Отмечены анимации, которых нет ни в одном профиле бота - при поимке их не выбрать. " +
                                            "Снимите галочку, чтобы убрать.", MessageType.Warning);

                    foreach (string state in missing)
                    {
                        KillToggle(selected, state, string.IsNullOrEmpty(state) ? "(пустое имя)" : state);
                    }
                }

                Hint(selected.arraySize == 0
                    ? "Ничего не отмечено - при поимке случайная из всех анимаций убийства профиля (как раньше)."
                    : "При поимке - случайная из отмеченных, которые есть в профиле текущего облика и которым хватает места; " +
                      "таких нет - бот играет действие 'Kill'.");
            }
        }

        /// <summary>
        /// Профиль анимаций и кто из бота им пользуется (тип бота, облики).
        /// </summary>
        private sealed class KillProfile
        {
            public NpcAnimationProfileSO Profile;
            public readonly List<string> Users = new();
        }

        /// <summary>
        /// Профили, из которых бот берёт анимацию убийства (как NpcController.CurrentAnimations): профиль облика NpcAppearance,
        /// а у облика без своего профиля или у бота без обликов - профиль типа бота.
        /// </summary>
        private static List<KillProfile> CollectKillProfiles(NpcController npc, SerializedObject serializedNpc)
        {
            var result = new List<KillProfile>();
            var definition = serializedNpc.FindProperty("m_Definition").objectReferenceValue as NpcTypeDefinitionSO;
            var typeProfile = definition != null ? definition.AnimationProfile : null;
            var appearance = serializedNpc.FindProperty("m_Appearance").objectReferenceValue as NpcAppearance;

            if (appearance == null)
            {
                appearance = npc.GetComponent<NpcAppearance>();
            }

            if (appearance == null)
            {
                AddKillProfileUser(result, typeProfile, "тип бота");
                return result;
            }

            using (var serializedAppearance = new SerializedObject(appearance))
            {
                var forms = serializedAppearance.FindProperty("m_Forms");

                if (forms == null || forms.arraySize == 0)
                {
                    AddKillProfileUser(result, typeProfile, "тип бота");
                    return result;
                }

                for (int i = 0; i < forms.arraySize; i++)
                {
                    var form = forms.GetArrayElementAtIndex(i);
                    string key = form.FindPropertyRelative("Key").stringValue;
                    string user = string.IsNullOrEmpty(key) ? $"облик {i + 1}" : $"облик '{key}'";
                    var formProfile = form.FindPropertyRelative("AnimationProfile").objectReferenceValue as NpcAnimationProfileSO;

                    if (formProfile != null)
                    {
                        AddKillProfileUser(result, formProfile, user);
                    }
                    else
                    {
                        AddKillProfileUser(result, typeProfile, user + " (профиль типа)");
                    }
                }
            }

            return result;
        }

        private static void AddKillProfileUser(List<KillProfile> profiles, NpcAnimationProfileSO profile, string user)
        {
            if (profile == null)
            {
                return;
            }

            var entry = profiles.FirstOrDefault(p => p.Profile == profile);

            if (entry == null)
            {
                entry = new KillProfile { Profile = profile };
                profiles.Add(entry);
            }

            entry.Users.Add(user);
        }

        /// <summary>
        /// Анимации убийства профиля (без пустых и повторов).
        /// </summary>
        private static List<NpcKillClip> GetKillAnimations(NpcAnimationProfileSO profile)
        {
            var kills = new List<NpcKillClip>();

            foreach (var kill in profile.KillClips)
            {
                if (kill.Clip != null && !kills.Exists(k => k.AnimatorState == kill.AnimatorState))
                {
                    kills.Add(kill);
                }
            }

            return kills;
        }

        /// <summary>
        /// Галочка одной анимации убийства: отметить - имя добавляется в список, снять - убираются все его копии.
        /// </summary>
        private static void KillToggle(SerializedProperty selected, string animatorState, string label)
        {
            int index = IndexOf(selected, animatorState);
            bool isOn = index >= 0;
            bool newOn = EditorGUILayout.ToggleLeft(label, isOn);

            if (newOn == isOn)
            {
                return;
            }

            if (newOn)
            {
                selected.InsertArrayElementAtIndex(selected.arraySize);
                selected.GetArrayElementAtIndex(selected.arraySize - 1).stringValue = animatorState;
                return;
            }

            while (index >= 0)
            {
                selected.DeleteArrayElementAtIndex(index);
                index = IndexOf(selected, animatorState);
            }
        }

        private static int IndexOf(SerializedProperty selected, string animatorState)
        {
            for (int i = 0; i < selected.arraySize; i++)
            {
                if (selected.GetArrayElementAtIndex(i).stringValue == animatorState)
                {
                    return i;
                }
            }

            return -1;
        }

        private static void Hint(string text)
        {
            EditorGUILayout.LabelField(text, EditorStyles.wordWrappedMiniLabel);
        }

        private static NpcTypeDefinitionSO CreateDefinition(NpcController npc)
        {
            string path = EditorUtility.SaveFilePanelInProject("Новый тип бота", $"NpcType_{npc.name}", "asset",
                "Где сохранить тип бота");

            if (string.IsNullOrEmpty(path))
            {
                return null;
            }

            var definition = CreateInstance<NpcTypeDefinitionSO>();
            AssetDatabase.CreateAsset(definition, path);
            AssetDatabase.SaveAssets();
            return definition;
        }

        private static bool Foldout(string title, string key, bool defaultOpen = true)
        {
            string stateKey = "NpcControllerEditor." + key;
            bool isOpen = SessionState.GetBool(stateKey, defaultOpen);
            bool newOpen = EditorGUILayout.BeginFoldoutHeaderGroup(isOpen, title);
            EditorGUILayout.EndFoldoutHeaderGroup();

            if (newOpen != isOpen)
            {
                SessionState.SetBool(stateKey, newOpen);
            }

            return newOpen;
        }

        private void OnDisable()
        {
            DestroyImmediate(m_DefinitionEditor);
            DestroyImmediate(m_AnimationProfileEditor);
            DestroyImmediate(m_SoundProfileEditor);
        }
    }

    /// <summary>
    /// Операции с типом бота из редактора.
    /// </summary>
    public static class NpcTypeDefinitionTools
    {
        /// <summary>
        /// Копия типа бота рядом с исходным ассетом (имя - тип + имя бота), назначается только этому боту.
        /// </summary>
        public static NpcTypeDefinitionSO CloneForBot(NpcController npc)
        {
            var source = npc.Definition;

            if (source == null)
            {
                return null;
            }

            string sourcePath = AssetDatabase.GetAssetPath(source);
            string folder = Path.GetDirectoryName(sourcePath)?.Replace('\\', '/') ?? "Assets";
            string copyPath = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{source.name}_{npc.name}.asset");

            if (!AssetDatabase.CopyAsset(sourcePath, copyPath))
            {
                Debug.LogError($"[NPC] Не удалось скопировать тип '{sourcePath}'.");
                return null;
            }

            var copy = AssetDatabase.LoadAssetAtPath<NpcTypeDefinitionSO>(copyPath);
            var serializedNpc = new SerializedObject(npc);
            serializedNpc.FindProperty("m_Definition").objectReferenceValue = copy;
            serializedNpc.ApplyModifiedProperties();
            Debug.Log($"[NPC] Для бота '{npc.name}' создан отдельный тип: {copyPath}", copy);
            return copy;
        }
    }
}
