using UnityEngine;

namespace Game.Scripts.Workshop.Runtime.Data
{
    /// <summary>
    /// Код кодового замка. Лежит отдельным ассетом: один и тот же код проверяет замок и показывает игроку то, откуда он его
    /// узнаёт.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Workshop/Door Code", fileName = "DoorCode")]
    public class DoorCodeSO : ScriptableObject
    {
        [Tooltip("Цифры кода, например 4815. Пусто - верного кода ещё нет: замок набирается, но не открывается.")]
        [SerializeField] private string m_Code;

        public string Code => m_Code;

        public bool IsRight(string input)
        {
            return !string.IsNullOrEmpty(m_Code) && input == m_Code;
        }
    }
}
