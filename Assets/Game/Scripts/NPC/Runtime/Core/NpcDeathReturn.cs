using System;
using Cysharp.Threading.Tasks;
using Game.Scripts.Contracts;
using Game.Scripts.NPC.Runtime.Controllers;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Core
{
    /// <summary>
    /// Конец игры после убийства: экран темнеет, и игра возвращается к последнему сохранению, а без ядра с сохранениями (сцена
    /// запущена сама по себе) - перезагружается сцена.
    /// </summary>
    public sealed class NpcDeathReturn
    {
        private readonly NpcController m_Npc;
        private readonly IPlayerCheckpointService m_CheckpointService;

        /// <param name="checkpointService">Null - сохранений нет.</param>
        public NpcDeathReturn(NpcController npc, IPlayerCheckpointService checkpointService)
        {
            m_Npc = npc;
            m_CheckpointService = checkpointService;
        }

        /// <summary>
        /// Через delay секунд затемнить экран за fadeDuration и загрузиться. False - загрузки не будет: сохранений нет, а
        /// перезагружать сцену нельзя (canReloadScene).
        /// </summary>
        public async UniTask<bool> ReturnAsync(float delay, float fadeDuration, bool canReloadScene)
        {
            var token = m_Npc.destroyCancellationToken;
            await UniTask.Delay(TimeSpan.FromSeconds(delay), cancellationToken: token);
            await NpcScreenFade.FadeOutAsync(fadeDuration, token);

            if (m_CheckpointService != null)
            {
                m_CheckpointService.ReturnToLastSave();
                return true;
            }

            if (!canReloadScene)
            {
                Debug.LogWarning($"[NPC] {m_Npc.name}: игрок убит, но в сцене нет IPlayerCheckpointService (PlayerCheckpointController ядра игры) - " +
                                 "вернуться к сохранению нельзя (например, сцена запущена сама по себе, без ядра).", m_Npc);
                return false;
            }

            m_Npc.LogDebug("сохранений нет - перезагружаю сцену");
            NpcScreenFade.ReloadActiveScene();
            return true;
        }
    }
}
