using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Scripts.Music.Core;
using Game.Scripts.Music.Data;
using GBS;
using GBS.Steps;
using UnityEngine;

namespace Game.Scripts.Music.Story
{
    /// <summary>
    /// Действие графа GBS: поставить уровень музыки или вернуть автоматический (по монстрам). Поставленный уровень держится, что бы
    /// ни делали монстры, и сохраняется вместе с сюжетом - не забудьте потом вернуть автоматический.
    /// </summary>
    [Serializable, GBSMenu("Music/Set Music Level")]
    public class SetMusicLevel : GBSAction, IGBSFastForward
    {
        [Tooltip("Вернуть автоматический уровень: снова считается сам по монстрам. Level тогда не важен.")]
        [SerializeField] private bool m_Automatic;
        [SerializeField] private MusicLevel m_Level;

        public SetMusicLevel()
        {
        }

        public SetMusicLevel(MusicLevel level)
        {
            m_Level = level;
        }

        public override UniTask ExecuteAsync(StoryContext context, CancellationToken token)
        {
            FastForward(context.State);
            return UniTask.CompletedTask;
        }

        public void FastForward(IStoryState state)
        {
            if (m_Automatic)
            {
                MusicStoryLevel.Clear(state);
            }
            else
            {
                MusicStoryLevel.Set(state, m_Level);
            }
        }
    }
}
