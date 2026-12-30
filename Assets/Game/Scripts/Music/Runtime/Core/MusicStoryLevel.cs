using Game.Scripts.Music.Data;
using GBS;

namespace Game.Scripts.Music.Core
{
    /// <summary>
    /// Уровень музыки, поставленный сюжетом. Лежит в состоянии сюжета, поэтому переживает сохранение и загрузку.
    /// </summary>
    public static class MusicStoryLevel
    {
        private const string Key = "Music/StoryLevel";

        // 0 - ключа ещё нет или уровень снова считается сам, поэтому уровни записаны со сдвигом.
        private const int Automatic = 0;

        public static void Set(IStoryState state, MusicLevel level)
        {
            state.SetValue(Key, (int)level + 1);
        }

        public static void Clear(IStoryState state)
        {
            state.SetValue(Key, Automatic);
        }

        public static bool TryGet(IStoryState state, out MusicLevel level)
        {
            int value = state != null ? state.GetValue(Key) : Automatic;
            level = value == Automatic ? MusicLevel.Calm : (MusicLevel)(value - 1);
            return value != Automatic;
        }
    }
}
