using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Scripts.Contracts;
using Game.Scripts.LocationScene.Runtime.Interfaces;
using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Core;
using GBS;
using GBS.Steps;
using UnityEngine;

namespace Game.Scripts.NPC.Story
{
    /// <summary>
    /// Условие сюжетного графа: игрока сейчас никто не преследует и не держит. Никто и не гнался - выполняется сразу; гнались -
    /// ждёт, пока все отстанут, и ещё немного. Ставится перед "Save/Save Game": сохранение посреди погони после загрузки
    /// вернуло бы игрока прямо к монстру.
    /// Сохранение, которое ждало, может наступить уже далеко от своей точки. Если точка стоит в переходной сцене, назначить её
    /// можно, только пока игрок в одной из двух локаций этого перехода: тогда укажите её в Checkpoint - условие подождёт и этого.
    /// Смотрит всех ботов загруженных сцен (NpcController), граф самого бота для этого не нужен.
    /// </summary>
    [Serializable, GBSMenu("NPC/Nobody Hunts Player")]
    public class NobodyHuntsPlayer : GBSCondition
    {
        private const int CheckIntervalMilliseconds = 250;

        [Tooltip("Если за игроком гнались: сколько секунд подряд должно быть спокойно.")]
        [SerializeField, Min(0f)] private float m_CalmSeconds = 3f;
        [Tooltip("Точка сохранения в переходной сцене: ждать, пока игрок будет в одной из локаций этого перехода. Пусто - не важно.")]
        [SerializeField, StoryKey(StoryKeyKind.Checkpoint)] private string m_Checkpoint;

        public NobodyHuntsPlayer()
        {
        }

        public NobodyHuntsPlayer(string checkpoint)
        {
            m_Checkpoint = checkpoint;
        }

        public override async UniTask WaitAsync(GBSConditionContext context, CancellationToken token)
        {
            if (IsReady(context.Story))
            {
                return;
            }

            float calm = 0f;

            while (calm < m_CalmSeconds)
            {
                await UniTask.Delay(CheckIntervalMilliseconds, cancellationToken: token);
                calm = IsReady(context.Story) ? calm + CheckIntervalMilliseconds * 0.001f : 0f;
            }
        }

        private bool IsReady(StoryContext story)
        {
            return !IsHunted(story) && IsCheckpointNear(story);
        }

        /// <summary>
        /// Точка загружена, и игрок в одной из локаций её перехода (или точка стоит в сцене самой локации).
        /// </summary>
        private bool IsCheckpointNear(StoryContext story)
        {
            if (string.IsNullOrEmpty(m_Checkpoint))
            {
                return true;
            }

            foreach (var checkpoint in story.ResolveAll<ILocationCheckpoint>())
            {
                if (checkpoint == null || checkpoint.CheckpointId != m_Checkpoint)
                {
                    continue;
                }

                var service = story.Resolve<ILocationSceneService>();
                var transition = service?.Catalog != null ? service.Catalog.FindTransitionByScenePath(checkpoint.ScenePath) : null;
                return transition == null || transition.GetOpposite(service.CurrentLocation.CurrentValue) != null;
            }

            return false;
        }

        private static bool IsHunted(StoryContext story)
        {
            var capture = story.Resolve<IPlayerCapture>();

            if (capture != null && capture.IsCaptured)
            {
                return true;
            }

            foreach (var npc in story.ResolveAll<NpcController>())
            {
                if (npc != null && npc.isActiveAndEnabled && npc.IsInitialized && IsHuntState(npc.CurrentState))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Бот заметил игрока, идёт к нему, гонится, ищет его после погони или нападает.</summary>
        private static bool IsHuntState(NpcStateId state)
        {
            switch (state)
            {
                case NpcStateId.Notice:
                case NpcStateId.Approach:
                case NpcStateId.Inspect:
                case NpcStateId.Threaten:
                case NpcStateId.Roar:
                case NpcStateId.Chase:
                case NpcStateId.GoToLastSeen:
                case NpcStateId.Search:
                case NpcStateId.Attack:
                case NpcStateId.Reach:
                case NpcStateId.ShelfHunt:
                    return true;

                default:
                    return false;
            }
        }
    }
}
