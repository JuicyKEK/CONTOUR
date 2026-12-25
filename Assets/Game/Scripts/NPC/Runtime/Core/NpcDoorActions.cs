using Cysharp.Threading.Tasks;
using Game.Scripts.InteractionObjects.Interfaces;
using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Data;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Core
{
    /// <summary>
    /// Что бот делает с дверями своей анимацией: выбивает с разбега и захлопывает рукой, не вставая. Открывает двери на ходу
    /// и проходит проёмы не он (NpcDoorNavigator, NpcDoorwayTraversal).
    /// </summary>
    public sealed class NpcDoorActions
    {
        private readonly NpcController m_Npc;
        private readonly NpcBlackboard m_Blackboard;
        private readonly NpcStateMachine m_StateMachine;
        private readonly NpcPose m_Pose;
        private readonly NpcClipAction m_ClipAction;

        public NpcDoorActions(NpcController npc, NpcBlackboard blackboard, NpcStateMachine stateMachine, NpcPose pose,
            NpcClipAction clipAction)
        {
            m_Npc = npc;
            m_Blackboard = blackboard;
            m_StateMachine = stateMachine;
            m_Pose = pose;
            m_ClipAction = clipAction;
        }

        /// <summary>Сколько дверей бот выбил.</summary>
        public int BreakCount { get; private set; }

        /// <summary>
        /// Выбить дверь с разбега. door - дверь или её проём: IBreakableDoor ищется в нём и его детях, потом в родителях.
        /// </summary>
        public bool Break(Transform door, NpcDoorBreakClip clip)
        {
            if (!clip.IsSet)
            {
                Debug.LogWarning($"[NPC] {m_Npc.name}: в профиле нет анимации 'Выбить дверь с разбега' - дверь '{door.name}' не выбить.", m_Npc);
                return false;
            }

            var breakable = door.GetComponentInChildren<IBreakableDoor>(true) ?? door.GetComponentInParent<IBreakableDoor>(true);

            if (breakable == null)
            {
                Debug.LogWarning($"[NPC] {m_Npc.name}: у '{door.name}' нет выбиваемой двери (IBreakableDoor) - анимация без двери.", m_Npc);
            }
            else if (breakable.IsBroken.CurrentValue)
            {
                m_Npc.SkipAction();
                m_Npc.LogDebug($"дверь '{door.name}' уже выбита - не выбивает");
                return true;
            }

            var self = m_Npc.transform;
            var direction = door.position - self.position;
            direction.y = 0f;
            direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : self.forward;
            var start = door.position - direction * clip.StartDistance;
            start.y = self.position.y;
            var startRotation = Quaternion.LookRotation(direction);

            // Бот уже стоит почти в начале (дошёл до точки перед дверью): доезжает до него плавно, без скачка в первом кадре.
            float startBlend = m_Pose.IsNear(start, startRotation) ? NpcPose.BlendSeconds : 0f;

            m_Npc.PlayAction(clip.AnimatorState, 0f, NpcStateId.Perform);
            m_Pose.Set(start, startRotation, startBlend);
            m_ClipAction.PlayFromStartIfExists(clip.AnimatorState);
            m_Npc.LogDebug($"выбивает дверь '{door.name}' с разбега {clip.StartDistance:0.##} м");
            BreakAsync(clip, breakable, m_Npc.ActionSerial).Forget();
            return true;
        }

        private async UniTaskVoid BreakAsync(NpcDoorBreakClip clip, IBreakableDoor door, int serial)
        {
            var timer = m_ClipAction.StartTimer(clip.AnimatorState);
            var token = m_Npc.destroyCancellationToken;
            await m_ClipAction.WaitAsync(serial, timer, clip.BreakTime, token);

            if (m_ClipAction.IsInterrupted(serial))
            {
                return;
            }

            if (door != null && !(door is Object doorObject && doorObject == null) && !door.IsBroken.CurrentValue)
            {
                door.Break();
            }

            BreakCount++;
            m_Npc.LogDebug("дверь выбита");
            await m_ClipAction.WaitAsync(serial, timer, clip.Duration, token);

            if (!m_ClipAction.IsInterrupted(serial))
            {
                m_ClipAction.Finish(clip.EndOffset, clip.ExitState);
            }
        }

        /// <summary>
        /// Бот может захлопнуть эту дверь рукой: он сидит на своей точке маршрута (поза, спокойное поведение), анимация есть,
        /// дверь открыта.
        /// </summary>
        public bool CanSlam(InteractionDoor door, NpcDoorSlamClip clip)
        {
            bool isSeated = m_Npc.CurrentState == NpcStateId.Patrol && m_Pose.IsHeld;
            return isSeated && clip.IsSet && door.IsOpen.CurrentValue;
        }

        /// <summary>
        /// Захлопнуть дверь рукой, не вставая (<see cref="CanSlam"/>).
        /// </summary>
        public void Slam(InteractionDoor door, NpcDoorSlamClip clip)
        {
            var self = m_Npc.transform;
            var position = self.position;
            var rotation = self.rotation;

            // Анимация - с первого кадра, переходом из той, что сейчас (он ест или пьёт, руки где угодно), как у других
            // действий: без рывка рук и головы. Корень и место те же - сидит.
            m_Npc.PlayAction(clip.AnimatorState, 0f, NpcStateId.Perform);
            m_Pose.Set(position, rotation, 0f);
            m_Npc.LogDebug($"тянется захлопнуть дверь '{door.name}'");
            SlamAsync(clip, door, m_Npc.ActionSerial).Forget();
        }

        private async UniTaskVoid SlamAsync(NpcDoorSlamClip clip, InteractionDoor door, int serial)
        {
            var timer = m_ClipAction.StartTimer(clip.AnimatorState);
            var token = m_Npc.destroyCancellationToken;
            await m_ClipAction.WaitAsync(serial, timer, clip.SlamTime, token);

            // Дверь захлопывается и тогда, когда анимацию перебили: сюжет ждёт закрытую дверь.
            if (door != null)
            {
                door.SlamShutAndLock();
            }

            m_Npc.LogDebug("дверь захлопнута");

            if (m_ClipAction.IsInterrupted(serial))
            {
                return;
            }

            await m_ClipAction.WaitAsync(serial, timer, clip.Duration, token);

            if (m_ClipAction.IsInterrupted(serial))
            {
                return;
            }

            // Анимация кончилась в позе, с которой началась: бот снова занят своими делами на ближайшей точке маршрута,
            // злость не сбрасывается.
            m_Npc.NotifyActionFinished();
            m_Blackboard.PatrolResumeNearest = true;
            m_StateMachine.ChangeState(m_Blackboard.CalmState);
        }
    }
}
