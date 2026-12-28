using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.HoleFace
{
    /// <summary>
    /// Зал глазами HoleFace: где он, где игрок, куда можно дойти и откуда игрока видно. В игре - HoleFaceHall.
    /// </summary>
    public interface IHoleFaceHall
    {
        Vector3 Bot { get; }
        /// <summary>Куда бот смотрит.</summary>
        Vector3 BotForward { get; }

        Vector3 Player { get; }
        int RouteCount { get; }

        Vector3 GetRoutePoint(int index);

        /// <summary>Место на полу рядом с point. False - стоять там негде.</summary>
        bool TryGetPlace(Vector3 point, out Vector3 place);

        /// <summary>Путь от бота: его длина и как близко (м) он проходит мимо игрока. False - туда не дойти.</summary>
        bool TryMeasurePath(Vector3 place, out float length, out float playerGap);

        /// <summary>Встав на это место, бот увидел бы игрока: стеллажи и стены его не закрывают.</summary>
        bool CanSeePlayerFrom(Vector3 place);
    }
}
