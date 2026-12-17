using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Fearful.Controllers
{
    /// <summary>
    /// Угол для пугливого монстра (FearfulBehaviour) - ставится на сцене. Положение и поворот объекта - поза корня монстра
    /// в углу (может быть вне NavMesh: за торцом стены).
    ///  - Выглядывает из-за угла: торец стены у него слева (+X), головы высовываются за него; Look Offset - где его головы,
    ///    отсюда он должен видеть игрока прямой линией.
    ///  - Забивается в угол: спиной в угол, лицом в комнату.
    /// </summary>
    public class NpcCornerPoint : MonoBehaviour, INpcCorner
    {
        [Tooltip("Что монстр делает в этом углу.")]
        [SerializeField] private NpcCornerKind m_Kind = NpcCornerKind.Peek;

        [Tooltip("Где его головы, когда он выглядывает, - в осях точки (X - к торцу стены, Y - вверх, Z - вперёд), м.")]
        [SerializeField] private Vector3 m_LookOffset = new(0.35f, 1.6f, 0.1f);

        public NpcCornerKind Kind => m_Kind;
        public Transform Pose => transform;
        public Vector3 LookPoint => transform.TransformPoint(m_LookOffset);

        private void OnDrawGizmos()
        {
            var position = transform.position;
            var forward = transform.forward;
            Gizmos.color = m_Kind == NpcCornerKind.Peek ? new Color(1f, 0.8f, 0.2f) : new Color(0.9f, 0.3f, 0.3f);
            Gizmos.DrawWireSphere(position + Vector3.up * 0.05f, 0.25f);
            Gizmos.DrawLine(position + Vector3.up * 0.05f, position + Vector3.up * 0.05f + forward * 0.6f);

            if (m_Kind == NpcCornerKind.Peek)
            {
                var look = LookPoint;
                Gizmos.DrawLine(position, look);
                Gizmos.DrawWireSphere(look, 0.08f);
            }
        }
    }
}
