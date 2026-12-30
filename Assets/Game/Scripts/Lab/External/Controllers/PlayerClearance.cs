using System;
using Game.Scripts.Contracts;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Lab.Controllers
{
    /// <summary>
    /// Объект появился там, где стоит игрок (заразилась зона, и проход зарос): видно его сразу, а твёрдым для игрока он
    /// становится, только когда игрок вышел из его объёма. Игрока не выталкивает, и внутри он не застревает. Объект таял,
    /// игрок пошёл сквозь него, и он снова вырос (InfectionCleanupMeltView вернул коллайдеры) - то же самое.
    /// Вешается на корень объекта, который включает и выключает InfectionRangeObject.
    /// </summary>
    [JDIMonoController]
    public class PlayerClearance : MonoBehaviour, IUpdateSequence
    {
        [Tooltip("Объём объекта: коробка-триггер вокруг всех его коллайдеров.")]
        [SerializeField] private BoxCollider m_Volume;
        [Tooltip("Запас вокруг объёма, м: примерно радиус игрока.")]
        [SerializeField, Min(0f)] private float m_Margin = 0.45f;

        [Inject(IsOptional = true)] private IPlayerLocator m_PlayerLocator;

        private Collider[] m_Colliders = Array.Empty<Collider>();
        private Collider m_Player;
        private bool m_IsPassable;

        private void OnEnable()
        {
            m_Colliders = Array.FindAll(GetComponentsInChildren<Collider>(true), item => !item.isTrigger);
            m_IsPassable = true;
            CustomUpdate();
        }

        public void CustomUpdate()
        {
            if (!isActiveAndEnabled)
            {
                return;
            }

            if (!m_Volume.enabled)
            {
                m_IsPassable = true;
                return;
            }

            if (!m_IsPassable)
            {
                return;
            }

            var player = m_PlayerLocator?.PlayerTransform;

            if (player == null)
            {
                return;
            }

            if (m_Player == null)
            {
                m_Player = player.GetComponentInChildren<CharacterController>();
            }

            m_IsPassable = IsInside(player.position);

            if (m_Player == null)
            {
                return;
            }

            // Каждый кадр: включённый заново коллайдер забывает, с кем он не сталкивается.
            foreach (var item in m_Colliders)
            {
                if (item != null && item.enabled && item.gameObject.activeInHierarchy)
                {
                    Physics.IgnoreCollision(m_Player, item, m_IsPassable);
                }
            }
        }

        private bool IsInside(Vector3 position)
        {
            var area = m_Volume.transform;
            var local = area.InverseTransformPoint(position) - m_Volume.center;
            var scale = area.lossyScale;
            var half = m_Volume.size * 0.5f;

            return Mathf.Abs(local.x) <= half.x + m_Margin / Mathf.Abs(scale.x)
                   && Mathf.Abs(local.z) <= half.z + m_Margin / Mathf.Abs(scale.z)
                   && local.y >= -half.y - 2f && local.y <= half.y + 0.2f;
        }
    }
}
