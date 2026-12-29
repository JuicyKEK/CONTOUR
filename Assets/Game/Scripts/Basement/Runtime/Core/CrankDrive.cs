using UnityEngine;

namespace Game.Scripts.Basement.Runtime.Core
{
    /// <summary>
    /// Кривошип: палец ходит по кругу вокруг оси колеса и ведёт за собой тягу. Спарник (без поршня) просто ходит за пальцем,
    /// шатун ещё и смотрит на поршень, а поршень ездит вдоль X. Все размеры берутся из положения частей в модели: у тяги
    /// опора на пальце, у колеса - на оси, у поршня - на его пальце; у всех трёх один родитель, ось колеса - Z.
    /// </summary>
    public sealed class CrankDrive
    {
        private readonly Transform m_Rod;
        private readonly Transform m_Piston;
        private readonly Vector3 m_Center;
        private readonly Vector3 m_Crank;
        private readonly Vector3 m_PistonRest;
        private readonly Quaternion m_RodRest;
        private readonly float m_Length;
        private readonly float m_RestAngle;

        public CrankDrive(Transform wheel, Transform rod, Transform piston)
        {
            m_Rod = rod;
            m_Piston = piston;
            m_Center = wheel.localPosition;
            var pin = rod.localPosition;
            m_Crank = new Vector3(pin.x - m_Center.x, pin.y - m_Center.y, 0f);
            m_Center.z = pin.z;
            m_RodRest = rod.localRotation;

            if (piston != null)
            {
                m_PistonRest = piston.localPosition;
                var toPiston = m_PistonRest - pin;
                m_Length = new Vector2(toPiston.x, toPiston.y).magnitude;
                m_RestAngle = Mathf.Atan2(toPiston.y, toPiston.x) * Mathf.Rad2Deg;
            }
        }

        /// <summary>Повернуть кривошип на angle градусов от положения в модели.</summary>
        public void SetAngle(float angle)
        {
            var pin = m_Center + Quaternion.AngleAxis(angle, Vector3.forward) * m_Crank;
            m_Rod.localPosition = pin;

            if (m_Piston == null)
            {
                return;
            }

            float height = m_PistonRest.y - pin.y;
            float side = m_PistonRest.x >= m_Center.x ? 1f : -1f;
            float along = side * Mathf.Sqrt(Mathf.Max(0f, m_Length * m_Length - height * height));
            m_Piston.localPosition = new Vector3(pin.x + along, m_PistonRest.y, m_PistonRest.z);
            m_Rod.localRotation = Quaternion.AngleAxis(Mathf.Atan2(height, along) * Mathf.Rad2Deg - m_RestAngle, Vector3.forward) * m_RodRest;
        }
    }
}
