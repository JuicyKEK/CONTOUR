using System;
using Game.Scripts.Basement.Runtime.Interfaces;
using Game.Scripts.InteractionHints;
using Game.Scripts.InteractionObjects.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Basement.Controllers
{
    /// <summary>
    /// Паровой двигатель. Уголь в топку закидывают штатным взаимодействием с предметом (InteractWithKey на топке): двигатель
    /// разгорается, за Start Duration секунд набирает ход и даёт ток - на щитке загорается его лампочка. Гаснуть он не умеет.
    /// Огонь, ход и звук - SteamEngineFireView, SteamEngineMotionView, SteamEngineSoundView. Сохраняет SteamEngineStateSaver.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(110)]
    public class SteamEngineController : MonoBehaviour, ISteamEngine, ISequence, IUpdateSequence
    {
        [Tooltip("Номер двигателя: 1 или 2 - какая лампочка на щитке его.")]
        [SerializeField, Range(1, 2)] private int m_Number = 1;

        [Tooltip("Топка: взаимодействие с углём в руках.")]
        [SerializeField] private InteractWithKey m_Firebox;

        [Tooltip("За сколько секунд двигатель набирает полный ход и даёт ток.")]
        [SerializeField, Min(0.1f)] private float m_StartDuration = 7f;

        [Tooltip("Как набирает ход: по горизонтали время 0..1, по вертикали ход 0..1.")]
        [SerializeField] private AnimationCurve m_StartCurve = new(new Keyframe(0f, 0f, 0f, 0f), new Keyframe(0.2f, 0.06f), new Keyframe(1f, 1f, 0.6f, 0f));

        private readonly ReactiveProperty<bool> m_IsRunning = new(false);
        private readonly ReactiveProperty<bool> m_IsPowering = new(false);
        private IDisposable m_Subscription;
        private float m_Progress;

        public int Number => m_Number;
        public ReadOnlyReactiveProperty<bool> IsRunning => m_IsRunning;
        public ReadOnlyReactiveProperty<bool> IsPowering => m_IsPowering;
        public float Speed => m_IsRunning.Value ? Mathf.Clamp01(m_StartCurve.Evaluate(m_Progress)) : 0f;

        /// <summary>Состояние пришло из сохранения: виды встают сразу, без розжига и звука.</summary>
        public bool IsRestoringState { get; private set; }

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_Firebox == null)
            {
                Debug.LogWarning($"[SteamEngine] {name}: не назначена топка (InteractWithKey).", this);
                return;
            }

            m_Subscription = m_Firebox.InteractAction.Subscribe(_ => Ignite());
            UpdateFirebox();
        }

        public void CustomUpdate()
        {
            if (!m_IsRunning.Value || m_IsPowering.Value)
            {
                return;
            }

            m_Progress = Mathf.Min(1f, m_Progress + Time.deltaTime / m_StartDuration);

            if (m_Progress >= 1f)
            {
                m_IsPowering.Value = true;
            }
        }

        public void RestoreState(bool isRunning)
        {
            IsRestoringState = true;

            try
            {
                m_Progress = isRunning ? 1f : 0f;
                m_IsRunning.Value = isRunning;
                m_IsPowering.Value = isRunning;
                UpdateFirebox();
            }
            finally
            {
                IsRestoringState = false;
            }
        }

        private void Ignite()
        {
            if (m_IsRunning.Value)
            {
                return;
            }

            m_Progress = 0f;
            m_IsRunning.Value = true;
            UpdateFirebox();
        }

        /// <summary>В горящую топку уголь больше не закинуть.</summary>
        private void UpdateFirebox()
        {
            if (m_Firebox != null && m_Firebox.TryGetComponent(out Collider area))
            {
                area.enabled = !m_IsRunning.Value;
            }
        }

        private void OnDestroy()
        {
            m_Subscription?.Dispose();
            m_IsRunning.Dispose();
            m_IsPowering.Dispose();
        }
    }
}
