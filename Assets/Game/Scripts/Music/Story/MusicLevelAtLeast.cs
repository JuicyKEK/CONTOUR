using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Scripts.Music.Data;
using Game.Scripts.Music.Interfaces;
using GBS;
using GBS.Steps;
using UnityEngine;

namespace Game.Scripts.Music.Story
{
    /// <summary>
    /// Условие графа GBS: уровень музыки не ниже заданного (например, 3 - за игроком гонятся). Считается сам уровень, а не звук:
    /// слой входит чуть позже, на границе такта.
    /// </summary>
    [Serializable, GBSMenu("Music/Music Level At Least")]
    public class MusicLevelAtLeast : GBSCondition
    {
        [SerializeField] private MusicLevel m_Level = MusicLevel.Near;

        public MusicLevelAtLeast()
        {
        }

        public MusicLevelAtLeast(MusicLevel level)
        {
            m_Level = level;
        }

        public override UniTask WaitAsync(GBSConditionContext context, CancellationToken token)
        {
            var music = context.Story.Resolve<IMusicLevel>();

            if (music == null)
            {
                Debug.LogWarning("[GBS] Music Level At Least: в игре нет MusicLevelController - уровня музыки не дождаться.");
                return UniTask.Never(token);
            }

            return music.Level.CurrentValue >= m_Level
                ? UniTask.CompletedTask
                : UniTask.WaitUntil(() => music.Level.CurrentValue >= m_Level, cancellationToken: token);
        }
    }
}
