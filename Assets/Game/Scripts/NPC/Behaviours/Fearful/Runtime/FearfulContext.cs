using System.Collections.Generic;
using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Fearful
{
    /// <summary>
    /// Настройки пугливого монстра из инспектора модуля поведения (FearfulBehaviour) - для его состояний.
    /// </summary>
    public class FearfulSettings
    {
        public float ChaseDistance;
        public float RelocateSeconds;
        public float FleeSpeed;
        public float SneakSpeed;
        public float SneakDistance;
        public float PassRadius;
        public float EscapeMargin;
        public float CowerSearchDistance;
        public string PeekKey;
        public string SneakKey;
        public string CowerKey;
    }

    /// <summary>
    /// Общее для состояний пугливого монстра: что он знает об игроке, углы, где он сейчас и куда идёт, настройки.
    /// </summary>
    public class FearfulContext
    {
        private readonly CornerQuery m_Query = new();
        private readonly ICornerPicker m_RelocationPicker = new FarthestVisibleCornerPicker();

        public FearfulContext(FearfulSenses senses, IReadOnlyList<INpcCorner> corners, FearfulSettings settings)
        {
            Senses = senses;
            Corners = corners;
            Settings = settings;
        }

        public FearfulSenses Senses { get; }
        public IReadOnlyList<INpcCorner> Corners { get; }
        public FearfulSettings Settings { get; }

        /// <summary>Угол, из-за которого он выглядывает или в котором сидит.</summary>
        public INpcCorner CurrentCorner { get; set; }

        /// <summary>Угол, к которому он крадётся.</summary>
        public INpcCorner TargetCorner { get; set; }

        /// <summary>Сидит, забившись в угол, - его можно разорвать.</summary>
        public bool IsSeated { get; set; }

        /// <summary>Игрок его разрывает или уже разорвал: состояния больше ничего не делают.</summary>
        public bool IsTorn { get; set; }

        /// <summary>
        /// Игрок спугнул - заметил его (головы видны Notice Seconds не дальше Notice Distance): «а если его игрок замечает, то он
        /// убегает». Chase Distance - только «преследует» (таймер переселения), не спугивает: иначе с угла у спуска он убегал бы
        /// раньше, чем игрок его увидит.
        /// </summary>
        public bool IsScared => Senses.IsNoticed;

        /// <summary>Вопрос к выбору угла от лица бота (один объект на все вопросы).</summary>
        public CornerQuery CreateQuery(NpcBlackboard blackboard, INpcCorner keep = null)
        {
            m_Query.Agent = blackboard.Agent;
            m_Query.Self = blackboard.Self;
            m_Query.Player = blackboard.PlayerTransform;
            m_Query.Definition = blackboard.Definition;
            m_Query.Corners = Corners;
            m_Query.Keep = keep;
            m_Query.PassRadius = Settings.PassRadius;
            return m_Query;
        }

        /// <summary>
        /// Игрок не преследует его Relocate Seconds: самый дальний от игрока угол, откуда игрока видно прямой линией (слова
        /// владельца). Нашёлся другой угол - он в TargetCorner, true. Нет - отсчёт заново, false.
        /// </summary>
        public bool TryPickRelocation(NpcBlackboard blackboard)
        {
            if (Senses.NotChasedSeconds < Settings.RelocateSeconds)
            {
                return false;
            }

            Senses.ResetNotChased();
            var corner = m_RelocationPicker.Pick(CreateQuery(blackboard));

            if (corner == null || corner == CurrentCorner)
            {
                return false;
            }

            TargetCorner = corner;
            return true;
        }

        /// <summary>Монстр у позы угла (ближе distance, м, по полу).</summary>
        public static bool IsNear(Transform self, INpcCorner corner, float distance)
        {
            if (corner == null || corner.Pose == null)
            {
                return false;
            }

            var offset = corner.Pose.position - self.position;
            offset.y = 0f;
            return offset.magnitude <= distance;
        }
    }
}
