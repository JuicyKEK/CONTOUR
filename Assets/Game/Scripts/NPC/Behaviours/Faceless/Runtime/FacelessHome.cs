using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Faceless
{
    /// <summary>
    /// Место стоящего Faceless: где его поставили в сцене и куда он смотрел. После погони он возвращается сюда.
    /// </summary>
    public sealed class FacelessHome
    {
        private readonly Vector3 m_Position;
        private readonly Quaternion m_Rotation;

        public FacelessHome(Transform self)
        {
            m_Position = self.position;
            m_Rotation = self.rotation;
        }

        /// <summary>Монстр ушёл с места и ещё не вернулся.</summary>
        public bool IsAway { get; private set; }

        public void Leave()
        {
            IsAway = true;
        }

        public void Arrive()
        {
            IsAway = false;
        }

        /// <summary>Идти на место: спокойно, встать точно и повернуться, как стоял.</summary>
        public void SetAsMoveTarget(NpcBlackboard blackboard)
        {
            blackboard.MoveTarget = m_Position;
            blackboard.MoveTargetRotation = m_Rotation;
            blackboard.MovePace = NpcPace.Calm;
            blackboard.MoveTargetKey = null;
            blackboard.IsMoveExact = true;
        }
    }
}
