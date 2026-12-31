using Game.Scripts.Houses.Runtime.Core;
using Game.Scripts.NPC.Behaviours.Common.Controllers;
using Game.Scripts.NPC.Behaviours.CrabShell;
using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;

namespace Game.Scripts.Houses.Controllers
{
    /// <summary>
    /// Собака в подвешенном доме: перед тем как схватить игрока, ищет вокруг него свободную полосу пола под клип убийства - в нём
    /// игрок падает на спину на 1,55 м. Поиск места - тот же, что у CrabShell (CrabShellKillRoom): поворот вокруг игрока, тесно в
    /// любую сторону - небольшой сдвиг. Без него в узких комнатах камера игрока оказывалась за стеной. От домов не зависит:
    /// годится любому боту с атакой "Убийство", настройки места - свои у каждого.
    /// </summary>
    [DisallowMultipleComponent]
    public class HouseDogKillRoom : NpcBehaviourModule
    {
        [Tooltip("Действуют только поля раздела «Убийство».")]
        [SerializeField] private CrabShellSettingsSO m_Settings;
        [Tooltip("Тесно: за сколько секунд бот вместе с игроком съезжает на свободное место; с большим поворотом - до 1,8 раза " +
                 "дольше (HouseDogAttackState). 0 - сразу, как у CrabShell.")]
        [SerializeField, Range(0f, 0.5f)] private float m_ShiftSeconds;

        protected override void RegisterOwnStates(NpcStateMachine stateMachine, NpcBlackboard blackboard)
        {
            if (m_Settings == null)
            {
                Debug.LogWarning($"[NPC] '{name}': не заданы настройки места под убийство - бот хватает как стоит.", this);
                return;
            }

            var room = new CrabShellKillRoom(m_Settings, transform);
            float distance = KillDistance(blackboard);

            if (m_ShiftSeconds > 0f)
            {
                stateMachine.Register(new HouseDogAttackState(room, distance, m_ShiftSeconds));
            }
            else
            {
                stateMachine.Register(new CrabShellAttackState(room, distance));
            }
        }

        // На каком расстоянии от игрока бот хватает: Distance первой включённой анимации убийства, иначе Catch Distance типа.
        private static float KillDistance(NpcBlackboard blackboard)
        {
            var profile = blackboard.Definition.AnimationProfile;

            if (profile != null)
            {
                foreach (var clip in profile.KillClips)
                {
                    if (clip.IsUsed && clip.Distance > 0f)
                    {
                        return clip.Distance;
                    }
                }
            }

            return blackboard.Definition.CatchDistance;
        }
    }
}
