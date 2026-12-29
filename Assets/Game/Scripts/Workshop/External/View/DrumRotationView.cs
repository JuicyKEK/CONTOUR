using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Workshop.View
{
    /// <summary>
    /// Барабан печи медленно вращается вокруг своей оси всё время, пока игрок в цехе.
    /// </summary>
    [JDIMonoController]
    public class DrumRotationView : MonoBehaviour, IUpdateSequence
    {
        [Tooltip("Что вращается. Опора - на оси барабана.")]
        [SerializeField] private Transform m_Drum;
        [SerializeField] private Vector3 m_Axis = Vector3.right;
        [Tooltip("Оборотов в минуту.")]
        [SerializeField] private float m_TurnsPerMinute = 1.5f;

        public void CustomUpdate()
        {
            m_Drum.localRotation *= Quaternion.AngleAxis(m_TurnsPerMinute * 6f * Time.deltaTime, m_Axis);
        }
    }
}
