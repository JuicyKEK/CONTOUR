using System;
using System.Collections.Generic;
using DG.Tweening;
using Game.Scripts.Basement.Runtime.Core;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Pool.View
{
    /// <summary>
    /// То, что светится и гудит, пока стоит флаг сюжета: лампочка щита, шкала радио, спирали печи. Разгорается и гаснет плавно;
    /// сцену загрузили с поднятым флагом - горит сразу.
    /// Части модели ищутся по имени, у их материала должно быть включено свечение (Emission).
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(135)]
    public class StoryGlowView : MonoBehaviour, ISequence
    {
        private static readonly int s_EmissionColor = Shader.PropertyToID("_EmissionColor");

        [Tooltip("Флаг сюжета: горит.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_Flag;

        [Header("Свечение")]
        [Tooltip("Имена светящихся частей модели.")]
        [SerializeField] private string[] m_PartNames = Array.Empty<string>();
        [SerializeField, ColorUsage(false, true)] private Color m_Color = Color.white;
        [Tooltip("Свет. Необязательно.")]
        [SerializeField] private Light m_Light;
        [SerializeField, Min(0f)] private float m_LightIntensity = 1f;

        [Header("Звук")]
        [Tooltip("Звучит, пока горит (зациклен). Необязательно.")]
        [SerializeField] private AudioSource m_LoopSource;
        [SerializeField, Range(0f, 1f)] private float m_LoopVolume = 0.6f;

        [Header("Время")]
        [Tooltip("За сколько секунд разгорается.")]
        [SerializeField, Min(0f)] private float m_Rise = 0.15f;
        [Tooltip("За сколько секунд гаснет.")]
        [SerializeField, Min(0f)] private float m_Fall = 0.15f;

        // В сцене без ядра игры сюжета нет.
        [Inject(IsOptional = true)] private IStoryState m_State;

        private readonly List<Renderer> m_Parts = new();
        private MaterialPropertyBlock m_Block;
        private Tween m_Tween;
        private float m_Glow;
        private bool m_IsOn;

        public void MethodInit()
        {
            m_Block = new MaterialPropertyBlock();

            foreach (string partName in m_PartNames)
            {
                var part = MechanismParts.Find(this, null, partName);

                if (part != null)
                {
                    m_Parts.AddRange(part.GetComponentsInChildren<Renderer>(true));
                }
            }
        }

        public void MethodStart()
        {
            m_IsOn = m_State != null && m_State.GetFlag(m_Flag);
            SetGlow(m_IsOn ? 1f : 0f);
            UpdateLoop();

            if (m_State != null)
            {
                m_State.Changed += OnStoryChanged;
            }
        }

        private void OnStoryChanged(string key)
        {
            if (key != m_Flag || m_State.GetFlag(m_Flag) == m_IsOn)
            {
                return;
            }

            m_IsOn = !m_IsOn;
            UpdateLoop();
            m_Tween?.Kill();
            m_Tween = DOTween.To(() => m_Glow, SetGlow, m_IsOn ? 1f : 0f, m_IsOn ? m_Rise : m_Fall).OnComplete(UpdateLoop);
        }

        private void SetGlow(float glow)
        {
            m_Glow = glow;

            foreach (var part in m_Parts)
            {
                part.GetPropertyBlock(m_Block);
                m_Block.SetColor(s_EmissionColor, m_Color * glow);
                part.SetPropertyBlock(m_Block);
            }

            if (m_Light != null)
            {
                m_Light.enabled = glow > 0f;
                m_Light.intensity = m_LightIntensity * glow;
            }

            if (m_LoopSource != null)
            {
                m_LoopSource.volume = m_LoopVolume * glow;
            }
        }

        // Монстр слышит источник, пока он играет, поэтому погасший источник именно останавливается, а не молчит.
        private void UpdateLoop()
        {
            if (m_LoopSource == null)
            {
                return;
            }

            if (m_IsOn && !m_LoopSource.isPlaying)
            {
                m_LoopSource.Play();
            }
            else if (!m_IsOn && m_Glow <= 0f)
            {
                m_LoopSource.Stop();
            }
        }

        private void OnDestroy()
        {
            m_Tween?.Kill();

            if (m_State != null)
            {
                m_State.Changed -= OnStoryChanged;
            }
        }
    }
}
