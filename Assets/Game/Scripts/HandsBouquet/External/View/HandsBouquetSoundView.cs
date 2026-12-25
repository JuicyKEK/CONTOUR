using Game.Scripts.Audio;
using R3;
using UnityEngine;

namespace Game.Scripts.HandsBouquet.View
{
    /// <summary>
    /// Один звук сцены захвата: в какой фазе и на каких секундах её клипа он играет (TimedSoundView, на IsPlaySound подписан
    /// SoundPlayer на этом же объекте). Лежит на дочернем объекте букета; звуков столько, сколько таких объектов.
    /// </summary>
    public class HandsBouquetSoundView : TimedSoundView
    {
        // Запас на загрузку записи.
        private const float DestroyDelay = 1f;

        [Tooltip("Во время чего звучит: Grab - окно осмотра, Strangle - удушье, Run - побег.")]
        [SerializeField] private HandsBouquetPhase m_PlayPhase = HandsBouquetPhase.Strangle;

        [Header("Звук дольше сцены")]
        [Tooltip("Включено - звучит один раз и доигрывает до конца, даже если букет уже исчез (игрок ещё откашливается).")]
        [SerializeField] private bool m_PlayToEnd;
        [Tooltip("Источник, на котором играет SoundPlayer: когда его запись кончится, объект со звуком удалится сам. Нужен " +
                 "только для Play To End.")]
        [SerializeField] private AudioSource m_AudioSource;

        private readonly CompositeDisposable m_Disposables = new();
        private IHandsBouquetScene m_Scene;

        protected override bool IsClipPlaying => m_Scene.Phase.CurrentValue == m_PlayPhase;
        protected override float ClipTime => m_Scene.PhaseTime;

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

        protected override bool OnPlayed()
        {
            if (!m_PlayToEnd || m_AudioSource == null)
            {
                return true;
            }

            Detach();
            return false;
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

        protected override void OnDestroy()
        {
            m_Disposables.Dispose();
            base.OnDestroy();
        }
    }
}
