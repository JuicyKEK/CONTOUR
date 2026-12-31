using AZE.AdvancedFirstPerson;
using Game.Scripts.Houses.Runtime.Core;
using Game.Scripts.Houses.Runtime.Interfaces;
using Game.Scripts.Houses.Zones;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Houses.Controllers
{
    /// <summary>
    /// Где игрок: в этой ли локации, на каком уступе, в укрытии ли. Спрашивает зоны каждый кадр, раньше остальных
    /// контроллеров домов. Локация может быть загружена, а игрок - ещё или уже в другом месте (дверь, лифт), поэтому всё,
    /// что меняет игрока и тяжесть, смотрит на <see cref="IsInArea"/>.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(140)]
    [DisallowMultipleComponent]
    public class HousesPlayerPlaceController : MonoBehaviour, IHousesPlayerPlace, ISequence, IUpdateSequence
    {
        [Tooltip("Вся локация с запасом: балкон у двери (без каморки), дом, пустота под ним (падение), лифт. Вышел - всё как везде.")]
        [SerializeField] private BoxCollider m_Area;

        [Tooltip("Объект, под которым лежат все зоны: уступы, укрытия, место без качки.")]
        [SerializeField] private Transform m_ZonesRoot;

        // Сцена запущена без ядра игры - игрока нет.
        [Inject(IsOptional = true)] private IPlayerMoveController m_MoveController;

        private LedgeZone[] m_Ledges;
        private ShelterZone[] m_Shelters;
        private SwayRestZone[] m_RestZones;

        public PlayerMovementStateMachine Player { get; private set; }
        public Vector3 Feet { get; private set; }
        public bool IsInArea { get; private set; }
        public bool IsAtRest { get; private set; }
        public bool IsSheltered { get; private set; }
        public bool IsIndoors { get; private set; }
        public IColossusLedge Ledge { get; private set; }

        public void MethodInit()
        {
            m_Ledges = m_ZonesRoot.GetComponentsInChildren<LedgeZone>(true);
            m_Shelters = m_ZonesRoot.GetComponentsInChildren<ShelterZone>(true);
            m_RestZones = m_ZonesRoot.GetComponentsInChildren<SwayRestZone>(true);
        }

        public void MethodStart()
        {
            Refresh();
        }

        public void CustomUpdate()
        {
            Refresh();
        }

        private void Refresh()
        {
            Player = m_MoveController as PlayerMovementStateMachine;

            if (Player == null)
            {
                IsInArea = false;
                return;
            }

            Feet = Player.transform.position;
            IsInArea = BoxArea.Contains(m_Area, Feet);
            var shelter = IsInArea ? Find(m_Shelters) : null;
            IsSheltered = shelter != null;
            IsIndoors = IsSheltered && shelter.IsIndoors;
            IsAtRest = IsInArea && Find(m_RestZones) != null;
            Ledge = IsInArea && !IsSheltered ? Find(m_Ledges) : null;
        }

        private T Find<T>(T[] zones) where T : HousesZone
        {
            foreach (var zone in zones)
            {
                if (zone != null && zone.isActiveAndEnabled && zone.Contains(Feet))
                {
                    return zone;
                }
            }

            return null;
        }
    }
}
