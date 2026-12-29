using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.FlatPanelMan
{
    /// <summary>
    /// Поза FlatPanelMan: на своём месте стоит плитой, уходя - выходит из неё, вернувшись - встаёт снова. Под взглядом замирает в той
    /// позе, в какой его увидели. Состояния аниматора зовутся именами клипов.
    /// </summary>
    public sealed class FlatPanelManPose
    {
        private const float FadeSeconds = 0.15f;

        private static readonly int s_Idle = Animator.StringToHash("Idle");

        private readonly Animator m_Animator;
        private readonly FlatPanelManSettingsSO m_Settings;
        // В начале аниматор уже стоит плитой.
        private bool m_IsSlab = true;

        public FlatPanelManPose(Animator animator, FlatPanelManSettingsSO settings)
        {
            m_Animator = animator;
            m_Settings = settings;
        }

        /// <summary>Встать плитой. Клипов этой позы нет - обычная стойка.</summary>
        public void Settle()
        {
            if (m_IsSlab)
            {
                return;
            }

            m_IsSlab = true;

            // Из начала в саму позу аниматор переходит сам.
            if (!TryCrossFade(m_Settings.HoldInClip) && !TryCrossFade(m_Settings.HoldLoopClip))
            {
                m_Animator.CrossFadeInFixedTime(s_Idle, FadeSeconds);
            }
        }

        /// <summary>Выйти из позы плиты.</summary>
        /// <returns>Через сколько секунд можно идти.</returns>
        public float Rise()
        {
            if (!m_IsSlab)
            {
                return 0f;
            }

            m_IsSlab = false;
            return TryCrossFade(m_Settings.HoldOutClip) ? m_Settings.HoldOutClip.length : 0f;
        }

        public void SetFrozen(bool isFrozen)
        {
            m_Animator.speed = isFrozen ? 0f : 1f;
        }

        private bool TryCrossFade(AnimationClip clip)
        {
            if (clip == null || !m_Animator.HasState(0, Animator.StringToHash(clip.name)))
            {
                return false;
            }

            m_Animator.CrossFadeInFixedTime(clip.name, FadeSeconds, 0, 0f);
            return true;
        }
    }
}
