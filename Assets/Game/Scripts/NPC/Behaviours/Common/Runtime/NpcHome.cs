using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Common
{
    /// <summary>
    /// Место бота, который стоит, пока его не трогают: где его поставили в сцене и куда он смотрел. Ушёл оттуда - возвращается.
    /// </summary>
    public sealed class NpcHome
    {
        public NpcHome(Transform self)
        {
            Position = self.position;
            Rotation = self.rotation;
        }

        public Vector3 Position { get; }

        public Quaternion Rotation { get; }

        /// <summary>Бот ушёл с места и ещё не вернулся.</summary>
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
            blackboard.MoveTarget = Position;
            blackboard.MoveTargetRotation = Rotation;
            blackboard.MovePace = NpcPace.Calm;
            blackboard.MoveTargetKey = null;
            blackboard.IsMoveExact = true;
        }
    }
}
