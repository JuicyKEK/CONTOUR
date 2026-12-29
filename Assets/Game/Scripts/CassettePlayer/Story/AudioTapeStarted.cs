using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using GBS.Steps;
using Game.Scripts.Instructions.Data;
using Game.Scripts.Instructions.Interfaces;
using GBS;
using UnityEngine;

namespace Game.Scripts.Instructions.Story
{
    /// <summary>
    /// Условие графа GBS: игрок включил кассету в плеере (выбрана эта кассета и идёт воспроизведение). Плеер живёт в сцене ядра,
    /// поэтому условие срабатывает, где бы игрок её ни включил. Сервис берётся через context.Resolve, как в MarkAudioTapeCompleted.
    /// </summary>
    [Serializable, GBSMenu("Audio Tapes/Tape Started")]
    public class AudioTapeStarted : GBSCondition
    {
        [Tooltip("Кассета, которую должен включить игрок.")]
        [SerializeField] private AudioTapeDefinitionSO m_Tape;

        public AudioTapeStarted()
        {
        }

        public AudioTapeStarted(AudioTapeDefinitionSO tape)
        {
            m_Tape = tape;
        }

        public override async UniTask WaitAsync(GBSConditionContext context, CancellationToken token)
        {
            var player = context.Story.Resolve<ICassettePlayer>();

            if (m_Tape == null || player == null)
            {
                Debug.LogWarning(m_Tape == null
                    ? "[GBS] Tape Started: не назначена кассета."
                    : $"[GBS] Tape Started: на сцене нет кассетного плеера - '{m_Tape.TapeId}' не дождаться.");
                await UniTask.Never(token);
                return;
            }

            await UniTask.WaitUntil(() => player.IsPlaying.CurrentValue && player.CurrentTape.CurrentValue == m_Tape,
                cancellationToken: token);
        }
    }
}
