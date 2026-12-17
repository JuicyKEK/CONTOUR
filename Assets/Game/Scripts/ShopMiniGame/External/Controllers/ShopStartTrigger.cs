using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.ShopMiniGame.Controllers
{
    /// <summary>
    /// Триггер старта мини-игры: игрок вошёл в коллайдер - IShopMiniGameCommands.StartGame. Игра стартует один раз,
    /// повторные входы ничего не делают. При добавлении компонента коллайдер сам становится триггером, а объект - слоем
    /// Ignore Raycast (как у LocationTransitionGate), чтобы триггер не перехватывал лучи взаимодействия игрока.
    /// </summary>
    [JDIMonoController]
    public class ShopStartTrigger : MonoBehaviour
    {
        private const int IgnoreRaycastLayer = 2;

        [Tooltip("Тег объекта игрока.")]
        [SerializeField] private string m_PlayerTag = "Player";

        [Inject] private IShopMiniGameCommands m_MiniGame;

        private void Reset()
        {
            var trigger = GetComponent<Collider>();

            if (trigger == null)
            {
                trigger = gameObject.AddComponent<BoxCollider>();
            }

            trigger.isTrigger = true;
            gameObject.layer = IgnoreRaycastLayer;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (m_MiniGame == null || !other.CompareTag(m_PlayerTag))
            {
                return;
            }

            m_MiniGame.StartGame();
        }
    }
}
