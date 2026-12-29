using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.PoolManager
{
    /// <summary>Шум, который слышит управляющий бассейном (вентиль, радио): где, на сколько метров и звучит ли сейчас.</summary>
    public interface IPoolManagerNoise
    {
        float Radius { get; }

        /// <summary>Приманка (радио): громче всего, к ней он идёт, когда не занят игроком.</summary>
        bool IsLure { get; }

        Vector3 Position { get; }

        bool IsSounding { get; }
    }
}
