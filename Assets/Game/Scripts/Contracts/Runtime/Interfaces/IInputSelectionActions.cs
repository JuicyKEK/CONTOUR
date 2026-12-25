using System;

namespace Game.Scripts.Contracts
{
    public interface IInputSelectionActions
    {
        void AddScrollMouseAction(Action<float> action);
        void AddPressKeyboardNumbersAction(Action<int> action);
    }
}