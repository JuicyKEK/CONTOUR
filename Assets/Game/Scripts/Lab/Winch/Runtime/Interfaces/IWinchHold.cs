using UnityEngine;

namespace Game.Scripts.Lab.Runtime.Interfaces
{
    /// <summary>
    /// Цепь лебёдки, которая держит оковы цели (IWinchTarget): откуда она выходит, какой длины, и как её отпустить.
    /// </summary>
    public interface IWinchHold
    {
        /// <summary>Откуда выходит цепь (выход цепи на лебёдке).</summary>
        Vector3 Anchor { get; }

        /// <summary>Длина цепи: от выхода цепи до точки на теле в миг захвата, плюс запас из настроек лебёдки.</summary>
        float ChainLength { get; }

        /// <summary>Цель вырвалась из этих оков: цепь сматывается, лебёдку можно заводить снова (стопор снимать не надо).</summary>
        void Release();
    }
}
