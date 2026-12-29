using Game.Scripts.NPC.Runtime.Controllers;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Mimic
{
    /// <summary>
    /// Показывает действия мимика: переводит аниматор в состояние с именем клипа и включает звук с этим же именем из профиля
    /// звуков. Переходы ведёт сам, а не через PlayAnimationSound: у того все они одной длины и всегда с начала клипа, а здесь
    /// замирание продолжает шаг почти без перехода, шаг же начинается там, где ноги ближе к покою.
    /// </summary>
    public sealed class MimicAnimations
    {
        // Состояние аниматора, где клип идёт задом наперёд, зовётся именем клипа и этим словом.
        private const string BackwardsSuffix = "_Back";
        // Клипы одного действия стыкуются поза в позу.
        private const float ClipFadeSeconds = 0.15f;
        private const float StepFadeSeconds = 0.05f;
        // Кадр не попадает точно в нужное место круга: столько круга после него ещё годится.
        private const float StepTolerance = 0.06f;

        private static readonly int s_Idle = Animator.StringToHash("Idle");
        private static readonly int s_Walk = Animator.StringToHash("Walk");
        private static readonly int s_Run = Animator.StringToHash("Run");

        private readonly NpcController m_Npc;
        private readonly Animator m_Animator;
        private readonly MimicSettingsSO m_Settings;

        public MimicAnimations(NpcController npc, Animator animator, MimicSettingsSO settings)
        {
            m_Npc = npc;
            m_Animator = animator;
            m_Settings = settings;
        }

        private bool IsWalking => m_Animator.GetCurrentAnimatorStateInfo(0).shortNameHash == s_Walk && !m_Animator.IsInTransition(0);

        /// <summary>Круг шага сейчас на этой доле. Шаг не играет (мимик стоит) - ждать нечего, тоже true.</summary>
        public bool IsStepAt(float share)
        {
            return !IsWalking
                   || Mathf.Repeat(m_Animator.GetCurrentAnimatorStateInfo(0).normalizedTime - share, 1f) <= StepTolerance;
        }

        public void Walk(AnimationClip clip)
        {
            float start = clip != null ? clip.length * m_Settings.WalkRestShare : 0f;
            CrossFade(s_Walk, m_Settings.WalkBlendSeconds, start);
        }

        public void Stand() => CrossFade(s_Idle, m_Settings.WalkBlendSeconds);

        public void Run() => CrossFade(s_Run, ClipFadeSeconds);

        /// <summary>Клип действия, начатый из позы, в которой кончился прошлый.</summary>
        public void Play(AnimationClip clip) => Play(clip, ClipFadeSeconds);

        /// <summary>Клип, продолжающий шаг с начала круга.</summary>
        public void PlayFromStep(AnimationClip clip) => Play(clip, IsWalking ? StepFadeSeconds : m_Settings.WalkBlendSeconds);

        /// <summary>Конец действия. Из шага - плавнее: поза круга с началом этого клипа только близка.</summary>
        public void PlayEnd(AnimationClip clip) => Play(clip, IsWalking ? m_Settings.WalkBlendSeconds : ClipFadeSeconds);

        /// <summary>
        /// Клип задом наперёд, звук - по своему ключу. Начало состояния со скоростью -1 - это конец клипа, поэтому сдвига начала нет.
        /// </summary>
        public void PlayBackwards(AnimationClip clip, string soundKey)
        {
            if (clip != null)
            {
                CrossFade(Animator.StringToHash(clip.name + BackwardsSuffix), ClipFadeSeconds);
                m_Npc.PlayActionSound(soundKey);
            }
        }

        /// <summary>Клип из любой позы, звук - по своему ключу. Клипа нет - остаётся в той позе, в которой был.</summary>
        public void PlayFromAnyPose(AnimationClip clip, string soundKey)
        {
            if (clip != null)
            {
                CrossFade(Animator.StringToHash(clip.name), m_Settings.WalkBlendSeconds);
            }

            m_Npc.PlayActionSound(soundKey);
        }

        private void Play(AnimationClip clip, float fadeSeconds)
        {
            if (clip == null)
            {
                return;
            }

            CrossFade(Animator.StringToHash(clip.name), fadeSeconds);
            m_Npc.PlayActionSound(clip.name);
        }

        private void CrossFade(int state, float fadeSeconds, float startSeconds = 0f)
        {
            if (m_Animator.isActiveAndEnabled && m_Animator.HasState(0, state))
            {
                m_Animator.CrossFadeInFixedTime(state, fadeSeconds, 0, startSeconds);
            }
        }
    }
}
