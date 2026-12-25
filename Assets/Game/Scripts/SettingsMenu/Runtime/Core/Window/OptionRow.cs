using System;
using System.Collections.Generic;
using R3;

namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Строка с выбором значения типа TValue.
    /// </summary>
    public class OptionRow<TValue> : IOptionRow, IDisposable
    {
        private readonly Func<TValue, string> m_GetTitle;
        private readonly List<TValue> m_Values = new();

        private readonly ReactiveProperty<IReadOnlyList<string>> m_Options = new(Array.Empty<string>());
        private readonly ReactiveProperty<int> m_SelectedIndex = new(0);
        private readonly ReactiveProperty<bool> m_IsVisible = new(true);
        private readonly ReactiveProperty<bool> m_IsInteractable = new(true);
        private readonly Subject<TValue> m_Chosen = new();

        public OptionRow(string title, Func<TValue, string> getTitle)
        {
            Title = title;
            m_GetTitle = getTitle;
        }

        public string Title { get; }
        public ReadOnlyReactiveProperty<IReadOnlyList<string>> Options => m_Options;
        public ReadOnlyReactiveProperty<int> SelectedIndex => m_SelectedIndex;
        public ReadOnlyReactiveProperty<bool> IsVisible => m_IsVisible;
        public ReadOnlyReactiveProperty<bool> IsInteractable => m_IsInteractable;

        /// <summary>
        /// Значение выбрал игрок. На <see cref="Select"/> не срабатывает.
        /// </summary>
        public Observable<TValue> Chosen => m_Chosen;

        public TValue Value => m_Values[m_SelectedIndex.Value];

        public void SetValues(IEnumerable<TValue> values)
        {
            m_Values.Clear();
            m_Values.AddRange(values);

            var titles = new List<string>();

            foreach (var value in m_Values)
            {
                titles.Add(m_GetTitle(value));
            }

            m_SelectedIndex.Value = 0;
            m_Options.Value = titles;
        }

        /// <summary>
        /// Показывает значение. Если такого в списке нет - первое.
        /// </summary>
        public void Select(TValue value)
        {
            m_SelectedIndex.Value = Math.Max(0, m_Values.IndexOf(value));
        }

        public void Choose(int index)
        {
            m_SelectedIndex.Value = index;
            m_Chosen.OnNext(Value);
        }

        public void SetVisible(bool isVisible)
        {
            m_IsVisible.Value = isVisible;
        }

        public void SetInteractable(bool isInteractable)
        {
            m_IsInteractable.Value = isInteractable;
        }

        public void Dispose()
        {
            m_Chosen.Dispose();
            m_IsInteractable.Dispose();
            m_IsVisible.Dispose();
            m_SelectedIndex.Dispose();
            m_Options.Dispose();
        }
    }
}
