using UnityEngine;

namespace Game.Scripts.SpaceWarp.Core
{
    /// <summary>Где сейчас каждая волна изгиба. Волны текут с разной скоростью, поэтому картина не повторяется.</summary>
    public struct SpaceWarpPhases
    {
        private const float FullTurn = Mathf.PI * 2f;

        public float Twist;
        public float BendX;
        public float BendY;
        public float Squeeze;
        public float Lean;
        public float Bow;

        public static SpaceWarpPhases Initial => new() { Twist = 0f, BendX = 2f, BendY = 0.5f, Squeeze = 1f, Lean = 4f, Bow = 3f };

        public void Advance(in SpaceWarpShape shape, float deltaTime)
        {
            Twist = Mathf.Repeat(Twist + shape.TwistSpeed * deltaTime, FullTurn);
            BendX = Mathf.Repeat(BendX + shape.BendSpeedX * deltaTime, FullTurn);
            BendY = Mathf.Repeat(BendY + shape.BendSpeedY * deltaTime, FullTurn);
            Squeeze = Mathf.Repeat(Squeeze + shape.SqueezeSpeed * deltaTime, FullTurn);
            Lean = Mathf.Repeat(Lean + shape.LeanSpeed * deltaTime, FullTurn);
            Bow = Mathf.Repeat(Bow + shape.BowSpeed * deltaTime, FullTurn);
        }
    }
}
