using Game.Scripts.LocationState.Runtime.Controllers;
using Game.Scripts.ShopMiniGame.Data;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.ShopMiniGame.Controllers
{
    /// <summary>
    /// Сохраняет, что мини-игра в магазине выиграна (IRestorableShopMiniGame на этом же объекте - ShopMiniGameController).
    /// После загрузки и при возвращении в магазин выигранная игра сразу стоит в Won: не начинается снова, букеты не
    /// раскладываются. Не выиграна - хранить нечего (в сцене игра ещё не начата).
    /// </summary>
    [JDIMonoController]
    public class ShopMiniGameStateSaver : LocationStateSaver
    {
        private IRestorableShopMiniGame m_MiniGame;

        private IRestorableShopMiniGame MiniGame => m_MiniGame ??= GetComponent<IRestorableShopMiniGame>();

        public override string CaptureState()
        {
            if (!HasMiniGame() || !MiniGame.IsWon)
            {
                return null;
            }

            return JsonUtility.ToJson(new ShopMiniGameSaveData { IsWon = true });
        }

        public override void ApplySavedState(string state)
        {
            if (!HasMiniGame() || string.IsNullOrEmpty(state))
            {
                return;
            }

            var saved = JsonUtility.FromJson<ShopMiniGameSaveData>(state);

            if (saved != null && saved.IsWon)
            {
                MiniGame.RestoreWon();
            }
        }

        private bool HasMiniGame()
        {
            if (MiniGame != null)
            {
                return true;
            }

            Debug.LogError($"[LocationState] ShopMiniGameStateSaver '{name}': на объекте нет мини-игры " +
                           "(ShopMiniGameController).", this);
            return false;
        }
    }
}
