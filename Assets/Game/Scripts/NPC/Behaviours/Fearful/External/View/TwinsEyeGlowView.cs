using System.Collections.Generic;
using Game.Scripts.NPC.Behaviours.Fearful.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Fearful.View
{
    /// <summary>
    /// Слабое свечение глаз двойняшек (слова владельца: «можно двойняшкам добавить слабое свечение (лучше шейдером) в глазах,
    /// чтобы игрок ее даже в темноте мог заметить», цвет «Тускло-жёлтый»). Само свечение - эмиссия материала тела
    /// (Medpunkt_10_Body: сила и цвет - _EmissionColor, только там). Этот вид его гасит: в разрыве глаза плавно гаснут,
    /// когда тела раскрыты (секунда разрыва NpcTearApartBehaviour.TearTime), у мёртвой (INpcDeathState.IsDead, в том числе
    /// после загрузки сохранения) - темны. Поведение не меняется, только читается. Вид - на корне модели (префаб
    /// Medpunkt_10), поведение - на объекте над ней (в сцене), поэтому оно ищется вверх по иерархии.
    /// </summary>
    [JDIMonoController]
    public class TwinsEyeGlowView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [Tooltip("Окончания имён рендереров тела (половины). Ищутся при старте - замена FBX ссылок не ломает.")]
        [SerializeField] private List<string> m_RendererSuffixes = new() { "_HalfL", "_HalfR" };

        [Tooltip("Имя материала тела (эмиссия глаз; сила и цвет свечения - его _EmissionColor).")]
        [SerializeField] private string m_BodyMaterialName = "Medpunkt_10_Body";

        [Tooltip("Секунда разрыва, с которой глаза начинают гаснуть (тела раскрыты).")]
        [SerializeField, Min(0f)] private float m_FadeStartSeconds = 4f;

        [Tooltip("За сколько секунд глаза гаснут.")]
        [SerializeField, Min(0.01f)] private float m_FadeSeconds = 0.6f;

        private NpcTearApartBehaviour m_Tear;
        private INpcDeathState m_Death;
        private TwinsEyeGlow m_Glow;

        /// <summary>Сколько свечения сейчас: 1 - как в материале, 0 - темно (для отладки и проверок).</summary>
        public float Glow => m_Glow != null ? m_Glow.Glow : -1f;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_Tear = GetComponentInParent<NpcTearApartBehaviour>(true);
            m_Death = GetComponentInParent<INpcDeathState>(true);
            m_Glow = new TwinsEyeGlow(transform, m_RendererSuffixes, m_BodyMaterialName);

            if (m_Glow.SlotCount == 0)
            {
                Debug.LogWarning($"[NPC] '{name}': TwinsEyeGlowView не нашёл рендереров {string.Join("/", m_RendererSuffixes)} " +
                                 $"с материалом '{m_BodyMaterialName}' - глаза не гаснут.", this);
            }

            if (m_Tear == null && m_Death == null)
            {
                Debug.LogWarning($"[NPC] '{name}': TwinsEyeGlowView не нашёл над собой NpcTearApartBehaviour / INpcDeathState - " +
                                 "глаза светятся всегда.", this);
            }
        }

        public void CustomUpdate()
        {
            if (m_Glow == null || !gameObject.activeInHierarchy)
            {
                return;
            }

            m_Glow.Apply(CurrentGlow());
        }

        private float CurrentGlow()
        {
            if (m_Death != null && m_Death.IsDead.CurrentValue)
            {
                return 0f;
            }

            if (m_Tear != null && m_Tear.Phase.CurrentValue != NpcTearPhase.None)
            {
                return TwinsEyeGlow.Fade(m_Tear.TearTime, m_FadeStartSeconds, m_FadeSeconds);
            }

            return 1f;
        }
    }
}
