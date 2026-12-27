using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Wheelchair.View
{
    /// <summary>
    /// Руки игрока на ручках кресла-каталки: видны, только пока игрок у ручек. Пока его подтягивает - стоят на первом кадре
    /// Grab, дальше играют те же клипы и с того же времени, что монстр (WheelchairMonsterView). Катание (Push) после Grab
    /// аниматор включает сам; в нём руки качаются в такт шагам, поэтому клип идёт с той скоростью, с какой игрок катит
    /// кресло. Вешается не на сами руки: их объект выключается.
    /// </summary>
    [JDIMonoController]
    public class WheelchairHandsView : WheelchairView, IUpdateSequence
    {
        // Игрок стоит за креслом в стольких метрах от его середины: кресло поворачивается на месте - он обходит его.
        private const float StandRadius = 0.8f;
        private const float MaxClipSpeed = 1.5f;

        [Tooltip("Модель рук игрока - стоит в той же точке и с тем же поворотом, что кресло.")]
        [SerializeField] private GameObject m_Hands;
        [Tooltip("Аниматор рук.")]
        [SerializeField] private Animator m_Animator;
        [Tooltip("Состояние аниматора: берётся за ручки.")]
        [SerializeField] private string m_GrabState = "Grab";
        [Tooltip("Состояние аниматора: отпускает ручки.")]
        [SerializeField] private string m_ReleaseState = "Release";
        [Tooltip("За сколько секунд начинается Release - как Hands Fade у монстра.")]
        [SerializeField, Min(0f)] private float m_ReleaseFade = 0.12f;

        [Header("Катание")]
        [Tooltip("При какой скорости кресла (м/с) клип Push идёт как снят: семь шагов за четыре секунды.")]
        [SerializeField, Min(0.1f)] private float m_PushClipSpeed = 2f;
        [Tooltip("Доля скорости клипа, когда кресло стоит: руки на ручках едва шевелятся.")]
        [SerializeField, Range(0f, 1f)] private float m_StandClipSpeed = 0.15f;
        [Tooltip("За сколько секунд клип разгоняется от нуля до полной скорости.")]
        [SerializeField, Min(0.01f)] private float m_PushClipFade = 0.35f;

        private Transform m_Chair;
        private Vector3 m_LastPosition;
        private Vector3 m_LastForward;

        public void CustomUpdate()
        {
            if (m_Chair == null || !isActiveAndEnabled || Time.deltaTime <= 0f)
            {
                return;
            }

            float path = Vector3.Distance(m_Chair.position, m_LastPosition) +
                         Vector3.Angle(m_Chair.forward, m_LastForward) * Mathf.Deg2Rad * StandRadius;
            m_LastPosition = m_Chair.position;
            m_LastForward = m_Chair.forward;

            if (Wheelchair.Phase.CurrentValue == WheelchairPhase.Pushing)
            {
                float speed = Mathf.Clamp(path / Time.deltaTime / m_PushClipSpeed, m_StandClipSpeed, MaxClipSpeed);
                m_Animator.speed = Mathf.MoveTowards(m_Animator.speed, speed, Time.deltaTime / m_PushClipFade);
            }
        }

        protected override void Bind()
        {
            m_Chair = ((Component)Wheelchair).transform;

            Wheelchair.HasPlayer
                .Subscribe(hasPlayer => m_Hands.SetActive(hasPlayer))
                .AddTo(Disposables);

            Wheelchair.Phase
                .Subscribe(Show)
                .AddTo(Disposables);
        }

        private void Show(WheelchairPhase phase)
        {
            switch (phase)
            {
                case WheelchairPhase.Pulling:
                    m_Animator.speed = 0f;
                    m_Animator.Play(m_GrabState, 0, 0f);
                    // Поза нужна сразу: к глазам в ней уже поехал вид игрока.
                    m_Animator.Update(0f);
                    break;
                case WheelchairPhase.Grabbing:
                    m_Animator.speed = 1f;
                    m_Animator.Play(m_GrabState, 0, 0f);
                    break;
                case WheelchairPhase.Releasing:
                    m_Animator.speed = 1f;
                    m_Animator.CrossFadeInFixedTime(m_ReleaseState, m_ReleaseFade, 0, 0f);
                    break;
            }
        }
    }
}
