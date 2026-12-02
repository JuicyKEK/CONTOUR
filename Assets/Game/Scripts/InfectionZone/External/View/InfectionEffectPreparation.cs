using UnityEngine;

namespace Game.Scripts.InfectionZone.External.View
{
    /// <summary>
    /// Очередь подготовки эффектов заражения заранее (плавление <see cref="InfectionCleanupMeltView"/>, разрастание
    /// <see cref="InfectionSpreadGrowView"/>): после загрузки локации каждый объект готовится в своём кадре, чтобы
    /// подготовка десятков объектов не собиралась в один длинный кадр.
    /// </summary>
    public static class InfectionEffectPreparation
    {
        private static int s_LastReservedFrame;

        /// <summary>
        /// Последний занятый кадр подготовки: пока он не прошёл, кто-то из объектов ещё ждёт своей подготовки.
        /// </summary>
        public static int LastReservedFrame => s_LastReservedFrame;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_LastReservedFrame = 0;
        }

        /// <summary>
        /// Сколько кадров подождать объекту, чтобы готовиться в своём, никем ещё не занятом кадре (не раньше следующего).
        /// </summary>
        public static int ReserveFrameDelay()
        {
            int frame = Mathf.Max(s_LastReservedFrame + 1, Time.frameCount + 1);
            s_LastReservedFrame = frame;
            return frame - Time.frameCount;
        }
    }
}
