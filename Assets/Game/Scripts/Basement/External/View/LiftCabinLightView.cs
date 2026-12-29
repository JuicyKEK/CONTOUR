using Game.Scripts.Basement.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Scripts.Basement.View
{
    /// <summary>
    /// Свет внутри кабины лифта (<see cref="LiftController"/>) не зависит от локации, иначе в поездке стены меняли бы цвет в
    /// тот кадр, когда игрока переносят из одной кабины в другую:
    ///  - рассеянный свет у кабины свой, а не локации: свет её лампы, отражённый от стен. Без него углы, куда лампа
    ///    светит вскользь, чёрные. Лампа моргает и гаснет (<see cref="LiftLampView"/>) - он вместе с ней;
    ///  - двери закрыты - кабину освещает только её лампа: у соседних ламп локации теней нет, и они светили бы сквозь двери.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(136)]
    public class LiftCabinLightView : MonoBehaviour, ISequence
    {
        [SerializeField] private LiftController m_Lift;
        [SerializeField] private LiftLampView m_Lamp;

        [Header("Что освещается")]
        [Tooltip("Кабина и панель.")]
        [SerializeField] private Renderer[] m_Renderers;
        [Tooltip("Створки. Отражённого света у них нет: их видно и снаружи, а туда он не выходит.")]
        [SerializeField] private Renderer[] m_Doors;

        [Header("Рассеянный свет")]
        [Tooltip("Когда лампа погасла.")]
        [SerializeField, ColorUsage(false)] private Color m_Ambient = new(0.05f, 0.05f, 0.05f);
        [Tooltip("Добавляется, когда лампа горит: её свет, отражённый от стен.")]
        [SerializeField, ColorUsage(false)] private Color m_Bounce = new(0.27f, 0.21f, 0.155f);

        [Header("Слои освещения (Rendering Layers)")]
        [Tooltip("Двери открыты: кабину освещают и лампы локации.")]
        [SerializeField] private RenderingLayerMask m_OpenLayers;
        [Tooltip("Двери закрыты: только лампа кабины. Этот слой должен быть и у неё.")]
        [SerializeField] private RenderingLayerMask m_ClosedLayers;

        private readonly CompositeDisposable m_Disposables = new();

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            ApplyAmbient(m_Doors, m_Ambient.linear);
            m_Lamp.Brightness
                .Subscribe(brightness => ApplyAmbient(m_Renderers, m_Ambient.linear + m_Bounce.linear * brightness))
                .AddTo(m_Disposables);
            m_Lift.DoorsClosed.Select(closed => closed >= 1f).DistinctUntilChanged().Subscribe(ApplyLayers).AddTo(m_Disposables);
        }

        private static void ApplyAmbient(Renderer[] renderers, Color color)
        {
            var probe = new SphericalHarmonicsL2();
            probe.AddAmbientLight(color);
            var probes = new[] { probe };
            var block = new MaterialPropertyBlock();

            foreach (var part in renderers)
            {
                part.lightProbeUsage = LightProbeUsage.CustomProvided;
                part.GetPropertyBlock(block);
                block.CopySHCoefficientArraysFrom(probes);
                part.SetPropertyBlock(block);
            }
        }

        private void ApplyLayers(bool isClosed)
        {
            uint layers = isClosed ? m_ClosedLayers : m_OpenLayers;
            SetLayers(m_Renderers, layers);
            SetLayers(m_Doors, layers);
        }

        private static void SetLayers(Renderer[] renderers, uint layers)
        {
            foreach (var part in renderers)
            {
                part.renderingLayerMask = layers;
            }
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
