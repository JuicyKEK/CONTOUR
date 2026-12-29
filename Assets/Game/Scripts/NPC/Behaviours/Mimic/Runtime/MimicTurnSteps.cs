using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Mimic
{
    /// <summary>
    /// Ноги мимика переступают, пока тело поворачивается на месте: два слоя аниматора только для ног с клипом ходьбы. Наружные к
    /// повороту ноги идут вперёд, внутренние - тем же клипом назад, темп - от угла, на который повернулось тело. Тело и клип,
    /// который сейчас играет, не меняются. Поворот кончился - ноги плавно возвращаются в позу клипа.
    /// </summary>
    public sealed class MimicTurnSteps
    {
        // Слои аниматора и их же параметры: место в круге шага, 0..1.
        private const string LeftLegs = "TurnLegsLeft";
        private const string RightLegs = "TurnLegsRight";

        private const float FadeSeconds = 0.15f;
        // Медленнее тело почти стоит, градусов в секунду.
        private const float SlowestTurn = 15f;

        private static readonly int s_LeftPhase = Animator.StringToHash(LeftLegs);
        private static readonly int s_RightPhase = Animator.StringToHash(RightLegs);

        private readonly Transform m_Body;
        private readonly Animator m_Animator;
        private readonly MimicSettingsSO m_Settings;
        private float m_LastYaw;
        private float m_Phase;
        private float m_Weight;

        public MimicTurnSteps(Transform body, Animator animator, MimicSettingsSO settings)
        {
            m_Body = body;
            m_Animator = animator;
            m_Settings = settings;
            m_LastYaw = body.eulerAngles.y;
        }

        /// <param name="isStandingOnLegs">Стоит на месте в позе, из которой можно шагать: сам он сейчас не идёт и не бежит.</param>
        public void Tick(bool isStandingOnLegs, float deltaTime)
        {
            float yaw = m_Body.eulerAngles.y;
            float turn = Mathf.DeltaAngle(m_LastYaw, yaw);
            m_LastYaw = yaw;

            bool isStepping = m_Settings.StepsWhenTurning && isStandingOnLegs && Mathf.Abs(turn) > SlowestTurn * deltaTime;

            if (!isStepping && m_Weight <= 0f)
            {
                return;
            }

            if (m_Weight <= 0f)
            {
                m_Phase = m_Settings.TurnStepStart;
            }

            m_Weight = Mathf.MoveTowards(m_Weight, isStepping ? 1f : 0f, deltaTime / FadeSeconds);

            if (isStepping)
            {
                m_Phase = Mathf.Repeat(m_Phase + turn / m_Settings.TurnDegreesPerStep, 1f);
            }

            Apply();
        }

        /// <summary>Ноги сразу в позе клипа.</summary>
        public void Stop()
        {
            if (m_Weight > 0f)
            {
                m_Weight = 0f;
                Apply();
            }
        }

        private void Apply()
        {
            int left = m_Animator.GetLayerIndex(LeftLegs);
            int right = m_Animator.GetLayerIndex(RightLegs);

            if (left < 0 || right < 0)
            {
                return;
            }

            m_Animator.SetFloat(s_LeftPhase, m_Phase);
            m_Animator.SetFloat(s_RightPhase, Mathf.Repeat(m_Settings.TurnRightLegsStart - m_Phase, 1f));
            m_Animator.SetLayerWeight(left, m_Weight * m_Settings.TurnStepSize);
            m_Animator.SetLayerWeight(right, m_Weight * m_Settings.TurnStepSize);
        }
    }
}
