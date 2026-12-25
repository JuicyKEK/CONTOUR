using System;
using UnityEngine;

namespace Game.Scripts.Wheelchair.Core
{
    /// <summary>
    /// Какой путь прокатилось кресло - по самому быстрому колесу: на месте кресло тоже катится, когда поворачивает.
    /// </summary>
    public sealed class WheelchairRollMeter
    {
        private readonly Transform m_Chair;
        private readonly WheelchairTrack[] m_Tracks;

        public WheelchairRollMeter(Transform chair, Transform[] wheels)
        {
            m_Chair = chair;
            m_Tracks = Array.ConvertAll(wheels, wheel => new WheelchairTrack(wheel));
        }

        /// <summary>
        /// Метры с прошлого раза.
        /// </summary>
        public float Advance()
        {
            float path = 0f;

            foreach (var track in m_Tracks)
            {
                path = Mathf.Max(path, Mathf.Abs(Vector3.Dot(track.Advance(), m_Chair.forward)));
            }

            return path;
        }
    }
}
