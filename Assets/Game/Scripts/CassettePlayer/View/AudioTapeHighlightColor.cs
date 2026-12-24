using Game.Scripts.Instructions.Controllers;
using Game.Scripts.Rendering;
using UnityEngine;

namespace Game.Scripts.Instructions.View
{
    /// <summary>
    /// Выбирает материал корпуса и цвета подсветки по типу кассеты в AudioTapePickup.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(PickupHighlight))]
    public class AudioTapeHighlightColor : MonoBehaviour, IPickupHighlightColorSource
    {
        [Header("Обычная кассета: свечение")]
        [ColorUsage(false, true)]
        [SerializeField] private Color m_NormalColor = new Color(1f, 0.82f, 0.35f);
        [SerializeField, Min(0f)] private float m_NormalIntensity = 0.6f;

        [Header("Обычная кассета: обводка")]
        [ColorUsage(false, true)]
        [SerializeField] private Color m_NormalOutlineColor = new Color(1f, 0.82f, 0.35f);
        [SerializeField, Min(0f)] private float m_NormalOutlineIntensity = 0.6f;
        
        [Header("Обычная кассета: материал")]
        [SerializeField] private Material m_Material;

        [Header("Злая кассета: свечение")]
        [ColorUsage(false, true)]
        [SerializeField] private Color m_EvilColor = new Color(1f, 0.08f, 0.05f);
        [SerializeField, Min(0f)] private float m_EvilIntensity = 1f;

        [Header("Злая кассета: обводка")]
        [ColorUsage(false, true)]
        [SerializeField] private Color m_EvilOutlineColor = new Color(1f, 0.08f, 0.05f);
        [SerializeField, Min(0f)] private float m_EvilOutlineIntensity = 1f;
        
        [Header("Злая кассета: материал")]
        [SerializeField] private Material m_EvilMaterial;

        private AudioTapePickup m_Pickup;

        private MeshRenderer m_Body;

        private void OnEnable()
        {
            m_Body = GetComponent<MeshRenderer>();
            RefreshMaterial();
        }

#if UNITY_EDITOR
        // В редакторе вне Play корпус обновляется и при смене описания кассеты в инспекторе. В игре описание не меняется.
        private void Update()
        {
            if (!Application.isPlaying)
            {
                RefreshMaterial();
            }
        }
#endif

        private void RefreshMaterial()
        {
            Material material = IsEvil() ? m_EvilMaterial : m_Material;
            if (m_Body != null && material != null && m_Body.sharedMaterial != material)
            {
                m_Body.sharedMaterial = material;
            }
        }

        private bool IsEvil()
        {
            if (m_Pickup == null)
            {
                m_Pickup = GetComponent<AudioTapePickup>();
            }

            var definition = m_Pickup != null ? m_Pickup.TapeDefinition : null;
            return definition != null && definition.IsEvilCassette;
        }

        public bool TryGetHighlightColors(out Color glow, out Color outline)
        {
            bool isEvil = IsEvil();
            glow = isEvil ? PickupHighlight.Scale(m_EvilColor, m_EvilIntensity) : PickupHighlight.Scale(m_NormalColor, m_NormalIntensity);
            outline = isEvil
                ? PickupHighlight.Scale(m_EvilOutlineColor, m_EvilOutlineIntensity)
                : PickupHighlight.Scale(m_NormalOutlineColor, m_NormalOutlineIntensity);
            return true;
        }
    }
}
