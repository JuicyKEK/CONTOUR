namespace Game.Scripts.PlayerHands.Runtime.Data
{
    /// <summary>
    /// Какая рука игрока.
    /// </summary>
    public enum HandSide
    {
        Right = 0,
        Left = 1
    }

    /// <summary>
    /// Чем рука берётся за предмет.
    /// </summary>
    public enum HandGripKind
    {
        /// <summary>Кулак вокруг ручки, штурвала, перекладины.</summary>
        Fist = 0,
        /// <summary>Ладонь упирается.</summary>
        Palm = 1,
        /// <summary>Указательный палец нажимает.</summary>
        Point = 2,
        /// <summary>Большой и указательный держат ручку, головку засова.</summary>
        Pinch = 3,
        /// <summary>Упирается плечо, рука согнута и прижата к груди.</summary>
        Shoulder = 4
    }
}