using Game.Scripts.Houses.Runtime.Core;
using Game.Scripts.Houses.Runtime.Data;
using Game.Scripts.Houses.Runtime.Interfaces;
using UnityEngine;

namespace Game.Scripts.Houses.Zones
{
    /// <summary>
    /// Уступ: игрок стоит на нём слишком долго - сюда бьёт рука колосса, и на нём от удара не спастись.
    /// Коробка: ось Z - от стены наружу, задняя грань - ровно по стене (на неё ляжет ладонь), высота - с запасом на прыжок.
    /// Уступ вокруг угла - две коробки, каждая своей осью Z от своей стены.
    /// </summary>
    public class LedgeZone : HousesZone, IColossusLedge
    {
        [Tooltip("Первый уступ: игроку дают больше времени (First Ledge Seconds).")]
        [SerializeField] private bool m_IsFirst;

        [Tooltip("Откуда приходит рука, если смотреть на стену снаружи: 0 - снизу, больше нуля - слева, меньше - справа.")]
        [SerializeField, Range(-75f, 75f)] private float m_ArmAngle;

        [Tooltip("Угол не менять по взгляду: рука всегда приходит с этой стороны. Для уступов, где с других сторон она задевает каморку или балкон.")]
        [SerializeField] private bool m_IsArmAngleFixed;

        [Tooltip("Сдвиг точки удара вдоль стены от игрока, метры: больше нуля - вправо, если смотреть на стену снаружи, меньше - влево. 0 - бить прямо в игрока. Игрок должен оставаться в радиусе смерти (Kill Radius).")]
        [SerializeField] private float m_HitShift;

        [Tooltip("Точка удара не идёт за игроком: всегда середина коробки и Hit Shift. Для уступов, где места для руки мало.")]
        [SerializeField] private bool m_IsHitFixed;

        [Tooltip("Рука поднимается вплотную к дому и приходит вдоль стены (кривые Along Wall в ColossusHandSettings), а не с улицы. Для уступов у стены с дверью: между ней и домом меньше шести метров.")]
        [SerializeField] private bool m_IsAlongWall;

        public bool IsFirst => m_IsFirst;
        public bool IsArmAngleFixed => m_IsArmAngleFixed;

        public ColossusTarget GetTarget(Vector3 feet, float height)
        {
            var box = FindNearestBox(feet);
            var local = box.transform.InverseTransformPoint(feet) - box.center;
            float side = m_IsHitFixed ? 0f : Mathf.Clamp(local.x, -box.size.x * 0.5f, box.size.x * 0.5f);
            var point = box.transform.TransformPoint(box.center + new Vector3(side, 0f, -box.size.z * 0.5f));
            var outward = box.transform.forward;
            point += Vector3.Cross(Vector3.up, -outward) * m_HitShift;
            point.y = feet.y + height;
            return new ColossusTarget(point, outward, m_ArmAngle, 1f, m_IsAlongWall);
        }

        private BoxCollider FindNearestBox(Vector3 feet)
        {
            BoxCollider nearest = null;
            float nearestDistance = float.MaxValue;

            foreach (var box in Boxes)
            {
                if (BoxArea.Contains(box, feet))
                {
                    return box;
                }

                float distance = (box.transform.TransformPoint(box.center) - feet).sqrMagnitude;

                if (distance < nearestDistance)
                {
                    nearest = box;
                    nearestDistance = distance;
                }
            }

            return nearest;
        }
    }
}
