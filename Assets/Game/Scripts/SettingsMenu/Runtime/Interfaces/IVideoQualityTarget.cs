using System;
using UnityEngine.Rendering.Universal;

namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Что параметр графики может поменять. Всё, что он не тронул, остаётся как в проекте.
    /// </summary>
    public interface IVideoQualityTarget
    {
        /// <summary>
        /// Копия URP-ассета проекта на время игры. Сам ассет не меняется.
        /// </summary>
        UniversalRenderPipelineAsset Pipeline { get; }

        /// <summary>
        /// Записывает в <see cref="Pipeline"/> поля, для которых в URP нет открытых свойств: имена полей объекта fields
        /// должны совпадать с именами сериализуемых полей ассета.
        /// </summary>
        void OverwritePipeline(object fields);

        /// <summary>
        /// Рендерер, которым рисуют камеры. Берётся из списка рендереров URP-ассета.
        /// </summary>
        void SetRenderer(ScriptableRendererData renderer);

        /// <summary>
        /// Сглаживание камеры игрока.
        /// </summary>
        void SetAntialiasing(AntialiasingMode mode, AntialiasingQuality quality);

        /// <summary>
        /// Меняет настройку вне URP-ассета (например из QualitySettings) и запоминает значение проекта, чтобы вернуть его,
        /// когда параметр снова станет максимальным. key - любое постоянное имя этой настройки.
        /// </summary>
        void Override<T>(string key, Func<T> read, Action<T> write, T value);
    }
}
