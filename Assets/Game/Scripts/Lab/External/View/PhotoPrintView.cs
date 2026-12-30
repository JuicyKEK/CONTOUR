using Game.Scripts.InteractionObjects.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Lab.View
{
    /// <summary>
    /// Снимок в ванночке проявляется, пока держат E (InteractionHold): поверх него лежит чистый лист, он становится прозрачным.
    /// Отпустили - остаётся, как проступило.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(135)]
    public class PhotoPrintView : MonoBehaviour, ISequence, IUpdateSequence
    {
        private static readonly int s_BaseColor = Shader.PropertyToID("_BaseColor");

        [SerializeField] private InteractionHold m_Hold;
        [Tooltip("Чистый лист поверх снимка. Материал прозрачный.")]
        [SerializeField] private Renderer m_Blank;
        [Tooltip("По горизонтали - сколько сделано (0..1), по вертикали - насколько снимок проступил (0..1).")]
        [SerializeField] private AnimationCurve m_Curve = new(new Keyframe(0f, 0f), new Keyframe(0.25f, 0.03f), new Keyframe(1f, 1f));

        private MaterialPropertyBlock m_Block;
        private Color m_Color;
        private float m_Shown = -1f;

        public void MethodInit()
        {
            m_Block = new MaterialPropertyBlock();
            m_Color = m_Blank.sharedMaterial.GetColor(s_BaseColor);
        }

        public void MethodStart()
        {
            Apply();
        }

        public void CustomUpdate()
        {
            Apply();
        }

        private void Apply()
        {
            float shown = m_Hold.HoldProgress == null ? 0f : Mathf.Clamp01(m_Curve.Evaluate(m_Hold.HoldProgress.CurrentValue));

            if (Mathf.Approximately(shown, m_Shown))
            {
                return;
            }

            m_Shown = shown;
            m_Blank.enabled = shown < 1f;
            m_Blank.GetPropertyBlock(m_Block);
            m_Block.SetColor(s_BaseColor, new Color(m_Color.r, m_Color.g, m_Color.b, m_Color.a * (1f - shown)));
            m_Blank.SetPropertyBlock(m_Block);
        }
    }
}
