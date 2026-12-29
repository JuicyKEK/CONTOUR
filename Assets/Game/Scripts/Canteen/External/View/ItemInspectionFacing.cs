using Game.Scripts.Contracts;
using UnityEngine;

namespace Game.Scripts.Canteen.View
{
    /// <summary>
    /// Каким боком предмет встаёт перед камерой осмотра. Без него предмет встаёт так, как лежал относительно игрока, и
    /// плоский предмет со стола (пропуск, кассета) виден ребром - тонкой полоской. Вешается на подбираемый предмет рядом с
    /// InspectOnFirstPickup. Осмотр идёт как обычно (кнопки, вращение, приближение): окно спрашивает предмет, не ведёт ли он
    /// осмотр сам (IItemInspectionTakeover), - этот только задаёт, каким боком предмет прилетит, и вести отказывается.
    /// </summary>
    public class ItemInspectionFacing : MonoBehaviour, IItemInspectionTakeover
    {
        [Tooltip("Ось предмета (в осях этого объекта), которая смотрит на игрока: лицо пропуска, наклейка кассеты.")]
        [SerializeField] private Vector3 m_FaceAxis = Vector3.forward;
        [Tooltip("Ось предмета (в осях этого объекта), которая на экране смотрит вверх.")]
        [SerializeField] private Vector3 m_UpAxis = Vector3.up;
        [Tooltip("Наклон перед камерой, градусы: X - верх от игрока (+) или к игроку (-), Y - поворот вбок, Z - наклон вбок.")]
        [SerializeField] private Vector3 m_Tilt = new(10f, 0f, 0f);

        /// <summary>Поворот предмета относительно камеры осмотра.</summary>
        public Quaternion ViewRotation
        {
            get
            {
                var face = m_FaceAxis.sqrMagnitude > 0.0001f ? m_FaceAxis : Vector3.forward;
                var up = m_UpAxis.sqrMagnitude > 0.0001f && Vector3.Cross(face, m_UpAxis).sqrMagnitude > 0.0001f ? m_UpAxis : Vector3.up;

                // Ось лица - на камеру (камера смотрит по +Z), ось верха - вверх экрана, потом наклон.
                return Quaternion.Euler(m_Tilt) * Quaternion.LookRotation(Vector3.back, Vector3.up) *
                       Quaternion.Inverse(Quaternion.LookRotation(face, up));
            }
        }

        public bool TryTakeOver(IItemInspectionStage stage)
        {
            stage.SetViewRotation(ViewRotation);
            return false;
        }

        public bool UpdateTakeover()
        {
            return false;
        }

        public void OnTakeoverEnded(bool isCompleted)
        {
        }
    }
}
