namespace Game.Scripts.NPC.Behaviours.Mimic
{
    /// <summary>
    /// Мимик глазами своей группы (MimicGroupRoutine).
    /// </summary>
    public interface IMimicGroupMember
    {
        MimicRoutine Routine { get; }

        /// <summary>Спокоен и крутит действия.</summary>
        bool IsPerforming { get; }

        /// <summary>Показывает игроку, что тот ошибается.</summary>
        bool IsWarning { get; }

        /// <summary>Бросился: погоня, захват, убийство.</summary>
        bool IsAttacking { get; }

        /// <summary>Ходит, а не стоит на месте.</summary>
        bool IsWalking { get; }

        /// <summary>Видит игрока.</summary>
        bool IsPlayerSeen { get; }

        /// <summary>Игрок видит его.</summary>
        bool IsSeenByPlayer { get; }
    }
}
