using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.ChainedSuit
{
    /// <summary>
    /// Рывок ChainedSuit на месте: зажим взял первую руку (Snare_L / Snare_R, Snare Seconds), вторую (Snare_L_Second /
    /// Snare_R_Second, Second Snare Seconds), шею (Snare_Neck_Kneel, Neck Snare Seconds, удар коленей о пол на Kneel Hit Seconds)
    /// или рука вырывается (Break_R / Break_L, Break Seconds: на Break Release Seconds зажим слетает - рука свободна, её лебёдка
    /// сматывает цепь, сигнал «рука вырвалась»). За первые Snare Turn Seconds захвата руки доворачивается так, чтобы
    /// лебёдка правой руки была справа, левой - слева (клипы рассчитаны на лебёдки по бокам). Потом: шея - на колени (Kneel); обе
    /// руки - скован (Bound: его тянут к точке удержания); иначе - погоня, если видит игрока, или слушает (на привязи).
    /// </summary>
    public sealed class ChainedSuitSnaredState : NpcState
    {
        private readonly ChainedSuitMind m_Mind;
        private float m_Time;
        private float m_Duration;
        private Quaternion m_TurnFrom;
        private Quaternion m_TurnTo;
        private bool m_IsTurning;
        private bool m_IsReleaseDue;

        public ChainedSuitSnaredState(ChainedSuitMind mind)
        {
            m_Mind = mind;
        }

        public override NpcStateId Id => NpcStateId.Snared;

        public override void Enter(NpcBlackboard blackboard)
        {
            Restart(blackboard);
        }

        /// <summary>Новый рывок, пока ещё дёргается от прежнего (вторая лебёдка выстрелила сразу за первой).</summary>
        public void Restart(NpcBlackboard blackboard)
        {
            var settings = m_Mind.Settings;
            var bonds = m_Mind.Bonds;
            NpcNavigation.Halt(blackboard.Agent);
            m_Mind.ListenUntil = -1f;
            m_Time = 0f;
            m_IsTurning = false;
            m_IsReleaseDue = false;
            bool isSecond = bonds.HandCount == 2;
            string key;

            switch (m_Mind.Jerk)
            {
                case ChainedSuitJerk.LeftHand:
                    m_Mind.TautUntil = Time.time + settings.SnareTautSeconds;
                    key = isSecond ? settings.SnareLeftSecondKey : settings.SnareLeftKey;
                    m_Duration = isSecond ? settings.SecondSnareSeconds : settings.SnareSeconds;
                    StartTurn(ChainedSuitSlot.LeftHand);
                    break;
                case ChainedSuitJerk.RightHand:
                    m_Mind.TautUntil = Time.time + settings.SnareTautSeconds;
                    key = isSecond ? settings.SnareRightSecondKey : settings.SnareRightKey;
                    m_Duration = isSecond ? settings.SecondSnareSeconds : settings.SnareSeconds;
                    StartTurn(ChainedSuitSlot.RightHand);
                    break;
                case ChainedSuitJerk.Neck:
                    key = settings.NeckSnareKey;
                    m_Duration = settings.NeckSnareSeconds;
                    break;
                default:
                    key = m_Mind.BreakingHand == ChainedSuitSlot.RightHand ? settings.BreakRightKey : settings.BreakLeftKey;
                    m_Duration = settings.BreakSeconds;
                    m_IsReleaseDue = bonds.IsHeld(m_Mind.BreakingHand);
                    break;
            }

            // Звуки рывка - в профиле звуков по ключу клипа (щелчок зажима, рывок, удар коленей - с задержкой по кадрам клипа);
            // волочение и метание (циклы) замолкают.
            m_Mind.Body.StopLoops();
            m_Mind.Body.Play(key);

            if (m_Mind.Jerk == ChainedSuitJerk.Neck)
            {
                m_Mind.Body.Kneel();
            }
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            var settings = m_Mind.Settings;
            m_Time += deltaTime;

            if (m_IsTurning)
            {
                float t = Mathf.Clamp01(m_Time / settings.SnareTurnSeconds);
                m_Mind.Self.rotation = Quaternion.Slerp(m_TurnFrom, m_TurnTo, t);
                m_IsTurning = t < 1f;
            }

            if (m_IsReleaseDue && m_Time >= settings.BreakReleaseSeconds)
            {
                m_IsReleaseDue = false;
                m_Mind.Bonds.Free(m_Mind.BreakingHand);
                m_Mind.Story.HandFreed();
                blackboard.Controller.LogDebug($"вырвал руку {m_Mind.BreakingHand}");
            }

            if (m_Time < m_Duration)
            {
                return null;
            }

            var bonds = m_Mind.Bonds;

            if (bonds.IsKneeling)
            {
                return NpcStateId.Kneel;
            }

            if (bonds.IsBound)
            {
                return NpcStateId.Bound;
            }

            return m_Mind.Sees(blackboard) ? NpcStateId.Chase : NpcStateId.Patrol;
        }

        // Лебёдка этой руки - сбоку от него, с её стороны: правая - справа, левая - слева.
        private void StartTurn(ChainedSuitSlot hand)
        {
            if (!m_Mind.Bonds.TryGetAnchor(hand, out var anchor))
            {
                return;
            }

            var toWinch = anchor - m_Mind.Self.position;
            toWinch.y = 0f;

            if (toWinch.sqrMagnitude < 0.01f)
            {
                return;
            }

            var right = hand == ChainedSuitSlot.RightHand ? toWinch.normalized : -toWinch.normalized;
            m_TurnFrom = m_Mind.Self.rotation;
            m_TurnTo = Quaternion.LookRotation(Vector3.Cross(right, Vector3.up), Vector3.up);
            m_IsTurning = true;
        }
    }
}
