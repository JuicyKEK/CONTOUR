using Game.Scripts.Audio.Interfaces;
using Game.Scripts.Houses.Runtime.Core;
using Game.Scripts.Houses.Runtime.Data;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Houses.View
{
    /// <summary>
    /// Свободная створка на петле (дверца шкафа, форточка, сорванная дверь - не та, что открывает игрок): наклон водит её туда
    /// и обратно, удар распахивает, об упор она стучит (на IsPlaySound подписан SoundPlayer на этом же объекте).
    /// Пивот - на петле, ось петли - ось Y.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(158)]
    public class SwingingLeafView : SwayedPartView, ISoundPlay
    {
        [Tooltip("Куда от петли смотрит створка в её осях: (1, 0, 0) - вдоль X.")]
        [SerializeField] private Vector3 m_LeafDirection = Vector3.right;
        [Tooltip("Дальше этих углов от положения в сцене створка не идёт, градусы (вокруг Y).")]
        [SerializeField] private Vector2 m_Limits = new(-100f, 0f);

        private readonly Subject<Unit> m_IsPlaySound = new();
        private Quaternion m_StartRotation;
        private float m_Angle;
        private float m_Speed;

        public Subject<Unit> IsPlaySound => m_IsPlaySound;

        public override void MethodInit()
        {
            m_StartRotation = transform.localRotation;
        }

        protected override void OnHit(ColossusTarget target)
        {
            m_Speed += GetTurn(target.Outward) * Settings.LeafHitSpeed * target.Strength;
        }

        protected override void Swing(float deltaTime)
        {
            m_Speed += GetTurn(SwayRotation.ToLean(Sway.Upright)) * Settings.LeafPull * deltaTime;
            m_Speed *= Mathf.Exp(-Settings.LeafDrag * deltaTime);
            float angle = m_Angle + m_Speed * deltaTime;
            m_Angle = Mathf.Clamp(angle, m_Limits.x, m_Limits.y);

            if (!Mathf.Approximately(angle, m_Angle))
            {
                Bump();
            }

            transform.localRotation = m_StartRotation * Quaternion.Euler(0f, m_Angle, 0f);
        }

        /// <summary>Насколько сила по полу поворачивает створку вокруг петли: 1 - ровно поперёк неё.</summary>
        private float GetTurn(Vector3 force)
        {
            return Vector3.Dot(Vector3.Cross(transform.TransformDirection(m_LeafDirection.normalized), force), transform.up);
        }

        private void Bump()
        {
            if (Mathf.Abs(m_Speed) > Settings.LeafSoundSpeed)
            {
                m_IsPlaySound.OnNext(Unit.Default);
            }

            m_Speed *= -Settings.LeafBounce;
        }

        protected override void OnDestroy()
        {
            m_IsPlaySound.Dispose();
            base.OnDestroy();
        }
    }
}
