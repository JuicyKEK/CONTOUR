using Game.Scripts.Houses.Runtime.Data;
using Game.Scripts.Houses.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Houses.View
{
    /// <summary>
    /// Модель руки колосса: стоит там, где велит контроллер, и играет клип шага - состояние аниматора с именем шага
    /// (Rise, Slam, Rest, Retreat, Catch). Пока рука внизу в тумане (Idle), модель выключена.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(152)]
    public class ColossusHandView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [Tooltip("Модель руки: корень с аниматором.")]
        [SerializeField] private Animator m_Animator;

        [Inject] private IColossusHand m_Hand;

        private readonly CompositeDisposable m_Disposables = new();

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_Hand.Stage.Subscribe(Show).AddTo(m_Disposables);
        }

        public void CustomUpdate()
        {
            Place();
        }

        private void Show(ColossusStage stage)
        {
            m_Animator.gameObject.SetActive(stage != ColossusStage.Idle);

            if (stage != ColossusStage.Idle)
            {
                Place();
                m_Animator.Play(stage.ToString(), 0, 0f);
            }
        }

        private void Place()
        {
            m_Animator.transform.SetPositionAndRotation(m_Hand.Position, m_Hand.Rotation);
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
