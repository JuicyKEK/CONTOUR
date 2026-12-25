using System.Collections.Generic;
using Game.Scripts.NPC.Behaviours.Fearful;
using UnityEngine;

namespace Game.TestScenes.EnemyShowcase
{
    /// <summary>
    /// Только для показа: глаза двойняшек в ряду витрины гаснут так же, как в игре (TwinsEyeGlowView), но без поведения -
    /// секунда разрыва берётся из состояния аниматора Tear_Death. В остальных клипах глаза светятся как в материале;
    /// при повторе ряда Tear_Death они снова светятся.
    /// </summary>
    public class EnemyShowcaseEyeGlow : MonoBehaviour
    {
        [Tooltip("Окончания имён рендереров тела (половины).")]
        [SerializeField] private List<string> m_RendererSuffixes = new() { "_HalfL", "_HalfR" };

        [Tooltip("Имя материала тела (эмиссия глаз).")]
        [SerializeField] private string m_BodyMaterialName = "Medpunkt_10_Body";

        [Tooltip("Состояние аниматора - разрыв.")]
        [SerializeField] private string m_TearState = "Tear_Death";

        [Tooltip("Секунда разрыва, с которой глаза начинают гаснуть.")]
        [SerializeField, Min(0f)] private float m_FadeStartSeconds = 4f;

        [Tooltip("За сколько секунд глаза гаснут.")]
        [SerializeField, Min(0.01f)] private float m_FadeSeconds = 0.6f;

        private Animator m_Animator;
        private TwinsEyeGlow m_Glow;
        private int m_TearHash;

        public float Glow => m_Glow != null ? m_Glow.Glow : -1f;

        private void Start()
        {
            m_Animator = GetComponentInChildren<Animator>(true);
            m_TearHash = Animator.StringToHash(m_TearState);
            m_Glow = new TwinsEyeGlow(transform, m_RendererSuffixes, m_BodyMaterialName);
        }

        private void LateUpdate()
        {
            if (m_Glow == null)
            {
                return;
            }

            m_Glow.Apply(TryGetTearTime(out float time) ? TwinsEyeGlow.Fade(time, m_FadeStartSeconds, m_FadeSeconds) : 1f);
        }

        private bool TryGetTearTime(out float time)
        {
            time = 0f;

            if (m_Animator == null || !m_Animator.isActiveAndEnabled || m_Animator.runtimeAnimatorController == null)
            {
                return false;
            }

            var info = m_Animator.GetCurrentAnimatorStateInfo(0);

            if (info.shortNameHash != m_TearHash && m_Animator.IsInTransition(0))
            {
                info = m_Animator.GetNextAnimatorStateInfo(0);
            }

            if (info.shortNameHash != m_TearHash)
            {
                return false;
            }

            // зацикленный клип начинается заново без Play - считаем секунду внутри текущего круга
            time = (info.loop ? Mathf.Repeat(info.normalizedTime, 1f) : info.normalizedTime) * info.length;
            return true;
        }
    }
}
