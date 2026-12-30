using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;

namespace Game.Scripts.Localization.Core
{
    /// <summary>
    /// Порядок запасных шрифтов у шрифтов игры. У китайского и японского одни и те же коды иероглифов, а начертания разные,
    /// поэтому шрифт выбранного языка должен искаться первым. Меняются сами ассеты - порядок проекта возвращает
    /// <see cref="Dispose"/>, а в редакторе после Play ещё и LocalizedFontsPlayModeGuard.
    /// </summary>
    public class LocalizedFonts : IDisposable
    {
        private readonly IReadOnlyList<TMP_FontAsset> m_BaseFonts;
        private readonly List<List<TMP_FontAsset>> m_ProjectFallbacks = new();

        public LocalizedFonts(IReadOnlyList<TMP_FontAsset> baseFonts)
        {
            m_BaseFonts = baseFonts;

            foreach (var font in baseFonts)
            {
                m_ProjectFallbacks.Add(font.fallbackFontAssetTable);
            }
        }

        /// <param name="languageFont">Null - порядок проекта.</param>
        public void SetFirstFallback(TMP_FontAsset languageFont)
        {
            for (int i = 0; i < m_BaseFonts.Count; i++)
            {
                var fallbacks = m_ProjectFallbacks[i];

                if (languageFont != null)
                {
                    fallbacks = new List<TMP_FontAsset> { languageFont };
                    fallbacks.AddRange(m_ProjectFallbacks[i].Where(font => font != languageFont));
                }

                SetFallbacks(m_BaseFonts[i], fallbacks);
            }
        }

        public void Dispose()
        {
            SetFirstFallback(null);
        }

        private static void SetFallbacks(TMP_FontAsset font, List<TMP_FontAsset> fallbacks)
        {
            bool isSameOrder = font.fallbackFontAssetTable.SequenceEqual(fallbacks);
            font.fallbackFontAssetTable = fallbacks;

            if (!isSameOrder)
            {
                // Символы, найденные в запасных шрифтах, шрифт запоминает у себя - без этого остались бы прежние начертания.
                font.ReadFontAssetDefinition();
            }
        }
    }
}
