using System;
using System.Collections.Generic;
using Game.Scripts.LocationScene.Runtime.Data;
using UnityEngine;

namespace Game.Scripts.Music.Data
{
    /// <summary>
    /// Какой набор музыки играет в какой локации. Локации нет в списке или набор пуст - музыки в ней нет.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Music/Music Catalog", fileName = "MusicCatalog")]
    public class MusicCatalogSO : ScriptableObject
    {
        [Serializable]
        private struct LocationMusic
        {
            public LocationDefinitionSO Location;
            public MusicSetSO Set;
        }

        [Serializable]
        private struct TransitionMusic
        {
            public LocationTransitionDefinitionSO Transition;
            public MusicSetSO Set;
        }

        [SerializeField] private List<LocationMusic> m_Locations = new();
        [Tooltip("Только переходы со своей музыкой (или с тишиной - пустой набор). В остальных играет музыка локации, из которой игрок " +
                 "вышел, пока он не войдёт в следующую. Если между двумя локациями два перехода, музыка у них общая.")]
        [SerializeField] private List<TransitionMusic> m_Transitions = new();

        /// <param name="location">Где игрок.</param>
        /// <param name="pending">Локация на другом конце перехода, в котором игрок сейчас (null - он не в переходе).</param>
        public MusicSetSO Find(LocationDefinitionSO location, LocationDefinitionSO pending)
        {
            if (location == null)
            {
                return null;
            }

            if (pending != null)
            {
                for (int i = 0; i < m_Transitions.Count; i++)
                {
                    var transition = m_Transitions[i].Transition;

                    if (transition != null && transition.GetOpposite(location) == pending)
                    {
                        return m_Transitions[i].Set;
                    }
                }
            }

            for (int i = 0; i < m_Locations.Count; i++)
            {
                if (m_Locations[i].Location == location)
                {
                    return m_Locations[i].Set;
                }
            }

            return null;
        }
    }
}
