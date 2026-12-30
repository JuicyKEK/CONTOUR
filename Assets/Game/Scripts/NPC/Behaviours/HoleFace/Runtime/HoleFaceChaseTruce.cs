using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Interfaces;

namespace Game.Scripts.NPC.Behaviours.HoleFace
{
    /// <summary>
    /// Погоня HoleFace кончается, как только бот видит, что игрок смотрит на букет, - и в самой погоне, и в поиске после неё:
    /// бот подходит и осматривает его, как если бы игрок пропустил только первое время.
    /// </summary>
    public sealed class HoleFaceChaseTruce
    {
        private readonly INpcPlayerCheck m_Check;
        private bool m_IsActive;

        public HoleFaceChaseTruce(INpcPlayerCheck check)
        {
            m_Check = check;
        }

        /// <summary>Погоня началась. Нашёл игрока в поиске и снова погнался - та же погоня.</summary>
        public void Begin()
        {
            m_IsActive = true;
        }

        /// <summary>Погоня и поиск после неё кончились.</summary>
        public void End()
        {
            m_IsActive = false;
        }

        /// <summary>
        /// Раз в кадр, пока бот гонится или ищет, - до всего остального: иначе в этом же кадре он успеет схватить.
        /// True - простил: дальше <see cref="Accept"/>.
        /// </summary>
        public bool IsMet(NpcBlackboard blackboard)
        {
            return m_IsActive && blackboard.CanSeePlayer && m_Check.IsMet;
        }

        /// <summary>Снимает агрессию. Возвращает, что бот делает дальше.</summary>
        public static NpcStateId Accept(NpcBlackboard blackboard)
        {
            blackboard.Controller.SetAggressive(false);
            blackboard.Controller.LogDebug("в погоне увидел, что игрок смотрит на букет: подходит осмотреть");
            return NpcStateId.Approach;
        }
    }
}
