using System;
using Game.Scripts.InteractionObjects.Controllers;
using R3;
using UnityEngine;

namespace Game.Scripts.InteractionObjects.View
{
    /// <summary>
    /// Коллайдер предмета, который роняют удержанием E (InteractionHold): пока предмет стоит, коллайдер полный - он
    /// перекрывает проход, и камера толкающего в него не залезает. Когда предмет лёг (InteractionHold.IsSettled), коллайдер
    /// становится низким (ниже шага игрока) - игрок заходит на лежащий предмет и идёт по нему; лишние коллайдеры (полки,
    /// вставшие рёбрами) выключаются. Снова стоит - снова полный.
    /// </summary>
    public class InteractionHoldFallenColliderView : MonoBehaviour
    {
        [SerializeField] private InteractionHold m_Hold;

        [Tooltip("Коллайдер предмета, который после падения становится низким.")]
        [SerializeField] private BoxCollider m_Collider;

        [Tooltip("Куда предмет падает - направление в осях коллайдера (0, 0, 1 - вперёд по оси Z). Этой стороной он ложится " +
                 "на пол, и по ней коллайдер становится низким.")]
        [SerializeField] private Vector3 m_Forward = Vector3.forward;

        [Tooltip("Высота лежащего предмета для коллайдера, м. Меньше шага игрока (0.3) - игрок заходит на него без прыжка.")]
        [SerializeField, Min(0.01f)] private float m_FallenHeight = 0.25f;

        [Tooltip("Что выключить, когда предмет лёг: например тонкие коллайдеры полок, которые встали бы рёбрами.")]
        [SerializeField] private Collider[] m_DisableWhenFallen = Array.Empty<Collider>();

        private readonly CompositeDisposable m_Disposables = new();
        private Vector3 m_StandingCenter;
        private Vector3 m_StandingSize;
        private Vector3 m_FallenCenter;
        private Vector3 m_FallenSize;

        private void Awake()
        {
            if (m_Collider == null)
            {
                return;
            }

            m_StandingCenter = m_Collider.center;
            m_StandingSize = m_Collider.size;

            // Ось, вдоль которой предмет ложится на пол, и сторона, которой ложится; по ней коллайдер - низкий слой.
            int axis = Mathf.Abs(m_Forward.x) >= Mathf.Abs(m_Forward.y) && Mathf.Abs(m_Forward.x) >= Mathf.Abs(m_Forward.z) ? 0
                : Mathf.Abs(m_Forward.y) >= Mathf.Abs(m_Forward.z) ? 1 : 2;
            float side = Mathf.Sign(m_Forward[axis]);
            float height = Mathf.Min(m_FallenHeight, m_StandingSize[axis]);
            float face = m_StandingCenter[axis] + side * m_StandingSize[axis] * 0.5f;

            m_FallenCenter = m_StandingCenter;
            m_FallenSize = m_StandingSize;
            m_FallenCenter[axis] = face - side * height * 0.5f;
            m_FallenSize[axis] = height;
        }

        private void Start()
        {
            if (m_Hold == null || m_Collider == null)
            {
                Debug.LogWarning($"[{nameof(InteractionHoldFallenColliderView)}] {name}: не назначены действие или коллайдер.", this);
                return;
            }

            // С самого начала предмет уже лежит.
            if (m_Hold.IsSettled.CurrentValue)
            {
                SetFallen(true);
            }

            m_Hold.IsSettled
                .Skip(1)
                .Subscribe(SetFallen)
                .AddTo(m_Disposables);
        }

        private void SetFallen(bool isFallen)
        {
            m_Collider.center = isFallen ? m_FallenCenter : m_StandingCenter;
            m_Collider.size = isFallen ? m_FallenSize : m_StandingSize;

            foreach (Collider other in m_DisableWhenFallen)
            {
                if (other != null)
                {
                    other.enabled = !isFallen;
                }
            }
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
