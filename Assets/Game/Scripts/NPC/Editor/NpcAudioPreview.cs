using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Game.Scripts.NPC.Editor
{
    /// <summary>
    /// Послушать звук в инспекторе, не запуская игру: предпрослушивание редактора (UnityEditor.AudioUtil, открытого
    /// доступа к нему нет). Звучит на полной громкости, без задержки и расстояния.
    /// </summary>
    internal static class NpcAudioPreview
    {
        private const BindingFlags StaticMethods = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly Type s_AudioUtil = typeof(AudioImporter).Assembly.GetType("UnityEditor.AudioUtil");
        private static readonly MethodInfo s_Play = s_AudioUtil?.GetMethod("PlayPreviewClip", StaticMethods, null,
            new[] { typeof(AudioClip), typeof(int), typeof(bool) }, null);
        private static readonly MethodInfo s_Stop = s_AudioUtil?.GetMethod("StopAllPreviewClips", StaticMethods, null, Type.EmptyTypes, null);
        private static readonly MethodInfo s_IsPlaying = s_AudioUtil?.GetMethod("IsPreviewClipPlaying", StaticMethods, null, Type.EmptyTypes, null);

        private static AudioClip s_Clip;

        public static bool IsAvailable => s_Play != null && s_Stop != null && s_IsPlaying != null;

        public static bool IsPlaying(AudioClip clip)
        {
            return IsAvailable && s_Clip == clip && (bool)s_IsPlaying.Invoke(null, null);
        }

        public static void Play(AudioClip clip)
        {
            if (!IsAvailable)
            {
                return;
            }

            s_Stop.Invoke(null, null);
            s_Play.Invoke(null, new object[] { clip, 0, false });
            s_Clip = clip;
        }

        public static void Stop()
        {
            if (!IsAvailable || s_Clip == null)
            {
                return;
            }

            s_Stop.Invoke(null, null);
            s_Clip = null;
        }
    }
}
