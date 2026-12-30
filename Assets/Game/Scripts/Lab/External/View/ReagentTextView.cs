using System;
using Game.Scripts.Lab.Runtime.Data;
using Game.Scripts.Localization.Core;
using R3;
using UnityEngine;

namespace Game.Scripts.Lab.View
{
    /// <summary>
    /// Строка на доске: слова написаны мелом на картинке, своя клетка листа на каждый язык текста, а цифру ставит рецепт
    /// (<see cref="ReagentRecipeSO"/>). Поменяли порядок в рецепте - поменялась и доска. Цифра берётся из названия реактива.
    /// Слизанную строку выключает флаг сюжета, смена языка её не возвращает.
    /// </summary>
    public class ReagentTextView : MonoBehaviour
    {
        [SerializeField] private ReagentRecipeSO m_Recipe;
        [Tooltip("Который по порядку реактив, с 1.")]
        [SerializeField, Min(1)] private int m_Number = 1;
        [Tooltip("Слова строки: показывают клетку листа со словами. Столбец - номер строки, ряд сверху - язык текста, размер клетки - Tiling материала.")]
        [SerializeField] private Renderer m_Words;
        [Tooltip("Знак на месте цифры: показывает клетку листа с цифрами.")]
        [SerializeField] private Renderer m_Digit;
        [Tooltip("Сколько клеток на листе с цифрами. Клетки 0-9 - сами цифры.")]
        [SerializeField, Min(1)] private int m_SheetCells = 16;

        private Material m_WordsMaterial;
        private Material m_Material;
        private IDisposable m_LanguageSubscription;

        private void Awake()
        {
            m_WordsMaterial = m_Words.material;

            if (m_Number > m_Recipe.Order.Count)
            {
                return;
            }

            foreach (char symbol in m_Recipe.Order[m_Number - 1].Label)
            {
                if (char.IsDigit(symbol))
                {
                    m_Material = m_Digit.material;
                    m_Material.mainTextureOffset = new Vector2((symbol - '0') / (float)m_SheetCells, 0f);
                    return;
                }
            }
        }

        private void OnEnable()
        {
            // Подписка сразу отдаёт и текущий язык.
            m_LanguageSubscription = Localizer.TextLanguage.Subscribe(ShowWords);
        }

        private void OnDisable()
        {
            m_LanguageSubscription.Dispose();
        }

        private void OnDestroy()
        {
            if (m_WordsMaterial != null)
            {
                Destroy(m_WordsMaterial);
            }

            if (m_Material != null)
            {
                Destroy(m_Material);
            }
        }

        private void ShowWords(GameLanguage language)
        {
            var cell = m_WordsMaterial.mainTextureScale;
            m_WordsMaterial.mainTextureOffset = new Vector2((m_Number - 1) * cell.x, 1f - ((int)language + 1) * cell.y);
        }
    }
}
