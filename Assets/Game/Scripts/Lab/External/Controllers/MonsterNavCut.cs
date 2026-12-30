using System.Collections.Generic;
using Game.Scripts.Lab.Core;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.Lab.Controllers
{
    /// <summary>
    /// Вырез в навигации монстров там, где пройти нельзя: чёрная масса, пропажа моста над ямой. Монстры идут в обход.
    /// Из-под монстра пол не вырезается: сначала ждём, пока он выйдет сам, а застрявшего ставим за край.
    /// </summary>
    [JDIMonoController]
    public class MonsterNavCut : MonoBehaviour, IUpdateSequence
    {
        private const float CheckInterval = 0.25f;

        [Tooltip("Вырез: NavMeshObstacle с Carve, коробка.")]
        [SerializeField] private NavMeshObstacle m_Obstacle;
        [Tooltip("За чем следим: коробка моста или массы. Тающий объект ещё виден, но его коробка уже выключена.")]
        [SerializeField] private Collider m_Watched;
        [Tooltip("Да - вырез есть, когда объекта нет (мост исчез - под ним яма). Нет - пока он есть (масса загородила проход).")]
        [SerializeField] private bool m_CutWhenGone;
        [Tooltip("Сколько секунд ждать, пока монстр выйдет сам. Потом он переставляется за край. 0 - сразу.")]
        [SerializeField, Min(0f)] private float m_MaxWait = 6f;

        private readonly List<NavMeshAgent> m_Agents = new();
        private bool m_IsCut;
        private float m_NextCheck;
        private float m_Waited;

        private void OnEnable()
        {
            Open();
        }

        public void CustomUpdate()
        {
            if (!isActiveAndEnabled)
            {
                return;
            }

            if ((m_Watched.enabled && m_Watched.gameObject.activeInHierarchy) == m_CutWhenGone)
            {
                Open();
                return;
            }

            if (m_IsCut)
            {
                return;
            }

            // Масса таяла и выросла снова: плавление само вернуло вырез, а в её проходе может стоять монстр.
            m_Obstacle.enabled = false;

            m_Waited += Time.deltaTime;
            m_NextCheck -= Time.deltaTime;

            if (m_NextCheck > 0f)
            {
                return;
            }

            m_NextCheck = CheckInterval;
            var area = m_Obstacle.transform;

            if (MonsterArea.Find(area, m_Obstacle.center, m_Obstacle.size, 0f, m_Agents))
            {
                if (m_Waited < m_MaxWait)
                {
                    return;
                }

                foreach (var agent in m_Agents)
                {
                    MonsterArea.MoveOut(agent, area, m_Obstacle.center, m_Obstacle.size);
                }
            }

            m_IsCut = true;
            m_Obstacle.enabled = true;
        }

        private void Open()
        {
            m_IsCut = false;
            m_Obstacle.enabled = false;
            m_NextCheck = 0f;
            m_Waited = 0f;
        }
    }
}
