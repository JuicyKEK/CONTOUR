using R3;

namespace Game.Scripts.ShopMiniGame
{
    /// <summary>
    /// Ключ на столе продавщицы - награда за выигранную мини-игру: «LeopardSeller кладет ключ на стол». Даёт
    /// ShopMiniGameController; на столе его показывает ShopRewardKeyView.
    /// </summary>
    public interface IShopRewardKey
    {
        // Ключ уже лежит на столе (или его уже подобрали).
        ReadOnlyReactiveProperty<bool> IsShown { get; }

        // Положить ключ на стол сейчас (продавщица отпустила его). Мини-игра не выиграна или ключ уже положен - ничего.
        void Show();
    }
}
