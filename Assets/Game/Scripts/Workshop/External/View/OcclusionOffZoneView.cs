using UnityEngine;

namespace Game.Scripts.Workshop.View
{
    /// <summary>
    /// Зона у проёма, которого не было, когда запекали отсечение (Occlusion Culling) хаба: там на его месте стена, и хаб
    /// через проём рисуется не весь. Пока игрок в зоне, камера запечённым отсечением не пользуется.
    /// Стоит на объекте с коллайдером-триггером. После нового запекания хаба вместе с проёмами зона не нужна.
    /// </summary>
    public class OcclusionOffZoneView : MonoBehaviour
    {
        private const int IgnoreRaycastLayer = 2;

        [Tooltip("Тег объекта игрока.")]
        [SerializeField] private string m_PlayerTag = "Player";

        private Camera m_Camera;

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
            if (!other.CompareTag(m_PlayerTag) || m_Camera != null)
            {
                return;
            }

            m_Camera = Camera.main;

            if (m_Camera != null)
            {
                m_Camera.useOcclusionCulling = false;
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.CompareTag(m_PlayerTag))
            {
                Restore();
            }
        }

        private void OnDisable()
        {
            Restore();
        }

        private void Restore()
        {
            if (m_Camera != null)
            {
                m_Camera.useOcclusionCulling = true;
            }

            m_Camera = null;
        }
    }
}
