namespace Game.Scripts.HandsBouquet
{
    /// <summary>
    /// Как букет из рук бежит. Задаётся в инспекторе HandsBouquetMotionView, раздел «Побег».
    /// </summary>
    public readonly struct HandsBouquetRunSettings
    {
        // м/с.
        public readonly float Speed;
        // Градусов в секунду.
        public readonly float TurnSpeed;
        // За сколько метров до препятствия сворачивать.
        public readonly float LookAhead;
        public readonly float MinDuration;
        public readonly float MaxDuration;

        public HandsBouquetRunSettings(float speed, float turnSpeed, float lookAhead, float minDuration, float maxDuration)
        {
            Speed = speed;
            TurnSpeed = turnSpeed;
            LookAhead = lookAhead;
            MinDuration = minDuration;
            MaxDuration = maxDuration;
        }
    }
}
