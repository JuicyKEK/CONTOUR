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

    /// <summary>
    /// Куда убежать от игрока: угол, из-за которого выглядывают, дальше от игрока, чем монстр сейчас (на Margin), до него
    /// можно дойти и путь не идёт мимо игрока. Из таких - самый далёкий от игрока; угол, к которому монстр уже бежит,
    /// остаётся, пока подходит.
    /// </summary>
    public class RefugeCornerPicker : ICornerPicker
    {
        private readonly float m_Margin;

        public RefugeCornerPicker(float margin)
        {
            m_Margin = margin;
        }

        public INpcCorner Pick(CornerQuery query)
        {
            if (query.Corners == null)
            {
                return null;
            }

            float minAway = query.DistanceToPlayer(query.Self.position) + m_Margin;

            if (IsGood(query, query.Keep, minAway - m_Margin))
            {
                return query.Keep;
            }

            INpcCorner best = null;
            float bestAway = -1f;

            foreach (var corner in query.Corners)
            {
                if (corner == null || corner == query.Keep || corner.Kind != NpcCornerKind.Peek)
                {
                    continue;
                }

                float away = query.DistanceToPlayer(corner.Pose.position);

                if (away < minAway || away <= bestAway || !CornerPaths.TryGetSafePath(query, corner, out _, out _))
                {
                    continue;
                }

                best = corner;
                bestAway = away;
            }

            return best;
        }

        private static bool IsGood(CornerQuery query, INpcCorner corner, float minAway)
        {
            return corner != null && corner.Kind == NpcCornerKind.Peek && corner.Pose != null
                   && query.DistanceToPlayer(corner.Pose.position) >= minAway
                   && CornerPaths.TryGetSafePath(query, corner, out _, out _);
        }
    }

    /// <summary>
    /// Ближайший по пути угол нужного вида не дальше Max Path Length: до него можно дойти и путь не идёт мимо игрока
    /// (забиться в угол, когда бежать некуда; выглядывать из ближайшего угла в тупике).
    /// </summary>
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

    /// <summary>
    /// "Дальний угол от игрока, от которого игрока видно прямой линией" (слова владельца): угол, из-за которого
    /// выглядывают, от его головы до глаз игрока ничего не загораживает, до него можно дойти и путь не идёт мимо игрока. Из
    /// таких - самый далёкий от игрока.
    /// </summary>
    public class FarthestVisibleCornerPicker : ICornerPicker
    {
        public INpcCorner Pick(CornerQuery query)
        {
            if (query.Corners == null || query.Player == null)
            {
                return null;
            }

            INpcCorner best = null;
            float bestAway = -1f;

            foreach (var corner in query.Corners)
            {
                if (corner == null || corner.Kind != NpcCornerKind.Peek || corner.Pose == null)
                {
                    continue;
                }

                float away = query.DistanceToPlayer(corner.Pose.position);

                if (away <= bestAway || !HasClearLine(query, corner) || !CornerPaths.TryGetSafePath(query, corner, out _, out _))
                {
                    continue;
                }

                best = corner;
                bestAway = away;
            }

            return best;
        }

        // Как у HoleFace: от глаз игрока (камера) до головы монстра в углу ничего не загораживает - свои коллайдеры бота и
        // тело игрока не в счёт.
        private static bool HasClearLine(CornerQuery query, INpcCorner corner)
        {
            return !PlayerSightCheck.IsHiddenFromPlayer(corner.LookPoint, query.Self, query.Player);
        }
    }
}
