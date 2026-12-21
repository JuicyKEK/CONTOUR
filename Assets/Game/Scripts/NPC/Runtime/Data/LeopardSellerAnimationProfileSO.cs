using System;
using System.Collections.Generic;
using Game.Scripts.NPC.Runtime.Interfaces;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Data
{
    /// <summary>
    /// Анимации продавщицы (LeopardSeller): у прилавка - позы ожидания и "кладёт ключ на стол"; на охоте - поверху, по верху
    /// стеллажей (NpcShelfHuntState), в масштабе охоты; убийство с верха стеллажа - не вставая (игрока подтягивает к ней).
    /// </summary>
    [CreateAssetMenu(menuName = "NPC/Animation Profile - Leopard Seller", fileName = "NpcAnimationProfile")]
    public class LeopardSellerAnimationProfileSO : NpcAnimationProfileSO, INpcReachKillAnimation, INpcShelfHuntAnimations
    {
        [Header("У прилавка")]
        [Tooltip("Позы ожидания у прилавка (петли): бот переходит от одной к другой в случайном порядке.")]
        [NpcClipPreview, SerializeField] private AnimationClip[] m_CounterIdles = Array.Empty<AnimationClip>();

        [Tooltip("Кладёт ключ на стол.")]
        [NpcClipPreview, SerializeField] private AnimationClip m_KeyPut;

        [Tooltip("На какой секунде анимации ключ отпущен - дальше он лежит на столе.")]
        [SerializeField, Min(0f)] private float m_KeyReleaseSeconds = 2.1f;

        [Tooltip("Кость, в которой ключ, пока его несут к столу.")]
        [SerializeField] private string m_KeySocketBone = "KeySocket_Hand";

        [Header("Охота поверху (по верху стеллажей)")]
        [Tooltip("Во сколько раз модель на охоте больше, чем у прилавка (клипы охоты сделаны под этот масштаб).")]
        [SerializeField, Min(0.01f)] private float m_HuntScale = 1.7f;

        [Tooltip("Висит пауком в углу под потолком (петля).")]
        [SerializeField] private NpcShelfMoveClip m_CornerLoop;

        [Tooltip("Выход из угла на верх стеллажа. Root Move и Turn - где корень в конце (от точки угла).")]
        [SerializeField] private NpcShelfMoveClip m_CornerExit;

        [Tooltip("Бег по верху (на месте; Speed - скорость, м/с).")]
        [SerializeField] private NpcShelfMoveClip m_Run;

        [Tooltip("Подтягивание по верху (на месте; Speed - скорость, м/с): короткий шаг и разворот на месте.")]
        [SerializeField] private NpcShelfMoveClip m_Pull;

        [Tooltip("Перелёт на соседний ряд через проход (вправо).")]
        [SerializeField] private NpcShelfMoveClip m_AisleCross;

        [Tooltip("Перелёт на соседний ряд через широкий проход (вправо).")]
        [SerializeField] private NpcShelfMoveClip m_AisleCrossWide;

        [Tooltip("Поворот налево на краю ряда.")]
        [SerializeField] private NpcShelfMoveClip m_TurnLeft;

        [Tooltip("Поворот направо на краю ряда.")]
        [SerializeField] private NpcShelfMoveClip m_TurnRight;

        [Tooltip("Свешивается с верха в проход (вправо).")]
        [SerializeField] private NpcShelfMoveClip m_HangIn;

        [Tooltip("Висит над проходом и тянется (петля).")]
        [SerializeField] private NpcShelfMoveClip m_HangLoop;

        [Tooltip("Возвращается на верх.")]
        [SerializeField] private NpcShelfMoveClip m_HangOut;

        [Header("Убийство с верха стеллажа")]
        [Tooltip("Анимации убийства с верха (из Kill Clips) и где в их первом кадре игрок. Бот берёт случайную из включённых.")]
        [SerializeField] private NpcShelfKillPlacement[] m_ShelfKills = Array.Empty<NpcShelfKillPlacement>();

        // Выбранное убийство (TryChooseShelfKill) - его отдаёт ReachKill. Не сохраняется в ассет.
        [NonSerialized] private int m_ChosenKill = -1;

        public IReadOnlyList<AnimationClip> CounterIdles => m_CounterIdles ?? Array.Empty<AnimationClip>();
        public string KeyPutState => NpcClipInfo.StateName(m_KeyPut);
        public float KeyPutDuration => NpcClipInfo.Length(m_KeyPut);
        public float KeyReleaseSeconds => m_KeyReleaseSeconds;
        public string KeySocketBone => m_KeySocketBone;

        public float HuntScale => m_HuntScale;
        public NpcShelfMoveClip CornerLoop => m_CornerLoop;
        public NpcShelfMoveClip CornerExit => m_CornerExit;
        public NpcShelfMoveClip Run => m_Run;
        public NpcShelfMoveClip Pull => m_Pull;
        public NpcShelfMoveClip AisleCross => m_AisleCross;
        public NpcShelfMoveClip AisleCrossWide => m_AisleCrossWide;
        public NpcShelfMoveClip TurnLeft => m_TurnLeft;
        public NpcShelfMoveClip TurnRight => m_TurnRight;
        public NpcShelfMoveClip HangIn => m_HangIn;
        public NpcShelfMoveClip HangLoop => m_HangLoop;
        public NpcShelfMoveClip HangOut => m_HangOut;

        /// <summary>Убийство не вставая - выбранное убийство с верха стеллажа (не выбрано - первое включённое).</summary>
        public NpcKillClip ReachKill
        {
            get
            {
                if (m_ShelfKills == null)
                {
                    return default;
                }

                if (m_ChosenKill >= 0 && m_ChosenKill < m_ShelfKills.Length && TryFindKill(m_ShelfKills[m_ChosenKill].Clip, out var chosen))
                {
                    return chosen;
                }

                foreach (var placement in m_ShelfKills)
                {
                    if (TryFindKill(placement.Clip, out var kill))
                    {
                        return kill;
                    }
                }

                return default;
            }
        }

        public bool TryChooseShelfKill(out NpcKillClip kill, out Vector2 playerAt)
        {
            kill = default;
            playerAt = default;
            m_ChosenKill = -1;

            if (m_ShelfKills == null)
            {
                return false;
            }

            int count = 0;

            // Случайная из включённых: каждая подходящая заменяет выбранную с вероятностью 1/номер.
            for (int i = 0; i < m_ShelfKills.Length; i++)
            {
                if (!TryFindKill(m_ShelfKills[i].Clip, out var candidate))
                {
                    continue;
                }

                count++;

                if (UnityEngine.Random.Range(0, count) == 0)
                {
                    m_ChosenKill = i;
                    kill = candidate;
                    playerAt = m_ShelfKills[i].PlayerAt;
                }
            }

            return count > 0;
        }

        private bool TryFindKill(AnimationClip clip, out NpcKillClip kill)
        {
            kill = default;

            if (clip == null)
            {
                return false;
            }

            foreach (var candidate in KillClips)
            {
                if (candidate.Clip == clip && candidate.IsUsed)
                {
                    kill = candidate;
                    return true;
                }
            }

            return false;
        }
    }
}
