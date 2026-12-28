namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Время кадра в миллисекундах. Кадр длится столько, сколько работает более медленный из двух.
    /// </summary>
    public readonly struct FrameTime
    {
        /// <summary>
        /// Видеокарта занята такую часть кадра или больше - кадр держит она.
        /// </summary>
        private const float GpuBoundShare = 0.9f;

        public FrameTime(float cpu, float gpu)
        {
            Cpu = cpu;
            Gpu = gpu;
        }

        public float Cpu { get; }
        public float Gpu { get; }
        public float Total => Cpu > Gpu ? Cpu : Gpu;

        /// <summary>
        /// Разбирает замер. Если кадр держит не видеокарта, то время процессора - весь кадр: главный поток и поток рендера ждут
        /// друг друга и остальные потоки, и на слабом процессоре даже более долгий из них заметно короче кадра.
        /// </summary>
        /// <param name="frame">Полное время кадра.</param>
        /// <param name="cpuThread">Более долгий из двух потоков - главного и рендера.</param>
        public static FrameTime FromSample(float frame, float cpuThread, float gpu)
        {
            bool isGpuBound = gpu >= frame * GpuBoundShare;
            return new FrameTime(isGpuBound ? cpuThread : frame, gpu);
        }
    }
}
