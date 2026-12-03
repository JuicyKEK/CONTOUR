using UnityEngine;

namespace Game.Scripts.ShaderPrewarm.Runtime.Interfaces
{
    /// <summary>
    /// Эффект, который можно заранее показать камере прогрева (<see cref="IShaderPrewarmService"/>): плавление
    /// аномалии, разрастание гнезда, появление объектов при росте заражения. Сам эффект при этом не запускается -
    /// источник только ставит его временные копии через <see cref="IShaderPrewarmContext"/>.
    /// </summary>
    public interface IShaderPrewarmSource
    {
        /// <summary>
        /// Что это за эффект - для строки в консоль (например "плавление").
        /// </summary>
        string PrewarmLabel { get; }

        /// <summary>
        /// Есть что показать: эффект подготовлен и ещё не начался (не плавится, не разросся). Проверяется в момент показа.
        /// </summary>
        bool IsPrewarmReady { get; }

        /// <summary>
        /// Где эффект в мире: камера прогрева встанет рядом и посмотрит на эти границы - так в кадр попадёт тот же
        /// свет, что и у игрока, который смотрит туда. false - показывать нечего.
        /// </summary>
        bool TryGetPrewarmBounds(out Bounds bounds);

        /// <summary>
        /// Поставить временные копии эффекта (context.AddMesh, AddParticles, AddDecal) и вызвать context.Render().
        /// Всё происходит в одном вызове: копии рисуются только камерой прогрева и сразу убираются.
        /// </summary>
        void Prewarm(IShaderPrewarmContext context);
    }
}
