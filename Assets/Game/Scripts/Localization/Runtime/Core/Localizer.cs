using System;
using R3;
using UnityEngine;
#if UNITY_EDITOR
using System.Collections.Generic;
#endif

namespace Game.Scripts.Localization.Core
{
    /// <summary>
    /// Языки игры и перевод текста. Статический, как <see cref="SettingsMenu.Core.GameSettingsSession"/>: надписи живут во
    /// всех сценах и создаются обычным Instantiate, без DI. Пока язык никто не поставил (сцену запустили без меню), он
    /// русский, а текст показывается как есть.
    /// </summary>
    public static class Localizer
    {
        private static ReactiveProperty<GameLanguage> s_TextLanguage = new(GameLanguage.Russian);
        private static ReactiveProperty<GameLanguage> s_AudioLanguage = new(GameLanguage.Russian);
        private static TranslationTable s_Table;

        public static ReadOnlyReactiveProperty<GameLanguage> TextLanguage => s_TextLanguage;
        public static ReadOnlyReactiveProperty<GameLanguage> AudioLanguage => s_AudioLanguage;

        /// <param name="table">Переводы на этот язык. Null - переводить не нужно: игра написана на русском.</param>
        public static void SetTextLanguage(GameLanguage language, TranslationTable table)
        {
            s_Table = table;
            s_TextLanguage.Value = language;
        }

        public static void SetAudioLanguage(GameLanguage language)
        {
            s_AudioLanguage.Value = language;
        }

        /// <summary>
        /// Перевод на выбранный язык. Если его нет - тот же текст.
        /// </summary>
        public static string Translate(string text)
        {
            return TryTranslate(text, out string translation) ? translation : text;
        }

        /// <returns>false - переводить не нужно (язык русский, текст пустой) или перевода нет.</returns>
        public static bool TryTranslate(string text, out string translation)
        {
            translation = null;

            if (s_Table == null || string.IsNullOrEmpty(text))
            {
                return false;
            }

            if (s_Table.TryTranslate(text, out translation))
            {
                return true;
            }

#if UNITY_EDITOR
            ReportMissing(text);
#endif
            return false;
        }

        /// <summary>
        /// Текст с подстановкой: ключ в таблице - сам шаблон с {0}. Строки в аргументах тоже переводятся.
        /// </summary>
        public static string Format(string template, params object[] args)
        {
            return string.Format(Translate(template), Array.ConvertAll(args, TranslateArgument));
        }

        private static object TranslateArgument(object argument)
        {
            return argument is string text ? Translate(text) : argument;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            s_Table = null;
            s_TextLanguage = new ReactiveProperty<GameLanguage>(GameLanguage.Russian);
            s_AudioLanguage = new ReactiveProperty<GameLanguage>(GameLanguage.Russian);
#if UNITY_EDITOR
            s_Reported.Clear();
#endif
        }

#if UNITY_EDITOR
        private static readonly HashSet<string> s_Reported = new();

        private static void ReportMissing(string text)
        {
            if (HasCyrillic(text) && s_Reported.Add(text))
            {
                Debug.LogWarning($"[Localization] Нет перевода ({s_TextLanguage.Value}): '{text}'");
            }
        }

        private static bool HasCyrillic(string text)
        {
            foreach (char symbol in text)
            {
                if (symbol >= '\u0400' && symbol <= '\u04FF')
                {
                    return true;
                }
            }

            return false;
        }
#endif
    }
}
