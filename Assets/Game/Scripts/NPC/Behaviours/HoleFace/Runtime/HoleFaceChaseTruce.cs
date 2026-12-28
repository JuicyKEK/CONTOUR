using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Interfaces;

namespace Game.Scripts.NPC.Behaviours.HoleFace
{
    /// <summary>
    /// Погоня HoleFace прощает игрока, который забежал за угол и смотрит на букет: бот терял его из виду, увидел снова и
    /// LookSeconds секунд следит за его взглядом. Смотрит на букет - погоня кончается: бот подходит и осматривает его, как
    /// если бы игрок пропустил только первое время. Не терял из виду - не прощает.
    /// </summary>
    public sealed class HoleFaceChaseTruce
    {
        private readonly INpcPlayerCheck m_Check;
        private readonly float m_HiddenSeconds;
        private readonly float m_LookSeconds;
        private bool m_IsActive;
        private float m_HiddenTime;
        private float m_LookTime;

        /// <param name="hiddenSeconds">Не видел игрока меньше - значит, не терял.</param>
        /// <param name="lookSeconds">Сколько следит за взглядом, увидев снова. 0 - не прощает никогда.</param>
        public HoleFaceChaseTruce(INpcPlayerCheck check, float hiddenSeconds, float lookSeconds)
        {
            m_Check = check;
            m_HiddenSeconds = hiddenSeconds;
            m_LookSeconds = lookSeconds;
        }

        /// <summary>Погоня началась. Нашёл игрока в поиске и снова погнался - та же погоня.</summary>
        public void Begin()
        {
            if (m_IsActive)
            {
                return;
            }

            m_IsActive = m_LookSeconds > 0f;
            m_HiddenTime = 0f;
            m_LookTime = 0f;
        }

        /// <summary>Погоня и поиск после неё кончились.</summary>
        public void End()
        {
            m_IsActive = false;
        }

        /// <summary>Раз в кадр, пока бот гонится или ищет. True - простил: дальше <see cref="Accept"/>.</summary>
        public bool Tick(bool canSeePlayer, float deltaTime)
        {
            if (!m_IsActive)
            {
                return false;
            }

            if (!canSeePlayer)
            {
                m_HiddenTime += deltaTime;
                m_LookTime = 0f;
                return false;
            }

            if (m_HiddenTime >= m_HiddenSeconds)
            {
                m_LookTime = m_LookSeconds;
            }

            m_HiddenTime = 0f;

            if (m_LookTime <= 0f)
            {
                return false;
            }

            m_LookTime -= deltaTime;
            return m_Check.IsMet;
        }

        /// <summary>
        /// Бот в поиске постоял, глядя на игрока, и готов снова погнаться: игрок сейчас смотрит на букет - прощает.
        /// </summary>
        public bool CanAcceptFound()
        {
            return m_IsActive && m_Check.IsMet;
        }

        /// <summary>Снимает агрессию. Возвращает, что бот делает дальше.</summary>
        public static NpcStateId Accept(NpcBlackboard blackboard)
        {
            blackboard.Controller.SetAggressive(false);
            blackboard.Controller.LogDebug("терял игрока в погоне, увидел - тот смотрит на букет: подходит осмотреть");
            return NpcStateId.Approach;
        }
    }
}
