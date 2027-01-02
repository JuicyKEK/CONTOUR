using Game.Scripts.Houses.Runtime.Data;
using R3;
using UnityEngine;

namespace Game.Scripts.Houses.Runtime.Interfaces
{
    /// <summary>
    /// Рука колосса: что делает и где она. Когда и куда бить, решает тот, кто её зовёт. Даёт ColossusHandController.
    /// </summary>
    public interface IColossusHand
    {
        ReadOnlyReactiveProperty<ColossusStage> Stage { get; }

        /// <summary>Секунд с начала шага.</summary>
        float StageTime { get; }

        /// <summary>Корень руки: у стены - точка удара, в поимке - ноги игрока.</summary>
        Vector3 Position { get; }
        Quaternion Rotation { get; }

        /// <summary>Идёт к точке удара вдоль стены: <see cref="ColossusTarget.IsAlongWall"/>.</summary>
        bool IsAlongWall { get; }

        /// <summary>Ладонь коснулась стены.</summary>
        Observable<ColossusTarget> Impacted { get; }

        /// <summary>Ничем не занята и может появиться.</summary>
        bool IsFree { get; }

        /// <summary>Начать удар. false - рука занята или ей сейчас нельзя появляться.</summary>
        bool TryStrike(ColossusTarget target);

        /// <summary>Рука ещё поднимается - перевести её на новую точку (плавно, вдоль стены).</summary>
        void Aim(ColossusTarget target);

        /// <summary>Поймать падающего игрока, бросив всё остальное. false - ей сейчас нельзя появляться.</summary>
        bool TryCatch(Vector3 feet, Vector3 outward);
    }
}
