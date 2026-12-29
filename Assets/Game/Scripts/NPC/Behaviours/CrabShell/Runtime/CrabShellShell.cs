using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.CrabShell
{
    /// <summary>
    /// Панцирь CrabShell в аниматоре: ложится в глыбу, лежит камнем и встаёт. Клипы ShellHide и StandUp играются кусками (числа -
    /// CrabShellSettingsSO): время клипа задаёт код через параметры аниматора ShellTime и StandTime (Motion Time состояний
    /// ShellHide и StandUp, доля длины клипа), поэтому кусок можно сыграть быстрее клипа, а глыба лежит на одном кадре.
    /// Встал - аниматор плавно возвращается в Idle, дальше ходьбу и бег ведёт NpcAnimatorDriver по скорости.
    /// </summary>
    public sealed class CrabShellShell
    {
        private const string ShellState = "ShellHide";
        private const string StandState = "StandUp";
        private const string IdleState = "Idle";
        private const float DefaultClipLength = 7f;

        private static readonly int s_ShellHash = Animator.StringToHash(ShellState);
        private static readonly int s_StandHash = Animator.StringToHash(StandState);
        private static readonly int s_IdleHash = Animator.StringToHash(IdleState);
        private static readonly int s_ShellTimeHash = Animator.StringToHash("ShellTime");
        private static readonly int s_StandTimeHash = Animator.StringToHash("StandTime");

        private enum Step
        {
            Up,
            Tuck,
            Lying,
            Peek,
            Glance,
            Unfold,
            Rise,
            Hold,
            Fall
        }

        private readonly Animator m_Animator;
        private readonly CrabShellSettingsSO m_Settings;
        private readonly CrabShellShellSound m_Sound;
        private readonly float m_ShellLength = DefaultClipLength;
        private readonly float m_StandLength = DefaultClipLength;
        private Step m_Step = Step.Up;
        private float m_StepTime;

        public CrabShellShell(Animator animator, CrabShellSettingsSO settings, CrabShellShellSound sound)
        {
            m_Animator = animator;
            m_Settings = settings;
            m_Sound = sound;
            var controller = animator != null ? animator.runtimeAnimatorController : null;

            if (controller == null)
            {
                return;
            }

            foreach (var clip in controller.animationClips)
            {
                if (clip == null)
                {
                    continue;
                }

                if (clip.name == ShellState)
                {
                    m_ShellLength = clip.length;
                }
                else if (clip.name == StandState)
                {
                    m_StandLength = clip.length;
                }
            }
        }

        /// <summary>Стоит на ногах: подъём кончился или не начинался.</summary>
        public bool IsUp => m_Step == Step.Up;

        /// <summary>Лежит глыбой (свернулся до конца).</summary>
        public bool IsLying => m_Step == Step.Lying;

        /// <summary>Ложится - ещё не глыба.</summary>
        public bool IsTucking => m_Step == Step.Tuck;

        /// <summary>Встаёт: от того, как выглянула голова, до погони.</summary>
        public bool IsWaking => m_Step >= Step.Peek;

        /// <summary>Встаёт и уже выбирается из-под панциря - пора поворачиваться к игроку.</summary>
        public bool IsTurning => m_Step >= Step.Unfold;

        /// <summary>Что делает сейчас (для отладки).</summary>
        public string StepName => m_Step.ToString();

        /// <summary>Лечь глыбой. instantly - сразу лежит (начало сцены), иначе сворачивается куском Tuck.</summary>
        public void LieDown(bool instantly)
        {
            var tuck = m_Settings.Tuck;

            if (instantly || tuck.Seconds <= 0f)
            {
                SetShellTime(tuck.To);
                Play(s_ShellHash, 0f);
                m_Step = Step.Lying;
                return;
            }

            SetShellTime(tuck.From);
            Play(s_ShellHash, m_Settings.Blend);
            m_Sound?.Play(m_Settings.TuckSound);
            Begin(Step.Tuck);
        }

        /// <summary>Встать: голова выглядывает, потом подъём и погоня. Только из лежащей глыбы.</summary>
        public void WakeUp()
        {
            if (m_Step != Step.Lying)
            {
                return;
            }

            m_Sound?.Play(m_Settings.PeekSound);
            Begin(Step.Peek);
        }

        /// <summary>Сразу на ноги (команда графа, убийство, ложился и заметил): аниматор плавно уходит в Idle.</summary>
        public void StandNow()
        {
            if (m_Step == Step.Up)
            {
                return;
            }

            m_Step = Step.Up;
            Play(s_IdleHash, Mathf.Max(m_Settings.Blend, 0.2f));
        }

        public void Tick(float deltaTime)
        {
            if (m_Step == Step.Up || m_Step == Step.Lying)
            {
                return;
            }

            m_StepTime += deltaTime;

            switch (m_Step)
            {
                case Step.Tuck:
                    if (PlayShellPart(m_Settings.Tuck))
                    {
                        m_Step = Step.Lying;
                    }

                    break;
                case Step.Peek:
                    if (PlayShellPart(m_Settings.Peek))
                    {
                        Begin(Step.Glance);
                    }

                    break;
                case Step.Glance:
                    if (PlayShellPart(m_Settings.Glance))
                    {
                        Begin(Step.Unfold);
                        m_Sound?.Play(m_Settings.RiseSound);
                    }

                    break;
                case Step.Unfold:
                    if (PlayShellPart(m_Settings.Unfold))
                    {
                        if (m_Settings.StandsUp)
                        {
                            SetStandTime(m_Settings.Rise.From);
                            Play(s_StandHash, m_Settings.Blend);
                            Begin(Step.Rise);
                        }
                        else
                        {
                            Finish();
                        }
                    }

                    break;
                case Step.Rise:
                    if (PlayStandPart(m_Settings.Rise))
                    {
                        Begin(Step.Hold);
                    }

                    break;
                case Step.Hold:
                    if (PlayStandPart(m_Settings.Hold))
                    {
                        Begin(Step.Fall);
                    }

                    break;
                case Step.Fall:
                    if (PlayStandPart(m_Settings.Fall))
                    {
                        Finish();
                    }

                    break;
            }
        }

        private void Finish()
        {
            m_Step = Step.Up;
            Play(s_IdleHash, m_Settings.Blend);
        }

        private void Begin(Step step)
        {
            m_Step = step;
            m_StepTime = 0f;
        }

        // Кусок ShellHide по времени шага; true - доиграл.
        private bool PlayShellPart(CrabShellClipPart part)
        {
            float share = part.Seconds > 0f ? Mathf.Clamp01(m_StepTime / part.Seconds) : 1f;
            SetShellTime(Mathf.Lerp(part.From, part.To, share));
            return share >= 1f;
        }

        private bool PlayStandPart(CrabShellClipPart part)
        {
            float share = part.Seconds > 0f ? Mathf.Clamp01(m_StepTime / part.Seconds) : 1f;
            SetStandTime(Mathf.Lerp(part.From, part.To, share));
            return share >= 1f;
        }

        private void SetShellTime(float seconds)
        {
            if (m_Animator != null)
            {
                m_Animator.SetFloat(s_ShellTimeHash, Mathf.Clamp01(seconds / m_ShellLength));
            }
        }

        private void SetStandTime(float seconds)
        {
            if (m_Animator != null)
            {
                m_Animator.SetFloat(s_StandTimeHash, Mathf.Clamp01(seconds / m_StandLength));
            }
        }

        private void Play(int state, float fadeSeconds)
        {
            if (m_Animator == null || !m_Animator.isActiveAndEnabled || !m_Animator.HasState(0, state))
            {
                return;
            }

            if (fadeSeconds <= 0f)
            {
                m_Animator.Play(state, 0, 0f);
            }
            else
            {
                m_Animator.CrossFadeInFixedTime(state, fadeSeconds, 0);
            }
        }
    }
}
