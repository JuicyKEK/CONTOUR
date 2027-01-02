using UnityEngine;

namespace Game.Scripts.Houses.Runtime.Data
{
    /// <summary>
    /// Куда бьёт рука колосса.
    /// </summary>
    public readonly struct ColossusTarget
    {
        /// <summary>Точка на стене: сюда ложится середина ладони.</summary>
        public Vector3 Point { get; }

        /// <summary>От стены наружу.</summary>
        public Vector3 Outward { get; }

        /// <summary>
        /// Откуда приходит рука, градусы, если смотреть на стену снаружи: 0 - снизу, больше нуля - слева, меньше - справа.
        /// </summary>
        public float ArmAngle { get; }

        /// <summary>Сила удара, 1 - полная.</summary>
        public float Strength { get; }

        /// <summary>
        /// Рука поднимается вплотную к дому и приходит вдоль стены (кривые Along Wall в ColossusHandSettings), а не с улицы.
        /// </summary>
        public bool IsAlongWall { get; }

        public ColossusTarget(Vector3 point, Vector3 outward, float armAngle, float strength, bool isAlongWall = false)
        {
            Point = point;
            Outward = outward;
            ArmAngle = armAngle;
            Strength = strength;
            IsAlongWall = isAlongWall;
        }

        /// <summary>Тот же удар в другую точку.</summary>
        public ColossusTarget WithPoint(Vector3 point)
        {
            return new ColossusTarget(point, Outward, ArmAngle, Strength, IsAlongWall);
        }

        /// <summary>Поворот корня руки: +Z в стену, +Y - куда смотрят пальцы.</summary>
        public Quaternion GetHandRotation()
        {
            return Quaternion.LookRotation(-Outward, Vector3.up) * Quaternion.AngleAxis(-ArmAngle, Vector3.forward);
        }
    }
}
