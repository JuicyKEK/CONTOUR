using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Wheelchair.View
{
    /// <summary>
    /// Руки игрока на ручках кресла-каталки: видны, только пока игрок у ручек. Пока его подтягивает - стоят на первом кадре
    /// Grab, дальше играют те же клипы и с того же времени, что монстр (WheelchairMonsterView). Катание (Push) после Grab
    /// аниматор включает сам. Вешается не на сами руки: их объект выключается.
    /// </summary>
    [JDIMonoController]
    public class WheelchairHandsView : WheelchairView
    {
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

        protected override void Bind()
        {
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
                    m_Animator.CrossFadeInFixedTime(m_ReleaseState, m_ReleaseFade, 0, 0f);
                    break;
            }
        }
    }
}
