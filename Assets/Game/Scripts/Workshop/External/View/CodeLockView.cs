using System.Collections.Generic;
using DG.Tweening;
using Game.Scripts.Basement.Runtime.Core;
using Game.Scripts.Workshop.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Workshop.View
{
    /// <summary>
    /// Вид кодового замка (<see cref="CodeLock"/>): вдавленные кнопки, цифры в окошке, лампочка и звуки. Части модели находятся по
    /// именам (Btn_0 ... Btn_9, Digit_1 ... Digit_4, Lamp), зоны нажатия сами встают на кнопки: модель можно заменить.
    /// Цифра в окошке - клетка общего листа с цифрами: рисунок сдвигается вдоль листа.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(135)]
    public class CodeLockView : MonoBehaviour, ISequence
    {
        private static readonly int s_BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int s_EmissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly int s_BaseMapTransform = Shader.PropertyToID("_BaseMap_ST");

        [SerializeField] private CodeLock m_Lock;
        [SerializeField] private CodeLockButton[] m_Buttons = System.Array.Empty<CodeLockButton>();

        [Header("Кнопки")]
        [Tooltip("Начало имени кнопки в модели, дальше идёт цифра.")]
        [SerializeField] private string m_CapName = "Btn_";
        [Tooltip("Куда и насколько вдавливается, м (в осях кнопки).")]
        [SerializeField] private Vector3 m_PressShift = new(0f, 0f, -0.006f);
        [Tooltip("За сколько секунд вдавливается и возвращается.")]
        [SerializeField, Min(0.02f)] private float m_PressDuration = 0.16f;

        [Header("Окошко и лампочка")]
        [Tooltip("Начало имени знака в окошке модели, дальше идёт его номер слева направо, с 1.")]
        [SerializeField] private string m_DigitName = "Digit_";
        [Tooltip("Сколько клеток на листе с цифрами. Клетки 0-9 - сами цифры.")]
        [SerializeField, Min(1)] private int m_SheetCells = 16;
        [Tooltip("Клетка листа на месте ненабранной цифры.")]
        [SerializeField, Min(0)] private int m_EmptyCell = 11;
        [Tooltip("Имя лампочки в модели.")]
        [SerializeField] private string m_LampName = "Lamp";
        [SerializeField] private Color m_IdleColor = new(0.25f, 0.02f, 0.02f);
        [SerializeField] private Color m_RejectColor = new(1f, 0.08f, 0.05f);
        [SerializeField] private Color m_AcceptColor = new(0.12f, 0.85f, 0.2f);
        [SerializeField, Min(0f)] private float m_Emission = 3f;
        [Tooltip("Сколько секунд горит красная, когда код неверный.")]
        [SerializeField, Min(0.1f)] private float m_RejectDuration = 1.1f;

        [Header("Звук")]
        [SerializeField] private AudioSource m_AudioSource;
        [SerializeField] private AudioClip m_PressClip;
        [SerializeField] private AudioClip m_RejectClip;
        [SerializeField] private AudioClip m_AcceptClip;

        private readonly CompositeDisposable m_Disposables = new();
        private readonly Dictionary<Transform, Vector3> m_CapRests = new();
        private readonly List<Renderer> m_Digits = new();
        private MaterialPropertyBlock m_Block;
        private Renderer m_Lamp;
        private Tween m_LampTween;

        public void MethodInit()
        {
            m_Block = new MaterialPropertyBlock();
            m_Lamp = FindRenderer(m_LampName);

            for (var digit = FindRenderer(m_DigitName + 1); digit != null; digit = FindRenderer(m_DigitName + (m_Digits.Count + 1)))
            {
                m_Digits.Add(digit);
            }

            foreach (var button in m_Buttons)
            {
                var cap = FindRenderer(m_CapName + button.Digit);

                if (cap != null)
                {
                    button.transform.position = GetFacePoint(cap);
                }
            }
        }

        private Renderer FindRenderer(string partName)
        {
            var part = MechanismParts.Find(this, null, partName);
            return part != null ? part.GetComponentInChildren<Renderer>() : null;
        }

        /// <summary>Середина лицевой стороны части: лицо замка - его ось Z.</summary>
        private Vector3 GetFacePoint(Renderer part)
        {
            var bounds = part.localBounds;
            var toLock = transform.worldToLocalMatrix * part.localToWorldMatrix;
            var center = toLock.MultiplyPoint3x4(bounds.center);
            var extents = bounds.extents;
            float depth = Mathf.Abs(toLock.m20) * extents.x + Mathf.Abs(toLock.m21) * extents.y + Mathf.Abs(toLock.m22) * extents.z;
            return transform.TransformPoint(new Vector3(center.x, center.y, center.z + depth));
        }

        public void MethodStart()
        {
            foreach (var button in m_Buttons)
            {
                var cap = MechanismParts.Find(this, null, m_CapName + button.Digit);

                if (cap != null)
                {
                    m_CapRests[cap] = cap.localPosition;
                }

                button.Pressed.Subscribe(_ => PressButton(cap)).AddTo(m_Disposables);
            }

            m_Lock.Input.Subscribe(ShowDigits).AddTo(m_Disposables);
            m_Lock.Rejected.Subscribe(_ => Reject()).AddTo(m_Disposables);
            ShowLamp(m_Lock.IsAccepted.CurrentValue ? m_AcceptColor : m_IdleColor);
            m_Lock.IsAccepted.Skip(1).Subscribe(_ => Accept()).AddTo(m_Disposables);
        }

        private void PressButton(Transform cap)
        {
            m_AudioSource.PlayOneShot(m_PressClip);

            if (cap == null)
            {
                return;
            }

            cap.DOKill();
            cap.localPosition = m_CapRests[cap];
            cap.DOLocalMove(m_CapRests[cap] + cap.localRotation * m_PressShift, m_PressDuration * 0.5f).SetLoops(2, LoopType.Yoyo);
        }

        private void ShowDigits(string input)
        {
            for (int i = 0; i < m_Digits.Count; i++)
            {
                int cell = i < input.Length ? input[i] - '0' : m_EmptyCell;
                m_Digits[i].GetPropertyBlock(m_Block);
                m_Block.SetVector(s_BaseMapTransform, new Vector4(1f, 1f, cell / (float)m_SheetCells, 0f));
                m_Digits[i].SetPropertyBlock(m_Block);
            }
        }

        private void Reject()
        {
            m_AudioSource.PlayOneShot(m_RejectClip);
            ShowLamp(m_RejectColor);
            m_LampTween?.Kill();
            m_LampTween = DOVirtual.DelayedCall(m_RejectDuration, () => ShowLamp(m_IdleColor), false);
        }

        private void Accept()
        {
            m_AudioSource.PlayOneShot(m_AcceptClip);
            m_LampTween?.Kill();
            ShowLamp(m_AcceptColor);
        }

        private void ShowLamp(Color color)
        {
            if (m_Lamp == null)
            {
                return;
            }

            m_Lamp.GetPropertyBlock(m_Block);
            m_Block.SetColor(s_BaseColor, color);
            m_Block.SetColor(s_EmissionColor, color * m_Emission);
            m_Lamp.SetPropertyBlock(m_Block);
        }

        private void OnDestroy()
        {
            m_LampTween?.Kill();

            foreach (var cap in m_CapRests.Keys)
            {
                cap.DOKill();
            }

            m_Disposables.Dispose();
        }
    }
}
