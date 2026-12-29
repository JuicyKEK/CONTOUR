using System.Collections.Generic;
using Game.Scripts.NPC.Behaviours.Faceless.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Faceless.View
{
    /// <summary>
    /// Знак игроку, что он засмотрелся на лицо Faceless: край экрана плывёт и темнеет, нарастает гул. Один на локацию - берёт
    /// самый большой взгляд из всех Faceless сцены; отвёл глаза - стихает. Край рисует материал на прямоугольнике, который его
    /// шейдер растягивает на весь экран (Game/Screen/GazeEdge), настройки URP не нужны.
    /// </summary>
    [JDIMonoController]
    public class FacelessGazeScreenView : MonoBehaviour, ISequence, IUpdateSequence
    {
        private const float HiddenLevel = 0.001f;
        // Прямоугольник должен попадать в кадр, куда бы ни смотрел игрок, м.
        private const float BoundsSize = 2000f;

        private static readonly int s_LevelId = Shader.PropertyToID("_Level");

        [Inject(IsOptional = true)] private List<FacelessBehaviour> m_Faceless = new();

        [Tooltip("Прямоугольник с материалом края экрана.")]
        [SerializeField] private Renderer m_Edge;

        [Tooltip("Гул, который нарастает со взглядом: зацикленный, не в пространстве (Spatial Blend 0), группа Sfx.")]
        [SerializeField] private AudioSource m_Hum;

        [Tooltip("Громкость гула от взгляда (0 - не смотрит, 1 - монстр разозлён).")]
        [SerializeField] private AnimationCurve m_HumVolume = AnimationCurve.EaseInOut(0f, 0f, 1f, 0.8f);

        [Tooltip("Высота гула в начале и при полном взгляде.")]
        [SerializeField] private Vector2 m_HumPitch = new(0.85f, 1.25f);

        [Tooltip("Как быстро знак догоняет взгляд, долей в секунду: резко брошенная погоня гасит его плавно.")]
        [SerializeField, Min(0.1f)] private float m_FollowSpeed = 3f;

        private MaterialPropertyBlock m_Properties;
        private float m_Level;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_Properties = new MaterialPropertyBlock();
            m_Edge.localBounds = new Bounds(Vector3.zero, Vector3.one * BoundsSize);
            m_Hum.loop = true;
            Show(0f);
        }

        public void CustomUpdate()
        {
            float target = StrongestGaze();

            if (Mathf.Approximately(m_Level, target))
            {
                return;
            }

            Show(Mathf.MoveTowards(m_Level, target, m_FollowSpeed * Time.deltaTime));
        }

        private float StrongestGaze()
        {
            float strongest = 0f;

            foreach (var faceless in m_Faceless)
            {
                if (faceless != null && faceless.isActiveAndEnabled)
                {
                    strongest = Mathf.Max(strongest, faceless.Gaze.CurrentValue);
                }
            }

            return strongest;
        }

        private void Show(float level)
        {
            m_Level = level;
            bool isVisible = level > HiddenLevel;
            m_Edge.enabled = isVisible;
            m_Properties.SetFloat(s_LevelId, level);
            m_Edge.SetPropertyBlock(m_Properties);

            m_Hum.volume = m_HumVolume.Evaluate(level);
            m_Hum.pitch = Mathf.Lerp(m_HumPitch.x, m_HumPitch.y, level);

            if (isVisible != m_Hum.isPlaying)
            {
                SetHumPlaying(isVisible);
            }
        }

        private void SetHumPlaying(bool isPlaying)
        {
            if (isPlaying)
            {
                m_Hum.Play();
            }
            else
            {
                m_Hum.Stop();
            }
        }
    }
}
