using System.Collections.Generic;
using UnityEngine;

namespace Game.Scripts.ItemInspection
{
    /// <summary>
    /// Поза модели: положение, поворот и масштаб каждого объекта её дерева относительно родителя - какими они были при
    /// создании. Применить её можно и к самой модели, и к её копии с таким же деревом. Корень не трогается: это место
    /// модели в сцене, за это время её могли передвинуть.
    /// </summary>
    public class ModelPose
    {
        private readonly Transform[] m_Nodes;
        private readonly Vector3[] m_Positions;
        private readonly Quaternion[] m_Rotations;
        private readonly Vector3[] m_Scales;

        /// <summary>
        /// Объекты модели: первый - корень, родители всегда раньше детей.
        /// </summary>
        public IReadOnlyList<Transform> Nodes => m_Nodes;

        public ModelPose(Transform root)
        {
            m_Nodes = root.GetComponentsInChildren<Transform>(true);
            m_Positions = new Vector3[m_Nodes.Length];
            m_Rotations = new Quaternion[m_Nodes.Length];
            m_Scales = new Vector3[m_Nodes.Length];

            for (int i = 0; i < m_Nodes.Length; i++)
            {
                m_Positions[i] = m_Nodes[i].localPosition;
                m_Rotations[i] = m_Nodes[i].localRotation;
                m_Scales[i] = m_Nodes[i].localScale;
            }
        }

        public void Apply()
        {
            Apply(m_Nodes);
        }

        /// <summary>
        /// Применяет позу к копии модели: объекты - в том же порядке, что и в <see cref="Nodes"/>, null пропускаются.
        /// </summary>
        public void Apply(IReadOnlyList<Transform> nodes)
        {
            for (int i = 1; i < m_Nodes.Length; i++)
            {
                if (nodes[i] == null)
                {
                    continue;
                }

                nodes[i].SetLocalPositionAndRotation(m_Positions[i], m_Rotations[i]);
                nodes[i].localScale = m_Scales[i];
            }
        }
    }
}
