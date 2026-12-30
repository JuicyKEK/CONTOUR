using System;
using TMPro;
using UnityEngine;

namespace Game.Scripts.Localization.Data
{
    [Serializable]
    public class TextLanguageOption : LanguageOption
    {
        [Tooltip("Название колонки в таблице переводов.")]
        [SerializeField] private string m_Column;

        [Tooltip("Запасной шрифт, который на этом языке ищется первым. Пусто - порядок остаётся как в шрифтах.")]
        [SerializeField] private TMP_FontAsset m_FirstFallbackFont;

        public string Column => m_Column;
        public TMP_FontAsset FirstFallbackFont => m_FirstFallbackFont;
    }
}
