using DG.Tweening;
using Game.Scripts.InteractionObjects.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.InteractionObjects.View
{
    /// <summary>
    /// Полить цветок (InteractionUse): когда голова повернулась к горшку (InteractionUseCameraView), в него сверху льётся
    /// вода - струя частиц (эффект Water_Pour) отвесно падает из точки на Height метров над целью Target (земля в горшке).
    /// Когда голова начинает возвращаться, струя перестаёт литься, уже падающие капли долетают. Пока льётся - IsPouring
    /// (на него подписан звук, InteractionUsePourSound). Рук и лейки нет - видна только вода; если на объекте есть
    /// InteractionUseKettleView, струя льётся из носика чайника, который к ней подносится сам.
    /// </summary>
    [JDIMonoController]
    public class InteractionUsePourView : MonoBehaviour, ISequence
    {
        public ReadOnlyReactiveProperty<bool> IsPouring => m_IsPouring;

        /// <summary>
        /// Через сколько секунд от начала действия начинает литься (по нему встаёт чайник, InteractionUseKettleView).
        /// </summary>
        public float Delay => m_Delay;

        /// <summary>
        /// За сколько секунд до конца действия перестаёт литься.
        /// </summary>
        public float StopBeforeEnd => m_StopBeforeEnd;

        /// <summary>
        /// Откуда льётся струя (в мире): Height метров над целью.
        /// </summary>
        public Vector3 PourOrigin => m_Target != null ? m_Target.position + Vector3.up * m_Height : transform.position;

        [Tooltip("Действие с предметом. Пусто - на этом же объекте.")]
        [SerializeField] private InteractionUse m_Use;

        [Tooltip("Струя - система частиц эффекта Water_Pour (дочерний объект). Пока не льют, она не испускает капли.")]
        [SerializeField] private ParticleSystem m_Pour;

        [Tooltip("Куда льётся - точка на земле в горшке. Струя не длиннее, чем до неё.")]
        [SerializeField] private Transform m_Target;

        [Tooltip("С какой высоты над целью льётся, м.")]
        [SerializeField, Min(0.02f)] private float m_Height = 0.35f;

        [Tooltip("Через сколько секунд от начала действия начинает литься (голова уже почти повернулась к горшку).")]
        [SerializeField, Min(0f)] private float m_Delay = 0.8f;

        [Tooltip("За сколько секунд до конца действия перестаёт литься (тогда же голова начинает возвращаться).")]
        [SerializeField, Min(0f)] private float m_StopBeforeEnd = 0.5f;

        private readonly CompositeDisposable m_Disposables = new();
        private readonly ReactiveProperty<bool> m_IsPouring = new(false);
        private Sequence m_Sequence;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_Use == null)
            {
                TryGetComponent(out m_Use);
            }

            if (m_Use == null || m_Pour == null || m_Target == null)
            {
                Debug.LogWarning($"[{nameof(InteractionUsePourView)}] {name}: не назначены действие (InteractionUse), струя или цель.", this);
                return;
            }

            SetPouring(false);

            m_Use.IsUsing
                .Skip(1)
                .Where(isUsing => isUsing)
                .Subscribe(_ => Play())
                .AddTo(m_Disposables);
        }

        private void Play()
        {
            float pour = Mathf.Max(0f, m_Use.Duration - m_Delay - m_StopBeforeEnd);

            m_Sequence?.Kill();
            m_Sequence = DOTween.Sequence()
                .AppendInterval(m_Delay)
                .AppendCallback(StartPour)
                .AppendInterval(pour)
                .AppendCallback(() => SetPouring(false))
                .OnKill(() => m_Sequence = null);
        }

        private void StartPour()
        {
            // Струя падает отвесно из точки над целью.
            Transform pour = m_Pour.transform;
            pour.SetPositionAndRotation(m_Target.position + Vector3.up * m_Height, Quaternion.identity);

            // Капля живёт, пока падает до цели (+10 %, как у витрины, EnemyShowcasePour): дальше земли не уходит.
            ParticleSystem.MainModule main = m_Pour.main;
            float speed = main.startSpeed.constantMax;
            float gravity = Physics.gravity.magnitude * Mathf.Max(0.01f, main.gravityModifierMultiplier);
            float life = (-speed + Mathf.Sqrt(speed * speed + 2f * gravity * m_Height)) / gravity;
            main.startLifetime = life * 1.1f;

            SetPouring(true);
        }

        private void SetPouring(bool isPouring)
        {
            if (m_Pour != null)
            {
                ParticleSystem.EmissionModule emission = m_Pour.emission;
                emission.enabled = isPouring;

                if (isPouring && !m_Pour.isPlaying)
                {
                    m_Pour.Play();
                }
            }

            m_IsPouring.Value = isPouring;
        }

        private void OnDrawGizmosSelected()
        {
            if (m_Target == null)
            {
                return;
            }

            Vector3 from = m_Target.position + Vector3.up * m_Height;
            Gizmos.color = new Color(0.3f, 0.6f, 1f);
            Gizmos.DrawLine(from, m_Target.position);
            Gizmos.DrawWireSphere(m_Target.position, 0.03f);
        }

        private void OnDestroy()
        {
            m_Sequence?.Kill();
            m_Disposables.Dispose();
            m_IsPouring.Dispose();
        }
    }
}
