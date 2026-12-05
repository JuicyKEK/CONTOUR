using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.TvStatic.External.View
{
    /// <summary>
    /// Телевизор, у которого кончился эфир: на экране шум (шейдер Game/Environment/TvStatic), а от экрана в комнату
    /// идёт слабый свет. Экран и свет мерцают вместе: несколько раз в секунду выбирается новая яркость, она уходит и в
    /// материал экрана (_Flicker), и в силу света (от той, что задана у источника света в сцене). Пока объект выключен
    /// (например, этаж не в фокусе), ничего не считается.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(400)]
    public class TvStaticView : MonoBehaviour, ISequence, IUpdateSequence
    {
        private static readonly int s_FlickerId = Shader.PropertyToID("_Flicker");

        [Tooltip("Плоскость экрана с материалом TvStatic.")]
        [SerializeField] private Renderer m_Screen;
        [Tooltip("Свет от экрана в комнату. Его сила в сцене - сила без мерцания.")]
        [SerializeField] private Light m_Light;

        [Header("Мерцание")]
        [Tooltip("Сколько раз в секунду выбирается новая яркость экрана и света.")]
        [SerializeField, Range(1f, 60f)] private float m_FlickerFps = 12f;
        [Tooltip("Насколько яркость может просесть: 0 - не мерцает, 1 - до темноты.")]
        [SerializeField, Range(0f, 1f)] private float m_FlickerDepth = 0.25f;
        [Tooltip("За сколько секунд яркость примерно догоняет новое значение. 0 - скачком.")]
        [SerializeField, Min(0f)] private float m_Smoothing = 0.04f;

        private MaterialPropertyBlock m_Block;
        private float m_LightIntensity;
        private float m_Target = 1f;
        private float m_Current = 1f;
        private float m_StepTimer;

        public void MethodInit()
        {
            m_Block = new MaterialPropertyBlock();
            m_LightIntensity = m_Light != null ? m_Light.intensity : 0f;
        }

        public void MethodStart()
        {
        }

        public void CustomUpdate()
        {
            if (!isActiveAndEnabled || m_Block == null)
            {
                return;
            }

            float deltaTime = Time.deltaTime;
            m_StepTimer -= deltaTime;

            if (m_StepTimer <= 0f)
            {
                m_StepTimer = 1f / m_FlickerFps;
                m_Target = 1f - m_FlickerDepth * Random.value;
            }

            m_Current = m_Smoothing > 0f
                ? Mathf.Lerp(m_Current, m_Target, 1f - Mathf.Exp(-deltaTime / m_Smoothing))
                : m_Target;

            if (m_Light != null)
            {
                m_Light.intensity = m_LightIntensity * m_Current;
            }

            if (m_Screen != null)
            {
                m_Screen.GetPropertyBlock(m_Block);
                m_Block.SetFloat(s_FlickerId, m_Current);
                m_Screen.SetPropertyBlock(m_Block);
            }
        }
    }
}
