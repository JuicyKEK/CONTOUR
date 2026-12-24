namespace Game.Scripts.LocationFloors.Runtime.Data
{
    /// <summary>
    /// Сколько частей включило и выключило одно переключение этажей и сколько времени это заняло.
    /// </summary>
    public struct LocationFloorSwitchStats
    {
        public int Frames;
        public int SwitchedOn;
        public int SwitchedOff;
        public double TotalMs;
        public double MaxFrameMs;
        public double MaxPartMs;
        public string MaxPartName;
    }
}
