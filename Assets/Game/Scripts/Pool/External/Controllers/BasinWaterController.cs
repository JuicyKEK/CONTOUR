using System;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Pool.Controllers
{
    /// <summary>
    /// Вода в чаше бассейна: каждый открытый вентиль опускает её на ступень, плавно. Какая ступень, решает граф - он ставит
    /// флаги по порядку. Чашу загрузили заново - вода сразу стоит на своей ступени. Последняя ступень ниже дна: воды больше
    /// нет, поверхность не рисуется, но объект остаётся - по его высоте управляющий и звук шагов узнают уровень.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(120)]
    public class BasinWaterController : MonoBehaviour, ISequence, IUpdateSequence
    {
        [Serializable]
        private class Stage
        {
            [Tooltip("Флаг графа: вода опускается на эту ступень.")]
            [StoryKey(StoryKeyKind.Flag)] public string Flag;
            [Tooltip("Высота воды на этой ступени, м (в осях этого объекта, 0 - пол зала).")]
            public float Level;
            [Tooltip("За сколько секунд вода туда опускается.")]
            [Min(0.1f)] public float Duration = 12f;
        }

        [Tooltip("Поверхность воды (WaterSurface): опускается она.")]
        [SerializeField] private Transform m_Surface;
        [Tooltip("Высота полной воды, м.")]
        [SerializeField] private float m_FullLevel = -0.35f;
        [Tooltip("Ступени по порядку. Последняя - ниже дна.")]
        [SerializeField] private Stage[] m_Stages = Array.Empty<Stage>();
        [Tooltip("За сколько секунд вода набирает скорость и останавливается.")]
        [SerializeField, Min(0.05f)] private float m_Smoothness = 1.5f;

        // В сцене без ядра игры сюжета нет.
        [Inject(IsOptional = true)] private IStoryState m_State;

        private readonly ReactiveProperty<bool> m_IsDraining = new(false);
        private MeshRenderer[] m_Renderers;
        private float m_Target;
        private float m_Speed;
        private float m_Velocity;

        /// <summary>Вода сейчас уходит.</summary>
        public ReadOnlyReactiveProperty<bool> IsDraining => m_IsDraining;

        /// <summary>Высота воды в осях этого объекта, м.</summary>
        public float Level { get; private set; }

        private bool IsEmpty => m_Stages.Length > 0 && Level <= m_Stages[^1].Level + 0.001f;

        public void MethodInit()
        {
            m_Renderers = m_Surface.GetComponentsInChildren<MeshRenderer>(true);
        }

        public void MethodStart()
        {
            var stage = FindStage();
            Level = m_Target = stage?.Level ?? m_FullLevel;
            Place();

            if (m_State != null)
            {
                m_State.Changed += OnStoryChanged;
            }
        }

        public void CustomUpdate()
        {
            if (!m_IsDraining.Value)
            {
                return;
            }

            // К концу хода замедляется, но не до нуля: иначе последние миллиметры уходили бы бесконечно.
            float left = Level - m_Target;
            float wanted = Mathf.Clamp(left / m_Smoothness * 2f, m_Speed * 0.1f, m_Speed);
            m_Velocity = Mathf.MoveTowards(m_Velocity, wanted, m_Speed / m_Smoothness * Time.deltaTime);
            Level = Mathf.MoveTowards(Level, m_Target, m_Velocity * Time.deltaTime);
            Place();

            if (Level <= m_Target)
            {
                m_Velocity = 0f;
                m_IsDraining.Value = false;
            }
        }

        private void OnStoryChanged(string key)
        {
            var stage = FindStage();

            if (stage == null || stage.Level >= m_Target)
            {
                return;
            }

            m_Target = stage.Level;
            m_Speed = (Level - m_Target) / stage.Duration;
            m_IsDraining.Value = true;
        }

        private Stage FindStage()
        {
            return m_State == null ? null : Array.FindLast(m_Stages, stage => m_State.GetFlag(stage.Flag));
        }

        private void Place()
        {
            var position = m_Surface.localPosition;
            position.y = m_Surface.parent.InverseTransformPoint(transform.TransformPoint(0f, Level, 0f)).y;
            m_Surface.localPosition = position;

            foreach (var surface in m_Renderers)
            {
                surface.enabled = !IsEmpty;
            }
        }

        private void OnDestroy()
        {
            if (m_State != null)
            {
                m_State.Changed -= OnStoryChanged;
            }

            m_IsDraining.Dispose();
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.8f);
            Gizmos.DrawWireCube(new Vector3(0f, m_FullLevel, 0f), new Vector3(4f, 0f, 4f));

            foreach (var stage in m_Stages)
            {
                Gizmos.DrawWireCube(new Vector3(0f, stage.Level, 0f), new Vector3(4f, 0f, 4f));
            }
        }
    }
}
