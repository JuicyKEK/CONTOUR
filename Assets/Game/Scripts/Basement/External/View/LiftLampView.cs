using Game.Scripts.Basement.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Basement.View
{
    /// <summary>
    /// Лампа в кабине лифта (<see cref="LiftController"/>): горит ровно, моргает, когда пошли двери или тронулась кабина, и
    /// время от времени в поездке. На время переноса игрока в другую кабину гаснет совсем.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(135)]
    public class LiftLampView : MonoBehaviour, ISequence, IUpdateSequence
    {
        private static readonly int s_BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] private LiftController m_Lift;
        [SerializeField] private Light m_Light;
        [Tooltip("Плафон: его цвет гаснет вместе со светом.")]
        [SerializeField] private Renderer m_Lamp;

        [Header("Моргание")]
        [Tooltip("Через сколько секунд моргает в поездке: от и до.")]
        [SerializeField] private Vector2 m_BlinkInterval = new(0.7f, 2.2f);
        [Tooltip("Сколько секунд длится моргание: от и до.")]
        [SerializeField] private Vector2 m_BlinkDuration = new(0.04f, 0.14f);
        [Tooltip("Какая часть света остаётся, пока лампа моргает: от и до.")]
        [SerializeField] private Vector2 m_BlinkBrightness = new(0.15f, 0.6f);

        private readonly ReactiveProperty<float> m_Brightness = new(1f);
        private readonly CompositeDisposable m_Disposables = new();
        private MaterialPropertyBlock m_Block;
        private Color m_LampColor;
        private float m_Intensity;
        private float m_CurrentBlinkBrightness;
        private float m_BlinkEndTime;
        private float m_NextBlinkTime;

        /// <summary>Какая часть света горит: 1 - как обычно, 0 - погасла.</summary>
        public ReadOnlyReactiveProperty<float> Brightness => m_Brightness;

        public void MethodInit()
        {
            m_Block = new MaterialPropertyBlock();
            m_LampColor = m_Lamp.sharedMaterial.GetColor(s_BaseColorId);
            m_Intensity = m_Light.intensity;
        }

        public void MethodStart()
        {
            m_Lift.DoorsMoved.Subscribe(_ => Blink()).AddTo(m_Disposables);
            m_Lift.IsRiding.Where(isRiding => isRiding).Subscribe(_ => Blink()).AddTo(m_Disposables);
        }

        public void CustomUpdate()
        {
            if (m_Lift.IsRiding.CurrentValue && Time.time >= m_NextBlinkTime)
            {
                Blink();
            }

            SetBrightness(m_Lift.IsDark.CurrentValue ? 0f : Time.time < m_BlinkEndTime ? m_CurrentBlinkBrightness : 1f);
        }

        private void Blink()
        {
            m_CurrentBlinkBrightness = GetRandom(m_BlinkBrightness);
            m_BlinkEndTime = Time.time + GetRandom(m_BlinkDuration);
            m_NextBlinkTime = m_BlinkEndTime + GetRandom(m_BlinkInterval);
        }

        private void SetBrightness(float brightness)
        {
            if (Mathf.Approximately(m_Brightness.Value, brightness))
            {
                return;
            }

            m_Light.intensity = m_Intensity * brightness;
            m_Block.SetColor(s_BaseColorId, m_LampColor * brightness);
            m_Lamp.SetPropertyBlock(m_Block);
            m_Brightness.Value = brightness;
        }

        private static float GetRandom(Vector2 range)
        {
            return Random.Range(range.x, range.y);
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
            m_Brightness.Dispose();
        }
    }
}
