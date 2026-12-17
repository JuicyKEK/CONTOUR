namespace Game.Scripts.ShopMiniGame
{
    /// <summary>
    /// Мини-игра, состояние которой сохраняется (ShopMiniGameStateSaver): выиграна ли она, и вернуть выигрыш из сохранения.
    /// </summary>
    public interface IRestorableShopMiniGame
    {
        bool IsWon { get; }

        // Игра уже выиграна: сразу Won, без старта, букетов и сигналов сюжету.
        void RestoreWon();
    }
}
