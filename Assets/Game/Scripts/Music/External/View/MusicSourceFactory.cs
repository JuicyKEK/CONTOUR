using UnityEngine;
using UnityEngine.Audio;

namespace Game.Scripts.Music.View
{
    /// <summary>
    /// Источники музыки: все одинаковые - без места в мире, в группе музыки, и Unity не отдаёт их голоса другим звукам.
    /// </summary>
    public sealed class MusicSourceFactory
    {
        private readonly GameObject m_Owner;
        private readonly AudioMixerGroup m_Group;

        public MusicSourceFactory(GameObject owner, AudioMixerGroup group)
        {
            m_Owner = owner;
            m_Group = group;
        }

        public AudioSource Create(bool isLooped)
        {
            var source = m_Owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = isLooped;
            source.spatialBlend = 0f;
            source.priority = 0;
            source.dopplerLevel = 0f;
            source.reverbZoneMix = 0f;
            source.bypassReverbZones = true;
            source.outputAudioMixerGroup = m_Group;
            return source;
        }
    }
}
