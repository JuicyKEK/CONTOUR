using System;
using UnityEngine;

namespace Game.Scripts.Audio.Footsteps
{
    /// <summary>
    /// Звуки шагов по одной поверхности (бетон, металл, дерево, гравий...).
    /// Какая поверхность под ногами - определяет <see cref="FootstepSurfaceLibrarySO"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Audio/Footstep Surface", fileName = "FootstepSurface")]
    public class FootstepSurfaceSO : ScriptableObject
    {
        [Tooltip("Шаги обычным шагом (выбирается случайный, не повторяя предыдущий).")]
        [SerializeField] private AudioClip[] m_WalkClips = Array.Empty<AudioClip>();
        [Tooltip("Шаги бегом. Пусто - звучат обычные шаги.")]
        [SerializeField] private AudioClip[] m_RunClips = Array.Empty<AudioClip>();
        [Tooltip("Шаги вприсядку. Пусто - звучат обычные шаги.")]
        [SerializeField] private AudioClip[] m_CrouchClips = Array.Empty<AudioClip>();
        [SerializeField, Range(0f, 1f)] private float m_Volume = 1f;
        [Tooltip("Разброс высоты звука, чтобы одинаковые шаги не звучали механически.")]
        [SerializeField, Range(0.5f, 2f)] private float m_MinPitch = 0.94f;
        [SerializeField, Range(0.5f, 2f)] private float m_MaxPitch = 1.06f;

        [Header("Шум для монстров")]
        [Tooltip("По этой поверхности шаги слышно на своём расстоянии (вода). Выключено - на обычном, из PlayerNoiseController.")]
        [SerializeField] private bool m_HasOwnNoise;
        [Tooltip("Обычный шаг слышно на столько метров (0 - не слышно).")]
        [SerializeField, Min(0f)] private float m_WalkNoise;
        [Tooltip("Шаг бегом.")]
        [SerializeField, Min(0f)] private float m_SprintNoise;
        [Tooltip("Шаг вприсядку.")]
        [SerializeField, Min(0f)] private float m_CrouchNoise;
        [Tooltip("Приземление после прыжка или падения.")]
        [SerializeField, Min(0f)] private float m_LandingNoise;

        public float Volume => m_Volume;

        public float RandomPitch()
        {
            return UnityEngine.Random.Range(Mathf.Min(m_MinPitch, m_MaxPitch), Mathf.Max(m_MinPitch, m_MaxPitch));
        }

        /// <summary>
        /// На сколько метров слышно шаг по этой поверхности. false - своего шума у поверхности нет.
        /// </summary>
        public bool TryGetNoise(PlayerGait gait, out float radius)
        {
            radius = gait switch
            {
                PlayerGait.Sprint => m_SprintNoise,
                PlayerGait.Crouch => m_CrouchNoise,
                PlayerGait.Landing => m_LandingNoise,
                _ => m_WalkNoise
            };

            return m_HasOwnNoise;
        }

        /// <summary>
        /// Случайный звук шага; если звуков несколько - не тот же, что в прошлый раз.
        /// </summary>
        public AudioClip PickClip(PlayerGait gait, AudioClip previous)
        {
            var clips = gait switch
            {
                PlayerGait.Sprint when m_RunClips is { Length: > 0 } => m_RunClips,
                PlayerGait.Crouch when m_CrouchClips is { Length: > 0 } => m_CrouchClips,
                _ => m_WalkClips
            };

            if (clips == null || clips.Length == 0)
            {
                return null;
            }

            if (clips.Length == 1)
            {
                return clips[0];
            }

            var clip = clips[UnityEngine.Random.Range(0, clips.Length)];

            if (clip == previous)
            {
                clip = clips[(Array.IndexOf(clips, clip) + 1 + UnityEngine.Random.Range(0, clips.Length - 1)) % clips.Length];
            }

            return clip;
        }
    }
}
