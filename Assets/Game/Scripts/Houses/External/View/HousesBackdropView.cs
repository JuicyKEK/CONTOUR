using System;
using Game.Scripts.Contracts;
using Game.Scripts.Houses.Runtime.Core;
using Game.Scripts.LocationScene.Runtime.Data;
using Game.Scripts.LocationScene.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Houses.View
{
    /// <summary>
    /// Вид за решёткой двери: небо, соседние дома, подставной главный дом. Есть, только пока его видно: игрок в каморке или у
    /// открытой двери в неё, а потом - всё время, пока игрок в самих домах. В столовой он не рисуется.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(120)]
    public class HousesBackdropView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [Tooltip("Локация подвешенных домов: пока игрок в ней, вид есть всегда.")]
        [SerializeField] private LocationDefinitionSO m_Location;
        [Tooltip("Коробки, из которых вид виден: каморка и место перед её дверью. Проверяется, где ноги игрока.")]
        [SerializeField] private BoxCollider[] m_Areas = Array.Empty<BoxCollider>();
        [Tooltip("Что показывать. В сцене выключено.")]
        [SerializeField] private GameObject[] m_Objects = Array.Empty<GameObject>();

        // В сцене без ядра игры загрузчика и игрока нет: вид остаётся, как в сцене.
        [Inject(IsOptional = true)] private ILocationSceneService m_LocationService;
        [Inject(IsOptional = true)] private IPlayerLocator m_PlayerLocator;

        private bool m_IsShown;
        private bool m_IsStarted;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_LocationService == null || m_PlayerLocator == null)
            {
                return;
            }

            m_IsStarted = true;
            m_IsShown = IsNeeded();
            Apply();
        }

        public void CustomUpdate()
        {
            if (!m_IsStarted || IsNeeded() == m_IsShown)
            {
                return;
            }

            m_IsShown = !m_IsShown;
            Apply();
        }

        private bool IsNeeded()
        {
            if (m_LocationService.CurrentLocation.CurrentValue == m_Location)
            {
                return true;
            }

            var player = m_PlayerLocator.PlayerTransform;

            if (player == null)
            {
                return false;
            }

            foreach (var area in m_Areas)
            {
                if (BoxArea.Contains(area, player.position))
                {
                    return true;
                }
            }

            return false;
        }

        private void Apply()
        {
            foreach (var item in m_Objects)
            {
                if (item != null)
                {
                    item.SetActive(m_IsShown);
                }
            }
        }
    }
}
