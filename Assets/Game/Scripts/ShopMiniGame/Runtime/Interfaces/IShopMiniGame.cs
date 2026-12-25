using Game.Scripts.Contracts;
using R3;

namespace Game.Scripts.ShopMiniGame
{
    /// <summary>
    /// Мини-игра в магазине для вьюх и режиссёра монстров - только чтение: стадия, исход, время, положенные букеты.
    /// Даёт ShopMiniGameController. Время на часах = EndClockSeconds - RemainingSeconds.
    /// </summary>
    public interface IShopMiniGame
    {
        ReadOnlyReactiveProperty<ShopMiniGamePhase> Phase { get; }

        // None, пока исход не решён (до конца нагнетания или пока не вышло время).
        ReadOnlyReactiveProperty<ShopMiniGameOutcome> Outcome { get; }

        // Сколько секунд осталось до конца; до старта - 0.
        ReadOnlyReactiveProperty<float> RemainingSeconds { get; }

        ReadOnlyReactiveProperty<int> DeliveredCount { get; }

        // Сколько секунд дано на игру при старте; до старта - 0.
        float DurationSeconds { get; }

        // Конец игры на часах, секунды от 0:00 (7:00 - 25200).
        float EndClockSeconds { get; }

        // Какие предметы - букеты мини-игры.
        IItemCategory Bouquets { get; }

        Observable<ShopBouquetDelivery> Delivered { get; }

        // Время вышло (часы дошли до конца), до решения об исходе.
        Observable<Unit> TimeUp { get; }
    }
}
