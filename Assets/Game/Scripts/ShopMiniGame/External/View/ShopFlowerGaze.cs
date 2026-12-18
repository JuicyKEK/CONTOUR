using UnityEngine;

namespace Game.Scripts.ShopMiniGame.View
{
    /// <summary>Глаз в сердцевине цветка смотрит на игрока в пределах своего сектора.</summary>
    [DisallowMultipleComponent]
    public sealed class ShopFlowerGaze : MonoBehaviour
    {
        [SerializeField, Range(0f, 70f)] private float m_MaxAngle = 43f;
        [SerializeField, Min(0f)] private float m_Range = 11f;
        [SerializeField, Min(0f)] private float m_Speed = 90f;
        private Camera m_Camera;
        private Quaternion m_Rest;

        private void Awake()
        {
            m_Rest = transform.localRotation;
        }

        private void LateUpdate()
        {
            if (m_Camera == null || !m_Camera.isActiveAndEnabled)
            {
                m_Camera = Camera.main;
            }

            Quaternion target = m_Rest;
            if (m_Camera != null)
            {
                Vector3 offset = m_Camera.transform.position - transform.position;
                if (offset.sqrMagnitude < m_Range * m_Range && offset.sqrMagnitude > 0.0001f)
                {
                    Vector3 local = transform.parent != null
                        ? transform.parent.InverseTransformDirection(offset)
                        : offset;
                    Vector3 forward = m_Rest * Vector3.back;
                    if (Vector3.Dot(local, forward) > 0f)
                    {
                        Quaternion follow = Quaternion.FromToRotation(forward, local.normalized) * m_Rest;
                        target = Quaternion.RotateTowards(m_Rest, follow, m_MaxAngle);
                    }
                }
            }

            transform.localRotation = Quaternion.RotateTowards(
                transform.localRotation, target, m_Speed * Time.deltaTime);
        }
    }
}
