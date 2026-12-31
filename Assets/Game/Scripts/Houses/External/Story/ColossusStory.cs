using Game.Scripts.Houses.Runtime.Interfaces;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Houses.Story
{
    /// <summary>
    /// Сообщает сюжету: ладонь ударила по дому, игрок прыгнул - каждый раз. Ударить велит граф - реакцией сцены
    /// (StorySceneReactions зовёт ColossusStrikePoint.Strike). Пустой ключ - об этом не сообщается.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(150)]
    public class ColossusStory : MonoBehaviour, ISequence
    {
        [Tooltip("Ладонь ударила по дому.")]
        [SerializeField, StoryKey(StoryKeyKind.Signal)] private string m_HitSignal = "Houses/Hand/Hit";
        [Tooltip("Игрок прыгнул в этой локации.")]
        [SerializeField, StoryKey(StoryKeyKind.Signal)] private string m_JumpSignal = "Houses/Jump/Done";

        [Inject] private IColossusHand m_Hand;
        [Inject] private IHousesJump m_Jump;
        // В сцене без ядра игры сюжета нет.
        [Inject(IsOptional = true)] private IStoryState m_State;

        private readonly CompositeDisposable m_Disposables = new();

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_State == null)
            {
                return;
            }

            // Пустой ключ StoryState пропускает сам.
            m_Hand.Impacted.Subscribe(_ => m_State.RaiseSignal(m_HitSignal)).AddTo(m_Disposables);
            m_Jump.Jumped.Subscribe(_ => m_State.RaiseSignal(m_JumpSignal)).AddTo(m_Disposables);
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
