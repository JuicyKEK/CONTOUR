using System;
using Game.Scripts.InteractionObjects.Interfaces;
using R3;
using UnityEngine;

namespace Game.Scripts.LocationFloors.External.View
{
    /// <summary>
    /// Проход между двумя зонами видимости (LocationZone): дверь, проём без двери, дыра в стене, полу или потолке,
    /// пролом, снесённая стена, решётка, обвал. Проход с дверью открыт, пока дверь не закрыта до конца: открывается,
    /// открыта или ещё закрывается. Проход без двери открыт всегда.
    ///
    /// Состояние двери берётся у неё самой: подписка на IsOpen, а пока створка закрывается - IsMoving вида двери.
    /// Состояние из сохранения (дверь встаёт закрытой без анимации) - закрыт сразу.
    ///
    /// Вместе с проходом открывается и закрывается портал отсечения (OcclusionPortal) в его проёме. Без портала комната
    /// за закрытой дверью рисуется: двери двигаются, и запечённое отсечение их преградой не считает.
    /// </summary>
    public class LocationZonePassage : MonoBehaviour
    {
        [SerializeField] private LocationZone m_ZoneA;
        [SerializeField] private LocationZone m_ZoneB;
        [Tooltip("Дверь прохода (InteractionDoor или NonInteractionDoor). Пусто - проход открыт всегда.")]
        [SerializeField] private MonoBehaviour m_Door;
        [Tooltip("Портал отсечения в проёме: пока проход закрыт, то, что видно только сквозь него, не рисуется. Пусто - " +
                 "отсечения проход не касается.")]
        [SerializeField] private OcclusionPortal m_Portal;
        [Tooltip("Где проход (координаты мира) - для окна Scene и отчёта проверки.")]
        [SerializeField] private Bounds m_Opening;
        [Tooltip("Проход задан вручную: повторное построение зон его не удаляет и не меняет.")]
        [SerializeField] private bool m_IsManual;

        private IDisposable m_Subscription;
        private IRestorableDoor m_RestorableDoor;
        private IInteractionDoorView[] m_DoorViews;
        private Action<LocationZonePassage> m_OnChanged;
        private bool m_HasDoorState;
        private bool m_IsDoorOpen;
        private bool m_IsClosing;

        public LocationZone ZoneA => m_ZoneA;
        public LocationZone ZoneB => m_ZoneB;
        public MonoBehaviour Door => m_Door;
        public OcclusionPortal Portal => m_Portal;
        public Bounds Opening => m_Opening;
        public bool IsManual => m_IsManual;

        /// <summary>
        /// Сквозь проход видно: двери нет или она закрыта не до конца.
        /// </summary>
        public bool IsOpen => !m_HasDoorState || m_IsDoorOpen || m_IsClosing;

        /// <summary>
        /// Дверь закрыли, а створка ещё поворачивается: пока это так, проход открыт, и нужно спрашивать UpdateClosing.
        /// </summary>
        public bool IsClosing => m_IsClosing;

        /// <summary>
        /// Начинает следить за дверью прохода: onChanged - открылся или закрылся (или начал закрываться).
        /// </summary>
        public void StartTracking(Action<LocationZonePassage> onChanged)
        {
            m_OnChanged = onChanged;

            if (m_Door != null && m_Subscription == null)
            {
                SubscribeToDoor();
            }

            UpdatePortal();
        }

        /// <summary>
        /// Для закрывающейся двери: true - створка закрылась до конца, проход закрыт.
        /// </summary>
        public bool UpdateClosing()
        {
            if (!m_IsClosing || IsLeafMoving())
            {
                return false;
            }

            m_IsClosing = false;
            UpdatePortal();
            return true;
        }

        public void DrawGizmos(Color color)
        {
            Gizmos.color = color;
            Gizmos.DrawWireCube(m_Opening.center, m_Opening.size);
        }

        private void SubscribeToDoor()
        {
            ReadOnlyReactiveProperty<bool> isOpen;

            switch (m_Door)
            {
                case IInteractionDoor door:
                    m_RestorableDoor = door;
                    // GetState создаёт состояние двери, если её Awake ещё не было (часть этажа выключена с загрузки).
                    door.GetState(out m_IsDoorOpen, out _);
                    isOpen = door.IsOpen;
                    break;
                case IInteractionSimpleDoor simpleDoor:
                    m_RestorableDoor = simpleDoor;
                    simpleDoor.GetState(out m_IsDoorOpen, out _);
                    isOpen = simpleDoor.IsOpen;
                    break;
                default:
                    Debug.LogWarning($"[LocationZones] Проход '{name}': '{m_Door.name}' не дверь (нет IInteractionDoor или " +
                                     "IInteractionSimpleDoor) - проход считается открытым всегда.", this);
                    return;
            }

            m_HasDoorState = true;
            m_DoorViews = m_Door.GetComponents<IInteractionDoorView>();
            m_Subscription = isOpen.Skip(1).Subscribe(OnDoorChanged);
        }

        private void OnDoorChanged(bool isOpen)
        {
            m_IsDoorOpen = isOpen;
            // Закрыли - створка ещё поворачивается (её вид начинает поворот в этом же вызове). Из сохранения - уже стоит.
            m_IsClosing = !isOpen && !m_RestorableDoor.IsRestoringState;
            UpdatePortal();
            m_OnChanged?.Invoke(this);
        }

        private void UpdatePortal()
        {
            if (m_Portal != null)
            {
                m_Portal.open = IsOpen;
            }
        }

        private bool IsLeafMoving()
        {
            if (m_DoorViews == null)
            {
                return false;
            }

            foreach (var view in m_DoorViews)
            {
                if (view is UnityEngine.Object viewObject && viewObject != null && view.IsMoving)
                {
                    return true;
                }
            }

            return false;
        }

        private void OnDrawGizmosSelected()
        {
            DrawGizmos(m_Door != null ? new Color(1f, 0.6f, 0.1f) : new Color(1f, 0.95f, 0.2f));

            if (m_ZoneA != null && m_ZoneB != null)
            {
                Gizmos.DrawLine(m_Opening.center, m_ZoneA.GetCentre());
                Gizmos.DrawLine(m_Opening.center, m_ZoneB.GetCentre());
            }
        }

        private void OnDestroy()
        {
            m_Subscription?.Dispose();
        }
    }
}
