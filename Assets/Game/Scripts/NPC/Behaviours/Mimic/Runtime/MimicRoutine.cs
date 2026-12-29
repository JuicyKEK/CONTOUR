using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Game.Scripts.NPC.Behaviours.Mimic
{
    public enum MimicActPhase
    {
        /// <summary>Встаёт в покой плавно, без своего клипа: после ходьбы, своего дела, погони и знака ошибки.</summary>
        Rest = 0,
        In = 1,
        Loop = 2,
        Out = 3
    }

    /// <summary>
    /// Очередь действий мимика: какое идёт сейчас, начинается оно, держится или кончается, и какое следующее. В группе
    /// (MimicGroupRoutine) следующее действие и когда его начать решает она.
    /// </summary>
    public sealed class MimicRoutine
    {
        private readonly MimicSettingsSO m_Settings;
        private readonly Func<float, bool> m_IsStepAt;
        private readonly bool m_IsStanding;
        private readonly MimicGroupRoutine m_Group;
        private readonly List<MimicAct> m_Choice = new();
        private MimicAct m_Next;
        private float m_PhaseSeconds;
        private float m_PhaseTime;

        /// <param name="settings">Действия и сколько они длятся.</param>
        /// <param name="isStepAt">Круг шага сейчас на этой доле (0 - начало).</param>
        /// <param name="isStanding">Не ходит: в «идёт» стоит и ждёт.</param>
        /// <param name="group">Мимики того же места; null - он сам по себе.</param>
        public MimicRoutine(MimicSettingsSO settings, Func<float, bool> isStepAt, bool isStanding = false, MimicGroupRoutine group = null)
        {
            m_Settings = settings;
            m_IsStepAt = isStepAt;
            m_IsStanding = isStanding;
            m_Group = group;
            Act = settings.Acts[0];
        }

        public MimicAct Act { get; private set; }
        public MimicActPhase Phase { get; private set; }

        /// <summary>Действие уже видно (начало доиграло): с этого момента игроку есть что повторять.</summary>
        public bool IsShown => Phase == MimicActPhase.Loop;

        /// <summary>Действие видно, и группа ещё держит его: с этого момента игрок должен его повторять.</summary>
        public bool IsDemanding => IsShown && (!IsLed || Act.Kind == m_Group.Kind);

        /// <summary>Действия выбирает группа: кто-то из неё видит игрока.</summary>
        public bool IsLed => m_Group != null && m_Group.IsActive;

        /// <summary>Встал в покой и готов начать следующее действие.</summary>
        public bool IsRested => Phase == MimicActPhase.Rest && m_PhaseTime <= 0f;

        /// <summary>Сколько секунд идёт эта часть действия.</summary>
        public float PhaseElapsed => m_PhaseSeconds - m_PhaseTime;

        /// <summary>Клип, которым он опускается на все ноги из той позы, в которой стоит сейчас. null - опускаться не нужно.</summary>
        public AnimationClip SettleClip
        {
            get
            {
                bool isUpright = Act.Kind switch
                {
                    MimicActKind.Walk => IsShown && !m_IsStanding,
                    MimicActKind.Freeze => IsShown || Phase == MimicActPhase.In,
                    _ => false
                };

                return isUpright ? m_Settings.WalkOutClip : null;
            }
        }

        /// <summary>Встать в покой, оттуда - новое действие.</summary>
        public void Rest()
        {
            SetPhase(MimicActPhase.Rest, m_Settings.WalkBlendSeconds);
        }

        /// <summary>
        /// Делает ли игрок то, что сейчас от него нужно. Стоящий в «идёт» ничего не требует, кроме «не бежать»; группа требует
        /// идти, только если игрок видел идущего.
        /// </summary>
        public bool IsRepeatedBy(in MimicPlayerAction player)
        {
            var kind = IsLed ? m_Group.Kind : Act.Kind;
            bool isFree = kind == MimicActKind.Walk && (m_IsStanding || IsLed && !m_Group.IsWalkKnown);
            return isFree ? !player.IsRunning : m_Settings.IsRepeating(kind, player);
        }

        /// <summary>Есть ли у него это действие.</summary>
        public bool TryGetAct(MimicActKind kind, out MimicAct act)
        {
            foreach (var candidate in m_Settings.Acts)
            {
                if (candidate.Kind == kind && candidate.Weight > 0f)
                {
                    act = candidate;
                    return true;
                }
            }

            act = null;
            return false;
        }

        /// <summary>Мимик видит игрока - изображает человека, не видит - ходит или занят своим делом.</summary>
        /// <returns>true - сменилось действие или его часть.</returns>
        public bool Tick(bool isPlayerSeen, float deltaTime)
        {
            // Один из группы напал - остальные стоят.
            if (m_Group != null && m_Group.IsAttacking)
            {
                if (Phase == MimicActPhase.Rest)
                {
                    return false;
                }

                Rest();
                return true;
            }

            // Увидел игрока за своим делом - бросает его.
            if (Act.Kind == MimicActKind.Work && isPlayerSeen && Phase != MimicActPhase.Rest)
            {
                Rest();
                return true;
            }

            m_PhaseTime -= deltaTime;

            // Общее действие держится, пока его держит группа, своё - сколько выпало.
            if (IsLed && Phase == MimicActPhase.Loop ? Act.Kind == m_Group.Kind : m_PhaseTime > 0f)
            {
                return false;
            }

            switch (Phase)
            {
                case MimicActPhase.In when Act.Kind == MimicActKind.Work:
                    Rest();
                    break;

                case MimicActPhase.In:
                    SetPhase(MimicActPhase.Loop, m_Settings.RandomActSeconds() - InSeconds(Act) - OutSeconds(Act));
                    break;

                case MimicActPhase.Loop:
                    m_Next = IsLed ? LedAct() : m_Next ?? Pick(isPlayerSeen);
                    bool isFreezing = m_Next is { Kind: MimicActKind.Freeze };

                    // Из шага выходит там, где поза совпадает: клип замирания продолжает круг с начала, в покой - где ноги к нему ближе.
                    if (Act.Kind == MimicActKind.Walk && !m_IsStepAt(isFreezing ? 0f : m_Settings.WalkRestShare))
                    {
                        return false;
                    }

                    if (isFreezing)
                    {
                        Begin(m_Next);
                    }
                    else if (Act.OutClip != null)
                    {
                        SetPhase(MimicActPhase.Out, OutSeconds(Act));
                    }
                    else
                    {
                        Rest();
                    }

                    break;

                case MimicActPhase.Out when IsLed:
                    Rest();
                    break;

                case MimicActPhase.Rest when IsLed:
                    if (!m_Group.CanBegin || !TryGetAct(m_Group.Kind, out var led))
                    {
                        return false;
                    }

                    Begin(led);
                    break;

                default:
                    Begin(m_Next != null && IsSuitable(m_Next, isPlayerSeen) ? m_Next : Pick(isPlayerSeen));
                    break;
            }

            return true;
        }

        private void Begin(MimicAct act)
        {
            m_Next = null;
            Act = act;
            SetPhase(MimicActPhase.In, InSeconds(act));
        }

        private void SetPhase(MimicActPhase phase, float seconds)
        {
            Phase = phase;
            m_PhaseSeconds = seconds;
            m_PhaseTime = seconds;
        }

        private static float InSeconds(MimicAct act) => act.InClip != null ? act.InClip.length : 0f;

        // Своего клипа конца нет - плавный переход в покой.
        private float OutSeconds(MimicAct act) => act.OutClip != null ? act.OutClip.length : m_Settings.WalkBlendSeconds;

        // Такого действия у него нет - стоит в покое, пока группа не перейдёт к следующему.
        private MimicAct LedAct() => TryGetAct(m_Group.Kind, out var act) ? act : null;

        private bool IsSuitable(MimicAct act, bool isPlayerSeen)
        {
            if (act == Act || act.Weight <= 0f)
            {
                return false;
            }

            return act.Kind switch
            {
                MimicActKind.Walk => true,
                MimicActKind.Work => !isPlayerSeen,
                // Замирают только на ходу.
                MimicActKind.Freeze => isPlayerSeen && Act.Kind == MimicActKind.Walk && IsShown,
                _ => isPlayerSeen
            };
        }

        private MimicAct Pick(bool isPlayerSeen)
        {
            m_Choice.Clear();
            float total = 0f;

            foreach (var act in m_Settings.Acts)
            {
                if (IsSuitable(act, isPlayerSeen))
                {
                    m_Choice.Add(act);
                    total += act.Weight;
                }
            }

            float roll = Random.value * total;

            foreach (var act in m_Choice)
            {
                roll -= act.Weight;

                if (roll <= 0f)
                {
                    return act;
                }
            }

            return m_Choice.Count > 0 ? m_Choice[^1] : Act;
        }
    }
}
