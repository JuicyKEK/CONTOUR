using Game.Scripts.InteractionHints;
using UnityEngine;

namespace Game.Scripts.Basement.Controllers
{
    /// <summary>
    /// Подсказка топки («нужен уголь») видна, только если двигатель после нажатия E так и не разгорелся.
    /// </summary>
    public class ColdFireboxHintCondition : MonoBehaviour, IInteractionHintCondition
    {
        [SerializeField] private SteamEngineController m_Engine;

        public bool CanShowHint()
        {
            return m_Engine != null && !m_Engine.IsRunning.CurrentValue;
        }
    }
}
