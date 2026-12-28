using System;

namespace Game.Scripts.Contracts
{
    public interface IInputActions
    {
        void AddPressingButtonFAction(Action action);
        void AddPressingButtonRAction(Action action);
        void AddPressingButtonEAction(Action action);
        void AddReleasingButtonEAction(Action action);

        /// <summary>
        /// E нажали, пока управление у игрока отобрано (открыто окно). Нажатие, которым окно открыли, сюда не приходит.
        /// </summary>
        void AddPressingButtonEWithoutControlAction(Action action);

        void AddPressingButtonTabAction(Action action);
        void AddPressingMouseLeftButtonDownAction(Action action);
        void AddPressingMouseLeftButtonUpAction(Action action);
        void AddPressingMouseESCAction(Action action);
    }
}