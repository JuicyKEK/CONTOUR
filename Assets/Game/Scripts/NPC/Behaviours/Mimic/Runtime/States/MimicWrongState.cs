using System;
using Game.Scripts.NPC.Behaviours.Common;
using Game.Scripts.NPC.Runtime.Core;

namespace Game.Scripts.NPC.Behaviours.Mimic
{
    /// <summary>
    /// Знак ошибки (состояние Notice): мимик замер, рывком повернул голову к игроку, звук. Телом поворачивается за игроком. Клип и звук доигрывают целиком, и только
    /// тогда мимик решает: игрок всё ещё делает не то - бросается, начал делать то, что мимик показывал, или ушёл из виду -
    /// мимик возвращается к своим действиям. На игрока уже бросился другой из группы - этот не бросается.
    /// </summary>
    public class MimicWrongState : NpcState
    {
        private readonly MimicRoutine m_Routine;
        private readonly MimicAnger m_Anger;
        private readonly MimicSettingsSO m_Settings;
        private readonly MimicAnimations m_Animations;
        private readonly Func<MimicPlayerAction> m_PlayerAction;
        private readonly Func<bool> m_CanAttack;
        private readonly NpcHome m_Home;
        private float m_SettleTime;
        private float m_SignTime;

        /// <param name="canAttack">Можно ли броситься.</param>
        /// <param name="home">Место стоящего мимика; null - он ходит.</param>
        public MimicWrongState(MimicRoutine routine, MimicAnger anger, MimicSettingsSO settings, MimicAnimations animations,
            Func<MimicPlayerAction> playerAction, Func<bool> canAttack, NpcHome home)
        {
            m_Routine = routine;
            m_Anger = anger;
            m_Settings = settings;
            m_Animations = animations;
            m_PlayerAction = playerAction;
            m_CanAttack = canAttack;
            m_Home = home;
        }

        public override NpcStateId Id => NpcStateId.Notice;

        /// <summary>Идёт сам клип знака: мимик уже опустился и стоит на своих ногах.</summary>
        public bool IsSignShown { get; private set; }

        public override void Enter(NpcBlackboard blackboard)
        {
            var npc = blackboard.Controller;
            IsSignShown = false;
            m_Home?.Leave();
            NpcNavigation.Halt(blackboard.Agent);
            npc.StopActionLoops();
            npc.LogDebug($"злится: сам показывает {m_Routine.Act.Kind}, а игрок {m_PlayerAction()}");
            // Стоял на двух ногах - сперва опускается: клип знака ошибки начинается из покоя.
            var settle = m_Routine.SettleClip;
            m_SettleTime = settle != null ? settle.length : 0f;
            m_SignTime = m_SettleTime + m_Settings.WarningSeconds;

            if (settle != null)
            {
                m_Animations.PlayFromAnyPose(settle, settle.name);
            }
            else
            {
                ShowSign();
            }
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            m_SignTime -= deltaTime;
            NpcNavigation.FaceTowards(blackboard.Self, blackboard.LastKnownPlayerPosition, blackboard.Agent.angularSpeed, deltaTime);

            if (m_SettleTime > 0f)
            {
                m_SettleTime -= deltaTime;

                if (m_SettleTime <= 0f)
                {
                    ShowSign();
                }
            }

            // Игрока схватил другой монстр - знак уже некому показывать.
            if (m_SignTime > 0f && !blackboard.Controller.IsPlayerCaptured)
            {
                return null;
            }

            if (m_Anger.IsFull && m_CanAttack())
            {
                return NpcStateId.Chase;
            }

            if (!m_Anger.IsCalm)
            {
                return null;
            }

            blackboard.Controller.PrepareReturnToCalm();
            return blackboard.CalmState;
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            IsSignShown = false;
            blackboard.Controller.StopActionLoops();
            m_Animations.Stand();
            NpcNavigation.SetStopped(blackboard.Agent, false);
        }

        private void ShowSign()
        {
            IsSignShown = true;
            m_Animations.PlayFromAnyPose(m_Settings.WrongClip, m_Settings.WrongSoundKey);
        }
    }
}
