using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Game.TestScenes.SpaceWarp
{
    /// <summary>
    /// Монстр пробы без ИИ: ходит между двумя точками или, если скорость 0, стоит в первой. Модель появляется под этим объектом при запуске,
    /// раньше <see cref="Game.Scripts.SpaceWarp.View.SpaceWarpMaterials"/>, чтобы гнуться вместе с коридором.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class SpaceWarpWalker : MonoBehaviour
    {
        [Tooltip("Префаб модели с Animator.")]
        [SerializeField] private GameObject m_ModelPrefab;
        [Tooltip("Клип, который играет по кругу: ходьба или покой.")]
        [SerializeField] private AnimationClip m_Clip;
        [Tooltip("Скорость хода, м/с, под клип: ноги не должны скользить. 0 - стоит на месте.")]
        [SerializeField, Min(0f)] private float m_Speed = 0.75f;
        [Tooltip("Скорость разворота у концов пути, градусов в секунду.")]
        [SerializeField, Min(1f)] private float m_TurnSpeed = 240f;
        [Tooltip("Откуда начинает, в координатах сцены.")]
        [SerializeField] private Vector3 m_From;
        [Tooltip("Куда идёт (стоящий на месте туда смотрит).")]
        [SerializeField] private Vector3 m_To;

        private PlayableGraph m_Graph;
        private AnimationClipPlayable m_Playable;
        private bool m_IsReturning;

        private Vector3 Target => m_IsReturning ? m_From : m_To;

        /// <summary>Начать путь и клип сначала: одинаковый запуск даёт одинаковую картинку.</summary>
        public void Restart()
        {
            m_IsReturning = false;
            transform.SetPositionAndRotation(m_From, GetRotation(m_To - m_From));

            if (m_Playable.IsValid())
            {
                m_Playable.SetTime(0d);
            }
        }

        private void Awake()
        {
            if (m_ModelPrefab != null)
            {
                CreateModel();
            }

            Restart();
        }

        private void OnDestroy()
        {
            if (m_Graph.IsValid())
            {
                m_Graph.Destroy();
            }
        }

        private void Update()
        {
            // Клип без Loop Time сам по кругу не идёт.
            if (m_Playable.IsValid() && !m_Clip.isLooping && m_Playable.GetTime() >= m_Clip.length)
            {
                m_Playable.SetTime(m_Playable.GetTime() - m_Clip.length);
            }

            if (m_Speed <= 0f)
            {
                return;
            }

            var rotation = GetRotation(Target - transform.position);

            if (Quaternion.Angle(transform.rotation, rotation) > 0.1f)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, rotation, m_TurnSpeed * Time.deltaTime);

                return;
            }

            transform.position = Vector3.MoveTowards(transform.position, Target, m_Speed * Time.deltaTime);

            if (transform.position == Target)
            {
                m_IsReturning = !m_IsReturning;
            }
        }

        private void CreateModel()
        {
            var model = Instantiate(m_ModelPrefab, transform);
            model.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            var animator = model.GetComponentInChildren<Animator>();

            if (animator == null || m_Clip == null)
            {
                Debug.LogWarning($"[SpaceWarp] {name}: у модели нет Animator или не задан клип, она останется в исходной позе.", this);

                return;
            }

            // Контроллер модели играл бы поверх клипа. В кадр гнутую модель приводит изгиб, а не её место в мире, поэтому анимация идёт всегда.
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            m_Playable = AnimationPlayableUtilities.PlayClip(animator, m_Clip, out m_Graph);
        }

        private Quaternion GetRotation(Vector3 direction)
        {
            direction.y = 0f;

            return direction.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(direction) : transform.rotation;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.4f, 0.2f);
            Gizmos.DrawLine(m_From, m_To);
            Gizmos.DrawWireSphere(m_From, 0.2f);
            Gizmos.DrawWireSphere(m_To, 0.2f);
        }
    }
}
