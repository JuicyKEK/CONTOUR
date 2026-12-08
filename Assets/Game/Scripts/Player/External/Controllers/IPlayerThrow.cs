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
    /// Откуда и как бросили: глаза игрока в этот момент (положение и поворот) и скорость, м/с.
    /// </summary>
    public readonly struct PlayerThrowStart
    {
        public readonly Vector3 EyePosition;
        public readonly Quaternion EyeRotation;
        public readonly Vector3 Velocity;

        public PlayerThrowStart(Vector3 eyePosition, Quaternion eyeRotation, Vector3 velocity)
        {
            EyePosition = eyePosition;
            EyeRotation = eyeRotation;
            Velocity = velocity;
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
        /// с этой скоростью.
        /// </summary>
        void Throw(Vector3 eyePosition, Quaternion eyeRotation, Vector3 velocity);
    }

    /// <summary>
    /// Брошенный игрок долетел до пола (сообщает вид, который ведёт тело в полёте).
    /// </summary>
    public interface IPlayerThrowLanding
    {
        void Land();
    }
}
