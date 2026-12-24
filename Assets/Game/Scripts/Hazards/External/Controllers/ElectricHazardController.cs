using System;
using Cysharp.Threading.Tasks;
using Game.Scripts.Hazards.Runtime.Interfaces;
using Game.Scripts.InfectionZone.Runtime.Interfaces;
using Game.Scripts.LocationScene.Runtime.Interfaces;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.Player.External.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Hazards.External.Controllers
{
    /// <summary>
    /// Провода под током у ямы. Стоит на объекте с коллайдером-триггером - подходом к яме. Пока ток есть
    /// (<see cref="IsLive"/>), игрок, вошедший в триггер, погибает: управление отбирается (IPlayerCapture), вид
    /// показывает разряд (ElectricShockView), через Shock Duration секунд экран темнеет и игра возвращается к последнему
    /// сохранению - так же, как после убийства ботом (NpcController).
    /// Ток есть, пока заражение зоны не в диапазоне появления моста через яму (InfectionRangeObject моста): игрок заразил
    /// зону до появления моста - ток пропадает вместе с проводами (ElectricWiresView), к яме можно подойти. Своего порога
    /// нет - диапазон берётся у появления моста. Отдельно ничего не сохраняется: ток следует из уровня заражения зоны,
    /// а его сохраняет InfectionZoneSaveController.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(130)]
    public class ElectricHazardController : MonoBehaviour, IElectricHazard, ISequence, IUpdateSequence
    {
        private const int IgnoreRaycastLayer = 2;

        [Header("Ток")]
        [Tooltip("Зона заражения, от уровня которой зависит ток.")]
        [SerializeField] private MonoBehaviour m_ZoneSource; // должен реализовывать IInfectionZone

        [Tooltip("Появление моста через яму (InfectionRangeObject): пока заражение зоны в его диапазоне, тока нет.")]
        [SerializeField] private MonoBehaviour m_BridgeRangeSource; // должен реализовывать IInfectionRangeObject

        [Header("Удар током")]
        [Tooltip("Тег объекта игрока - его вход в триггер считается подходом к яме.")]
        [SerializeField] private string m_PlayerTag = "Player";

        [Tooltip("Сколько секунд игрока бьёт током (разряд и падение) до затемнения экрана.")]
        [SerializeField, Min(0.1f)] private float m_ShockDuration = 2.6f;

        [Tooltip("За сколько секунд экран темнеет перед возвратом к сохранению.")]
        [SerializeField, Min(0f)] private float m_FadeDuration = 1.2f;

        [Tooltip("Нет ядра игры с сохранениями (сцена запущена сама по себе) - перезагрузить сцену.")]
        [SerializeField] private bool m_ReloadSceneWithoutSave = true;

        [Header("Отладка")]
        [Tooltip("Писать в консоль, когда ток включается и отключается и когда игрока бьёт током.")]
        [SerializeField] private bool m_LogChanges = true;

        [Inject] private IPlayerCapture m_PlayerCapture;
        // В сцене без ядра игры сохранений нет.
        [Inject(IsOptional = true)] private IPlayerCheckpointService m_CheckpointService;

        private readonly CompositeDisposable m_Disposables = new();
        private readonly ReactiveProperty<bool> m_IsLive = new(false);
        private readonly ReactiveProperty<bool> m_IsShocking = new(false);
        private IInfectionZone m_Zone;
        private IInfectionRangeObject m_BridgeRange;
        private int m_PlayerOverlapCount;

        public ReadOnlyReactiveProperty<bool> IsLive => m_IsLive;
        public ReadOnlyReactiveProperty<bool> IsShocking => m_IsShocking;
        public float ShockDuration => m_ShockDuration;

        private void Reset()
        {
            var trigger = GetComponent<Collider>();

            if (trigger == null)
            {
                trigger = gameObject.AddComponent<BoxCollider>();
            }

            trigger.isTrigger = true;
            gameObject.layer = IgnoreRaycastLayer;
        }

        public void MethodInit()
        {
            m_Zone = m_ZoneSource as IInfectionZone;
            m_BridgeRange = m_BridgeRangeSource as IInfectionRangeObject;

            if (m_Zone == null)
            {
                Debug.LogError($"[ElectricHazard] {name}: m_ZoneSource должен реализовывать IInfectionZone - ток не включится.", this);
            }

            if (m_BridgeRange == null)
            {
                Debug.LogError($"[ElectricHazard] {name}: m_BridgeRangeSource должен реализовывать IInfectionRangeObject - ток не включится.", this);
            }
        }

        public void MethodStart()
        {
            // Уровень зоны к этому моменту уже восстановлен из сохранения или выставлен стартовый (зона - порядок 10).
            if (m_Zone == null || m_BridgeRange == null)
            {
                return;
            }

            m_Zone.InfectionLevel
                .Subscribe(UpdateLive)
                .AddTo(m_Disposables);
        }

        public void CustomUpdate()
        {
            if (m_PlayerOverlapCount == 0 || !m_IsLive.Value || m_IsShocking.Value || !isActiveAndEnabled)
            {
                return;
            }

            // Игрока уже схватил кто-то другой (бот, сюжет) - его смерть показывает тот.
            if (m_PlayerCapture != null && m_PlayerCapture.IsCaptured)
            {
                return;
            }

            Shock();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag(m_PlayerTag))
            {
                m_PlayerOverlapCount++;
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (m_PlayerOverlapCount > 0 && other.CompareTag(m_PlayerTag))
            {
                m_PlayerOverlapCount--;
            }
        }

        private void OnDisable()
        {
            // При выключении триггера Unity не присылает OnTriggerExit.
            m_PlayerOverlapCount = 0;
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
            m_IsLive.Dispose();
            m_IsShocking.Dispose();
        }

        /// <summary>
        /// Ток есть, пока заражение не в диапазоне появления моста (то же условие, что у InfectionRangeObject моста).
        /// </summary>
        private void UpdateLive(float infectionLevel)
        {
            bool isBridge = infectionLevel >= m_BridgeRange.MinInfectionPercent && infectionLevel <= m_BridgeRange.MaxInfectionPercent;
            bool isLive = !isBridge;

            if (m_IsLive.Value == isLive)
            {
                return;
            }

            m_IsLive.Value = isLive;
            Log(isLive
                ? $"ток включён: заражение {infectionLevel:0.##}%, моста нет (он появляется при {m_BridgeRange.MinInfectionPercent:0.##}..{m_BridgeRange.MaxInfectionPercent:0.##}%)"
                : $"ток отключён, провода пропали: заражение {infectionLevel:0.##}%, появился мост");
        }

        private void Shock()
        {
            m_IsShocking.Value = true;
            Log("игрок подошёл к проводам под током - удар током");

            if (m_PlayerCapture != null)
            {
                m_PlayerCapture.Capture(null);
            }
            else
            {
                Debug.LogWarning($"[ElectricHazard] {name}: у игрока нет PlayerCaptureController - управление при ударе током не отобрано.", this);
            }

            DeathSequenceAsync().Forget();
        }

        /// <summary>
        /// Смерть игрока, как после убийства ботом: разряд -> затемнение экрана -> возврат к последнему сохранению
        /// (без ядра игры с сохранениями - перезагрузка сцены).
        /// </summary>
        private async UniTaskVoid DeathSequenceAsync()
        {
            var token = destroyCancellationToken;
            await UniTask.Delay(TimeSpan.FromSeconds(m_ShockDuration), cancellationToken: token);
            await NpcScreenFade.FadeOutAsync(m_FadeDuration, token);

            if (m_CheckpointService != null)
            {
                m_CheckpointService.ReturnToLastSave();
                return;
            }

            if (!m_ReloadSceneWithoutSave)
            {
                Debug.LogWarning($"[ElectricHazard] {name}: игрок убит, но в сцене нет IPlayerCheckpointService (PlayerCheckpointController ядра игры) - " +
                                 "вернуться к сохранению нельзя (например, сцена запущена сама по себе, без ядра).", this);
                return;
            }

            Log("сохранений нет - перезагружаю сцену");
            NpcScreenFade.ReloadActiveScene();
        }

        private void Log(string message)
        {
            if (m_LogChanges)
            {
                Debug.Log($"[ElectricHazard] {name}: {message}", this);
            }
        }

        private void OnDrawGizmos()
        {
            if (!TryGetComponent(out BoxCollider box))
            {
                return;
            }

            // Красный - ток есть (в Play), жёлтый - в редакторе, серый - тока нет.
            bool isLive = !Application.isPlaying || m_IsLive.Value;
            var color = !Application.isPlaying ? new Color(1f, 0.8f, 0.1f) : isLive ? new Color(1f, 0.15f, 0.1f) : new Color(0.5f, 0.5f, 0.5f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(color.r, color.g, color.b, 0.2f);
            Gizmos.DrawCube(box.center, box.size);
            Gizmos.color = color;
            Gizmos.DrawWireCube(box.center, box.size);
        }
    }
}
