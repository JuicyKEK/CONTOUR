using Game.Scripts.NPC.Behaviours.Fearful.Controllers;
using Game.Scripts.Contracts;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Fearful.View
{
    /// <summary>
    /// Руки игрока в разрыве (модель PlayerHands с клипом рук Tear_Death, ребёнок модели монстра - в тех же осях): видны,
    /// только пока игрок рвёт монстра, и играют свой клип с начала одновременно с клипом монстра. Окно подбора - руки
    /// убраны.
    /// </summary>
    [JDIMonoController]
    public class PlayerHandsTearView : MonoBehaviour, ISequence, INpcTearHands
    {
        [Tooltip("Разрыв (NpcTearApartBehaviour) на объекте монстра.")]
        [SerializeField] private NpcTearApartBehaviour m_Tear;

        [Tooltip("Модель рук игрока - выключена, пока не рвут.")]
        [SerializeField] private GameObject m_Hands;

        [Tooltip("Аниматор рук. Пусто - на модели рук.")]
        [SerializeField] private Animator m_Animator;

        [Tooltip("Состояние аниматора рук - разрыв.")]
        [SerializeField] private string m_AnimatorState = "Tear_Death";

        private readonly CompositeDisposable m_Disposables = new();

        /// <summary>Модель рук разрыва (Hands) - только для чтения, для видов в префабе модели.</summary>
        public GameObject TearHands => m_Hands;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_Tear == null || m_Hands == null)
            {
                Debug.LogWarning($"[NPC] '{name}': у PlayerHandsTearView не задан разрыв или модель рук - рук в разрыве не будет.", this);
                return;
            }

            if (m_Animator == null)
            {
                m_Animator = m_Hands.GetComponentInChildren<Animator>(true);
            }

            m_Tear.Phase
                .Subscribe(OnPhaseChanged)
                .AddTo(m_Disposables);
        }

        private void OnPhaseChanged(NpcTearPhase phase)
        {
            bool isTearing = phase == NpcTearPhase.Tearing;
            m_Hands.SetActive(isTearing);

            if (isTearing && m_Animator != null && !string.IsNullOrEmpty(m_AnimatorState))
            {
                m_Animator.Play(m_AnimatorState, 0, 0f);
            }
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
