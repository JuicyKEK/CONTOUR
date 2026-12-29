using System.Collections.Generic;
using Game.Scripts.Basement.Runtime.Interfaces;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Basement.Controllers
{
    /// <summary>
    /// Щиток в щитовой: рубильник включается, только когда ток дают оба паровых двигателя (горят обе лампочки). Включили -
    /// в подвале есть питание (<see cref="IPowerGrid"/>).
    /// </summary>
    [JDIMonoController]
    public class SwitchboardController : PoweredSwitch, IPowerGrid
    {
        [Tooltip("Сколько двигателей должны давать ток.")]
        [SerializeField, Min(1)] private int m_EnginesNeeded = 2;

        [Inject(IsOptional = true)] private List<ISteamEngine> m_Engines;

        protected override bool HasPower
        {
            get
            {
                int powering = 0;

                if (m_Engines != null)
                {
                    foreach (var engine in m_Engines)
                    {
                        if (engine.IsPowering.CurrentValue)
                        {
                            powering++;
                        }
                    }
                }

                return powering >= m_EnginesNeeded;
            }
        }
    }
}
