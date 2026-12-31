namespace Game.Scripts.Houses.Runtime.Data
{
    /// <summary>
    /// Что делает рука колосса. Имена - как у состояний аниматора Colossus_Hand.
    /// </summary>
    public enum ColossusStage
    {
        /// <summary>В тумане внизу, её не видно.</summary>
        Idle = 0,

        /// <summary>Встаёт из тумана перед стеной: предвестие.</summary>
        Rise = 1,

        /// <summary>Замах и удар ладонью.</summary>
        Slam = 2,

        /// <summary>Ладонь лежит на стене.</summary>
        Rest = 3,

        /// <summary>Уходит вниз.</summary>
        Retreat = 4,

        /// <summary>Ловит упавшего игрока.</summary>
        Catch = 5
    }
}
