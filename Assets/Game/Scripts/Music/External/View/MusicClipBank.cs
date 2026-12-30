using System.Collections.Generic;
using Game.Scripts.Music.Data;
using UnityEngine;

namespace Game.Scripts.Music.View
{
    /// <summary>
    /// Держит в памяти только те звуки музыки, которые сейчас нужны: мелодии всех локаций сразу заняли бы сотни мегабайт. Работает с
    /// клипами, у которых в импорте выключено Preload Audio Data; остальные Unity держит сама.
    /// </summary>
    public sealed class MusicClipBank
    {
        private readonly Dictionary<AudioClip, int> m_Users = new();

        public void Acquire(AudioClip clip)
        {
            if (clip == null)
            {
                return;
            }

            m_Users.TryGetValue(clip, out int count);
            m_Users[clip] = count + 1;

            if (clip.loadState == AudioDataLoadState.Unloaded)
            {
                clip.LoadAudioData();
            }
        }

        public void Release(AudioClip clip)
        {
            if (clip == null || !m_Users.TryGetValue(clip, out int count))
            {
                return;
            }

            if (count > 1)
            {
                m_Users[clip] = count - 1;
                return;
            }

            m_Users.Remove(clip);

            if (!clip.preloadAudioData)
            {
                clip.UnloadAudioData();
            }
        }

        /// <summary>Загружается прямо сейчас. Незагрузившийся клип не ждём: он просто промолчит.</summary>
        public static bool IsLoading(AudioClip clip)
        {
            return clip != null && clip.loadState == AudioDataLoadState.Loading;
        }

        /// <summary>Слои и аплифтеры набора.</summary>
        public void AcquireMusic(MusicSetSO set)
        {
            for (int i = 0; i < MusicSetSO.LevelCount; i++)
            {
                var layer = set.GetLayer((MusicLevel)i);
                Acquire(layer.Clip);
                Acquire(layer.Riser);
            }
        }

        public void ReleaseMusic(MusicSetSO set)
        {
            for (int i = 0; i < MusicSetSO.LevelCount; i++)
            {
                var layer = set.GetLayer((MusicLevel)i);
                Release(layer.Clip);
                Release(layer.Riser);
            }
        }

        public static bool IsMusicLoading(MusicSetSO set)
        {
            for (int i = 0; i < MusicSetSO.LevelCount; i++)
            {
                var layer = set.GetLayer((MusicLevel)i);

                if (IsLoading(layer.Clip) || IsLoading(layer.Riser))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
