using Game.Scripts.Music.Core;
using Game.Scripts.Music.Data;
using UnityEditor;
using UnityEngine;

namespace Game.Scripts.Music.EditorTools
{
    /// <summary>
    /// Инспектор набора музыки: под полями - длина такта, паузы между призвуками и всё, что помешает слоям идти вместе.
    /// </summary>
    [CustomEditor(typeof(MusicSetSO))]
    public class MusicSetSOEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var set = (MusicSetSO)target;
            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(GetSummary(set), MessageType.None);
            var problems = MusicSetCheck.Find(set);

            foreach (string problem in problems)
            {
                EditorGUILayout.HelpBox(problem, MessageType.Warning);
            }

            if (problems.Count > 0 && GUILayout.Button("Настроить импорт звуков набора"))
            {
                MusicSetCheck.FixImport(set);
            }
        }

        private static string GetSummary(MusicSetSO set)
        {
            string text = $"Такт: {set.GetBarSeconds():F3} с, аплифтер: {set.RiserBars * set.GetBarSeconds():F2} с";

            for (int i = 0; i < MusicSetSO.LevelCount; i++)
            {
                var layer = set.GetLayer((MusicLevel)i);

                if (layer.Accents.Count > 0)
                {
                    text += $"\nПризвуки уровня {i}: пауза между ними {MusicAccentRange.Pause:F0}-" +
                            $"{MusicAccentRange.Pause + MusicAccentRange.GetWidth(layer.AccentFrequency):F0} с, момент случайный";
                }
            }

            return text;
        }
    }
}
