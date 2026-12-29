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
    ///  - рассеянный свет у кабины свой, а не локации;
    ///  - двери закрыты - кабину освещает только её лампа: у соседних ламп локации теней нет, и они светили бы сквозь двери.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(136)]
    public class LiftCabinLightView : MonoBehaviour, ISequence
    {
        [SerializeField] private LiftController m_Lift;

        [Tooltip("Что освещается: кабина, створки, панель.")]
        [SerializeField] private Renderer[] m_Renderers;
        [Tooltip("Рассеянный свет в кабине.")]
        [SerializeField, ColorUsage(false, true)] private Color m_Ambient = new(0.05f, 0.05f, 0.05f);

        [Header("Слои освещения (Rendering Layers)")]
        [Tooltip("Двери открыты: кабину освещают и лампы локации.")]
        [SerializeField] private RenderingLayerMask m_OpenLayers;
        [Tooltip("Двери закрыты: только лампа кабины. Этот слой должен быть и у неё.")]
        [SerializeField] private RenderingLayerMask m_ClosedLayers;

        private readonly CompositeDisposable m_Disposables = new();

        public void MethodInit()
        {
            ApplyAmbient();
        }

        public void MethodStart()
        {
            m_Lift.DoorsClosed.Select(closed => closed >= 1f).DistinctUntilChanged().Subscribe(ApplyLayers).AddTo(m_Disposables);
        }

        private void ApplyAmbient()
        {
            var probe = new SphericalHarmonicsL2();
            probe.AddAmbientLight(m_Ambient.linear);
            var probes = new[] { probe };
            var block = new MaterialPropertyBlock();

            foreach (var part in m_Renderers)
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

            foreach (var part in m_Renderers)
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
