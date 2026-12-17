using Game.Scripts.NPC.Runtime.Core;

namespace Game.Scripts.NPC.Runtime.Interfaces
{
    /// <summary>
    /// Модуль поведения отдельного монстра рядом с NpcController: после стандартного набора состояний
    /// регистрирует свои (или подменяет стандартное с тем же Id).
    /// </summary>
    public interface INpcStateProvider
    {
        void RegisterStates(NpcStateMachine stateMachine, NpcBlackboard blackboard);
    }
}
