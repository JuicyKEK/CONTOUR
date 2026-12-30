namespace Game.Scripts.Basement.Runtime.Data
{
    /// <summary>
    /// Как вода отвечает на движение.
    /// </summary>
    public enum WaterMotion
    {
        /// <summary>Прежние круги: каждый шаг пускает одинаковый круг.</summary>
        Rings = 0,

        /// <summary>Живая вода: тело толкает её, волны складываются и отражаются от стен.</summary>
        Live = 1
    }
}
