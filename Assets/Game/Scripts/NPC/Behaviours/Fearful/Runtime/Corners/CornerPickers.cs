using Game.Scripts.NPC.Behaviours.Common;

namespace Game.Scripts.NPC.Behaviours.Fearful
{
    /// <summary>
    /// Выбор угла для пугливого монстра. null - подходящего нет.
    /// </summary>
    public interface ICornerPicker
    {
        INpcCorner Pick(CornerQuery query);
    }

    /// <summary>Ближайшая доступная поза заданного типа, по длине пути.</summary>
    public class NearestCornerPicker : ICornerPicker
    {
        private readonly NpcCornerKind m_Kind;
        private readonly float m_MaxPathLength;

        public NearestCornerPicker(NpcCornerKind kind, float maxPathLength)
        {
            m_Kind = kind;
            m_MaxPathLength = maxPathLength;
        }

        public INpcCorner Pick(CornerQuery query)
        {
            if (query.Corners == null)
            {
                return null;
            }

            INpcCorner best = null;
            float bestLength = m_MaxPathLength;

            foreach (var corner in query.Corners)
            {
                if (corner == null || corner.Kind != m_Kind || corner.Pose == null)
                {
                    continue;
                }

                if (!CornerPaths.TryGetSafePath(query, corner, out _, out float length) || length > bestLength)
                {
                    continue;
                }

                best = corner;
                bestLength = length;
            }

            return best;
        }
    }

    /// <summary>Ближайший к игроку другой угол с обзором, вне кадра и не вплотную.</summary>
    public class NearestVisibleCornerPicker : ICornerPicker
    {
        public INpcCorner Pick(CornerQuery query)
        {
            if (query.Corners == null || query.Player == null)
            {
                return null;
            }

            INpcCorner best = null;
            float bestAway = query.Settings.NoticeDistance;
            foreach (var corner in query.Corners)
            {
                if (corner == null || corner == query.Exclude || corner.Kind != NpcCornerKind.Peek || corner.Pose == null)
                {
                    continue;
                }

                float away = query.DistanceToPlayer(corner.Pose.position);
                if (away > bestAway || away <= query.Settings.ScareDistance ||
                    PlayerSightCheck.IsHiddenFromPlayer(corner.LookPoint, query.Self, query.Player) ||
                    PlayerSightCheck.CanPlayerSee(corner.LookPoint, query.Self, query.Player) ||
                    !CornerPaths.TryGetSafePath(query, corner, out _, out _))
                {
                    continue;
                }

                best = corner;
                bestAway = away;
            }

            return best;
        }
    }
}
