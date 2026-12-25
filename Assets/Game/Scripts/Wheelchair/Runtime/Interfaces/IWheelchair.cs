using R3;

namespace Game.Scripts.Wheelchair
{
    /// <summary>
    /// Кресло-каталка с монстром, состояние для видов. Даёт WheelchairController.
    /// </summary>
    public interface IWheelchair
    {
        ReadOnlyReactiveProperty<WheelchairPhase> Phase { get; }

        /// <summary>
        /// Сколько секунд идёт фаза - время её клипа. Считается в Pulling, Grabbing и Releasing.
        /// </summary>
        float PhaseTime { get; }

        ReadOnlyReactiveProperty<WheelchairMood> Mood { get; }

        /// <summary>
        /// Игрок стоит так, что может взяться за ручки.
        /// </summary>
        ReadOnlyReactiveProperty<bool> CanGrab { get; }

        /// <summary>
        /// Игрок взялся и ещё не нажал E, чтобы отпустить.
        /// </summary>
        ReadOnlyReactiveProperty<bool> IsGrabbed { get; }

        /// <summary>
        /// Игрок у ручек: с начала подтягивания и до возврата управления после отпускания.
        /// </summary>
        ReadOnlyReactiveProperty<bool> HasPlayer { get; }

        /// <summary>
        /// Кресло с ходу во что-то упёрлось; значение - скорость удара, м/с.
        /// </summary>
        Observable<float> Bumped { get; }

        void Grab();
        void Release();
    }
}
