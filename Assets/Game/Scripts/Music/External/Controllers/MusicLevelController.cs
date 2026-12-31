using System.Collections.Generic;
using Game.Scripts.Contracts;
using Game.Scripts.Music.Core;
using Game.Scripts.Music.Data;
using Game.Scripts.Music.Interfaces;
using Game.Scripts.NPC.Runtime.Controllers;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Music.Controllers
{
    /// <summary>
    /// Считает уровень музыки: наибольший из тех, что дают монстры загруженных сцен (MusicThreatRulesSO), с выдержкой вниз. Сюжет
    /// может поставить уровень сам (узел графа "Music/Set Music Level") - тогда монстры не важны, пока он не вернёт
    /// автоматический. Живёт в сцене ядра. Как уровень звучит - MusicPlayerView.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(200)]
    [DisallowMultipleComponent]
    public class MusicLevelController : MonoBehaviour, IMusicLevel, ISequence, IUpdateSequence
    {
        private const float CheckInterval = 0.2f;

        [SerializeField] private MusicThreatRulesSO m_Rules;

        [Inject(IsOptional = true)] private List<NpcController> m_Npcs;
        [Inject(IsOptional = true)] private IPlayerLocator m_PlayerLocator;
        [Inject(IsOptional = true)] private IPlayerCapture m_PlayerCapture;
        [Inject(IsOptional = true)] private IStoryState m_StoryState;

        private readonly ReactiveProperty<MusicLevel> m_Level = new(MusicLevel.Calm);
        private readonly MusicLevelHold m_Hold = new();
        private readonly List<NpcMusicThreat> m_Threats = new();
        private MusicStateTable m_States;
        private List<NpcController> m_KnownNpcs;
        private MusicLevel m_Needed;
        private NpcMusicThreat m_Cause;
        private float m_NextCheckTime;
        private float m_LastCheckTime;

        public ReadOnlyReactiveProperty<MusicLevel> Level => m_Level;

        /// <summary>Уровень поставил сюжет.</summary>
        public bool IsSetByStory { get; private set; }

        /// <summary>Уровень, который монстры дают прямо сейчас, без выдержки.</summary>
        public MusicLevel Needed => m_Needed;

        /// <summary>Из-за кого он такой (null - ни из-за кого).</summary>
        public NpcController Cause => m_Cause?.Npc;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_Rules == null)
            {
                Debug.LogWarning($"[{nameof(MusicLevelController)}] {name}: не назначены правила (Rules) - уровень музыки меняет только сюжет.", this);
                return;
            }

            m_States = new MusicStateTable(m_Rules.States);
        }

        public void CustomUpdate()
        {
            if (Time.time < m_NextCheckTime)
            {
                return;
            }

            float deltaTime = Time.time - m_LastCheckTime;
            m_LastCheckTime = Time.time;
            m_NextCheckTime = Time.time + CheckInterval;

            var held = MusicLevel.Calm;

            if (m_States != null)
            {
                ReadThreats(deltaTime);
                held = m_Hold.Tick(Time.time, m_Needed, m_Rules.Hold);
            }

            IsSetByStory = MusicStoryLevel.TryGet(m_StoryState, out var storyLevel);
            m_Level.Value = IsSetByStory ? storyLevel : held;
        }

        private void OnDestroy()
        {
            m_Level.Dispose();
        }

        private void ReadThreats(float deltaTime)
        {
            CollectThreats();
            var player = m_PlayerLocator?.PlayerTransform;
            var needed = MusicLevel.Calm;
            NpcMusicThreat cause = null;

            if (player != null)
            {
                for (int i = 0; i < m_Threats.Count; i++)
                {
                    var level = m_Threats[i].Read(m_Rules, m_States, player.position, deltaTime);

                    if (level > needed)
                    {
                        needed = level;
                        cause = m_Threats[i];
                    }
                }
            }

            // Игрока держат: у монстра идёт анимация убийства, а не погоня, но музыка не должна спадать до самой загрузки.
            if (m_PlayerCapture != null && m_PlayerCapture.IsCaptured && needed < m_Needed)
            {
                return;
            }

            m_Needed = needed;
            m_Cause = cause;
        }

        // JuicyDI отдаёт новый список ботов, когда сцены загружаются и выгружаются.
        private void CollectThreats()
        {
            if (m_KnownNpcs == m_Npcs)
            {
                return;
            }

            m_KnownNpcs = m_Npcs;

            for (int i = m_Threats.Count - 1; i >= 0; i--)
            {
                if (m_Threats[i].Npc == null || m_Npcs == null || !m_Npcs.Contains(m_Threats[i].Npc))
                {
                    m_Threats.RemoveAt(i);
                }
            }

            if (m_Npcs == null)
            {
                return;
            }

            foreach (var npc in m_Npcs)
            {
                if (npc != null && !m_Threats.Exists(threat => threat.Npc == npc))
                {
                    m_Threats.Add(NpcMusicThreat.Create(npc));
                }
            }
        }
    }
}
