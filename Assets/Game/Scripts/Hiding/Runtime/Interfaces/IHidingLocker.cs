using UnityEngine;

namespace Game.Scripts.Hiding.Runtime.Interfaces
{
    /// <summary>
    /// Шкаф-укрытие для монстра, который их осматривает (ElevatorShadow). Шкафы с одним родителем в сцене - один ряд
    /// (Row). Дверцу во время осмотра крутит монстр (SetDoorAngle) по своим клипам.
    /// </summary>
    public interface IHidingLocker
    {
        Transform Transform { get; }

        /// <summary>Ряд: общий родитель шкафов, стоящих рядом.</summary>
        Transform Row { get; }

        /// <summary>Где встаёт корень монстра при осмотре (на полу перед дверцей).</summary>
        Vector3 MonsterPoint { get; }

        /// <summary>Как стоит монстр при осмотре: лицом к дверце.</summary>
        Quaternion MonsterRotation { get; }

        /// <summary>Игрок внутри (спрятан, залезает или вылезает).</summary>
        bool IsPlayerInside { get; }

        /// <summary>Дверцу сейчас открывает или закрывает игрок.</summary>
        bool IsPlayerUsing { get; }

        /// <summary>Дверцу держит монстр (идёт осмотр).</summary>
        bool IsInspected { get; }

        /// <summary>Монстр берётся за дверцу. False - её сейчас открывает игрок или уже осматривает другой.</summary>
        bool TryBeginInspect();

        /// <summary>Угол дверцы, градусов (0 - закрыта). Только во время осмотра.</summary>
        void SetDoorAngle(float degrees);

        /// <summary>Звук открывания: медленный (монстр) или обычный (игрок).</summary>
        void PlayOpenSound(bool isSlow);

        /// <summary>Удар закрывшейся дверцы.</summary>
        void PlaySlamSound();

        /// <summary>
        /// Осмотр кончился, игрок снова может открыть дверцу. isClosing: открытая дверца сама захлопывается (осмотр прервали);
        /// false - остаётся как есть (из шкафа вытащили игрока).
        /// </summary>
        void EndInspect(bool isClosing);
    }
}
