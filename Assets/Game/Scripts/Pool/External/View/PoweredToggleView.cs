using DG.Tweening;
using Game.Scripts.Basement.Runtime.Core;
using Game.Scripts.Pool.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Pool.View
{
    /// <summary>
    /// Ручка (<see cref="PoweredToggle"/>): поворачивается и щёлкает. Питания нет - поддаётся чуть-чуть и возвращается.
    /// Что при этом светится и гудит - StoryGlowView.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(135)]
    public class PoweredToggleView : MonoBehaviour, ISequence
    {
        [SerializeField] private PoweredToggle m_Toggle;

        [Header("Ручка")]
        [SerializeField] private string m_KnobName = "Knob";
        [Tooltip("Ось поворота в осях ручки.")]
        [SerializeField] private Vector3 m_Axis = Vector3.forward;
        [Tooltip("Угол от положения «выключено», градусы.")]
        [SerializeField] private float m_OnAngle = 180f;
        [SerializeField, Min(0.01f)] private float m_Duration = 0.35f;
        [Tooltip("Насколько ручка поддаётся, когда питания нет, градусы.")]
        [SerializeField] private float m_RefuseAngle = 14f;

        [Header("Звук")]
        [SerializeField] private AudioSource m_AudioSource;
        [SerializeField] private AudioClip m_SwitchClip;
        [Tooltip("Питания нет.")]
        [SerializeField] private AudioClip m_RefuseClip;

        private readonly CompositeDisposable m_Disposables = new();
        private Transform m_Knob;
        private Quaternion m_Rest;
        private Tween m_Tween;
        private float m_Angle;

        public void MethodInit()
        {
            m_Knob = MechanismParts.Find(this, null, m_KnobName);

            if (m_Knob != null)
            {
                m_Rest = m_Knob.localRotation;
            }
        }

        public void MethodStart()
        {
            SetAngle(GetTarget(m_Toggle.IsOn.CurrentValue));
            m_Toggle.IsOn.Skip(1).Subscribe(Turn).AddTo(m_Disposables);
            m_Toggle.Refused.Subscribe(_ => Refuse()).AddTo(m_Disposables);
        }

        private void Turn(bool isOn)
        {
            m_Tween?.Kill();
            m_Tween = DOTween.To(() => m_Angle, SetAngle, GetTarget(isOn), m_Duration).SetEase(Ease.OutBack);
            m_AudioSource.PlayOneShot(m_SwitchClip);
        }

        private void Refuse()
        {
            float rest = GetTarget(m_Toggle.IsOn.CurrentValue);
            m_Tween?.Kill();
            m_Tween = DOTween.Sequence()
                .Append(DOTween.To(() => m_Angle, SetAngle, rest + m_RefuseAngle, m_Duration * 0.5f).SetEase(Ease.OutQuad))
                .Append(DOTween.To(() => m_Angle, SetAngle, rest, m_Duration * 0.5f).SetEase(Ease.InQuad));
            m_AudioSource.PlayOneShot(m_RefuseClip);
        }

        private float GetTarget(bool isOn)
        {
            return isOn ? m_OnAngle : 0f;
        }

        private void SetAngle(float angle)
        {
            m_Angle = angle;

            if (m_Knob != null)
            {
                m_Knob.localRotation = m_Rest * Quaternion.AngleAxis(angle, m_Axis);
            }
        }

        private void OnDestroy()
        {
            m_Tween?.Kill();
            m_Disposables.Dispose();
        }
    }
}
