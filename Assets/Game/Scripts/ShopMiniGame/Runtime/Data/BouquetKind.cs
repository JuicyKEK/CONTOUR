namespace Game.Scripts.ShopMiniGame
{
    /// <summary>
    /// Вид букета в каталоге мини-игры.
    /// </summary>
    public enum BouquetKind
    {
        /// <summary>Обычный (неправильный) букет: им заставляют полки.</summary>
        Regular = 0,

        /// <summary>Правильный: ровно 5 куриных голов, у 2 красные глаза.</summary>
        Correct = 1,

        /// <summary>Ловушка - букет из каменных рук.</summary>
        Trap = 2
    }
}
