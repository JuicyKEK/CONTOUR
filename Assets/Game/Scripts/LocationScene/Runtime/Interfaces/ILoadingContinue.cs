using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game.Scripts.LocationScene.Runtime.Interfaces
{
    /// <summary>
    /// Экран загрузки после смерти игрока и после "Загрузить игру" из главного меню: значок загрузки останавливается,
    /// появляется "Нажмите для продолжения".
    /// </summary>
    public interface ILoadingContinue
    {
        /// <summary>
        /// Ждёт, пока игрок нажмёт любую клавишу или кнопку мыши и потом всё отпустит.
        /// </summary>
        UniTask WaitForContinueAsync(CancellationToken token);
    }
}
