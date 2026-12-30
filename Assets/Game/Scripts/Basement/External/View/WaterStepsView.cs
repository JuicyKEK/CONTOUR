using System;
using Game.Scripts.Audio.Footsteps;
using Game.Scripts.Basement.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Basement.View
{
    /// <summary>
    /// Шаги монстра по воде: круги, брызги и, если назначены, всплески. Вешается на корень монстра. Заданы стопы (Feet) -
    /// шаг, когда кость стопы опустилась; не заданы - через каждые Step Length метров пути, слева и справа от корня по
    /// очереди. Рядом с игроком тело монстра ещё и толкает воду, от шагов это не зависит. На сухом полу и в сцене без воды
    /// ничего не делает.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(126)]
    public class WaterStepsView : MonoBehaviour, ISequence, IUpdateSequence
    {
        // Дальше этого за один кадр (м) - монстра переставили, а не он прошёл.
        private const float TeleportDistance = 1.5f;
        // Насколько ниже Lift Height должна опуститься стопа, чтобы это был шаг, м.
        private const float PlantMargin = 0.03f;

        [Header("Шаг")]
        [Tooltip("Кости стоп. Пусто - шаги считаются по пройденному пути.")]
        [SerializeField] private Transform[] m_Feet = Array.Empty<Transform>();
        [Tooltip("Стопа поднята, если её кость выше корня монстра на столько метров.")]
        [SerializeField, Min(0.02f)] private float m_LiftHeight = 0.2f;
        [Tooltip("Без костей стоп: метров пути на один шаг.")]
        [SerializeField, Min(0.1f)] private float m_StepLength = 0.9f;
        [Tooltip("Без костей стоп: на сколько стопы разведены от середины, м.")]
        [SerializeField, Min(0f)] private float m_SideOffset = 0.15f;

        [Header("Круги и брызги")]
        [SerializeField, Min(0f)] private float m_WalkRing = 1.2f;
        [SerializeField, Min(0)] private int m_WalkSplash = 5;
        [SerializeField, Min(0f)] private float m_RunRing = 1.9f;
        [SerializeField, Min(0)] private int m_RunSplash = 20;
        [Tooltip("Быстрее этого монстр бежит, м/с.")]
        [SerializeField, Min(0.1f)] private float m_RunSpeed = 3f;

        [Header("Звук (необязательно)")]
        [SerializeField] private AudioSource m_AudioSource;
        [Tooltip("Всплески: та же поверхность, что у шагов игрока (FootstepSurface_Water).")]
        [SerializeField] private FootstepSurfaceSO m_Sounds;
        [SerializeField, Range(0f, 1f)] private float m_WalkVolume = 0.7f;
        [SerializeField, Range(0f, 1f)] private float m_RunVolume = 1f;

        // Монстр может стоять в сцене без воды.
        [Inject(IsOptional = true)] private IWaterSurface m_Water;
        [Inject(IsOptional = true)] private IWaterBodies m_Bodies;

        private bool[] m_IsLifted;
        private Vector3 m_LastPosition;
        private float m_Distance;
        private float m_Speed;
        private bool m_IsLeftNext;
        private AudioClip m_LastClip;

        public void MethodInit()
        {
            m_IsLifted = new bool[m_Feet.Length];
            m_LastPosition = transform.position;
        }

        public void MethodStart()
        {
        }

        public void CustomUpdate()
        {
            if (m_Water == null || !isActiveAndEnabled || Time.deltaTime <= 0f)
            {
                return;
            }

            m_Bodies?.Wade(transform);
            var position = transform.position;
            float moved = Vector2.Distance(new Vector2(position.x, position.z), new Vector2(m_LastPosition.x, m_LastPosition.z));
            m_LastPosition = position;

            if (moved > TeleportDistance)
            {
                return;
            }

            m_Speed = Mathf.Lerp(m_Speed, moved / Time.deltaTime, 1f - Mathf.Exp(-10f * Time.deltaTime));

            if (m_Feet.Length > 0)
            {
                UpdateFeet(position.y);
            }
            else
            {
                UpdateDistance(moved);
            }
        }

        private void UpdateFeet(float groundHeight)
        {
            for (int i = 0; i < m_Feet.Length; i++)
            {
                if (m_Feet[i] == null)
                {
                    continue;
                }

                var foot = m_Feet[i].position;
                float height = foot.y - groundHeight;

                if (height > m_LiftHeight)
                {
                    m_IsLifted[i] = true;
                }
                else if (m_IsLifted[i] && height < m_LiftHeight - PlantMargin)
                {
                    m_IsLifted[i] = false;
                    foot.y = groundHeight;
                    PlayStep(foot);
                }
            }
        }

        private void UpdateDistance(float moved)
        {
            m_Distance += moved;

            if (m_Distance < m_StepLength)
            {
                return;
            }

            m_Distance = 0f;
            m_IsLeftNext = !m_IsLeftNext;
            PlayStep(transform.position + transform.right * (m_IsLeftNext ? -m_SideOffset : m_SideOffset));
        }

        private void PlayStep(Vector3 position)
        {
            if (position.y > m_Water.Level)
            {
                return;
            }

            bool isRunning = m_Speed > m_RunSpeed;
            m_Water.Step(position, isRunning ? m_RunRing : m_WalkRing, isRunning ? m_RunSplash : m_WalkSplash);

            if (m_AudioSource == null || m_Sounds == null)
            {
                return;
            }

            m_LastClip = m_Sounds.PickClip(isRunning ? PlayerGait.Sprint : PlayerGait.Walk, m_LastClip);

            if (m_LastClip != null)
            {
                m_AudioSource.pitch = m_Sounds.RandomPitch();
                m_AudioSource.PlayOneShot(m_LastClip, (isRunning ? m_RunVolume : m_WalkVolume) * m_Sounds.Volume);
            }
        }
    }
}
