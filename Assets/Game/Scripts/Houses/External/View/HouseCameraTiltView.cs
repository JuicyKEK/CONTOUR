using Game.Scripts.Houses.Runtime.Core;
using Game.Scripts.Houses.Runtime.Data;
using Game.Scripts.Houses.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Houses.View
{
    /// <summary>
    /// Голова игрока держится прямо, пока дом кренится: комната видна наклонённой, а мир за окном - почти ровно. Работает,
    /// только пока игрок в локации: пришёл - на его камеру добавляется HouseCameraTilt, ушёл - убирается.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(157)]
    public class HouseCameraTiltView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [SerializeField] private HouseSwaySettingsSO m_Settings;

        [Inject] private IHouseSway m_Sway;
        [Inject] private IHousesPlayerPlace m_Place;

        private HouseCameraTilt m_Tilt;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
        }

        public void CustomUpdate()
        {
            if (!m_Sway.IsActive)
            {
                Remove();
                return;
            }

            if (m_Tilt == null)
            {
                m_Tilt = m_Place.Player.CameraTransform.gameObject.AddComponent<HouseCameraTilt>();
            }

            m_Tilt.Tilt = SwayRotation.Scale(m_Sway.Upright, m_Settings.CameraTilt);
        }

        private void Remove()
        {
            if (m_Tilt != null)
            {
                Destroy(m_Tilt);
                m_Tilt = null;
            }
        }

        private void OnDisable()
        {
            Remove();
        }
    }
}
