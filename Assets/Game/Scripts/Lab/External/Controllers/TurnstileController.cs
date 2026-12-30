using System;
using System.Collections.Generic;
using DG.Tweening;
using Game.Scripts.Workshop.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using Unity.AI.Navigation;
using UnityEngine;

namespace Game.Scripts.Lab.Controllers
{
    /// <summary>
    /// Ряд турникетов: по велению графа (<see cref="StoryMechanism"/>) они разом щёлкают, планки опускаются, и проход свободен
    /// навсегда. Модели турникетов - дети того же места, что и этот объект.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(130)]
    public class TurnstileController : StoryMechanism
    {
        [Tooltip("Имя вращающейся части в модели турникета: опора на её оси.")]
        [SerializeField] private string m_RotorName = "Rotor";
        [Tooltip("Ось поворота в осях этой части.")]
        [SerializeField] private Vector3 m_Axis = Vector3.right;
        [Tooltip("На сколько градусов поворачивается, чтобы планка не мешала пройти.")]
        [SerializeField] private float m_OpenAngle = 60f;
        [SerializeField, Min(0.05f)] private float m_Duration = 0.7f;
        [Tooltip("Насколько каждый следующий турникет отстаёт, с.")]
        [SerializeField, Min(0f)] private float m_Step = 0.18f;
        [Tooltip("Коллайдеры, которые загораживают проход: открылись - выключаются.")]
        [SerializeField] private Collider[] m_Barriers = Array.Empty<Collider>();
        [Tooltip("Связи навигации, по одной посередине каждого прохода: сам проход для навигации узок. В префабе выключены, " +
                 "включаются вместе с проходом.")]
        [SerializeField] private NavMeshLink[] m_MonsterPaths = Array.Empty<NavMeshLink>();

        [Header("Звук")]
        [SerializeField] private AudioSource m_AudioSource;
        [SerializeField] private AudioClip m_OpenClip;

        private readonly List<Transform> m_Rotors = new();
        private readonly List<Quaternion> m_Rests = new();
        private Tween m_Tween;

        public override void MethodInit()
        {
            foreach (var part in transform.parent.GetComponentsInChildren<Transform>(true))
            {
                if (part.name == m_RotorName)
                {
                    m_Rotors.Add(part);
                    m_Rests.Add(part.localRotation);
                }
            }
        }

        protected override void PlayMotion()
        {
            float total = m_Duration + m_Step * m_Rotors.Count;
            m_Tween = DOVirtual.Float(0f, total, total, SetTime).SetEase(Ease.Linear).OnComplete(FreePassage);
            m_AudioSource.PlayOneShot(m_OpenClip);
        }

        protected override void SetFinished()
        {
            SetTime(float.MaxValue);
            FreePassage();
        }

        private void SetTime(float time)
        {
            for (int i = 0; i < m_Rotors.Count; i++)
            {
                float share = DOVirtual.EasedValue(0f, 1f, Mathf.Clamp01((time - m_Step * i) / m_Duration), Ease.OutBounce);
                m_Rotors[i].localRotation = m_Rests[i] * Quaternion.AngleAxis(m_OpenAngle * share, m_Axis);
            }
        }

        private void FreePassage()
        {
            foreach (var barrier in m_Barriers)
            {
                barrier.enabled = false;
            }

            foreach (var path in m_MonsterPaths)
            {
                path.enabled = true;
            }
        }

        private void OnDestroy()
        {
            m_Tween?.Kill();
        }
    }
}
