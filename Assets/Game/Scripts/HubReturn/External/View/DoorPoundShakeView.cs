using System;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.HubReturn.View
{
    /// <summary>
    /// Дверь вздрагивает от ударов, пока в неё ломятся: пока поднят флаг сюжета (граф бота ставит его вместе с действием «ломится
    /// в дверь»), по кругу клипа на каждом ударе полотно коротко уходит от бьющего и возвращается на место. Только в сторону от
    /// него - к рукам бота полотно не двигается (запас до рук - миллиметры), без перелёта назад.
    /// Сдвигается положение полотна, поворот не трогается: открывает и закрывает дверь её вид (NonInteractionDoorView, поворот).
    /// Готовое не подошло: дрожь запертой двери (InteractionDoorView, TryOpenDoor) - только у InteractionDoor, это поворот на петлях
    /// на 5° в обе стороны, а не удары по времени клипа.
    /// </summary>
    // После HubReturnStoryEffects (120): хаб загрузили заново, мимика больше нет - эффекты уже сняли флаг стука его графа.
    [JDIMonoController]
    [SequenceParticipant(130)]
    public class DoorPoundShakeView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [Serializable]
        public struct Hit
        {
            [Tooltip("Время удара от начала круга клипа, с.")]
            public float Time;

            [Tooltip("Сила удара: 1 - обычный, больше - сильнее.")]
            public float Strength;
        }

        [Tooltip("Полотно двери, которое вздрагивает (объект двери с её коллайдером).")]
        [SerializeField] private Transform m_Leaf;

        [Tooltip("Откуда бьют - точка, где стоит бот. Полотно уходит от неё по своей нормали.")]
        [SerializeField] private Transform m_Striker;

        [Tooltip("Флаг сюжета: пока поднят, в дверь ломятся. Круг клипа отсчитывается от момента, когда флаг поднялся.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_PoundingFlag = "HubReturn/Gate/Pounding";

        [Tooltip("Длина круга клипа, с.")]
        [SerializeField, Min(0.1f)] private float m_Loop = 3.8f;

        [Tooltip("Удары в круге клипа.")]
        [SerializeField] private Hit[] m_Hits =
        {
            new() { Time = 0.533f, Strength = 1.6f },
            new() { Time = 0.867f, Strength = 1f },
            new() { Time = 1.100f, Strength = 1f },
            new() { Time = 1.333f, Strength = 1f },
            new() { Time = 1.533f, Strength = 1f },
            new() { Time = 2.067f, Strength = 1.6f },
            new() { Time = 2.500f, Strength = 2.2f },
        };

        [Tooltip("На сколько метров полотно уходит от обычного удара (сила 1).")]
        [SerializeField, Min(0f)] private float m_Amplitude = 0.004f;

        [Tooltip("За сколько секунд полотно уходит от удара.")]
        [SerializeField, Min(0.005f)] private float m_PushTime = 0.035f;

        [Tooltip("За сколько секунд полотно возвращается на место.")]
        [SerializeField, Min(0.01f)] private float m_ReturnTime = 0.18f;

        // В сцене без ядра игры сюжета нет.
        [Inject(IsOptional = true)] private IStoryState m_State;

        private Vector3 m_RestLocalPosition;
        private bool m_IsPounding;
        private float m_Time;
        // Последний удар: когда и насколько сильно (полотно в каждый момент - отклик последнего удара).
        private float m_LastHitTime = float.NegativeInfinity;
        private float m_LastHitStrength;
        private bool m_IsMoved;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_Leaf == null)
            {
                Debug.LogWarning($"[{nameof(DoorPoundShakeView)}] {name}: не назначено полотно двери.", this);
                return;
            }

            m_RestLocalPosition = m_Leaf.localPosition;

            if (m_State == null || string.IsNullOrEmpty(m_PoundingFlag))
            {
                return;
            }

            m_State.Changed += OnStoryChanged;
            m_IsPounding = m_State.GetFlag(m_PoundingFlag);
        }

        public void CustomUpdate()
        {
            if (!m_IsPounding && !m_IsMoved)
            {
                return;
            }

            float deltaTime = Time.deltaTime;

            if (m_IsPounding)
            {
                float previous = m_Time;
                m_Time += deltaTime;
                CheckHits(previous, m_Time);
            }
            else
            {
                m_Time += deltaTime;
            }

            float offset = GetOffset(m_Time - m_LastHitTime) * m_LastHitStrength * m_Amplitude;
            m_IsMoved = offset > 0f;
            m_Leaf.localPosition = m_RestLocalPosition + GetAwayLocal() * offset;
        }

        private void OnStoryChanged(string key)
        {
            if (key != m_PoundingFlag)
            {
                return;
            }

            bool isPounding = m_State.GetFlag(m_PoundingFlag);

            if (isPounding && !m_IsPounding)
            {
                m_Time = 0f;
                m_LastHitTime = float.NegativeInfinity;
            }

            m_IsPounding = isPounding;
        }

        // Удары, время которых в круге клипа попало в (from; to].
        private void CheckHits(float from, float to)
        {
            if (m_Hits == null)
            {
                return;
            }

            int firstLoop = Mathf.FloorToInt(from / m_Loop);
            int lastLoop = Mathf.FloorToInt(to / m_Loop);

            for (int loop = firstLoop; loop <= lastLoop; loop++)
            {
                foreach (var hit in m_Hits)
                {
                    float time = loop * m_Loop + hit.Time;

                    if (time > from && time <= to)
                    {
                        m_LastHitTime = time;
                        m_LastHitStrength = Mathf.Max(0f, hit.Strength);
                    }
                }
            }
        }

        // Отклик на удар через age секунд: быстро от бьющего, плавно назад до нуля; меньше нуля не бывает.
        private float GetOffset(float age)
        {
            if (age < 0f || age >= m_PushTime + m_ReturnTime)
            {
                return 0f;
            }

            if (age < m_PushTime)
            {
                float push = age / m_PushTime;
                return 1f - (1f - push) * (1f - push);
            }

            float back = (age - m_PushTime) / m_ReturnTime;
            return (1f - back) * (1f - back);
        }

        // Нормаль полотна (самая тонкая ось - ось Z двери) в сторону от бьющего, в осях родителя полотна.
        private Vector3 GetAwayLocal()
        {
            Vector3 normal = m_Leaf.forward;

            if (m_Striker != null && Vector3.Dot(m_Leaf.position - m_Striker.position, normal) < 0f)
            {
                normal = -normal;
            }

            return m_Leaf.parent != null ? m_Leaf.parent.InverseTransformDirection(normal) : normal;
        }

        private void OnDestroy()
        {
            if (m_State != null)
            {
                m_State.Changed -= OnStoryChanged;
            }
        }
    }
}
