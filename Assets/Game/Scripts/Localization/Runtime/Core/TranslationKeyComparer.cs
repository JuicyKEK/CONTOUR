using System;
using System.Collections.Generic;

namespace Game.Scripts.Localization.Core
{
    /// <summary>
    /// Сравнивает тексты без пробелов и переносов по краям - так же, как после Trim(), но не создавая новую строку на
    /// каждый поиск.
    /// </summary>
    public class TranslationKeyComparer : IEqualityComparer<string>
    {
        public bool Equals(string x, string y)
        {
            return x.AsSpan().Trim().SequenceEqual(y.AsSpan().Trim());
        }

        public int GetHashCode(string text)
        {
            int hash = 17;

            foreach (char symbol in text.AsSpan().Trim())
            {
                hash = unchecked(hash * 31 + symbol);
            }

            return hash;
        }
    }
}
