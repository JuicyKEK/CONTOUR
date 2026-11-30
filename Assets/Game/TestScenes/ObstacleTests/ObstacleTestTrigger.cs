using UnityEngine;
using UnityEngine.Events;

namespace Game.TestScenes.ObstacleTests
{
    /// <summary>
    /// Только для тестовой сцены препятствий: игрок вошёл в триггер - вызывается событие (например включить монстра
    /// и пустить его в погоню). Срабатывает один раз. Объект стоит на слое Ignore Raycast, чтобы не перехватывать луч
    /// взаимодействия.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class ObstacleTestTrigger : MonoBehaviour
    {
        [SerializeField] private string m_PlayerTag = "Player";

        [Tooltip("Что происходит, когда игрок вошёл в триггер.")]
        [SerializeField] private UnityEvent m_OnPlayerEnter = new();

        private bool m_IsTriggered;

        private void OnTriggerEnter(Collider other)
        {
            if (m_IsTriggered || !other.CompareTag(m_PlayerTag))
            {
                return;
            }

            m_IsTriggered = true;
            m_OnPlayerEnter.Invoke();
        }
    }
}
