namespace Game.Scripts.SpaceWarp.Core
{
    /// <summary>Размеры зоны изгиба.</summary>
    public struct SpaceWarpSpace
    {
        /// <summary>Длина зоны, м.</summary>
        public float Length;
        /// <summary>Высота оси закрутки над полом, м.</summary>
        public float AxisHeight;
        /// <summary>На скольких метрах у концов изгиб набирается с нуля.</summary>
        public float Fade;
        /// <summary>Ближе этого расстояния к камере сечение коридора выпрямляется, м. 0 - не выпрямляется.</summary>
        public float NearCalm;
        /// <summary>Общая сила, 0 - мир прямой.</summary>
        public float Strength;
    }
}
