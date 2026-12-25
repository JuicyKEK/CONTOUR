using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Scripts.Audio.Interfaces;
using R3;
using UnityEngine;

namespace Game.Scripts.Audio
{
    /// <summary>
    /// Звук на заданных секундах клипа (IsPlaySound, на него подписан SoundPlayer на этом же объекте). Что за клип, идёт ли
    /// он и на какой он секунде - решает наследник; когда клип начался, он вызывает <see cref="PlayAsync"/>.
    /// </summary>
    public abstract class TimedSoundView : MonoBehaviour, ISoundPlay
    {
        [Tooltip("На каких секундах клипа звучит.")]
        [SerializeField] private float[] m_Times = Array.Empty<float>();
        [Tooltip("Через сколько секунд всё повторяется, пока идёт клип (у клипа по кругу - его длина). 0 - не повторяется.")]
        [SerializeField, Min(0f)] private float m_RepeatEvery;

        private readonly Subject<Unit> m_IsPlaySound = new();

        public Subject<Unit> IsPlaySound => m_IsPlaySound;

        protected abstract bool IsClipPlaying { get; }
        protected abstract float ClipTime { get; }

        protected async UniTaskVoid PlayAsync(CancellationToken token)
        {
            float previousTime = -1f;

            while (IsClipPlaying)
            {
                float time = ClipTime;

                foreach (float playTime in m_Times)
                {
                    if (GetPlayCount(playTime, time) > GetPlayCount(playTime, previousTime))
                    {
                        m_IsPlaySound.OnNext(Unit.Default);

                        if (!OnPlayed())
                        {
                            return;
                        }
                    }
                }

                previousTime = time;

                if (await UniTask.Yield(PlayerLoopTiming.Update, token).SuppressCancellationThrow())
                {
                    return;
                }
            }
        }

        /// <summary>
        /// Звук только что начался. False - в этот раз больше не звучать.
        /// </summary>
        protected virtual bool OnPlayed()
        {
            return true;
        }

        protected virtual void OnDestroy()
        {
            m_IsPlaySound.Dispose();
        }

        // Сколько раз звук с секунды playTime должен был прозвучать к секунде time.
        private int GetPlayCount(float playTime, float time)
        {
            if (time < playTime)
            {
                return 0;
            }

            return m_RepeatEvery > 0f ? 1 + Mathf.FloorToInt((time - playTime) / m_RepeatEvery) : 1;
        }
    }
}
