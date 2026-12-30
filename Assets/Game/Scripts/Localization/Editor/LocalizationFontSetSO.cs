using System.Collections.Generic;
using Game.Scripts.Localization.Data;
using UnityEngine;

namespace Game.Scripts.Localization.EditorTools
{
    /// <summary>
    /// Запасные шрифты для языков, символов которых нет в шрифтах игры. Собирает их <see cref="LocalizationFontBuilder"/>.
    /// Нужен только в редакторе.
    /// </summary>
    [CreateAssetMenu(fileName = "LocalizationFontSet", menuName = "Game/Settings/Localization Font Set")]
    public class LocalizationFontSetSO : ScriptableObject
    {
        [Tooltip("Откуда брать таблицу переводов и названия языков.")]
        [SerializeField] private LocalizationConfig m_Config;
        [SerializeField] private LocalizationFontRecipe[] m_Fonts;

        public LocalizationConfig Config => m_Config;
        public IReadOnlyList<LocalizationFontRecipe> Fonts => m_Fonts;
    }
}
