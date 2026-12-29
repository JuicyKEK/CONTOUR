using System.Collections.Generic;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Mimic
{
    /// <summary>
    /// Общие действия мимиков одного места: игроку, которого видит хоть один, все показывают одно и то же и начинают вместе -
    /// понятно по любому из них, даже если остальные за стеной. Никто никого не ведёт: действие выбирает группа. Следующее
    /// ждёт, пока прошлое закончат все. Кто-то показывает знак ошибки - действие не меняется, пока он не решит; кто-то бросился -
    /// остальные стоят и сами не бросаются.
    /// </summary>
    public sealed class MimicGroupRoutine
    {
        private static readonly MimicActKind[] s_Kinds = { MimicActKind.Walk, MimicActKind.Freeze, MimicActKind.Crouch, MimicActKind.LookUp };

        private readonly List<IMimicGroupMember> m_Members = new();
        private readonly float[] m_Weights = new float[s_Kinds.Length];
        private readonly Vector2 m_HoldSeconds;
        private readonly float m_KeepSeconds;
        private float m_HoldTime;
        private float m_UnseenTime;

        /// <param name="holdSeconds">Сколько держится действие с момента, когда его показали все: от и до.</param>
        /// <param name="keepSeconds">Никто не видит игрока столько секунд - каждый возвращается к своим делам.</param>
        public MimicGroupRoutine(Vector2 holdSeconds, float keepSeconds)
        {
            m_HoldSeconds = holdSeconds;
            m_KeepSeconds = keepSeconds;
        }

        /// <summary>Игрок на виду хотя бы у одного: действия общие.</summary>
        public bool IsActive { get; private set; }

        /// <summary>Общее действие.</summary>
        public MimicActKind Kind { get; private set; }

        /// <summary>Прошлое действие закончили все - пора начинать это.</summary>
        public bool CanBegin { get; private set; }

        /// <summary>Игрок видел, как кто-то идёт. Видны только стоящие - он не может знать, что нужно идти.</summary>
        public bool IsWalkKnown { get; private set; }

        /// <summary>Один из группы бросился на игрока.</summary>
        public bool IsAttacking => IsAttackedByOther(null);

        public void Add(IMimicGroupMember member)
        {
            if (!m_Members.Contains(member))
            {
                m_Members.Add(member);
            }
        }

        public void Remove(IMimicGroupMember member)
        {
            m_Members.Remove(member);
        }

        /// <summary>На игрока уже бросился другой мимик группы.</summary>
        public bool IsAttackedByOther(IMimicGroupMember member)
        {
            foreach (var other in m_Members)
            {
                if (other != member && other.IsAttacking)
                {
                    return true;
                }
            }

            return false;
        }

        public void Tick(float deltaTime)
        {
            if (IsAttacking)
            {
                IsActive = false;
                return;
            }

            m_UnseenTime = IsPlayerSeen() ? 0f : m_UnseenTime + deltaTime;

            if (m_UnseenTime >= m_KeepSeconds || !IsActive && m_UnseenTime > 0f)
            {
                IsActive = false;
                return;
            }

            if (!IsActive)
            {
                Begin(Pick(false));
                IsActive = true;
            }

            IsWalkKnown = IsWalkKnown || Kind == MimicActKind.Walk && IsWalkSeen();

            if (!CanBegin)
            {
                CanBegin = IsEveryoneReady();
                return;
            }

            // Разозлённый ждёт, что игрок повторит это действие, - остальные показывают его же.
            if (IsAnyoneWarning() || !IsShownByEveryone())
            {
                return;
            }

            m_HoldTime -= deltaTime;

            if (m_HoldTime <= 0f)
            {
                Begin(Pick(true));
            }
        }

        private void Begin(MimicActKind kind)
        {
            Kind = kind;
            // Замирают на ходу, каждый на своём шаге.
            CanBegin = kind == MimicActKind.Freeze;
            IsWalkKnown = false;
            m_HoldTime = Random.Range(m_HoldSeconds.x, Mathf.Max(m_HoldSeconds.x, m_HoldSeconds.y));
        }

        private bool IsPlayerSeen()
        {
            foreach (var member in m_Members)
            {
                if (member.IsPlayerSeen)
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsWalkSeen()
        {
            foreach (var member in m_Members)
            {
                if (member.IsWalking && member.IsPerforming && member.Routine.IsDemanding && member.IsSeenByPlayer)
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsAnyoneWarning()
        {
            foreach (var member in m_Members)
            {
                if (member.IsWarning)
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsEveryoneReady()
        {
            foreach (var member in m_Members)
            {
                if (member.IsPerforming && !member.Routine.IsRested && !member.Routine.IsDemanding)
                {
                    return false;
                }
            }

            return true;
        }

        private bool IsShownByEveryone()
        {
            foreach (var member in m_Members)
            {
                if (member.IsPerforming && !member.Routine.IsDemanding && member.Routine.TryGetAct(Kind, out _))
                {
                    return false;
                }
            }

            return true;
        }

        // Подряд одно и то же не выпадает; замирают только после ходьбы; ходьба - только если есть кому ходить.
        private MimicActKind Pick(bool isNext)
        {
            float total = 0f;

            for (int i = 0; i < s_Kinds.Length; i++)
            {
                var kind = s_Kinds[i];
                bool isSuitable = !(isNext && kind == Kind) && (kind != MimicActKind.Freeze || isNext && Kind == MimicActKind.Walk);
                m_Weights[i] = isSuitable ? Weight(kind) : 0f;
                total += m_Weights[i];
            }

            float roll = Random.value * total;

            for (int i = 0; i < s_Kinds.Length; i++)
            {
                roll -= m_Weights[i];

                if (m_Weights[i] > 0f && roll <= 0f)
                {
                    return s_Kinds[i];
                }
            }

            return Kind;
        }

        // Как часто действие выпадает у тех, кто его умеет.
        private float Weight(MimicActKind kind)
        {
            float weight = 0f;

            foreach (var member in m_Members)
            {
                if (member.IsPerforming && (kind != MimicActKind.Walk || member.IsWalking) && member.Routine.TryGetAct(kind, out var act))
                {
                    weight = Mathf.Max(weight, act.Weight);
                }
            }

            return weight;
        }
    }
}
