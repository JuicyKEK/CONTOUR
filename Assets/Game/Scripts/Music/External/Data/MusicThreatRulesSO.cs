using System;
using System.Collections.Generic;
using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Data;
using UnityEngine;

namespace Game.Scripts.Music.Data
{
    /// <summary>
    /// По каким монстрам считается уровень музыки: расстояния, выдержка, что значит каждое состояние монстра и кто считается
    /// опасным.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Music/Threat Rules", fileName = "MusicThreatRules")]
    public class MusicThreatRulesSO : ScriptableObject
    {
        private enum Danger
        {
            [InspectorName("Всегда опасен")]
            Always,

            [InspectorName("Рядом не считается, погоня и поиск - да")]
            OnlyHunting
        }

        [Serializable]
        private struct TypeDanger
        {
            public NpcTypeDefinitionSO Type;
            public Danger Danger;
        }

        [SerializeField] private MusicThreatDistances m_Distances = new()
        {
            Near = 12f,
            NearHeight = 2.5f,
            Hunt = 40f,
            HuntHeight = 3f,
            AwaySeconds = 8f
        };

        [Header("Выдержка, секунды")]
        [SerializeField] private MusicHoldSettings m_Hold = new(6f, 4f, 3f);

        [Header("Состояние монстра - уровень")]
        [Tooltip("Состояние, которого здесь нет, - уровень 1, если монстр опасен и рядом.")]
        [SerializeField] private List<MusicStateLevel> m_States = new()
        {
            new MusicStateLevel(NpcStateId.Chase, MusicLevel.Chase),
            new MusicStateLevel(NpcStateId.Attack, MusicLevel.Chase),
            new MusicStateLevel(NpcStateId.Roar, MusicLevel.Chase),
            new MusicStateLevel(NpcStateId.ShelfHunt, MusicLevel.Chase),
            new MusicStateLevel(NpcStateId.GoToLastSeen, MusicLevel.Search, MusicLevel.Chase),
            new MusicStateLevel(NpcStateId.Search, MusicLevel.Search),
            new MusicStateLevel(NpcStateId.Perform, MusicLevel.Near, MusicLevel.Search),
            new MusicStateLevel(NpcStateId.Panic, MusicLevel.Calm),
            new MusicStateLevel(NpcStateId.Peek, MusicLevel.Calm),
            new MusicStateLevel(NpcStateId.Sneak, MusicLevel.Calm),
            new MusicStateLevel(NpcStateId.Cower, MusicLevel.Calm),
            new MusicStateLevel(NpcStateId.Kneel, MusicLevel.Calm)
        };

        [Header("Кто опасен")]
        [Tooltip("Только исключения. Остальные считаются по типу бота: с постоянной агрессией - если агрессивны, со шкалой злости - " +
                 "всегда, с агрессией от сюжета или заражения - пока агрессивны.")]
        [SerializeField] private List<TypeDanger> m_Types = new();

        public ref readonly MusicThreatDistances Distances => ref m_Distances;
        public ref readonly MusicHoldSettings Hold => ref m_Hold;
        public IReadOnlyList<MusicStateLevel> States => m_States;

        /// <summary>Монстр может навредить игроку.</summary>
        public bool IsHarmful(NpcController npc)
        {
            var type = npc.Definition;

            if (type == null)
            {
                return false;
            }

            for (int i = 0; i < m_Types.Count; i++)
            {
                if (m_Types[i].Type == type)
                {
                    return m_Types[i].Danger == Danger.Always;
                }
            }

            switch (type.AggressionMode)
            {
                case NpcAggressionMode.Fixed:
                    return type.StartsAggressive;

                case NpcAggressionMode.AngerMeter:
                    return true;

                default:
                    return npc.IsAggressive;
            }
        }
    }
}
