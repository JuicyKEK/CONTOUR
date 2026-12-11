using R3;
using UnityEngine;

namespace Game.Scripts.Player.External.Controllers
{
    public enum PlayerThrowPhase
    {
        // Не брошен.
        None = 0,
        // Летит по дуге.
        Flying = 1,
        // Упал и лежит.
        Lying = 2,
        // Встаёт, потом управление возвращается.
        GettingUp = 3
    }

    /// <summary>
    /// Откуда и как бросили: глаза игрока в этот момент (положение и поворот), скорость, м/с, и кто бросил (может быть
    /// null).
    /// </summary>
    public readonly struct PlayerThrowStart
    {
        public readonly Vector3 EyePosition;
        public readonly Quaternion EyeRotation;
        public readonly Vector3 Velocity;
        public readonly Transform Thrower;

        public PlayerThrowStart(Vector3 eyePosition, Quaternion eyeRotation, Vector3 velocity, Transform thrower)
        {
            EyePosition = eyePosition;
            EyeRotation = eyeRotation;
            Velocity = velocity;
            Thrower = thrower;
        }
    }

    /// <summary>
    /// Игрока бросили (монстр): управление отобрано, игрок летит по дуге, падает, лежит, встаёт - управление
    /// возвращается. Это не смерть.
    /// </summary>
    public interface IPlayerThrow
    {
        ReadOnlyReactiveProperty<PlayerThrowPhase> Phase { get; }

        PlayerThrowStart ThrowStart { get; }

        float LieDuration { get; }

        float GetUpDuration { get; }

        /// <summary>
        /// Бросить: глаза игрока сразу в eyePosition / eyeRotation (так кончилась анимация того, кто бросил), дальше полёт
        /// с этой скоростью. thrower - кто бросил: пробежит над лежащим игроком - камера трясётся.
        /// </summary>
        void Throw(Vector3 eyePosition, Quaternion eyeRotation, Vector3 velocity, Transform thrower);
    }

    /// <summary>
    /// Брошенный игрок долетел до пола (сообщает вид, который ведёт тело в полёте).
    /// </summary>
    public interface IPlayerThrowLanding
    {
        void Land();
    }
}
