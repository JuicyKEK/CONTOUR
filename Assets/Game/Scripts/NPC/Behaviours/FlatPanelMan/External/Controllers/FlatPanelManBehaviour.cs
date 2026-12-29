using Game.Scripts.Contracts;
using Game.Scripts.NPC.Behaviours.Common;
using Game.Scripts.NPC.Behaviours.Common.Controllers;
using Game.Scripts.NPC.Runtime.Core;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.FlatPanelMan.Controllers
{
    /// <summary>
    /// FlatPanelMan в складе плит:
    ///  1. Стоит среди плит как плита. Игрок рядом и не смотрит на него - подходит.
    ///  2. Игрок видит хоть часть его тела - замирает посреди шага и стоит, пока на него смотрят.
    ///  3. Дошёл вплотную, и игрок всё не оглядывается - хватает и убивает (штатный захват). Не бегает: идущего спокойным шагом без
    ///     остановок не догоняет.
    /// Из склада (Search Area у NpcController) не выходит: игрок ушёл или спрятался - возвращается на место, тоже только пока его
    /// не видят. Игрока держит другой монстр или у него отнято управление (осмотр, рычаг) - стоит и ждёт.
    /// Тип бота - агрессия «Фиксированное значение», агрессивный на старте; начальное и спокойное состояние - Idle.
    /// </summary>
    [JDIMonoController]
    public class FlatPanelManBehaviour : NpcBehaviourModule, IUpdateSequence
    {
        [Tooltip("Когда трогается, как быстро подходит, когда хватает.")]
        [SerializeField] private FlatPanelManSettingsSO m_Settings;

        [Tooltip("Animator модели: под взглядом он останавливается.")]
        [SerializeField] private Animator m_Animator;

        [Inject(IsOptional = true)] private IPlayerCapture m_PlayerCapture;
        [Inject(IsOptional = true)] private IPlayerHiding m_PlayerHiding;
        [Inject(IsOptional = true)] private IItemInspection m_ItemInspection;

        private FlatPanelManSight m_Sight;
        private PlayerControlTakenCheck m_ControlTaken;

        public FlatPanelManSettingsSO Settings => m_Settings;

        protected override void RegisterOwnStates(NpcStateMachine stateMachine, NpcBlackboard blackboard)
        {
            if (m_Settings == null || m_Animator == null)
            {
                Debug.LogError($"[NPC] '{name}': у FlatPanelMan не заданы настройки или Animator - он ведёт себя как обычный бот.", this);
                return;
            }

            if (Npc.SearchArea == null)
            {
                Debug.LogWarning($"[NPC] '{name}': у FlatPanelMan не задан склад (Search Area у NpcController) - он идёт за игроком куда угодно.", this);
            }

            var home = new NpcHome(transform);
            var pose = new FlatPanelManPose(m_Animator, m_Settings);
            m_Sight = new FlatPanelManSight(transform, m_Settings, () => Blackboard.PlayerTransform);
            m_ControlTaken = new PlayerControlTakenCheck(() => Blackboard.PlayerTransform, m_ItemInspection);

            stateMachine.Register(new FlatPanelManStandState(m_Sight, m_Settings, home, pose, IsPlayerInYard, IsPlayerHeld));
            stateMachine.Register(new FlatPanelManCreepState(m_Sight, m_Settings, home, pose, IsPlayerInYard, IsPlayerHeld));
            stateMachine.Register(new FlatPanelManChaseState());
        }

        public void CustomUpdate()
        {
            if (m_Sight != null && isActiveAndEnabled)
            {
                m_Sight.Tick(Time.deltaTime);
            }
        }

        private bool IsPlayerInYard()
        {
            bool isHidden = m_PlayerHiding != null && m_PlayerHiding.IsHidden.CurrentValue;
            return !isHidden && Blackboard.PlayerTransform != null && Npc.SearchArea.ContainsFloorPoint(Blackboard.PlayerTransform.position);
        }

        private bool IsPlayerHeld()
        {
            return m_PlayerCapture != null && m_PlayerCapture.IsCaptured || m_ControlTaken.IsMet;
        }
    }
}
