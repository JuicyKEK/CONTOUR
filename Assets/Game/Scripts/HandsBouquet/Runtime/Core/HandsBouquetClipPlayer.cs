using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Game.Scripts.HandsBouquet.Core
{
    /// <summary>
    /// Ставит модель в позу клипа на нужной секунде - сразу, в том же кадре. Сам время не двигает.
    /// </summary>
    public sealed class HandsBouquetClipPlayer : IDisposable
    {
        private readonly PlayableGraph m_Graph;
        private readonly AnimationPlayableOutput m_Output;
        private AnimationClip m_Clip;
        private AnimationClipPlayable m_Playable;

        public HandsBouquetClipPlayer(Animator animator)
        {
            m_Graph = PlayableGraph.Create(animator.name);
            m_Graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            m_Output = AnimationPlayableOutput.Create(m_Graph, "Model", animator);
            m_Graph.Play();
        }

        public void Show(AnimationClip clip, float time)
        {
            if (m_Clip != clip)
            {
                if (m_Playable.IsValid())
                {
                    m_Playable.Destroy();
                }

                m_Clip = clip;
                m_Playable = AnimationClipPlayable.Create(m_Graph, clip);
                m_Output.SetSourcePlayable(m_Playable);
            }

            m_Playable.SetTime(time);
            m_Graph.Evaluate();
        }

        public void Dispose()
        {
            if (m_Graph.IsValid())
            {
                m_Graph.Destroy();
            }
        }
    }
}
