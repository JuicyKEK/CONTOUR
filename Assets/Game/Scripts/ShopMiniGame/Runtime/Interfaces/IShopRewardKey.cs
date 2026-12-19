namespace Game.Scripts.ShopMiniGame
{
    /// <summary>
    /// Ключ на столе продавщицы - награда за выигранную мини-игру: «LeopardSeller кладет ключ на стол». Даёт
    /// ShopRewardKeyView.
    /// </summary>
    public interface IShopRewardKey
    {
        // Ключ уже лежит на столе (или его уже подобрали).
        bool IsShown { get; }

        // Положить ключ на стол сейчас (продавщица отпустила его). Мини-игра не выиграна или ключ уже подобран - ничего.
        void Show();
    }
}
