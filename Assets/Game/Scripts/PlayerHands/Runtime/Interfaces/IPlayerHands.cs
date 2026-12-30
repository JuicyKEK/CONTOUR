using Game.Scripts.PlayerHands.View;

namespace Game.Scripts.PlayerHands.Runtime.Interfaces
{
    /// <summary>
    /// Руки игрока перед камерой. Предмет просит взяться за свои точки хвата и отпустить их; когда руки дошли, видно по
    /// <see cref="HandsGrasp.Phase"/>.
    /// </summary>
    public interface IPlayerHands
    {
        /// <summary>
        /// Руки тянутся к точкам хвата и держатся за них, пока их не отпустят или не займёт другой предмет. false - сейчас
        /// рук не показать (игрока схватили).
        /// </summary>
        bool Take(HandsGrasp grasp);

        /// <summary>
        /// Отпустить. isSlipping - ладони срываются с предмета вперёд, а не убираются сразу. Эти точки уже не держат -
        /// ничего не происходит.
        /// </summary>
        void Release(HandsGrasp grasp, bool isSlipping = false);
    }
}