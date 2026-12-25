using System;
using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Data;
using Game.Scripts.NPC.Runtime.Interfaces;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Core
{
    /// <summary>
    /// Какой анимацией от первого лица бот убивает игрока: случайная из отмеченных в инспекторе бота, которой хватает места, и
    /// кость глаз игрока для неё. Подходящих нет - бот убивает без такой анимации (действие 'Kill').
    /// </summary>
    public sealed class NpcKillClipPicker
    {
        // Проверка места: шар такого радиуса на этих высотах (м над полом) и запас по длине.
        private const float SpaceRadius = 0.25f;
        private const float SpaceMargin = 0.3f;
        private static readonly float[] s_SpaceHeights = { 0.4f, 1.1f };

        private readonly NpcController m_Npc;
        private readonly NpcBlackboard m_Blackboard;
        private readonly NpcPlayerHold m_Hold;
        private readonly Animator m_Animator;

        public NpcKillClipPicker(NpcController npc, NpcBlackboard blackboard, NpcPlayerHold hold, Animator animator)
        {
            m_Npc = npc;
            m_Blackboard = blackboard;
            m_Hold = hold;
            m_Animator = animator;
        }

        /// <summary>
        /// Анимация убийства из профиля (случайная из chosenStates - Kill Animations бота; пусто - из всех) и кость глаз игрока
        /// в скелете бота. False - подходящих анимаций нет или в скелете нет такой кости.
        /// </summary>
        public bool TryPick(NpcAnimationProfileSO profile, string[] chosenStates, out NpcKillClip clip, out Transform eye)
        {
            clip = default;
            eye = null;

            if (profile == null || m_Animator == null || !profile.HasKillClips)
            {
                return false;
            }

            // Подходит отмеченная анимация, которой хватает места.
            if (!profile.TryGetRandomKillClip(candidate => IsChosen(candidate.AnimatorState, chosenStates) && HasRoom(candidate, out _), out clip) &&
                !TryGetRoomiest(profile, chosenStates, out clip))
            {
                return false;
            }

            eye = m_Hold.FindEye(profile);

            if (eye == null)
            {
                Debug.LogWarning($"[NPC] {m_Npc.name}: в скелете нет кости '{profile.KillEyeBone}' - убийство без анимации от первого лица.", m_Npc);
            }

            return eye != null;
        }

        /// <summary>
        /// Анимация убийства не вставая из профиля (INpcReachKillAnimation) и кость глаз игрока в скелете бота.
        /// False - анимации нет, она выключена в профиле или в скелете нет такой кости.
        /// </summary>
        public bool TryPickReach(NpcAnimationProfileSO profile, out NpcKillClip clip, out Transform eye)
        {
            clip = default;
            eye = null;
            var reachKill = profile is INpcReachKillAnimation animations ? animations.ReachKill : default;

            if (m_Animator == null || !reachKill.IsUsed)
            {
                return false;
            }

            clip = reachKill;
            eye = m_Hold.FindEye(profile);

            if (eye == null)
            {
                Debug.LogWarning($"[NPC] {m_Npc.name}: в скелете нет кости '{profile.KillEyeBone}' - убийство не вставая без анимации.", m_Npc);
            }

            return eye != null;
        }

        /// <summary>
        /// Ни одной отмеченной анимации убийства не хватает места - берётся та, где места больше всего: путь головы игрока
        /// заходит за стену или мебель меньше всех. False - отмеченных анимаций в профиле нет (или они там выключены).
        /// </summary>
        private bool TryGetRoomiest(NpcAnimationProfileSO profile, string[] chosenStates, out NpcKillClip clip)
        {
            clip = default;
            bool isFound = false;
            float bestShortage = float.MaxValue;
            string report = string.Empty;

            foreach (var candidate in profile.KillClips)
            {
                if (!candidate.IsUsed || !IsChosen(candidate.AnimatorState, chosenStates))
                {
                    continue;
                }

                HasRoom(candidate, out float shortage);
                report += $" '{candidate.AnimatorState}' {shortage:F2} м;";

                if (shortage < bestShortage)
                {
                    bestShortage = shortage;
                    clip = candidate;
                    isFound = true;
                }
            }

            if (isFound)
            {
                Debug.Log($"[NPC] {m_Npc.name}: ни одной анимации убийства не хватает места - выбрана '{clip.AnimatorState}', у неё места " +
                          $"больше всего. Насколько путь головы игрока заходит за стену или мебель:{report}", m_Npc);
            }

            return isFound;
        }

        /// <summary>
        /// Анимация убийства отмечена. Ничего не отмечено - подходит любая.
        /// </summary>
        private static bool IsChosen(string animatorState, string[] chosenStates)
        {
            return chosenStates == null || chosenStates.Length == 0 || Array.IndexOf(chosenStates, animatorState) >= 0;
        }

        /// <summary>
        /// Хватит ли места под анимацию убийства: путь головы игрока (NpcKillClip.EndOffset) от того места, где он стоит,
        /// свободен - нет стены или мебели (кроме самого бота и игрока). shortage - на сколько метров этот путь (с запасом)
        /// заходит за первую преграду на нём; 0 - места хватает.
        /// </summary>
        private bool HasRoom(NpcKillClip clip, out float shortage)
        {
            shortage = 0f;
            var self = m_Npc.transform;
            var player = m_Blackboard.PlayerTransform;

            if (player == null || clip.EndOffset == Vector2.zero)
            {
                return true;
            }

            var towardBot = self.position - player.position;
            towardBot.y = 0f;
            towardBot = towardBot.sqrMagnitude > 0.0001f ? towardBot.normalized : player.forward;
            var right = Vector3.Cross(Vector3.up, towardBot);
            var offset = right * clip.EndOffset.x + towardBot * clip.EndOffset.y;
            float length = offset.magnitude + SpaceMargin;
            var direction = offset.normalized;
            float free = length;
            bool hasRoom = true;

            foreach (float height in s_SpaceHeights)
            {
                var hits = Physics.SphereCastAll(player.position + Vector3.up * height, SpaceRadius, direction, length,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

                foreach (var hit in hits)
                {
                    if (!hit.collider.transform.IsChildOf(self) && !hit.collider.transform.IsChildOf(player))
                    {
                        hasRoom = false;
                        free = Mathf.Min(free, hit.distance);
                    }
                }
            }

            shortage = length - free;
            return hasRoom;
        }
    }
}
