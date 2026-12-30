using Game.Scripts.SpaceWarp.Core;
using UnityEngine;

namespace Game.Scripts.SpaceWarp.Data
{
    /// <summary>Готовый набор изгиба. Числа можно крутить прямо в Play: зона читает их каждый кадр.</summary>
    [CreateAssetMenu(fileName = "SpaceWarpProfile", menuName = "Game/Space Warp Profile")]
    public class SpaceWarpProfile : ScriptableObject
    {
        [SerializeField] private SpaceWarpShape m_Shape = SpaceWarpShape.Straight;

        public SpaceWarpShape Shape => m_Shape;
    }
}
