using Game.Scripts.Basement.Runtime.Core;
using Game.Scripts.Contracts;
using Game.Scripts.Workshop.Runtime.Data;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Workshop.Controllers
{
    /// <summary>
    /// Железная дверь лаборатории: код принят - крутится колесо, засовы отходят, и створка медленно открывается к игроку.
    /// Открывает её граф (<see cref="StoryMechanism"/>), второй раз она не закрывается.
    /// Придавить не может: игрок на пути створки - она стоит и ждёт.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(130)]
    public class LabDoorController : StoryMechanism, IUpdateSequence
    {
        [Header("Модель")]
        [Tooltip("Створка: опора на петлях, поворот вокруг Y. Пусто - ищется по имени в этом же месте сцены.")]
        [SerializeField] private Transform m_Leaf;
        [SerializeField] private string m_LeafName = "Leaf";
        [Tooltip("Колесо на створке, поворот вокруг Z. Пусто - ищется по имени.")]
        [SerializeField] private Transform m_Wheel;
        [SerializeField] private string m_WheelName = "Wheel";

        [Header("Движение")]
        [Tooltip("Через сколько секунд после верного кода начинает крутиться колесо.")]
        [SerializeField, Min(0f)] private float m_Delay = 0.8f;
        [SerializeField] private float m_WheelAngle = -540f;
        [SerializeField, Min(0.1f)] private float m_WheelDuration = 3f;
        [Tooltip("На сколько открывается створка, градусы.")]
        [SerializeField] private float m_LeafAngle = 100f;
        [SerializeField, Min(0.1f)] private float m_LeafDuration = 6f;

        [Header("Игрок на пути")]
        [Tooltip("Длина створки от петель, м.")]
        [SerializeField, Min(0.1f)] private float m_LeafLength = 3.2f;
        [Tooltip("Ближе этого перед створкой игрок - она стоит, м.")]
        [SerializeField, Min(0f)] private float m_SafeDistance = 0.9f;

        [Inject(IsOptional = true)] private IPlayerLocator m_PlayerLocator;

        private readonly ReactiveProperty<LabDoorStage> m_Stage = new(LabDoorStage.Closed);
        private readonly ReactiveProperty<bool> m_IsLeafMoving = new(false);
        private Quaternion m_LeafRest;
        private Quaternion m_WheelRest;
        private float m_Time;

        public ReadOnlyReactiveProperty<LabDoorStage> Stage => m_Stage;

        /// <summary>Створка идёт прямо сейчас, игрок ей не мешает.</summary>
        public ReadOnlyReactiveProperty<bool> IsLeafMoving => m_IsLeafMoving;

        public override void MethodInit()
        {
            m_Leaf = MechanismParts.Find(this, m_Leaf, m_LeafName);
            m_Wheel = MechanismParts.Find(this, m_Wheel, m_WheelName);
            m_LeafRest = m_Leaf.localRotation;
            m_WheelRest = m_Wheel.localRotation;
        }

        public void CustomUpdate()
        {
            switch (m_Stage.Value)
            {
                case LabDoorStage.Waiting:
                    if (Advance(m_Delay))
                    {
                        SetStage(LabDoorStage.Unlocking);
                    }

                    break;

                case LabDoorStage.Unlocking:
                    bool isUnlocked = Advance(m_WheelDuration);
                    TurnWheel(m_Time / m_WheelDuration);

                    if (isUnlocked)
                    {
                        SetStage(LabDoorStage.Opening);
                    }

                    break;

                case LabDoorStage.Opening:
                    m_IsLeafMoving.Value = !IsPlayerInWay();

                    if (!m_IsLeafMoving.Value)
                    {
                        break;
                    }

                    bool isOpen = Advance(m_LeafDuration);
                    TurnLeaf(m_Time / m_LeafDuration);

                    if (isOpen)
                    {
                        m_IsLeafMoving.Value = false;
                        SetStage(LabDoorStage.Open);
                    }

                    break;
            }
        }

        protected override void PlayMotion()
        {
            SetStage(LabDoorStage.Waiting);
        }

        protected override void SetFinished()
        {
            TurnWheel(1f);
            TurnLeaf(1f);
            SetStage(LabDoorStage.Open);
        }

        private bool Advance(float duration)
        {
            m_Time = Mathf.Min(m_Time + Time.deltaTime, duration);
            return m_Time >= duration;
        }

        private void SetStage(LabDoorStage stage)
        {
            m_Time = 0f;
            m_Stage.Value = stage;
        }

        private void TurnWheel(float progress)
        {
            m_Wheel.localRotation = m_WheelRest * Quaternion.AngleAxis(m_WheelAngle * Mathf.SmoothStep(0f, 1f, progress), Vector3.forward);
        }

        private void TurnLeaf(float progress)
        {
            m_Leaf.localRotation = m_LeafRest * Quaternion.AngleAxis(m_LeafAngle * Mathf.SmoothStep(0f, 1f, progress), Vector3.up);
        }

        /// <summary>Игрок перед створкой, с той стороны, куда она идёт. Створка растёт от петель в -X, лицо у неё +Z.</summary>
        private bool IsPlayerInWay()
        {
            var player = m_PlayerLocator?.PlayerTransform;

            if (player == null)
            {
                return false;
            }

            var local = m_Leaf.InverseTransformPoint(player.position);
            return local.z > -0.3f && local.z < m_SafeDistance && local.x > -m_LeafLength - 0.4f && local.x < 0.2f;
        }

        private void OnDestroy()
        {
            m_Stage.Dispose();
            m_IsLeafMoving.Dispose();
        }
    }
}
