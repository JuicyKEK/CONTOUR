using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Scripts.Localization.Core
{
    /// <summary>
    /// Переводы на один язык: русский текст - перевод. В таблице CSV первая колонка - русский текст, он же ключ, остальные -
    /// языки, по названиям из первой строки.
    /// </summary>
    public class TranslationTable
    {
        public const int KeyColumn = 0;

        private readonly Dictionary<string, string> m_Translations = new(new TranslationKeyComparer());

        /// <param name="fallbackColumn">Откуда брать перевод, если ячейка нужного языка пустая.</param>
        public TranslationTable(string csv, string column, string fallbackColumn)
        {
            var rows = CsvParser.Parse(csv);
            int columnIndex = FindColumn(rows, column);
            int fallbackIndex = FindColumn(rows, fallbackColumn);

            if (columnIndex < 0)
            {
                Debug.LogError($"[Localization] В таблице переводов нет колонки '{column}'.");
            }

            for (int i = 1; i < rows.Count; i++)
            {
                string key = GetCell(rows[i], KeyColumn);
                string translation = GetCell(rows[i], columnIndex);

                if (string.IsNullOrWhiteSpace(translation))
                {
                    translation = GetCell(rows[i], fallbackIndex);
                }

                if (!string.IsNullOrWhiteSpace(key) && !string.IsNullOrWhiteSpace(translation))
                {
                    m_Translations.TryAdd(key, translation);
                }
            }
        }

        public bool TryTranslate(string text, out string translation)
        {
            return m_Translations.TryGetValue(text, out translation);
        }

        /// <summary>
        /// Текст, который на всех языках пишется одинаково. Перевод из таблицы, если он есть, остаётся.
        /// </summary>
        public void AddUntranslated(string text)
        {
            m_Translations.TryAdd(text, text);
        }

        /// <returns>-1 - такой колонки нет.</returns>
        public static int FindColumn(IReadOnlyList<List<string>> rows, string column)
        {
            return rows.Count > 0
                ? rows[0].FindIndex(title => string.Equals(title.Trim(), column, StringComparison.OrdinalIgnoreCase))
                : -1;
        }

        /// <returns>Пустая строка - ячейки нет.</returns>
        public static string GetCell(IReadOnlyList<string> row, int column)
        {
            return column >= 0 && column < row.Count ? row[column] : string.Empty;
        }
    }
}
