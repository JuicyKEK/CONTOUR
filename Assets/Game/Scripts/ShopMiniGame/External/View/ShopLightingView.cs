using System.Collections.Generic;
using DG.Tweening;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.ShopMiniGame.View
{
    /// <summary>
    /// Во время затемнения поднимает потолок только при проигрыше.
    /// После победы включает обычный свет, после поражения оставляет аварийный.
    /// </summary>
    [JDIMonoController]
    public class ShopLightingView : MonoBehaviour, ISequence
    {
        [Tooltip("Группы ламп магазина.")]
        [SerializeField] private List<LightBlinkController> m_LightGroups = new();

        [Tooltip("Через сколько секунд лампы мигают на нагнетании: случайно от X до Y.")]
        [SerializeField] private Vector2 m_SuspenseBlinkInterval = new(0.4f, 1.2f);

        [Header("Зал магазина")]
        [SerializeField] private Transform m_Ceiling;
        [SerializeField] private Transform m_SuspendedFixtures;
        [SerializeField] private GameObject m_LitTubes;
        [Tooltip("Лампа из общей группы. По ней синхронизируется свечение трубок при мигании.")]
        [SerializeField] private Light m_TubeLight;
        [SerializeField] private GameObject m_Emergency;
        [SerializeField] private GameObject m_UpperHall;
        [SerializeField, Min(0)] private float m_LiftHeight = 6.4f;
        [SerializeField, Min(0)] private float m_LiftSeconds = 1.35f;

        [Inject] private IShopMiniGame m_MiniGame;

        private readonly CompositeDisposable m_Disposables = new();
        private Tween m_BlinkTween;
        private Tween m_LiftTween;
        private Vector3 m_InitialCeiling;
        private Vector3 m_InitialFixtures;
        private float m_Lift;
        private bool m_Raised;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_Ceiling != null)
            {
                m_InitialCeiling = m_Ceiling.localPosition;
            }

            if (m_SuspendedFixtures != null)
            {
                m_InitialFixtures = m_SuspendedFixtures.localPosition;
            }

            // При восстановлении состояния не воспроизводим вспышку или подъём повторно.
            ApplyPhase(m_MiniGame.Phase.CurrentValue, true);
            m_MiniGame.Phase
                .Skip(1)
                .Subscribe(phase => ApplyPhase(phase, false))
                .AddTo(m_Disposables);
        }

        private void ApplyPhase(ShopMiniGamePhase phase, bool initial)
        {
            m_BlinkTween?.Kill();
            m_BlinkTween = null;

            bool blackout = phase == ShopMiniGamePhase.Blackout;
            bool lost = phase == ShopMiniGamePhase.Lost;
            bool raise = lost || (blackout && m_MiniGame.Outcome.CurrentValue == ShopMiniGameOutcome.Lost);

            if (blackout || lost)
            {
                TurnOffAll();
            }

            SetActive(m_LitTubes, !blackout && !lost);
            SetActive(m_Emergency, lost);
            SetActive(m_UpperHall, raise);

            if (initial || raise != m_Raised)
            {
                m_Raised = raise;
                m_LiftTween?.Kill();
                m_LiftTween = null;
                if (raise && !initial && m_LiftSeconds > 0f)
                {
                    m_LiftTween = DOTween.To(() => m_Lift, SetLift, m_LiftHeight, m_LiftSeconds)
                        .SetEase(Ease.InOutSine);
                }
                else
                {
                    SetLift(raise ? m_LiftHeight : 0f);
                }
            }

            if (phase == ShopMiniGamePhase.Suspense)
            {
                ScheduleBlink();
            }
            else if (phase == ShopMiniGamePhase.Won && !initial)
            {
                ForEachGroup(group => group.TurnOn());
            }
        }

        private void LateUpdate()
        {
            // LightBlinkController меняет Light.enabled в корутине.
            if (m_TubeLight != null)
            {
                SetActive(m_LitTubes, m_TubeLight.isActiveAndEnabled);
            }
        }

        private static void SetActive(GameObject target, bool active)
        {
            if (target != null && target.activeSelf != active)
            {
                target.SetActive(active);
            }
        }

        private void SetLift(float height)
        {
            m_Lift = height;
            Vector3 offset = Vector3.up * height;
            if (m_Ceiling != null)
            {
                m_Ceiling.localPosition = m_InitialCeiling + offset;
            }

            if (m_SuspendedFixtures != null)
            {
                m_SuspendedFixtures.localPosition = m_InitialFixtures + offset;
            }
        }

        private void ScheduleBlink()
        {
            float delay = Random.Range(m_SuspenseBlinkInterval.x, m_SuspenseBlinkInterval.y);

            m_BlinkTween = DOVirtual.DelayedCall(delay, () =>
            {
                ForEachGroup(group => group.TurnOn());
                ScheduleBlink();
            }, false);
        }

        private void ForEachGroup(System.Action<LightBlinkController> action)
        {
            foreach (var group in m_LightGroups)
            {
                // Мигание - корутина: на выключенном объекте её не запустить.
                if (group != null && group.isActiveAndEnabled)
                {
                    action(group);
                }
            }
        }

        private void TurnOffAll()
        {
            // Гасит и выключенные группы: TurnOff корутину не запускает (идущее мигание он останавливает сам).
            foreach (var group in m_LightGroups)
            {
                if (group != null)
                {
                    group.TurnOff();
                }
            }
        }

        private void OnDestroy()
        {
            m_BlinkTween?.Kill();
            m_LiftTween?.Kill();
            m_Disposables.Dispose();
        }
    }
}
