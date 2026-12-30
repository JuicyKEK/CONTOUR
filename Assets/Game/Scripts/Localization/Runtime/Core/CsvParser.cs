using System.Collections.Generic;
using System.Text;

namespace Game.Scripts.Localization.Core
{
    /// <summary>
    /// Разбор CSV: ячейки в кавычках, переносы строк внутри них, разделитель "," или ";" (русский Excel сохраняет с ";").
    /// </summary>
    public static class CsvParser
    {
        /// <summary>
        /// Строки таблицы вместе с заголовком. Пустые строки пропускаются.
        /// </summary>
        public static List<List<string>> Parse(string text)
        {
            var rows = new List<List<string>>();
            var row = new List<string>();
            var cell = new StringBuilder();
            char delimiter = FindDelimiter(text);
            bool isQuoted = false;

            for (int i = 0; i < text.Length; i++)
            {
                char symbol = text[i];

                // Переносы строк Windows (\r\n -> \n) и BOM в начале файла.
                if (symbol == '\r' || symbol == '\uFEFF')
                {
                    continue;
                }

                if (isQuoted)
                {
                    if (symbol != '"')
                    {
                        cell.Append(symbol);
                    }
                    else if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        cell.Append('"');
                        i++;
                    }
                    else
                    {
                        isQuoted = false;
                    }
                }
                else if (symbol == '"' && cell.Length == 0)
                {
                    isQuoted = true;
                }
                else if (symbol == delimiter)
                {
                    EndCell(row, cell);
                }
                else if (symbol == '\n')
                {
                    EndCell(row, cell);
                    row = EndRow(rows, row);
                }
                else
                {
                    cell.Append(symbol);
                }
            }

            EndCell(row, cell);
            EndRow(rows, row);
            return rows;
        }

        private static void EndCell(List<string> row, StringBuilder cell)
        {
            row.Add(cell.ToString());
            cell.Clear();
        }

        private static List<string> EndRow(List<List<string>> rows, List<string> row)
        {
            if (row.Count > 1 || row[0].Length > 0)
            {
                rows.Add(row);
            }

            return new List<string>(row.Count);
        }

        private static char FindDelimiter(string text)
        {
            int commaCount = 0;
            int semicolonCount = 0;
            bool isQuoted = false;

            foreach (char symbol in text)
            {
                if (symbol == '"')
                {
                    isQuoted = !isQuoted;
                }
                else if (isQuoted)
                {
                    continue;
                }
                else if (symbol == ',')
                {
                    commaCount++;
                }
                else if (symbol == ';')
                {
                    semicolonCount++;
                }
                else if (symbol == '\n')
                {
                    break;
                }
            }

            return semicolonCount > commaCount ? ';' : ',';
        }
    }
}
