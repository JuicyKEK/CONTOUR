using System;
using System.Collections.Generic;
using Game.Scripts.Localization.Core;
using TMPro;
using UnityEngine;

namespace Game.Scripts.Localization.EditorTools
{
    /// <summary>
    /// Как собрать один запасной шрифт.
    /// </summary>
    [Serializable]
    public class LocalizationFontRecipe
    {
        [Tooltip("Какой шрифт пересобирать. Пусто - создастся рядом с исходным и запишется сюда.")]
        [SerializeField] private TMP_FontAsset m_FontAsset;
        [SerializeField] private Font m_SourceFont;

        [Header("Символы")]
        [Tooltip("Все символы колонок этих языков из таблицы и названия самих языков.")]
        [SerializeField] private GameLanguage[] m_Languages;

        [Tooltip("Символы, которые нужны всегда.")]
        [SerializeField, TextArea] private string m_Characters;

        [Tooltip("То же диапазонами кодов Юникода, через запятую: 0020-007E, 3000-3002.")]
        [SerializeField] private string m_Ranges;

        [Tooltip("Шрифты, для которых этот - запасной. Символ не собирается, если он есть в каждом из них.")]
        [SerializeField] private TMP_FontAsset[] m_BaseFonts;

        [Header("Атлас")]
        [Tooltip("Размер символа в атласе, пикселей.")]
        [SerializeField, Range(16, 128)] private int m_PointSize = 48;

        [Tooltip("Отступ вокруг символа, пикселей. Обводка и утолщение не могут быть шире его.")]
        [SerializeField, Range(1, 32)] private int m_Padding = 5;

        [Tooltip("Больше этого атлас не станет. Сам размер подбирается - наименьший, в который помещаются все символы.")]
        [SerializeField, Min(256)] private int m_MaxAtlasSize = 2048;

        [Tooltip("Сколько прибавить к значениям SDF (0-255): граница символа сдвигается наружу. Сдвиг в пикселях атласа - " +
                 "примерно Thickening * (Padding + 1) / 128.")]
        [SerializeField, Range(0, 100)] private int m_Thickening;

        public TMP_FontAsset FontAsset
        {
            get => m_FontAsset;
            set => m_FontAsset = value;
        }

        public Font SourceFont => m_SourceFont;
        public IReadOnlyList<GameLanguage> Languages => m_Languages;
        public string Characters => m_Characters;
        public string Ranges => m_Ranges;
        public IReadOnlyList<TMP_FontAsset> BaseFonts => m_BaseFonts;
        public int PointSize => m_PointSize;
        public int Padding => m_Padding;
        public int MaxAtlasSize => m_MaxAtlasSize;
        public int Thickening => m_Thickening;
    }
}
