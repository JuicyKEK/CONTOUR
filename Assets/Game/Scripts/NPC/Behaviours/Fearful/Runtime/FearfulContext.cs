using System.Collections.Generic;
using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Fearful
{
    [System.Serializable]
    public sealed class FearfulPassage
    {
        [Tooltip("Один край проёма на линии стены (локальные X/Z).")]
        public Vector2 From;
        [Tooltip("Другой край.")]
        public Vector2 To;
    }

    [System.Serializable]
    public sealed class FearfulEscapeArea
    {
        [Tooltip("Границы помещения или группы комнат в локальных координатах маршрута.")]
        public Bounds LocalBounds;
        [Tooltip("Точки на NavMesh за выходами в коридор (локальные X/Z).")]
        public Vector2[] Exits;
        [Tooltip("Не прокладывать первый побег через эту область.")]
        public bool AvoidOnFirstRun;
        [Tooltip("Проёмы помещения. Один перегорожен креслом-каталкой, другой держит игрок - бежать некуда, монстр сдаётся. " +
                 "Ни один не перегорожен - не сдаётся.")]
        public FearfulPassage[] Passages;
    }

    /// <summary>
    /// Настройки пугливого монстра из инспектора модуля поведения (FearfulBehaviour) - для его состояний.
    /// </summary>
    public class FearfulSettings
    {
        public float ScareDistance;
        public float NoticeDistance;
        public float ConfirmSeconds;
        public float MinPassRadius;
        public float SlipRadius;
        public float HoldRadius;
        public float BlockerGap;
        public Vector2 FirstVia;
        public FearfulEscapeArea[] EscapeAreas;
        public INpcCorner FirstHideout;
        public Transform RouteSpace;
        public Vector2[] Bypasses;
        public float RelocateSeconds;
        public float FleeSpeed;
        public float SneakSpeed;
        public float SneakDistance;
        public float BodyHalfWidth;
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
        private readonly BodyClearance m_Clearance;
        private readonly ICornerPicker m_RelocationPicker = new NearestVisibleCornerPicker();

        private float m_NextAttempt;

        public FearfulContext(FearfulSenses senses, IReadOnlyList<INpcCorner> corners, FearfulSettings settings,
            EscapePassages passages)
        {
            Senses = senses;
            Corners = corners;
            Settings = settings;
            Passages = passages;
            Escape = new EscapePlanner(settings);
            m_Clearance = new BodyClearance(settings.BodyHalfWidth);
            Runner = new BodyPathRunner(m_Clearance, settings.BodyHalfWidth);
        }

        public FearfulSenses Senses { get; }
        public IReadOnlyList<INpcCorner> Corners { get; }
        public EscapePlanner Escape { get; }

        /// <summary>Ведёт монстра так, чтобы тело не проходило сквозь стены.</summary>
        public BodyPathRunner Runner { get; }

        /// <summary>Проёмы комнат и кресло-каталка в них.</summary>
        public EscapePassages Passages { get; }

        public bool HasFled { get; set; }
        public float Hesitation { get; set; }
        public FearfulSettings Settings { get; }

        /// <summary>Угол, из-за которого он выглядывает или в котором сидит.</summary>
        public INpcCorner CurrentCorner { get; set; }

        /// <summary>Угол, к которому он крадётся.</summary>
        public INpcCorner TargetCorner { get; set; }

        /// <summary>Сидит, забившись в угол, - его можно разорвать.</summary>
        public bool IsSeated { get; set; }

        /// <summary>Игрок его разрывает или уже разорвал: состояния больше ничего не делают.</summary>
        public bool IsTorn { get; set; }

        // При первом появлении игрок должен успеть увидеть головы у спуска.
        public bool IsScared => Senses.IsNoticed ||
            (HasFled && Senses.CanSeePlayer && Senses.PlayerDistance <= Settings.ScareDistance);

        /// <summary>Вопрос к выбору угла от лица бота (один объект на все вопросы).</summary>
        public CornerQuery CreateQuery(NpcBlackboard blackboard)
        {
            m_Query.Agent = blackboard.Agent;
            m_Query.Self = blackboard.Self;
            m_Query.Player = blackboard.PlayerTransform;
            m_Query.Definition = blackboard.Definition;
            m_Query.Corners = Corners;
            m_Query.Exclude = CurrentCorner;
            m_Query.FirstRun = false;
            m_Query.Settings = Settings;
            m_Query.Passages = Passages;
            m_Query.Clearance = m_Clearance;
            // Один выход перегорожен креслом - другой держит игрок: вплотную мимо него уже не проскочить.
            m_Query.HoldRadius = Passages.HasClosed(m_Query.CurrentArea) ? Settings.HoldRadius : Settings.MinPassRadius;
            return m_Query;
        }

        /// <summary>Вопрос "куда сесть": в угол можно пробежать и рядом с игроком.</summary>
        public CornerQuery CreateSeatQuery(NpcBlackboard blackboard)
        {
            var query = CreateQuery(blackboard);
            query.HoldRadius = Settings.MinPassRadius;
            return query;
        }

        /// <summary>Монстр в помещении, где выход перегорожен креслом: только там он может сдаться.</summary>
        public bool IsRoomClosed(NpcBlackboard blackboard)
        {
            return Passages.HasClosed(CreateQuery(blackboard).CurrentArea);
        }

        public bool TryPickRelocation(NpcBlackboard blackboard)
        {
            // Стартовую сцену не прерываем, даже если игрок задержался этажом выше.
            if (!HasFled || !Senses.OnSameFloor || Senses.NotChasedSeconds < Settings.RelocateSeconds ||
                Senses.IsChased || Time.time < m_NextAttempt)
            {
                return false;
            }

            var corner = m_RelocationPicker.Pick(CreateQuery(blackboard));
            if (corner == null)
            {
                m_NextAttempt = Time.time + 2.5f;
                return false;
            }

            Senses.ResetNotChased();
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
