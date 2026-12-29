using System;
using Game.Scripts.Basement.Runtime.Data;
using Game.Scripts.Basement.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Basement.Controllers
{
    /// <summary>
    /// Струя пара или кипятка поперёк прохода. Бьёт до переключения насоса или после него: когда струям смениться,
    /// решает сюжет (<see cref="IBasementStory"/>), а если струи в сцене меняются группами - переключатель группы
    /// (<see cref="SteamJetSwitch"/> на любом из родителей струи). Сменились: старая гаснет за Fade Duration, новая сначала дрожит и свистит Warning Duration секунд и только
    /// потом бьёт. Игрок в зоне (триггер этого объекта) при бьющей струе погибает - об этом струя сообщает
    /// <see cref="IScaldDeath"/>. Монстрам струя не мешает.
    /// Сама ничего не сохраняет: какой струе бить, следует из сюжета, а при загрузке она сразу стоит в нужном виде.
    /// Как выглядит и звучит - SteamJetView и SteamJetSoundView.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(131)]
    public class SteamJetController : MonoBehaviour, ISequence, IUpdateSequence
    {
        private const int IgnoreRaycastLayer = 2;

        [Tooltip("Когда бьёт: до переключения насоса или после.")]
        [SerializeField] private SteamJetTime m_Time = SteamJetTime.BeforeSwitch;

        [Tooltip("Пар или кипяток.")]
        [SerializeField] private SteamJetKind m_Kind = SteamJetKind.Steam;

        [Tooltip("Сколько секунд новая струя дрожит и свистит, прежде чем ударить. В это время она не убивает.")]
        [SerializeField, Min(0f)] private float m_WarningDuration = 2f;

        [Tooltip("За сколько секунд струя гаснет.")]
        [SerializeField, Min(0.1f)] private float m_FadeDuration = 2.5f;

        [SerializeField] private string m_PlayerTag = "Player";

        // Сюжета или смерти от пара в сцене может не быть (черновик): струя тогда просто бьёт.
        [Inject(IsOptional = true)] private IBasementStory m_Story;
        [Inject(IsOptional = true)] private IScaldDeath m_ScaldDeath;

        private readonly ReactiveProperty<SteamJetPhase> m_Phase = new(SteamJetPhase.Off);
        private IDisposable m_Subscription;
        private float m_PhaseTime;
        private int m_PlayerOverlapCount;

        public ReadOnlyReactiveProperty<SteamJetPhase> Phase => m_Phase;
        public SteamJetKind Kind => m_Kind;

        /// <summary>Какая часть предупреждения или угасания прошла, 0..1.</summary>
        public float PhaseProgress => m_Phase.Value switch
        {
            SteamJetPhase.Warning => m_WarningDuration > 0f ? Mathf.Clamp01(m_PhaseTime / m_WarningDuration) : 1f,
            SteamJetPhase.Fading => Mathf.Clamp01(m_PhaseTime / m_FadeDuration),
            _ => 0f
        };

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
        }

        public void MethodStart()
        {
            // Сюжет к этому моменту уже помнит, сменились ли струи: эта сразу бьёт или её нет.
            var group = GetComponentInParent<SteamJetSwitch>();
            var switched = group != null ? group.IsSwitched : m_Story?.AreJetsSwitched;
            bool isSwitched = switched != null && switched.CurrentValue;
            SetPhase(IsWorking(isSwitched) ? SteamJetPhase.On : SteamJetPhase.Off);
            m_Subscription = switched?.Skip(1).Subscribe(OnJetsSwitched);
        }

        public void CustomUpdate()
        {
            m_PhaseTime += Time.deltaTime;

            switch (m_Phase.Value)
            {
                case SteamJetPhase.Warning when m_PhaseTime >= m_WarningDuration:
                    SetPhase(SteamJetPhase.On);
                    break;
                case SteamJetPhase.Fading when m_PhaseTime >= m_FadeDuration:
                    SetPhase(SteamJetPhase.Off);
                    break;
                case SteamJetPhase.On when m_PlayerOverlapCount > 0 && isActiveAndEnabled:
                    m_ScaldDeath?.Scald(transform.position);
                    break;
            }
        }

        private bool IsWorking(bool isSwitched)
        {
            return isSwitched == (m_Time == SteamJetTime.AfterSwitch);
        }

        private void OnJetsSwitched(bool isSwitched)
        {
            bool isWorking = IsWorking(isSwitched);
            bool isOn = m_Phase.Value is SteamJetPhase.On or SteamJetPhase.Warning;

            if (isWorking != isOn)
            {
                SetPhase(isWorking ? SteamJetPhase.Warning : SteamJetPhase.Fading);
            }
        }

        private void SetPhase(SteamJetPhase phase)
        {
            m_PhaseTime = 0f;
            m_Phase.Value = phase;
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
            m_Subscription?.Dispose();
            m_Phase.Dispose();
        }

        private void OnDrawGizmos()
        {
            if (!TryGetComponent(out BoxCollider box))
            {
                return;
            }

            // Красная - бьёт до переключения, голубая - после.
            var color = m_Time == SteamJetTime.BeforeSwitch ? new Color(1f, 0.25f, 0.15f) : new Color(0.2f, 0.7f, 1f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(color.r, color.g, color.b, 0.15f);
            Gizmos.DrawCube(box.center, box.size);
            Gizmos.color = color;
            Gizmos.DrawWireCube(box.center, box.size);
        }
    }
}
