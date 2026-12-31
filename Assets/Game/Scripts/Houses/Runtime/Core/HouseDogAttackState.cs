using DG.Tweening;
using Game.Scripts.NPC.Behaviours.CrabShell;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Data;
using Game.Scripts.NPC.Runtime.States;
using UnityEngine;

namespace Game.Scripts.Houses.Runtime.Core
{
    /// <summary>
    /// Атака - штатная (убийство), место под клип ищет CrabShellKillRoom. От CrabShellAttackState отличается тем, что
    /// переход на это место не виден скачком: оно ищется в кадре самого убийства (а не кадром раньше, обычной камерой), клип
    /// начинается там, где бот догнал игрока, и бот вместе с ним за ShiftSeconds съезжает и поворачивается на найденное место
    /// (большой поворот - дольше). Вид игрока - в его глазах в скелете бота, поэтому едет с ботом, расстояние между ними не
    /// меняется, промахнуться нельзя. Тело игрока стоит на новом месте сразу.
    /// </summary>
    public sealed class HouseDogAttackState : NpcAttackState
    {
        // Запас расстояния, с которым штатная атака ещё хватает (NpcAttackState): дальше него она вернётся в погоню.
        private const float ReachTolerance = 0.6f;
        // Сдвиг меньше этого (м) и поворот меньше этого (градусов) - бот встаёт на место сразу, как в любом убийстве.
        private const float MinShift = 0.05f;
        private const float MinTurn = 10f;
        // Поворот на LongTurn градусов и больше длится в LongTurnScale раз дольше сдвига без поворота, иначе он выглядит рывком.
        private const float LongTurn = 105f;
        private const float LongTurnScale = 1.8f;
        // Дольше нельзя: в клипе убийства собаки вид игрока сам начинает двигаться после 0,6 с.
        private const float MaxSeconds = 0.55f;

        private readonly CrabShellKillRoom m_Room;
        private readonly float m_Distance;
        private readonly float m_ShiftSeconds;
        private bool m_IsResolved;

        /// <param name="distance">На каком расстоянии от игрока бот хватает (Distance анимации убийства).</param>
        /// <param name="shiftSeconds">За сколько секунд бот с игроком съезжает на найденное место, если не поворачивается.</param>
        public HouseDogAttackState(CrabShellKillRoom room, float distance, float shiftSeconds)
        {
            m_Room = room;
            m_Distance = distance;
            m_ShiftSeconds = shiftSeconds;
        }

        public override void Enter(NpcBlackboard blackboard)
        {
            base.Enter(blackboard);
            m_IsResolved = false;
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            bool isKilling = !m_IsResolved && CanKill(blackboard);
            m_IsResolved = true;

            if (!isKilling)
            {
                return base.Tick(blackboard, deltaTime);
            }

            var self = blackboard.Self;
            var player = blackboard.PlayerTransform;
            var from = player.position;
            var ahead = from - self.position;
            ahead.y = 0f;
            var fromRotation = ahead.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(ahead) : self.rotation;

            m_Room.TurnToFreeSpace(blackboard, m_Distance);
            var next = base.Tick(blackboard, deltaTime);

            float turn = Quaternion.Angle(fromRotation, self.rotation);
            bool isMoved = turn > MinTurn || (player.position - from).sqrMagnitude > MinShift * MinShift;

            // Убийство поставило бота в позу перед игроком (NpcPlayerHold.SnapToPlayer). Анимации от первого лица нет - позы нет.
            if (blackboard.Controller.IsPosed && isMoved)
            {
                Slide(blackboard, from, fromRotation, player.position, SlideSeconds(turn));
            }

            return next;
        }

        // Поза - бот схватил посреди перелезания: там его держит она, места он не ищет.
        private static bool CanKill(NpcBlackboard blackboard)
        {
            return blackboard.Definition.AttackKind == NpcAttackKind.Kill
                   && blackboard.PlayerTransform != null
                   && !blackboard.Controller.IsPlayerCaptured
                   && !blackboard.Controller.IsPosed
                   && blackboard.DistanceToPlayer <= blackboard.Definition.CatchDistance + ReachTolerance;
        }

        private float SlideSeconds(float turn)
        {
            return Mathf.Min(MaxSeconds, m_ShiftSeconds * Mathf.Lerp(1f, LongTurnScale, turn / LongTurn));
        }

        // Место игрока едет по прямой from - to: что по ней проходит его капсула, проверил CrabShellKillRoom. Бот всё время перед
        // ним, как в начале клипа. Поза бота задана без перехода и сама его больше не двигает, агент в ней - тоже.
        private void Slide(NpcBlackboard blackboard, Vector3 from, Quaternion fromRotation, Vector3 to, float seconds)
        {
            var self = blackboard.Self;
            var npc = blackboard.Controller;
            var toRotation = self.rotation;
            var offset = Quaternion.Inverse(toRotation) * (self.position - to);
            int serial = npc.ActionSerial;
            Tween tween = null;

            void Place(float t)
            {
                // Убийство перебила другая команда - дальше бота ведёт она.
                if (npc.ActionSerial != serial || npc.CurrentState != NpcStateId.Perform)
                {
                    tween?.Kill();
                    return;
                }

                var rotation = Quaternion.Slerp(fromRotation, toRotation, t);
                self.SetPositionAndRotation(Vector3.Lerp(from, to, t) + rotation * offset, rotation);
            }

            Place(0f);
            tween = DOVirtual.Float(0f, 1f, seconds, Place).SetEase(Ease.InOutSine).SetLink(self.gameObject);
        }
    }
}
