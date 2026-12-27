using System;
using Game.Scripts.Contracts;
using Game.Scripts.Inventory.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.InputController
{
    /// <summary>
    /// Взгляд игрока на предметы (IPlayerItemGaze): прицел взаимодействия (IPlayerAimState.AimTarget) навёлся на
    /// предмет инвентаря на сцене (InventoryPickup) - отдаёт его ключ и его самого, ушёл с него - null. Свой луч не пускает.
    /// </summary>
    [JDIMonoController]
    public class PlayerItemGazeController : MonoBehaviour, IPlayerItemGaze, ISequence
    {
        [Inject] private IPlayerAimState m_AimState;

        private readonly ReactiveProperty<string> m_GazedItemKey = new();
        private InventoryPickup m_GazedPickup;
        private IDisposable m_Subscription;

        public ReadOnlyReactiveProperty<string> GazedItemKey => m_GazedItemKey;
        public Transform GazedItem => m_GazedPickup != null ? m_GazedPickup.transform : null;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_Subscription = m_AimState?.AimTarget.Subscribe(OnAimTargetChanged);
        }

        private void OnAimTargetChanged(IInteraction target)
        {
            m_GazedPickup = target as InventoryPickup;
            m_GazedItemKey.Value = m_GazedPickup != null ? m_GazedPickup.ObjectKey : null;
        }

        private void OnDestroy()
        {
            m_Subscription?.Dispose();
            m_GazedItemKey.Dispose();
        }
    }
}
