using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.TeacherLicker.Controllers
{
    /// <summary>
    /// Учитель слизывает написанное на доске (TeacherLicker, класс лаборатории): каждый раз, когда его аниматор доиграл клип
    /// LickWall до Lick At у доски (Board, не дальше Board Radius по полу), - сигнал сюжета Licked Signal. По сигналу граф стирает
    /// строку на доске и сам ведёт счёт. Где и когда учитель лижет, задают точка маршрута у доски (действие LickWall) или граф
    /// (NPC/Play Action) - этот компонент только сообщает. Вешается на корень учителя.
    /// </summary>
    [JDIMonoController]
    public class TeacherBoardLick : MonoBehaviour, IUpdateSequence
    {
        [Tooltip("Аниматор учителя. Пусто - первый Animator в детях.")]
        [SerializeField] private Animator m_Animator;
        [Tooltip("Доска (точка у доски в сцене). Пусто - лизнул где угодно, сигнал всё равно.")]
        [SerializeField] private Transform m_Board;
        [Tooltip("Учитель не дальше стольких метров по полу от точки доски - лижет доску.")]
        [SerializeField, Min(0.1f)] private float m_BoardRadius = 1.5f;
        [Tooltip("Состояние аниматора, в котором он лижет.")]
        [SerializeField] private string m_LickState = "LickWall";
        [Tooltip("На какой доле клипа строка слизана (0..1): тут и сигнал.")]
        [SerializeField, Range(0.05f, 1f)] private float m_LickAt = 0.85f;
        [Tooltip("Сигнал: слизал одну строку (каждый раз).")]
        [SerializeField, StoryKey(StoryKeyKind.Signal)] private string m_LickedSignal = "Lab/Class/BoardLicked";

        private bool m_IsCounted;
        private float m_LastTime;

        /// <summary>Сколько раз слизал (для отладки).</summary>
        public int Count { get; private set; }

        public void CustomUpdate()
        {
            if (m_Animator == null)
            {
                m_Animator = GetComponentInChildren<Animator>(true);

                if (m_Animator == null)
                {
                    return;
                }
            }

            var state = m_Animator.GetCurrentAnimatorStateInfo(0);

            if (!state.IsName(m_LickState))
            {
                m_IsCounted = false;
                m_LastTime = 0f;
                return;
            }

            // Клип начался заново (то же действие ещё раз) или зациклен и пошёл по новому кругу - новая строка.
            float time = state.normalizedTime;
            float phase = state.loop ? time - Mathf.Floor(time) : time;

            if (time < m_LastTime || (state.loop && Mathf.Floor(time) > Mathf.Floor(m_LastTime)))
            {
                m_IsCounted = false;
            }

            m_LastTime = time;

            if (m_IsCounted || phase < m_LickAt || !IsAtBoard())
            {
                return;
            }

            m_IsCounted = true;
            Count++;
            StorySignals.Raise(m_LickedSignal);
        }

        private bool IsAtBoard()
        {
            if (m_Board == null)
            {
                return true;
            }

            var offset = m_Board.position - transform.position;
            offset.y = 0f;
            return offset.sqrMagnitude <= m_BoardRadius * m_BoardRadius;
        }
    }
}
