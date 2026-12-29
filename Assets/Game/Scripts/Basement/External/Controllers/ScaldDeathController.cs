using System;
using Cysharp.Threading.Tasks;
using Game.Scripts.Basement.Runtime.Interfaces;
using Game.Scripts.Contracts;
using Game.Scripts.NPC.Runtime.Core;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Basement.Controllers
{
    /// <summary>
    /// Смерть от струи пара или кипятка, одна на сцену: управление отбирается (IPlayerCapture), вид показывает ожог
    /// (ScaldDeathView), через Scald Duration секунд экран темнеет и игра возвращается к последнему сохранению - так же, как
    /// после удара током (ElectricHazardController). Пока игрока держит кто-то другой, струи его не убивают.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(130)]
    public class ScaldDeathController : MonoBehaviour, IScaldDeath, ISequence
    {
        [Tooltip("Сколько секунд длится ожог (белый и красный экран, падение) до затемнения.")]
        [SerializeField, Min(0.1f)] private float m_ScaldDuration = 1.9f;

        [Tooltip("За сколько секунд экран темнеет перед возвратом к сохранению.")]
        [SerializeField, Min(0f)] private float m_FadeDuration = 1f;

        [Tooltip("Нет ядра игры с сохранениями (сцена запущена сама по себе) - перезагрузить сцену.")]
        [SerializeField] private bool m_ReloadSceneWithoutSave = true;

        // В сцене без игрока умирать некому, в сцене без ядра игры нет сохранений.
        [Inject(IsOptional = true)] private IPlayerCapture m_PlayerCapture;
        [Inject(IsOptional = true)] private IPlayerCheckpointService m_CheckpointService;

        private readonly ReactiveProperty<bool> m_IsScalding = new(false);

        public ReadOnlyReactiveProperty<bool> IsScalding => m_IsScalding;
        public Vector3 Source { get; private set; }
        public float ScaldDuration => m_ScaldDuration;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
        }

        public void Scald(Vector3 source)
        {
            if (m_IsScalding.Value || m_PlayerCapture == null || m_PlayerCapture.IsCaptured)
            {
                return;
            }

            Source = source;
            m_PlayerCapture.Capture(null);
            m_IsScalding.Value = true;
            Debug.Log($"[ScaldDeath] игрока обварило струёй у {source}", this);
            DeathSequenceAsync().Forget();
        }

        private async UniTaskVoid DeathSequenceAsync()
        {
            var token = destroyCancellationToken;
            await UniTask.Delay(TimeSpan.FromSeconds(m_ScaldDuration), cancellationToken: token);
            await NpcScreenFade.FadeOutAsync(m_FadeDuration, token);

            if (m_CheckpointService != null)
            {
                m_CheckpointService.ReturnToLastSave();
            }
            else if (m_ReloadSceneWithoutSave)
            {
                NpcScreenFade.ReloadActiveScene();
            }
            else
            {
                Debug.LogWarning($"[ScaldDeath] {name}: игрок погиб, но сохранений нет (сцена запущена без ядра игры).", this);
            }
        }

        private void OnDestroy()
        {
            m_IsScalding.Dispose();
        }
    }
}
