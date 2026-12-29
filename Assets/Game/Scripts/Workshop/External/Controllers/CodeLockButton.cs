using Game.Scripts.Contracts;
using R3;
using UnityEngine;

namespace Game.Scripts.Workshop.Controllers
{
    /// <summary>
    /// Кнопка кодового замка с одной цифрой. Коллайдер кнопки - на этом же объекте.
    /// </summary>
    public class CodeLockButton : MonoBehaviour, IInteraction
    {
        [SerializeField] private CodeLock m_Lock;
        [SerializeField, Range(0, 9)] private int m_Digit;

        private readonly Subject<Unit> m_Pressed = new();

        public int Digit => m_Digit;

        /// <summary>Кнопку вдавили - даже если замок её сейчас не слушает.</summary>
        public Observable<Unit> Pressed => m_Pressed;

        public void Interact()
        {
            m_Lock.Press(m_Digit);
            m_Pressed.OnNext(Unit.Default);
        }

        private void OnDestroy()
        {
            m_Pressed.Dispose();
        }
    }
}
