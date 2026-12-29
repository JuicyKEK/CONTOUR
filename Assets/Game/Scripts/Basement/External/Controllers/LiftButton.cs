using Game.Scripts.Contracts;
using Game.Scripts.InteractionHints;
using GBS;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Basement.Controllers
{
    /// <summary>
    /// Кнопка на панели лифта. Нажимается, пока лифт стоит и игрок в кабине. Едет ли лифт, решает сюжет (LiftStory). Пока
    /// сюжет не разрешил (Required Flag), подсказку, почему нельзя, показывает InteractionHint на этом же объекте.
    /// </summary>
    [JDIMonoController]
    public class LiftButton : MonoBehaviour, IInteraction, IInteractionHintCondition
    {
        [SerializeField] private LiftController m_Lift;

        [Tooltip("Флаг сюжета, без которого лифт не поедет: кнопка щёлкает, и появляется подсказка. Пусто - не проверяется.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_RequiredFlag;

        // В сцене без сюжета (черновик) проверять нечего.
        [Inject(IsOptional = true)] private IStoryState m_State;

        private readonly Subject<Unit> m_Clicked = new();
        private readonly Subject<Unit> m_Pressed = new();
        private bool m_WasRefused;

        /// <summary>Кнопку вдавили - даже если ехать пока нельзя.</summary>
        public Observable<Unit> Clicked => m_Clicked;

        /// <summary>Кнопку нажали, ехать можно.</summary>
        public Observable<Unit> Pressed => m_Pressed;

        public void Interact()
        {
            m_WasRefused = false;

            if (m_Lift == null || m_Lift.IsBusy || !m_Lift.IsPlayerInside())
            {
                return;
            }

            m_Clicked.OnNext(Unit.Default);
            m_WasRefused = m_State != null && !string.IsNullOrEmpty(m_RequiredFlag) && !m_State.GetFlag(m_RequiredFlag);

            if (!m_WasRefused)
            {
                m_Pressed.OnNext(Unit.Default);
            }
        }

        public bool CanShowHint()
        {
            return m_WasRefused;
        }

        private void OnDestroy()
        {
            m_Clicked.Dispose();
            m_Pressed.Dispose();
        }
    }
}
