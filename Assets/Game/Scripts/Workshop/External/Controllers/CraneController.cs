using System;
using DG.Tweening;
using Game.Scripts.Workshop.Runtime.Data;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Workshop.Controllers
{
    /// <summary>
    /// Мостовой кран: мост едет вдоль цеха (ось X крана), тележка поперёк (Z), крюк вниз и вверх (Y). Приезжает к плите,
    /// опускает крюк рядом с её петлёй, заводит его в петлю сбоку, поднимает плиту и держит: проход под ней открыт насовсем.
    /// Куда ехать, кран считает сам по петле плиты, поэтому плиту и сам кран можно двигать руками.
    /// Плита только поднимается, вниз и вбок к игроку не идёт: придавить она не может.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(130)]
    public class CraneController : StoryMechanism, IUpdateSequence
    {
        [Header("Части крана")]
        [Tooltip("Мост: едет вдоль X этого объекта.")]
        [SerializeField] private Transform m_Bridge;
        [Tooltip("Тележка, дочерняя мосту: едет вдоль Z.")]
        [SerializeField] private Transform m_Trolley;
        [Tooltip("Точка на тележке, с которой сходят тросы: вокруг неё качается груз. Дочерняя тележке.")]
        [SerializeField] private Transform m_Swing;
        [Tooltip("Крюк с тросами, дочерний точке качания: ходит вдоль Y.")]
        [SerializeField] private Transform m_Hook;
        [Tooltip("Место на крюке, где он держит петлю плиты.")]
        [SerializeField] private Transform m_Grip;
        [Tooltip("Тросы: опора внизу, у крюка. Тянутся вверх до точки качания.")]
        [SerializeField] private Transform[] m_Cables = Array.Empty<Transform>();

        [Header("Плита")]
        [Tooltip("Плита, которую поднимает кран: объект сцены.")]
        [SerializeField] private Transform m_Load;
        [Tooltip("Петля на плите: сюда приходит крюк. Дочерняя плите.")]
        [SerializeField] private Transform m_LoadPoint;
        [Tooltip("На сколько поднимает, м.")]
        [SerializeField, Min(0f)] private float m_LiftHeight = 2.7f;

        [Header("Движение")]
        [Tooltip("Через сколько секунд после рычага кран трогается.")]
        [SerializeField, Min(0f)] private float m_StartDelay = 0.8f;
        [Tooltip("Скорость моста и тележки, м/с.")]
        [SerializeField, Min(0.1f)] private float m_TravelSpeed = 1.8f;
        [Tooltip("Скорость пустого крюка, м/с.")]
        [SerializeField, Min(0.1f)] private float m_LowerSpeed = 1.2f;
        [Tooltip("Крюк опускается рядом с петлёй, на столько не доехав до неё, м. Зев крюка смотрит вдоль +X крана.")]
        [SerializeField, Min(0f)] private float m_ApproachDistance = 0.3f;
        [Tooltip("На сколько ниже петли держит крюк, пока заводит его, м: носок проходит под её верхом, низ крюка - над плитой.")]
        [SerializeField, Min(0f)] private float m_ApproachDepth = 0.176f;
        [Tooltip("Скорость моста, когда он заводит крюк в петлю, м/с.")]
        [SerializeField, Min(0.05f)] private float m_ApproachSpeed = 0.2f;
        [Tooltip("Сколько секунд цепляет плиту.")]
        [SerializeField, Min(0f)] private float m_HitchDuration = 1f;
        [Tooltip("Скорость подъёма плиты, м/с.")]
        [SerializeField, Min(0.1f)] private float m_LiftSpeed = 0.55f;

        [Header("Плита качается")]
        [Tooltip("Наклон сразу после подъёма, градусы. Качается только вдоль цеха: ряд плит она не заденет.")]
        [SerializeField, Range(0f, 5f)] private float m_SwingAngle = 0.9f;
        [Tooltip("Наклон, когда успокоилась, градусы.")]
        [SerializeField, Range(0f, 2f)] private float m_CalmSwingAngle = 0.15f;
        [Tooltip("За сколько секунд успокаивается.")]
        [SerializeField, Min(0.1f)] private float m_SwingCalmTime = 14f;
        [SerializeField, Min(0.1f)] private float m_SwingPeriod = 3.6f;

        private readonly ReactiveProperty<CraneStage> m_Stage = new(CraneStage.Idle);
        private float[] m_CableLengths;
        private float m_SwingTime;
        private Sequence m_Motion;

        public ReadOnlyReactiveProperty<CraneStage> Stage => m_Stage;

        public override void MethodInit()
        {
            m_CableLengths = new float[m_Cables.Length];

            for (int i = 0; i < m_Cables.Length; i++)
            {
                m_CableLengths[i] = GetModelLength(m_Cables[i]);
            }

            StretchCables();
        }

        public void CustomUpdate()
        {
            if (m_Stage.Value == CraneStage.Hold)
            {
                m_SwingTime += Time.deltaTime;
                UpdateSwing();
            }
            else if (m_Motion != null)
            {
                StretchCables();
            }
        }

        protected override void PlayMotion()
        {
            var shift = GetShift();
            var bridge = m_Bridge.localPosition + Vector3.right * shift.x;
            var besideLoop = bridge + Vector3.left * m_ApproachDistance;
            var trolley = m_Trolley.localPosition + Vector3.forward * shift.z;
            float low = m_Hook.localPosition.y + shift.y;
            float underLoop = low - m_ApproachDepth;

            m_Motion = DOTween.Sequence()
                .AppendInterval(m_StartDelay)
                .AppendCallback(() => m_Stage.Value = CraneStage.Travel)
                .Append(m_Bridge.DOLocalMove(besideLoop, Mathf.Abs(shift.x - m_ApproachDistance) / m_TravelSpeed).SetEase(Ease.InOutSine))
                .Join(m_Trolley.DOLocalMove(trolley, Mathf.Abs(shift.z) / m_TravelSpeed).SetEase(Ease.InOutSine))
                .AppendCallback(() => m_Stage.Value = CraneStage.Lower)
                .Append(m_Hook.DOLocalMoveY(underLoop, Mathf.Abs(shift.y - m_ApproachDepth) / m_LowerSpeed).SetEase(Ease.InOutSine))
                .AppendCallback(() => m_Stage.Value = CraneStage.Approach)
                .Append(m_Bridge.DOLocalMove(bridge, m_ApproachDistance / m_ApproachSpeed).SetEase(Ease.InOutSine))
                .Append(m_Hook.DOLocalMoveY(low, m_ApproachDepth / m_LiftSpeed).SetEase(Ease.InOutSine))
                .AppendCallback(Hitch)
                .AppendInterval(m_HitchDuration)
                .AppendCallback(() => m_Stage.Value = CraneStage.Lift)
                .Append(m_Hook.DOLocalMoveY(low + m_LiftHeight, m_LiftHeight / m_LiftSpeed).SetEase(Ease.InOutSine))
                .AppendCallback(() => m_Stage.Value = CraneStage.Hold)
                .SetLink(gameObject);
        }

        protected override void SetFinished()
        {
            var shift = GetShift();
            m_Bridge.localPosition += Vector3.right * shift.x;
            m_Trolley.localPosition += Vector3.forward * shift.z;
            m_Hook.localPosition += Vector3.up * shift.y;
            m_Load.SetParent(m_Hook, true);
            m_Hook.localPosition += Vector3.up * m_LiftHeight;
            // Давно успокоилась.
            m_SwingTime = m_SwingCalmTime * 5f;
            m_Stage.Value = CraneStage.Hold;
            UpdateSwing();
        }

        private void Hitch()
        {
            m_Load.SetParent(m_Hook, true);
            m_Stage.Value = CraneStage.Hitch;
        }

        /// <summary>На сколько надо сдвинуть мост (x), тележку (z) и крюк (y), чтобы крюк пришёл к петле.</summary>
        private Vector3 GetShift()
        {
            return transform.InverseTransformPoint(m_LoadPoint.position) - transform.InverseTransformPoint(m_Grip.position);
        }

        private void UpdateSwing()
        {
            float angle = m_CalmSwingAngle + (m_SwingAngle - m_CalmSwingAngle) * Mathf.Exp(-3f * m_SwingTime / m_SwingCalmTime);
            m_Swing.localRotation = Quaternion.Euler(0f, 0f, angle * Mathf.Sin(m_SwingTime * 2f * Mathf.PI / m_SwingPeriod));
            StretchCables();
        }

        private void StretchCables()
        {
            for (int i = 0; i < m_Cables.Length; i++)
            {
                var scale = m_Cables[i].localScale;
                scale.y = GetCableLength(m_Cables[i]) / m_CableLengths[i];
                m_Cables[i].localScale = scale;
            }
        }

        /// <summary>Длина троса в модели, при масштабе 1: от его опоры до верхнего конца.</summary>
        private static float GetModelLength(Transform cable)
        {
            float top = 0.01f;

            foreach (var part in cable.GetComponentsInChildren<Renderer>())
            {
                var bounds = part.localBounds;
                var toCable = cable.worldToLocalMatrix * part.localToWorldMatrix;
                var extents = bounds.extents;
                float height = Mathf.Abs(toCable.m10) * extents.x + Mathf.Abs(toCable.m11) * extents.y + Mathf.Abs(toCable.m12) * extents.z;
                top = Mathf.Max(top, toCable.MultiplyPoint3x4(bounds.center).y + height);
            }

            return top;
        }

        private float GetCableLength(Transform cable)
        {
            return Mathf.Max(0.01f, -m_Swing.InverseTransformPoint(cable.position).y);
        }

        private void OnDestroy()
        {
            m_Motion?.Kill();
            m_Stage.Dispose();
        }

        private void OnDrawGizmosSelected()
        {
            if (m_LoadPoint == null || m_Grip == null)
            {
                return;
            }

            // Откуда и куда придёт крюк.
            Gizmos.color = new Color(1f, 0.7f, 0.1f);
            Gizmos.DrawWireSphere(m_LoadPoint.position, 0.15f);
            Gizmos.DrawLine(m_Grip.position, m_LoadPoint.position);
        }
    }
}
