using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Game.Scripts.Localization.Core;
using Game.Scripts.Localization.Data;
using UnityEditor;
using UnityEngine;

namespace Game.Scripts.Localization.EditorTools
{
    /// <summary>
    /// Ищет в таблице переводов пустые ячейки, повторы ключей и переводы, в которых подстановки {0} не те, что в ключе.
    /// </summary>
    public static class LocalizationTableCheck
    {
        private static readonly Regex s_Placeholder = new(@"\{\d+[^{}]*\}");

        [MenuItem("Game/Локализация/Проверить таблицу")]
        private static void CheckAll()
        {
            foreach (var config in LocalizationAssets.FindAll<LocalizationConfig>())
            {
                var problems = FindProblems(config);

                if (problems.Count == 0)
                {
                    Debug.Log($"[Localization] '{config.Table.name}': ошибок нет.", config.Table);
                }
                else
                {
                    Debug.LogWarning($"[Localization] '{config.Table.name}': замечаний {problems.Count}\n" +
                                     string.Join("\n", problems), config.Table);
                }
            }
        }

        public static List<string> FindProblems(LocalizationConfig config)
        {
            var rows = CsvParser.Parse(config.Table.text);
            var problems = FindRepeatedKeys(rows);

            foreach (var language in config.TextLanguages.Where(option => option.Language != GameLanguage.Russian))
            {
                int column = TranslationTable.FindColumn(rows, language.Column);

                if (column < 0)
                {
                    problems.Add($"{language.Title}: нет колонки '{language.Column}'");
                    continue;
                }

                foreach (var row in rows.Skip(1))
                {
                    CheckCell(problems, language.Title, row, column);
                }
            }

            return problems;
        }

        private static List<string> FindRepeatedKeys(IEnumerable<List<string>> rows)
        {
            return rows.Skip(1)
                .GroupBy(row => row[TranslationTable.KeyColumn], new TranslationKeyComparer())
                .Where(group => group.Count() > 1)
                .Select(group => $"Ключ повторяется ({group.Count()}): '{group.Key}'")
                .ToList();
        }

        private static void CheckCell(List<string> problems, string language, IReadOnlyList<string> row, int column)
        {
            string key = row[TranslationTable.KeyColumn];
            string translation = TranslationTable.GetCell(row, column);

            if (string.IsNullOrWhiteSpace(translation))
            {
                problems.Add($"{language}: нет перевода '{key}'");
            }
            else if (!FindPlaceholders(key).SetEquals(FindPlaceholders(translation)))
            {
                problems.Add($"{language}: разные подстановки '{key}' - '{translation}'");
            }
        }

        private static HashSet<string> FindPlaceholders(string text)
        {
            return s_Placeholder.Matches(text).Select(match => match.Value).ToHashSet();
        }
    }
}
