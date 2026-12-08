using Game.Scripts.InfectionZone.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.InfectionZone.External.Controllers
{
    /// <summary>
    /// Триггер-область на уровне (статический коллайдер с IsTrigger = true), покрывающий
    /// физическую территорию зоны. Сообщает <see cref="IPlayerInfectionZoneTracker"/> о входе/выходе
    /// игрока, а тот определяет текущую зону - при её смене HUD показывает уровень заражения новой зоны
    /// (см. InfectionLevelHudController).
    ///
    /// Настройка: GameObject с коллайдером (или несколькими) по границам зоны, ссылка на зону в m_ZoneSource.
    /// Зона в другой сцене (подъезд считается территорией ЖК) - вместо ссылки её Id в m_ZoneId: зона берётся из реестра
    /// (<see cref="IInfectionZoneRegistry"/>), когда её сцена загружена, и отпускается, когда сцена выгружается. Пока зоны нет,
    /// триггер помнит, что игрок внутри, и сообщает о входе, как только зона появится.
    /// Триггеры соседних зон могут перекрываться на стыке, у одной зоны может быть несколько триггеров.
    /// При добавлении компонента коллайдер сам становится триггером, а объект - слоем Ignore Raycast
    /// (иначе большие триггеры перехватывают лучи взаимодействия игрока).
    ///
    /// Анимированный показ изменения уровня (<see cref="IInfectionLevelHud.ShowLevelChange"/>) сюда
    /// намеренно не вынесен - его вызывают напрямую скрипты, которыми меняется заражение
    /// (<see cref="InfectionCleanupObject"/>, <see cref="InfectionSpreadObject"/>,
    /// <see cref="Runtime.Controllers.StoryInfectionTrigger"/>).
    /// </summary>
    [JDIMonoController]
    public class InfectionZoneAreaTrigger : MonoBehaviour, ISequence
    {
        private const int IgnoreRaycastLayer = 2;

        [Header("Ссылка на зону")]
        [Tooltip("Зона, территорию которой покрывает этот триггер.")]
        [SerializeField] private MonoBehaviour m_ZoneSource; // должен реализовывать IInfectionZone

        [Tooltip("Или Id зоны из другой сцены (например HousingComplex) - если ссылка выше пуста. Зона берётся из реестра, " +
                 "пока её сцена загружена.")]
        [SerializeField] private string m_ZoneId;

        [Header("Игрок")]
        [Tooltip("Тег объекта игрока - вход коллайдера с этим тегом в триггер считается 'входом в зону'.")]
        [SerializeField] private string m_PlayerTag = "Player";

        [Inject] private IPlayerInfectionZoneTracker m_ZoneTracker;
        [Inject] private IInfectionZoneRegistry m_Registry;

        private IInfectionZone m_Zone;
        private IInfectionZoneRegistry m_SubscribedRegistry;
        private bool m_UsesZoneId;
        private int m_PlayerOverlapCount;

        /// <summary>
        /// Зона, территорию которой покрывает этот триггер (например боты по ней определяют свою зону
        /// и ищут игрока по всей зоне).
        /// </summary>
        public IInfectionZone Zone => m_Zone ?? m_ZoneSource as IInfectionZone;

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

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            // Зона по Id: берём её, если её сцена уже загружена, и следим за реестром - сцена зоны может загрузиться
            // позже или выгрузиться, пока триггер на месте.
            if (!m_UsesZoneId || m_Registry == null || m_SubscribedRegistry != null)
            {
                return;
            }

            m_SubscribedRegistry = m_Registry;
            m_SubscribedRegistry.ZoneRegistered += OnZoneRegistered;
            m_SubscribedRegistry.ZoneUnregistering += OnZoneUnregistering;
            BindZone(m_SubscribedRegistry.GetZone(m_ZoneId));
        }

        private void Awake()
        {
            m_Zone = m_ZoneSource as IInfectionZone;
            m_UsesZoneId = m_Zone == null && !string.IsNullOrEmpty(m_ZoneId);

            if (m_Zone == null && !m_UsesZoneId)
            {
                Debug.LogError($"[InfectionZoneAreaTrigger] {name}: m_ZoneSource должен реализовывать IInfectionZone (или задайте m_ZoneId).", this);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag(m_PlayerTag))
            {
                return;
            }

            // Пересечение помним и без зоны: зона по Id может появиться позже (её сцена ещё грузится).
            m_PlayerOverlapCount++;

            if (m_Zone != null)
            {
                m_ZoneTracker?.EnterZone(m_Zone);
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (m_PlayerOverlapCount == 0 || !other.CompareTag(m_PlayerTag))
            {
                return;
            }

            m_PlayerOverlapCount--;

            if (m_Zone != null)
            {
                m_ZoneTracker?.ExitZone(m_Zone);
            }
        }

        private void OnDisable()
        {
            // При выключении триггера Unity не присылает OnTriggerExit - снимаем пересечения сами.
            while (m_PlayerOverlapCount > 0)
            {
                m_PlayerOverlapCount--;

                if (m_Zone != null)
                {
                    m_ZoneTracker?.ExitZone(m_Zone);
                }
            }
        }

        private void OnDestroy()
        {
            if (m_SubscribedRegistry != null)
            {
                m_SubscribedRegistry.ZoneRegistered -= OnZoneRegistered;
                m_SubscribedRegistry.ZoneUnregistering -= OnZoneUnregistering;
                m_SubscribedRegistry = null;
            }
        }

        private void OnZoneRegistered(IInfectionZone zone)
        {
            if (zone != null && zone.ZoneId == m_ZoneId)
            {
                BindZone(zone);
            }
        }

        private void OnZoneUnregistering(IInfectionZone zone)
        {
            if (zone != null && ReferenceEquals(zone, m_Zone))
            {
                BindZone(null);
            }
        }

        /// <summary>
        /// Сменить зону по Id: игрок, который уже стоит в триггере, выходит из прежней зоны и входит в новую
        /// (столько раз, сколько коллайдеров триггера он пересекает).
        /// </summary>
        private void BindZone(IInfectionZone zone)
        {
            if (ReferenceEquals(zone, m_Zone))
            {
                return;
            }

            if (m_Zone != null)
            {
                for (int i = 0; i < m_PlayerOverlapCount; i++)
                {
                    m_ZoneTracker?.ExitZone(m_Zone);
                }
            }

            m_Zone = zone;

            if (m_Zone != null)
            {
                for (int i = 0; i < m_PlayerOverlapCount; i++)
                {
                    m_ZoneTracker?.EnterZone(m_Zone);
                }
            }
        }
    }
}
