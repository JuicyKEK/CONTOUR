using System;
using Game.Scripts.NPC.Runtime.Core;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;
using UnityEngine.Audio;
using Random = UnityEngine.Random;

namespace Game.Scripts.NPC.Behaviours.LeopardSeller.View
{
    /// <summary>
    /// Звук щупалец продавщицы по полкам: щупальце встало - присоска или шлепок, оторвалось - чмок, в точке хвата. Чем быстрее
    /// щупальце перелетело, тем громче. Звучит, только пока тело ведут щупальца (SellerTentacleView.Weight больше половины).
    /// </summary>
    [JDIMonoController]
    public class SellerTentacleGripSoundView : MonoBehaviour, ISequence, IUpdateSequence
    {
        private const float MinPitch = 0.92f;
        private const float MaxPitch = 1.08f;

        // При меньшем весе решатель хватов готовится заранее, щупалец ещё не видно.
        private const float VisibleWeight = 0.5f;

        private struct Tentacle
        {
            public bool IsGripping;
            public Vector3 Point;     // где держится, а в перелёте - где держалось
            public float ReleaseTime;
            public float Speed;       // скорость прошлого перелёта
        }

        [Tooltip("Щупальца. Пусто - на этом же объекте.")]
        [SerializeField] private SellerTentacleView m_View;

        [Header("Звуки")]
        [Tooltip("Щупальце встало на полку: присоска, шлепок. Звучит случайный. Пусто - тихо.")]
        [SerializeField] private AudioClip[] m_GripClips = Array.Empty<AudioClip>();
        [Tooltip("Щупальце оторвалось: чмок. Звучит случайный. Пусто - тихо.")]
        [SerializeField] private AudioClip[] m_ReleaseClips = Array.Empty<AudioClip>();
        [Tooltip("Громкость, когда щупальце встаёт на полной скорости.")]
        [SerializeField, Range(0f, 1f)] private float m_GripVolume = 0.7f;
        [Tooltip("Громкость, когда щупальце отрывается на полной скорости.")]
        [SerializeField, Range(0f, 1f)] private float m_ReleaseVolume = 0.4f;
        [Tooltip("Доля громкости у самого медленного щупальца.")]
        [SerializeField, Range(0f, 1f)] private float m_SlowVolume = 0.3f;
        [Tooltip("Скорость кончика (м/с, среднее за перелёт), с которой громкость полная.")]
        [SerializeField, Min(0.1f)] private float m_FullSpeed = 6f;

        [Header("Сколько сразу")]
        [Tooltip("Не больше стольких звуков в секунду: лишние не звучат.")]
        [SerializeField, Min(1f)] private float m_MaxPerSecond = 16f;
        [Tooltip("Не больше стольких звуков одновременно.")]
        [SerializeField, Range(1, 8)] private int m_MaxVoices = 4;

        [Header("Звук в пространстве")]
        [Tooltip("Ближе этого, м, громкость полная...")]
        [SerializeField, Min(0.1f)] private float m_MinDistance = 1f;
        [Tooltip("...и ровно затихает к этому расстоянию, м.")]
        [SerializeField, Min(0.2f)] private float m_MaxDistance = 18f;
        [Tooltip("Группа микшера - как у звука действий продавщицы.")]
        [SerializeField] private AudioMixerGroup m_MixerGroup;

        private AudioSource[] m_Sources = Array.Empty<AudioSource>();
        private Tentacle[] m_Tentacles = Array.Empty<Tentacle>();
        private bool m_IsFollowing;
        private float m_Time;
        private float m_NextSoundTime;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_View == null)
            {
                m_View = GetComponent<SellerTentacleView>();
            }

            m_Sources = new AudioSource[m_MaxVoices];

            for (int i = 0; i < m_Sources.Length; i++)
            {
                var source = NpcAudioPlayer.CreateSource(transform, "TentacleGrip", null, null);
                source.minDistance = m_MinDistance;
                source.maxDistance = Mathf.Max(m_MaxDistance, m_MinDistance + 0.1f);
                source.outputAudioMixerGroup = m_MixerGroup;
                // Источник перескакивает между точками хвата: от эффекта Доплера плыла бы высота.
                source.dopplerLevel = 0f;
                m_Sources[i] = source;
            }
        }

        public void CustomUpdate()
        {
            float deltaTime = Time.deltaTime;

            if (m_View == null || !isActiveAndEnabled || deltaTime <= 0f)
            {
                return;
            }

            if (m_View.Weight <= VisibleWeight)
            {
                m_IsFollowing = false;
                return;
            }

            m_Time += deltaTime;

            if (!m_IsFollowing)
            {
                // Щупальца только что повели тело: за что они уже держатся - не звук.
                m_IsFollowing = true;
                Remember();
                return;
            }

            for (int i = 0; i < m_Tentacles.Length; i++)
            {
                Follow(ref m_Tentacles[i], m_View.IsGripping(i), i);
            }
        }

        private void Remember()
        {
            if (m_Tentacles.Length != m_View.TentacleCount)
            {
                m_Tentacles = new Tentacle[m_View.TentacleCount];
            }

            for (int i = 0; i < m_Tentacles.Length; i++)
            {
                m_Tentacles[i] = new Tentacle
                {
                    IsGripping = m_View.IsGripping(i),
                    Point = m_View.GripPoint(i),
                    ReleaseTime = m_Time
                };
            }
        }

        private void Follow(ref Tentacle tentacle, bool isGripping, int index)
        {
            if (isGripping)
            {
                var point = m_View.GripPoint(index);

                if (!tentacle.IsGripping)
                {
                    float flight = Mathf.Max(m_Time - tentacle.ReleaseTime, Time.deltaTime);
                    tentacle.Speed = Vector3.Distance(tentacle.Point, point) / flight;
                    Play(m_GripClips, m_GripVolume, tentacle.Speed, point);
                }

                tentacle.Point = point;
            }
            else if (tentacle.IsGripping)
            {
                tentacle.ReleaseTime = m_Time;
                Play(m_ReleaseClips, m_ReleaseVolume, tentacle.Speed, tentacle.Point);
            }

            tentacle.IsGripping = isGripping;
        }

        private void Play(AudioClip[] clips, float volume, float speed, Vector3 point)
        {
            if (clips.Length == 0 || m_Time < m_NextSoundTime)
            {
                return;
            }

            foreach (var source in m_Sources)
            {
                if (source.isPlaying)
                {
                    continue;
                }

                m_NextSoundTime = m_Time + 1f / m_MaxPerSecond;
                source.transform.position = point;
                source.clip = clips[Random.Range(0, clips.Length)];
                source.volume = volume * Mathf.Lerp(m_SlowVolume, 1f, speed / m_FullSpeed);
                source.pitch = Random.Range(MinPitch, MaxPitch);
                source.Play();
                return;
            }
        }
    }
}
