namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Время кадра в миллисекундах. Кадр длится столько, сколько работает более медленный из двух.
    /// </summary>
    public readonly struct FrameTime
    {
        public FrameTime(float cpu, float gpu)
        {
            Cpu = cpu;
            Gpu = gpu;
        }

        public float Cpu { get; }
        public float Gpu { get; }
        public float Total => Cpu > Gpu ? Cpu : Gpu;
    }
}
