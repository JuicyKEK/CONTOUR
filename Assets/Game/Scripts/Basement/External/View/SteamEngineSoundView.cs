using Game.Scripts.Basement.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Basement.View
{
    /// <summary>
    /// Звук двигателя (<see cref="SteamEngineController"/>): уголь упал в топку, огонь занялся, стук разгоняется вместе с
    /// ходом, на полном ходу - свисток. После загрузки сразу стучит, без розжига.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(137)]
    public class SteamEngineSoundView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [SerializeField] private SteamEngineController m_Engine;

        [Tooltip("Источник стука (зациклен).")]
        [SerializeField] private AudioSource m_LoopSource;
        [SerializeField, Range(0f, 1f)] private float m_LoopVolume = 0.9f;
        [Tooltip("Источник огня (зациклен).")]
        [SerializeField] private AudioSource m_FireSource;
        [SerializeField, Range(0f, 1f)] private float m_FireVolume = 0.5f;

        [Tooltip("Источник разовых звуков.")]
        [SerializeField] private AudioSource m_OneShotSource;
        [Tooltip("Уголь закинули, огонь занялся.")]
        [SerializeField] private AudioClip m_Ignite;
        [Tooltip("Двигатель набрал ход и дал ток.")]
        [SerializeField] private AudioClip m_Whistle;

        private readonly CompositeDisposable m_Disposables = new();

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_Engine == null)
            {
                return;
            }

            m_Engine.IsRunning.Skip(1).Where(value => value).Subscribe(_ => PlayOnce(m_Ignite)).AddTo(m_Disposables);
            m_Engine.IsPowering.Skip(1).Where(value => value).Subscribe(_ => PlayOnce(m_Whistle)).AddTo(m_Disposables);
        }

        public void CustomUpdate()
        {
            if (m_Engine == null || !m_Engine.IsRunning.CurrentValue)
            {
                return;
            }

            float speed = m_Engine.Speed;

            if (m_LoopSource != null)
            {
                // Стук идёт в такт колёсам: высота звука - это ход.
                m_LoopSource.pitch = Mathf.Max(0.3f, speed);
                m_LoopSource.volume = m_LoopVolume * Mathf.Clamp01(speed * 2f);
                PlayLoop(m_LoopSource);
            }

            if (m_FireSource != null)
            {
                m_FireSource.volume = Mathf.MoveTowards(m_FireSource.volume, m_FireVolume, Time.deltaTime * m_FireVolume);
                PlayLoop(m_FireSource);
            }
        }

        private static void PlayLoop(AudioSource source)
        {
            if (!source.isPlaying)
            {
                source.Play();
            }
        }

        private void PlayOnce(AudioClip clip)
        {
            if (m_OneShotSource != null && clip != null && !m_Engine.IsRestoringState)
            {
                m_OneShotSource.PlayOneShot(clip);
            }
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
