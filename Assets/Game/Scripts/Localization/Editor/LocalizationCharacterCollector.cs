using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Game.Scripts.Localization.Core;
using Game.Scripts.Localization.Data;
using TMPro;

namespace Game.Scripts.Localization.EditorTools
{
    /// <summary>
    /// Собирает коды символов, которые нужны запасному шрифту.
    /// </summary>
    public class LocalizationCharacterCollector
    {
        private readonly LocalizationConfig m_Config;
        private readonly List<List<string>> m_Rows;

        public LocalizationCharacterCollector(LocalizationConfig config)
        {
            m_Config = config;
            m_Rows = CsvParser.Parse(config.Table.text);
        }

        public SortedSet<uint> Collect(LocalizationFontRecipe recipe)
        {
            var characters = new SortedSet<uint>();
            AddText(characters, recipe.Characters);
            AddRanges(characters, recipe.Ranges);

            foreach (var language in recipe.Languages)
            {
                AddLanguage(characters, m_Config.FindTextLanguage(language));
            }

            RemoveCommon(characters, recipe.BaseFonts);
            return characters;
        }

        private void AddLanguage(SortedSet<uint> characters, TextLanguageOption language)
        {
            AddText(characters, language.Title);

            int column = TranslationTable.FindColumn(m_Rows, language.Column);

            for (int i = 1; i < m_Rows.Count; i++)
            {
                AddText(characters, TranslationTable.GetCell(m_Rows[i], column));
            }
        }

        private static void AddText(SortedSet<uint> characters, string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length)
                {
                    characters.Add((uint)char.ConvertToUtf32(text[i], text[i + 1]));
                    i++;
                }
                else if (!char.IsControl(text[i]))
                {
                    characters.Add(text[i]);

                    // Надпись может быть набрана заглавными (стиль TMP) - тогда в тексте строчная, а показать нужно заглавную.
                    characters.Add(char.ToUpperInvariant(text[i]));
                }
            }
        }

        private static void AddRanges(SortedSet<uint> characters, string ranges)
        {
            foreach (string range in ranges.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                string[] codes = range.Split('-');
                uint last = ParseCode(codes[^1]);

                for (uint code = ParseCode(codes[0]); code <= last; code++)
                {
                    characters.Add(code);
                }
            }
        }

        private static uint ParseCode(string code)
        {
            return uint.Parse(code.Trim(), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        }

        private static void RemoveCommon(SortedSet<uint> characters, IReadOnlyList<TMP_FontAsset> fonts)
        {
            // Не HasCharacter: он отвечает "да" и на то, что раньше нашлось в запасных шрифтах.
            var tables = fonts.Select(font => font.characterTable.Select(character => character.unicode).ToHashSet()).ToList();

            if (tables.Count > 0)
            {
                characters.RemoveWhere(code => tables.All(table => table.Contains(code)));
            }
        }
    }
}
