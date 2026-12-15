using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Scripts.Audio.Interfaces;
using R3;
using UnityEngine;

namespace Game.Scripts.HandsBouquet.View
{
    /// <summary>
    /// Один звук сцены захвата: в какой фазе и на каких секундах её клипа он играет (IsPlaySound, на него подписан
    /// SoundPlayer на этом же объекте). Лежит на дочернем объекте букета; звуков столько, сколько таких объектов.
    /// </summary>
    public class HandsBouquetSoundView : MonoBehaviour, ISoundPlay
    {
        // Запас на загрузку записи.
        private const float DestroyDelay = 1f;

        [Tooltip("Во время чего звучит: Grab - окно осмотра, Strangle - удушье, Run - побег.")]
        [SerializeField] private HandsBouquetPhase m_PlayPhase = HandsBouquetPhase.Strangle;
        [Tooltip("На каких секундах клипа этой фазы.")]
        [SerializeField] private float[] m_Times = Array.Empty<float>();
        [Tooltip("Через сколько секунд всё повторяется, пока идёт фаза (у бега - длина его клипа). 0 - не повторяется.")]
        [SerializeField, Min(0f)] private float m_RepeatEvery;

        [Header("Звук дольше сцены")]
        [Tooltip("Включено - звучит один раз и доигрывает до конца, даже если букет уже исчез (игрок ещё откашливается).")]
        [SerializeField] private bool m_PlayToEnd;
        [Tooltip("Источник, на котором играет SoundPlayer: когда его запись кончится, объект со звуком удалится сам. Нужен " +
                 "только для Play To End.")]
        [SerializeField] private AudioSource m_AudioSource;

        private readonly CompositeDisposable m_Disposables = new();
        private readonly Subject<Unit> m_IsPlaySound = new();
        private IHandsBouquetScene m_Scene;

        public Subject<Unit> IsPlaySound => m_IsPlaySound;

        private void Start()
        {
            m_Scene = GetComponentInParent<IHandsBouquetScene>();

            if (m_Scene == null)
            {
                Debug.LogWarning($"[{nameof(HandsBouquetSoundView)}] {name}: выше нет букета (HandsBouquetController).", this);
                return;
            }

            if (m_PlayToEnd && m_AudioSource == null)
            {
                Debug.LogWarning($"[{nameof(HandsBouquetSoundView)}] {name}: для Play To End не назначен источник звука - звук " +
                                 "оборвётся, когда исчезнет букет.", this);
            }

            m_Scene.Phase
                .Where(phase => phase == m_PlayPhase)
                .Subscribe(_ => PlayAsync(destroyCancellationToken).Forget())
                .AddTo(m_Disposables);
        }

        private async UniTaskVoid PlayAsync(CancellationToken token)
        {
            float previousTime = -1f;

            while (m_Scene.Phase.CurrentValue == m_PlayPhase)
            {
                float time = m_Scene.PhaseTime;

                foreach (float playTime in m_Times)
                {
                    if (GetPlayCount(playTime, time) > GetPlayCount(playTime, previousTime))
                    {
                        m_IsPlaySound.OnNext(Unit.Default);

                        if (m_PlayToEnd && m_AudioSource != null)
                        {
                            Detach();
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
        /// Дальше объект со звуком живёт без букета, пока запись не доиграет.
        /// </summary>
        private void Detach()
        {
            transform.SetParent(null, true);
            float length = m_AudioSource.clip != null ? m_AudioSource.clip.length : 0f;
            Destroy(gameObject, length + DestroyDelay);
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

        private void OnDestroy()
        {
            m_Disposables.Dispose();
            m_IsPlaySound.Dispose();
        }
    }
}
