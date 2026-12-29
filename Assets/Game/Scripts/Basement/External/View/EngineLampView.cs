using System.Collections.Generic;
using Game.Scripts.Basement.Controllers;
using Game.Scripts.Basement.Runtime.Core;
using Game.Scripts.Basement.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Basement.View
{
    /// <summary>
    /// Лампочка двигателя на щитке: горит, когда её двигатель (<see cref="ISteamEngine.Number"/>) даёт ток. Стрелка рядом
    /// показывает его ход.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(137)]
    public class EngineLampView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [Tooltip("Номер двигателя: 1 или 2. Части модели щитка - Lamp_1 и Needle_1 или Lamp_2 и Needle_2.")]
        [SerializeField, Range(1, 2)] private int m_Number = 1;

        [Tooltip("Стекло лампочки. Пусто - ищется по имени Lamp_<номер> в этом же месте сцены.")]
        [SerializeField] private Transform m_Lamp;
        [Tooltip("Материал горящего стекла. Погасшее - то, что на модели.")]
        [SerializeField] private Material m_LitMaterial;
        [Tooltip("Свет лампочки. Необязательно.")]
        [SerializeField] private Light m_Light;
        [Tooltip("Щелчок, когда лампочка загорелась. Необязательно.")]
        [SerializeField] private AudioSource m_AudioSource;

        [Header("Стрелка")]
        [Tooltip("Стрелка. Пусто - ищется по имени Needle_<номер>.")]
        [SerializeField] private Transform m_Needle;
        [Tooltip("На сколько градусов отклоняется на полном ходу (вокруг своей оси Z, плюс - по часовой для смотрящего).")]
        [SerializeField] private float m_NeedleAngle = 165f;

        [Inject(IsOptional = true)] private List<ISteamEngine> m_Engines;

        private readonly CompositeDisposable m_Disposables = new();
        private ISteamEngine m_Engine;
        private Renderer[] m_Renderers = System.Array.Empty<Renderer>();
        private Material[] m_DarkMaterials;
        private Quaternion m_NeedleRest;

        public void MethodInit()
        {
            // Лампочка висит внутри механики щитка, а модель стоит рядом с самой механикой.
            var board = GetComponentInParent<SwitchboardController>(true);
            Component owner = board != null ? board : this;
            m_Lamp = MechanismParts.Find(owner, m_Lamp, "Lamp_" + m_Number);
            m_Needle = MechanismParts.Find(owner, m_Needle, "Needle_" + m_Number);

            if (m_Lamp != null)
            {
                m_Renderers = m_Lamp.GetComponentsInChildren<Renderer>(true);
                m_DarkMaterials = System.Array.ConvertAll(m_Renderers, r => r.sharedMaterial);

                if (m_Light != null)
                {
                    m_Light.transform.position = m_Lamp.position + transform.forward * 0.08f;
                }
            }

            if (m_Needle != null)
            {
                m_NeedleRest = m_Needle.localRotation;
            }
        }

        public void MethodStart()
        {
            m_Engine = m_Engines?.Find(engine => engine.Number == m_Number);
            SetLit(m_Engine != null && m_Engine.IsPowering.CurrentValue);

            m_Engine?.IsPowering
                .Skip(1)
                .Subscribe(isPowering =>
                {
                    SetLit(isPowering);

                    if (isPowering && m_AudioSource != null)
                    {
                        m_AudioSource.Play();
                    }
                })
                .AddTo(m_Disposables);
        }

        public void CustomUpdate()
        {
            if (m_Engine == null || m_Needle == null || !m_Engine.IsRunning.CurrentValue)
            {
                return;
            }

            float tremble = (Mathf.PerlinNoise(Time.time * 9f, m_Number * 5f) - 0.5f) * 0.06f;
            m_Needle.localRotation = m_NeedleRest * Quaternion.AngleAxis(m_NeedleAngle * (m_Engine.Speed + tremble), Vector3.forward);
        }

        private void SetLit(bool isLit)
        {
            for (int i = 0; i < m_Renderers.Length; i++)
            {
                m_Renderers[i].sharedMaterial = isLit && m_LitMaterial != null ? m_LitMaterial : m_DarkMaterials[i];
            }

            if (m_Light != null)
            {
                m_Light.enabled = isLit;
            }
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
