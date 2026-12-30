using Game.Scripts.PlayerHands.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.PlayerHands.View
{
    /// <summary>
    /// Основа вида «руки на предмете»: стоит рядом с взаимодействием, находит точки хвата (<see cref="HandGrip"/>) на
    /// движущейся части и просит руки игрока взяться за них. Когда браться и отпускать, решает наследник. Логику предмета не
    /// меняет: нет рук или точек - предмет работает как без этого вида. Наследник обязан быть помечен [JDIMonoController] -
    /// атрибут не наследуется.
    /// </summary>
    public abstract class HandsOnObjectView : MonoBehaviour, ISequence
    {
        [Inject(IsOptional = true)] private IPlayerHands m_PlayerHands;

        [Tooltip("Часть, на которой стоят точки хвата. Пусто - ищется по имени в этом же месте сцены.")]
        [SerializeField] private Transform m_Part;
        [Tooltip("Имя части в модели (Lever, Wheel, Knob).")]
        [SerializeField] private string m_PartName = "Lever";

        protected HandsGrasp Grasp { get; private set; }

        public void MethodInit()
        {
            m_Part = m_Part != null ? m_Part : FindPart();

            if (m_Part == null)
            {
                Debug.LogWarning($"[{GetType().Name}] {name}: нет части {m_PartName}, рук на предмете не будет.", this);
                return;
            }

            var grips = m_Part.GetComponentsInChildren<HandGrip>(true);

            foreach (var grip in grips)
            {
                grip.Prepare();
            }

            Grasp = new HandsGrasp(grips);
            Bind();
        }

        public void MethodStart()
        {
        }

        /// <summary>
        /// Точки хвата найдены, <see cref="Grasp"/> есть - подписаться на него.
        /// </summary>
        protected virtual void Bind()
        {
        }

        protected bool TakeHands()
        {
            return Grasp != null && Grasp.Grips.Count > 0 && isActiveAndEnabled && m_PlayerHands != null && m_PlayerHands.Take(Grasp);
        }

        protected void ReleaseHands(bool isSlipping = false)
        {
            if (Grasp != null)
            {
                m_PlayerHands?.Release(Grasp, isSlipping);
            }
        }

        // Модель и механика стоят рядом, на одном месте в сцене: часть ищется по имени у родителя механики.
        private Transform FindPart()
        {
            var place = transform.parent;

            if (place == null || string.IsNullOrEmpty(m_PartName))
            {
                return null;
            }

            foreach (var part in place.GetComponentsInChildren<Transform>(true))
            {
                if (part.name == m_PartName && !part.IsChildOf(transform))
                {
                    return part;
                }
            }

            return null;
        }

        protected virtual void OnDisable()
        {
            ReleaseHands();
        }

        protected virtual void OnDestroy()
        {
            Grasp?.Dispose();
        }
    }
}