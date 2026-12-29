using System;
using DG.Tweening;
using Game.Scripts.Basement.Controllers;
using Game.Scripts.Basement.Runtime.Core;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Basement.View
{
    /// <summary>
    /// Ход рукоятки рубильника или рычага (<see cref="PoweredSwitch"/>): переключили - идёт до упора, питания нет - дёргается
    /// и возвращается.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(135)]
    public class SwitchHandleView : MonoBehaviour, ISequence
    {
        [Serializable]
        private class Part
        {
            [Tooltip("Имя части в модели (Lever, Pointer).")]
            public string Name = "Lever";
            [Tooltip("Сама часть. Пусто - ищется по имени в этом же месте сцены.")]
            public Transform Target;
            [Tooltip("Ось поворота в осях части.")]
            public Vector3 Axis = Vector3.right;
            [Tooltip("Угол от положения в модели, пока не переключили, градусы.")]
            public float OffAngle;
            [Tooltip("Угол от положения в модели, когда переключили, градусы.")]
            public float OnAngle = 60f;

            [NonSerialized] public Quaternion Rest;
        }

        [SerializeField] private PoweredSwitch m_Switch;
        [SerializeField] private Part[] m_Parts = { new() };

        [Tooltip("Зона, на которую смотрит игрок. По ширине встаёт на первую часть - туда, где рукоятка у модели. Необязательно.")]
        [SerializeField] private BoxCollider m_Area;

        [Tooltip("За сколько секунд идёт до упора.")]
        [SerializeField, Min(0.01f)] private float m_Duration = 0.45f;
        [SerializeField] private Ease m_Ease = Ease.InBack;

        [Header("Отказ")]
        [Tooltip("Насколько рукоятка поддаётся, когда питания нет, в долях хода.")]
        [SerializeField, Range(0f, 0.5f)] private float m_RefuseShare = 0.13f;
        [SerializeField, Min(0.01f)] private float m_RefuseDuration = 0.4f;

        private readonly CompositeDisposable m_Disposables = new();
        private float m_Position;
        private Tween m_Tween;

        public void MethodInit()
        {
            foreach (var part in m_Parts)
            {
                part.Target = MechanismParts.Find(this, part.Target, part.Name);

                if (part.Target != null)
                {
                    part.Rest = part.Target.localRotation;
                }
            }

            if (m_Area != null && m_Parts.Length > 0 && m_Parts[0].Target != null)
            {
                var center = m_Area.center;
                center.x = m_Area.transform.InverseTransformPoint(m_Parts[0].Target.position).x;
                m_Area.center = center;
            }
        }

        public void MethodStart()
        {
            if (m_Switch == null)
            {
                Debug.LogWarning($"[{nameof(SwitchHandleView)}] {name}: не назначен рубильник или рычаг.", this);
                return;
            }

            SetPosition(m_Switch.IsOn.CurrentValue ? 1f : 0f);
            m_Switch.IsOn.Skip(1).Subscribe(Move).AddTo(m_Disposables);
            m_Switch.Refused.Subscribe(_ => Refuse()).AddTo(m_Disposables);
        }

        private void Move(bool isOn)
        {
            float target = isOn ? 1f : 0f;
            m_Tween?.Kill();

            if (m_Switch.IsRestoringState)
            {
                SetPosition(target);
                return;
            }

            m_Tween = DOTween.To(() => m_Position, SetPosition, target, m_Duration).SetEase(m_Ease);
        }

        private void Refuse()
        {
            m_Tween?.Kill();
            SetPosition(0f);
            m_Tween = DOTween.Sequence()
                .Append(DOTween.To(() => m_Position, SetPosition, m_RefuseShare, m_RefuseDuration * 0.25f).SetEase(Ease.OutQuad))
                .Append(DOTween.To(() => m_Position, SetPosition, 0f, m_RefuseDuration * 0.75f).SetEase(Ease.OutBounce));
        }

        private void SetPosition(float position)
        {
            m_Position = position;

            foreach (var part in m_Parts)
            {
                if (part.Target != null)
                {
                    part.Target.localRotation = part.Rest * Quaternion.AngleAxis(Mathf.LerpUnclamped(part.OffAngle, part.OnAngle, position), part.Axis);
                }
            }
        }

        private void OnDestroy()
        {
            m_Tween?.Kill();
            m_Disposables.Dispose();
        }
    }
}
