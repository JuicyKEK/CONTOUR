using R3;

namespace Game.Scripts.InteractionObjects.Interfaces
{
    /// <summary>
    /// Дверь, которую выбивают (по сюжету): полотно вылетает из проёма. Состояние сохраняется (BreakableDoorStateSaver).
    /// </summary>
    public interface IBreakableDoor
    {
        public ReadOnlyReactiveProperty<bool> IsBroken { get; }

        /// <summary>
        /// Идёт <see cref="RestoreState"/>: виды, получив в этот момент изменение состояния, должны сразу встать в нужное
        /// положение - без полёта и звука.
        /// </summary>
        public bool IsRestoringState { get; }

        public void Break();

        /// <summary>
        /// Ставит двери сохранённое состояние (после загрузки локации) - без полёта и звука.
        /// </summary>
        public void RestoreState(bool isBroken);
    }
}
