namespace Game.Scripts.Houses.Runtime.Data
{
    /// <summary>
    /// Откуда звучит удар.
    /// </summary>
    public enum ColossusSoundPlace
    {
        /// <summary>Где стоит объект со звуком.</summary>
        Own = 0,

        /// <summary>Из точки удара.</summary>
        HitPoint = 1,

        /// <summary>Вокруг игрока: вещи трясутся на его этаже.</summary>
        Player = 2
    }
}
