using System;
using System.Collections.Generic;
using Game.Scripts.PlayerHands.Runtime.Data;
using R3;

namespace Game.Scripts.PlayerHands.View
{
    /// <summary>
    /// Хват одного предмета: за какие точки берутся руки, с каким усилием и дошли ли они уже.
    /// </summary>
    public sealed class HandsGrasp : IDisposable
    {
        private readonly ReactiveProperty<HandsGraspPhase> m_Phase = new(HandsGraspPhase.Free);

        public HandsGrasp(IReadOnlyList<HandGrip> grips)
        {
            Grips = grips;
        }

        public IReadOnlyList<HandGrip> Grips { get; }

        /// <summary>Усилие 0..1: руки дрожат.</summary>
        public float Effort { get; set; }

        public ReadOnlyReactiveProperty<HandsGraspPhase> Phase => m_Phase;

        /// <summary>
        /// Ставят только руки игрока.
        /// </summary>
        public void SetPhase(HandsGraspPhase phase)
        {
            if (!m_Phase.IsDisposed)
            {
                m_Phase.Value = phase;
            }
        }

        public void Dispose()
        {
            m_Phase.Dispose();
        }
    }
}