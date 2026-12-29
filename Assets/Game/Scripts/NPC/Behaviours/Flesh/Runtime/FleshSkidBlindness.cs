using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Flesh
{
    /// <summary>
    /// Занос сбивает Flesh_3 взгляд. Он потерял игрока из виду, и его заносит на повороте (FleshHeavyTurns сбрасывает
    /// скорость), - снова увидеть игрока он не может, пока занос не кончится, корпус не повернётся по ходу и не пройдёт ещё
    /// Skid Blind Pause секунды. Бежит в это время туда, где видел игрока последним; добежал и не видит - обычный осмотр и
    /// поиск. Игрока ближе Skid Blind Near Distance видит всегда (вплотную мимо не проскочить). Так игрок, обогнувший углы
    /// высокой части, отрывается, а на прямой туша догоняет, как раньше.
    /// </summary>
    public sealed class FleshSkidBlindness
    {
        // Корпус «по ходу», когда смотрит не дальше этого угла (градусы) от направления бега; медленнее MinSpeed - стоит.
        private const float AlignedAngle = 20f;
        private const float MinSpeed = 0.3f;

        private readonly Transform m_Self;
        private readonly FleshHeavyTurns m_Turns;
        private readonly FleshHuntSettingsSO m_Settings;
        private float m_Calm;

        public FleshSkidBlindness(Transform self, FleshHeavyTurns turns, FleshHuntSettingsSO settings)
        {
            m_Self = self;
            m_Turns = turns;
            m_Settings = settings;
        }

        /// <summary>Сейчас не может увидеть игрока: потерял его на заносе (для отладки).</summary>
        public bool IsBlind { get; private set; }

        /// <summary>
        /// Раз в тик состояния, до решения «видит». sees - видит ли бот игрока сейчас (штатное зрение и присевший за
        /// укрытием). Возвращает true, если игрока надо считать невидимым.
        /// </summary>
        public bool Tick(NpcBlackboard blackboard, bool sees, float deltaTime)
        {
            bool isSkidding = m_Turns.Slowdown > 0f;

            if (!IsBlind)
            {
                if (sees || !isSkidding)
                {
                    return false;
                }

                IsBlind = true;
                m_Calm = 0f;
                blackboard.Controller.LogDebug("потерял игрока на заносе - не видит его, пока не выровняется");
            }

            if (blackboard.DistanceToPlayer <= m_Settings.SkidBlindNearDistance)
            {
                IsBlind = false;
                blackboard.Controller.LogDebug($"слепота после заноса кончилась: игрок ближе {m_Settings.SkidBlindNearDistance:0.0} м");
                return false;
            }

            m_Calm = isSkidding || !IsBodyAlongRun(blackboard) ? 0f : m_Calm + deltaTime;

            if (m_Calm < m_Settings.SkidBlindPause)
            {
                return true;
            }

            IsBlind = false;
            blackboard.Controller.LogDebug("слепота после заноса кончилась: выровнялся");
            return false;
        }

        private bool IsBodyAlongRun(NpcBlackboard blackboard)
        {
            if (blackboard.Agent == null)
            {
                return true;
            }

            var velocity = blackboard.Agent.velocity;
            velocity.y = 0f;

            if (velocity.sqrMagnitude < MinSpeed * MinSpeed)
            {
                return true;
            }

            var forward = m_Self.forward;
            forward.y = 0f;
            return Vector3.Angle(forward, velocity) <= AlignedAngle;
        }
    }
}
