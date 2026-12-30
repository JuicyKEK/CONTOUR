using System;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Game.Scripts.Audio
{
    /// <summary>
    /// Редкие тихие звуки места: скрип дома, стук в трубе (<see cref="VoicePlayer"/>). Каждый звучит из случайной точки
    /// списка. Пока объект выключен, ничего не звучит.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(400)]
    public class RareSoundsView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [Tooltip("Источник звука: дальность и кривая громкости - на нём.")]
        [SerializeField] private AudioSource m_Source;
        [Tooltip("Звуки, паузы между ними и громкость.")]
        [SerializeField] private VoiceSet m_Sounds;
        [Tooltip("Откуда может прозвучать: перед каждым звуком источник переезжает в случайную точку. Пусто - остаётся на месте.")]
        [SerializeField] private Transform[] m_Points = Array.Empty<Transform>();

        private VoicePlayer m_Player;
        private float m_FirstPause;
        private bool m_WasPlaying;

        public void MethodInit()
        {
            if (m_Source == null)
            {
                Debug.LogWarning($"[{nameof(RareSoundsView)}] {name}: не назначен источник звука.", this);
                return;
            }

            m_Player = new VoicePlayer(m_Source, 0f);
            m_FirstPause = Random.Range(m_Sounds.MinPause, m_Sounds.MaxPause);
            MoveToRandomPoint();
        }

        public void MethodStart()
        {
        }

        public void CustomUpdate()
        {
            if (m_Player == null || !isActiveAndEnabled)
            {
                return;
            }

            // VoicePlayer первую запись играет сразу, а здесь и перед ней нужна тишина.
            if (m_FirstPause > 0f)
            {
                m_FirstPause -= Time.deltaTime;

                if (m_FirstPause <= 0f)
                {
                    m_Player.SetVoice(m_Sounds);
                }

                return;
            }

            bool isPlaying = m_Source.isPlaying;

            if (m_WasPlaying && !isPlaying)
            {
                MoveToRandomPoint();
            }

            m_WasPlaying = isPlaying;
            m_Player.Tick(Time.deltaTime);
        }

        private void MoveToRandomPoint()
        {
            if (m_Points.Length == 0)
            {
                return;
            }

            var point = m_Points[Random.Range(0, m_Points.Length)];

            if (point != null)
            {
                m_Source.transform.position = point.position;
            }
        }

        private void OnDestroy()
        {
            m_Player?.Dispose();
        }
    }
}
