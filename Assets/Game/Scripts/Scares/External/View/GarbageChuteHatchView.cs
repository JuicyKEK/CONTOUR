using System;
using R3;
using UnityEngine;

namespace Game.Scripts.Scares
{
    /// <summary>
    /// Крышка люка мусоропровода: откидывается и закрывается по состоянию люка и звучит при этом. Открывается - падает с
    /// ускорением, ударяется и пару раз отскакивает. Когда открывать, решает <see cref="GarbageChuteHatch"/>.
    /// </summary>
    public sealed class GarbageChuteHatchView : IDisposable
    {
        private const float MinDuration = 0.01f;

        private readonly Transform m_Hatch;
        private readonly Vector3 m_HingeAxis;
        private readonly float m_OpenAngle;
        private readonly float m_OpenTime;
        private readonly float m_Bounce;
        private readonly float m_CloseTime;
        private readonly AudioSource m_OpenSound;
        private readonly AudioSource m_CloseSound;
        private readonly Quaternion m_Rest;
        private readonly IDisposable m_Subscription;

        private bool m_IsOpen;
        private float m_Timer;
        private float m_FromAngle;

        /// <summary>Текущий угол крышки, градусы.</summary>
        public float Angle { get; private set; }

        public GarbageChuteHatchView(Observable<bool> isOpen, Transform hatch, Vector3 hingeAxis, float openAngle, float openTime,
            float bounce, float closeTime, AudioSource openSound, AudioSource closeSound)
        {
            m_Hatch = hatch;
            m_HingeAxis = hingeAxis;
            m_OpenAngle = openAngle;
            m_OpenTime = openTime;
            m_Bounce = bounce;
            m_CloseTime = closeTime;
            m_OpenSound = openSound;
            m_CloseSound = closeSound;
            m_Rest = hatch != null ? hatch.localRotation : Quaternion.identity;

            // В начале крышка закрыта и стоит на месте.
            m_Subscription = isOpen
                .Skip(1)
                .Subscribe(StartMove);
        }

        public void Animate(float deltaTime)
        {
            m_Timer += deltaTime;
            Angle = m_IsOpen ? GetOpeningAngle() : GetClosingAngle();

            if (m_Hatch != null)
            {
                m_Hatch.localRotation = m_Rest * Quaternion.AngleAxis(Angle, m_HingeAxis);
            }
        }

        public void Dispose()
        {
            m_Subscription.Dispose();
        }

        private void StartMove(bool isOpen)
        {
            m_IsOpen = isOpen;
            m_Timer = 0f;
            m_FromAngle = Angle;
            Play(isOpen ? m_OpenSound : m_CloseSound);
        }

        private float GetOpeningAngle()
        {
            float fall = Mathf.Max(MinDuration, m_OpenTime);

            if (m_Timer < fall)
            {
                float progress = m_Timer / fall;
                return Mathf.Lerp(m_FromAngle, m_OpenAngle, progress * progress);
            }

            float bounceTime = m_Timer - fall;
            float decay = Mathf.Exp(-bounceTime * 6f);
            return m_OpenAngle - m_Bounce * Mathf.Abs(Mathf.Sin(bounceTime * Mathf.PI * 3.2f)) * decay;
        }

        private float GetClosingAngle()
        {
            float progress = Mathf.Clamp01(m_Timer / Mathf.Max(MinDuration, m_CloseTime));
            return Mathf.Lerp(m_FromAngle, 0f, progress * progress * (3f - 2f * progress));
        }

        private static void Play(AudioSource source)
        {
            if (source != null && source.clip != null)
            {
                source.Play();
            }
        }
    }
}
