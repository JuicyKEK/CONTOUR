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
    /// Очередь действий мимика: какое идёт сейчас, начинается оно, держится или кончается, и какое следующее.
    /// </summary>
    public sealed class MimicRoutine
    {
        private readonly MimicSettingsSO m_Settings;
        private readonly Func<float, bool> m_IsStepAt;
        private readonly List<MimicAct> m_Choice = new();
        private MimicAct m_Next;
        private float m_PhaseSeconds;
        private float m_PhaseTime;

        /// <param name="settings">Действия и сколько они длятся.</param>
        /// <param name="isStepAt">Круг шага сейчас на этой доле (0 - начало).</param>
        public MimicRoutine(MimicSettingsSO settings, Func<float, bool> isStepAt)
        {
            m_Settings = settings;
            m_IsStepAt = isStepAt;
            Act = settings.Acts[0];
        }

        public MimicAct Act { get; private set; }
        public MimicActPhase Phase { get; private set; }

        /// <summary>Действие уже видно (начало доиграло): с этого момента игроку есть что повторять.</summary>
        public bool IsShown => Phase == MimicActPhase.Loop;

        /// <summary>Сколько секунд идёт эта часть действия.</summary>
        public float PhaseElapsed => m_PhaseSeconds - m_PhaseTime;

        /// <summary>Клип, которым он опускается на все ноги из той позы, в которой стоит сейчас. null - опускаться не нужно.</summary>
        public AnimationClip SettleClip
        {
            get
            {
                bool isUpright = Act.Kind switch
                {
                    MimicActKind.Walk => IsShown,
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

        /// <summary>Мимик видит игрока - изображает человека, не видит - ходит или занят своим делом.</summary>
        /// <returns>true - сменилось действие или его часть.</returns>
        public bool Tick(bool isPlayerSeen, float deltaTime)
        {
            // Увидел игрока за своим делом - бросает его.
            if (Act.Kind == MimicActKind.Work && isPlayerSeen && Phase != MimicActPhase.Rest)
            {
                Rest();
                return true;
            }

            m_PhaseTime -= deltaTime;

            if (m_PhaseTime > 0f)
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
                    m_Next ??= Pick(isPlayerSeen);
                    bool isFreezing = m_Next.Kind == MimicActKind.Freeze;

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
