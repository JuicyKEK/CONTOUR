using System;
using R3;
using UnityEngine;

namespace Game.Scripts.Scares
{
    /// <summary>
    /// Звуки лица: удар зубов - на каждый стук, крик - пока лицо кричит. Режим сменился - прежний звук замолкает.
    /// </summary>
    public sealed class StaringFaceSoundView : IDisposable
    {
        private readonly AudioSource m_ChatterAudio;
        private readonly AudioClip[] m_ChatterClips;
        private readonly AudioSource m_ScreamAudio;
        private readonly CompositeDisposable m_Disposables = new();

        private int m_LastClip = -1;

        public StaringFaceSoundView(Observable<StaringFaceAnimator.FaceMode> mode, Observable<Unit> teethClacked,
            AudioSource chatterAudio, AudioClip[] chatterClips, AudioSource screamAudio)
        {
            m_ChatterAudio = chatterAudio;
            m_ChatterClips = chatterClips;
            m_ScreamAudio = screamAudio;

            mode
                .Skip(1)
                .Subscribe(OnModeChanged)
                .AddTo(m_Disposables);

            teethClacked
                .Subscribe(_ => PlayClack())
                .AddTo(m_Disposables);
        }

        public void Dispose()
        {
            m_Disposables.Dispose();
        }

        private void OnModeChanged(StaringFaceAnimator.FaceMode mode)
        {
            if (m_ChatterAudio != null)
            {
                m_ChatterAudio.loop = false;
                m_ChatterAudio.Stop();
            }

            if (m_ScreamAudio == null)
            {
                return;
            }

            if (mode != StaringFaceAnimator.FaceMode.Scream)
            {
                m_ScreamAudio.Stop();
                return;
            }

            if (m_ScreamAudio.clip != null)
            {
                m_ScreamAudio.Play();
            }
        }

        private void PlayClack()
        {
            if (m_ChatterAudio == null)
            {
                return;
            }

            var clip = PickClack();

            if (clip != null)
            {
                m_ChatterAudio.PlayOneShot(clip);
            }
        }

        private AudioClip PickClack()
        {
            if (m_ChatterClips == null || m_ChatterClips.Length == 0)
            {
                return m_ChatterAudio.clip;
            }

            int index = UnityEngine.Random.Range(0, m_ChatterClips.Length);

            if (index == m_LastClip)
            {
                index = (index + 1) % m_ChatterClips.Length;
            }

            m_LastClip = index;
            return m_ChatterClips[index];
        }
    }
}
