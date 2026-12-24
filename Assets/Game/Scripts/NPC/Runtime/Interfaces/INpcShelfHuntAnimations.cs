using Game.Scripts.NPC.Runtime.Data;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Interfaces
{
    /// <summary>
    /// Профиль анимаций бота, который охотится поверху - по верху стеллажей (NpcShelfHuntState): ждёт в углу под потолком,
    /// выходит из него, бегает по верху, перелетает через проходы, поворачивается на краях, свешивается в проход и
    /// прыгает на игрока с верха стеллажа.
    /// </summary>
    public interface INpcShelfHuntAnimations
    {
        /// <summary>Во сколько раз модель на охоте больше, чем в обычном облике (клипы охоты сделаны под этот масштаб).</summary>
        float HuntScale { get; }

        NpcShelfMoveClip CornerLoop { get; }
        NpcShelfMoveClip CornerExit { get; }
        NpcShelfMoveClip Run { get; }
        NpcShelfMoveClip Pull { get; }
        NpcShelfMoveClip AisleCross { get; }
        NpcShelfMoveClip AisleCrossWide { get; }
        NpcShelfMoveClip TurnLeft { get; }
        NpcShelfMoveClip TurnRight { get; }
        NpcShelfMoveClip HangIn { get; }
        NpcShelfMoveClip HangLoop { get; }
        NpcShelfMoveClip HangOut { get; }

        /// <summary>Прыжок на игрока: толчок с края верха, полёт (петля), промах (приземление на пол), с пола обратно на верх.</summary>
        NpcShelfMoveClip PounceStart { get; }
        NpcShelfMoveClip PounceAir { get; }
        NpcShelfMoveClip PounceMiss { get; }
        NpcShelfMoveClip PounceClimb { get; }

        /// <summary>
        /// Выбрать убийство после прыжка (случайное из включённых): им бот и убьёт (INpcReachKillAnimation.ReachKill).
        /// playerAt - где в его первом кадре (момент удара) игрок относительно корня бота (м; x - вправо, y - вперёд).
        /// </summary>
        bool TryChooseShelfKill(out NpcKillClip kill, out Vector2 playerAt);
    }
}
