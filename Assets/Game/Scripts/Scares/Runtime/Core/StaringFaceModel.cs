using System;
using R3;

namespace Game.Scripts.Scares
{
    /// <summary>
    /// Что делает лицо (StaringFaceAnimator) и сколько уже делает: режим ставит сюжет, крик кончается сам.
    /// </summary>
    public sealed class StaringFaceModel : IDisposable
    {
        // Без сравнения: тот же режим ещё раз - начать его заново.
        private readonly ReactiveProperty<StaringFaceAnimator.FaceMode> m_Mode = new(StaringFaceAnimator.FaceMode.Idle, null);

        public ReadOnlyReactiveProperty<StaringFaceAnimator.FaceMode> Mode => m_Mode;

        /// <summary>Сколько секунд идёт режим.</summary>
        public float ModeTime { get; private set; }

        public void SetMode(StaringFaceAnimator.FaceMode mode)
        {
            ModeTime = 0f;
            m_Mode.Value = mode;
        }

        public void Tick(float deltaTime)
        {
            ModeTime += deltaTime;
        }

        /// <summary>
        /// Крик длится screamDuration секунд (0 - пока не вызовут Calm), потом лицо успокаивается.
        /// </summary>
        public void FinishScream(float screamDuration)
        {
            if (m_Mode.Value == StaringFaceAnimator.FaceMode.Scream && screamDuration > 0f && ModeTime >= screamDuration)
            {
                SetMode(StaringFaceAnimator.FaceMode.Idle);
            }
        }

        public void Dispose()
        {
            m_Mode.Dispose();
        }
    }
}
