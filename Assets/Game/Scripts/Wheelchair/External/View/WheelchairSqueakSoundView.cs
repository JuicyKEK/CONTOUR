using System;
using Game.Scripts.Audio.Interfaces;
using Game.Scripts.Wheelchair.Core;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Game.Scripts.Wheelchair.View
{
    /// <summary>
    /// Скрип колёс кресла-каталки раз в несколько метров пути (на IsPlaySound подписан SoundPlayer на этом же объекте).
    /// </summary>
    [JDIMonoController]
    public class WheelchairSqueakSoundView : WheelchairView, IUpdateSequence, ISoundPlay
    {
        [Tooltip("Wheel_L и Wheel_R: по ним считается путь.")]
        [SerializeField] private Transform[] m_Wheels = Array.Empty<Transform>();
        [Tooltip("Скрипит через столько метров пути: случайно от Min...")]
        [SerializeField, Min(0.1f)] private float m_MinPath = 1.5f;
        [Tooltip("...до Max.")]
        [SerializeField, Min(0.1f)] private float m_MaxPath = 4f;

        private readonly Subject<Unit> m_IsPlaySound = new();
        private WheelchairRollMeter m_Meter;
        private float m_PathLeft;

        public Subject<Unit> IsPlaySound => m_IsPlaySound;

        protected override void Bind()
        {
            m_Meter = new WheelchairRollMeter(((Component)Wheelchair).transform, m_Wheels);
            m_PathLeft = Random.Range(m_MinPath, m_MaxPath);
        }

        public void CustomUpdate()
        {
            if (m_Meter == null || !isActiveAndEnabled)
            {
                return;
            }

            m_PathLeft -= m_Meter.Advance();

            if (m_PathLeft <= 0f)
            {
                m_PathLeft = Random.Range(m_MinPath, m_MaxPath);
                m_IsPlaySound.OnNext(Unit.Default);
            }
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            m_IsPlaySound.Dispose();
        }
    }
}
