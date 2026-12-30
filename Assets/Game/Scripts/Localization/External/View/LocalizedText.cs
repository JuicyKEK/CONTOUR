using System;
using Game.Scripts.Localization.Core;
using R3;
using TMPro;
using UnityEngine;

namespace Game.Scripts.Localization.View
{
    /// <summary>
    /// Показывает текст надписи на выбранном языке. Сам текст в компоненте TMP остаётся русским - он и есть ключ, поэтому
    /// вешать можно и на надпись, которую пишет код.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TMP_Text))]
    public class LocalizedText : MonoBehaviour, ITextPreprocessor
    {
        private TMP_Text m_Text;
        private IDisposable m_LanguageSubscription;

        private void Awake()
        {
            m_Text = GetComponent<TMP_Text>();
            m_Text.textPreprocessor = this;
        }

        private void OnEnable()
        {
            // Выключенной надписи подписка не нужна: при включении TMP сам разбирает текст заново.
            m_LanguageSubscription = Localizer.TextLanguage.Skip(1).Subscribe(_ => m_Text.SetAllDirty());
        }

        private void OnDisable()
        {
            m_LanguageSubscription.Dispose();
        }

        /// <summary>
        /// Зовёт TMP каждый раз, когда разбирает текст.
        /// </summary>
        public string PreprocessText(string text)
        {
            return Localizer.Translate(text);
        }
    }
}
