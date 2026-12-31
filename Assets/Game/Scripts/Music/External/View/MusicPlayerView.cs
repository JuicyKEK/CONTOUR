using Game.Scripts.Instructions.Interfaces;
using Game.Scripts.LocationScene.Runtime.Data;
using Game.Scripts.LocationScene.Runtime.Interfaces;
using Game.Scripts.Music.Data;
using Game.Scripts.Music.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;
using UnityEngine.Audio;

namespace Game.Scripts.Music.View
{
    /// <summary>
    /// Звук музыки: играет набор нынешней локации (MusicCatalogSO) на нынешнем уровне (<see cref="IMusicLevel"/>). Набор сменился -
    /// один плавно уходит, другой входит сразу на нужном уровне. Набора нет - тишина.
    /// Всё идёт по часам звука: на паузе и на экране загрузки звук игры стоит (AudioListener.pause), стоят и они, поэтому потом
    /// музыка продолжается с того же места. Пока играет кассета, музыка тише.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(210)]
    [DisallowMultipleComponent]
    public class MusicPlayerView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [Tooltip("Какой набор в какой локации.")]
        [SerializeField] private MusicCatalogSO m_Catalog;
        [Tooltip("Группа музыки микшера: её громкость - ползунок в настройках.")]
        [SerializeField] private AudioMixerGroup m_MixerGroup;
        [SerializeField, Range(0f, 1f)] private float m_Volume = 1f;
        [Tooltip("За сколько секунд музыка одной локации сменяет музыку другой.")]
        [SerializeField, Min(0f)] private float m_SetFadeSeconds = 5f;

        [Header("Пока играет кассета")]
        [Tooltip("Во сколько раз тише музыка: 1 - как обычно, 0 - молчит.")]
        [SerializeField, Range(0f, 1f)] private float m_CassetteVolume = 0.3f;
        [Tooltip("За сколько секунд музыка стихает и возвращается.")]
        [SerializeField, Min(0f)] private float m_CassetteFadeSeconds = 1.5f;

        [Inject(IsOptional = true)] private IMusicLevel m_Level;
        [Inject(IsOptional = true)] private ILocationSceneService m_Locations;
        [Inject(IsOptional = true)] private ICassettePlayer m_CassettePlayer;

        private MusicClipBank m_Bank;
        private MusicDeck m_Deck;
        private MusicDeck m_OtherDeck;
        private MusicAccentPlayer m_Accents;
        private LocationDefinitionSO m_Location;
        private LocationDefinitionSO m_Pending;
        private double m_Time;
        private float m_CassetteGain = 1f;
        private bool m_IsClockRestarted;

        public void MethodInit()
        {
            m_Bank = new MusicClipBank();
            var sources = new MusicSourceFactory(gameObject, m_MixerGroup);
            m_Deck = new MusicDeck(sources, m_Bank);
            m_OtherDeck = new MusicDeck(sources, m_Bank);
            m_Accents = new MusicAccentPlayer(sources, m_Bank);
            m_Time = AudioSettings.dspTime;
            AudioSettings.OnAudioConfigurationChanged += OnAudioConfigurationChanged;
        }

        public void MethodStart()
        {
            if (m_Level == null || m_Locations == null || m_Catalog == null)
            {
                Debug.LogWarning($"[{nameof(MusicPlayerView)}] {name}: нет каталога музыки (Catalog), MusicLevelController или загрузчика локаций - " +
                                 "музыки не будет.", this);
            }
        }

        public void CustomUpdate()
        {
            if (m_Deck == null || m_Level == null || m_Locations == null || m_Catalog == null)
            {
                return;
            }

            // Весь звук игры на паузе (меню, экран загрузки): часы звука стоят, а источники команд не слушают.
            if (AudioListener.pause)
            {
                return;
            }

            double time = AudioSettings.dspTime;
            float deltaTime = (float)(time - m_Time);
            m_Time = time;

            if (m_IsClockRestarted || deltaTime < 0f)
            {
                m_IsClockRestarted = false;
                m_Deck.Restart();
                m_OtherDeck.Stop();
                m_Accents.Restart();
                deltaTime = 0f;
            }

            UpdateSet();
            UpdateSound(time, deltaTime);
        }

        private void OnDestroy()
        {
            AudioSettings.OnAudioConfigurationChanged -= OnAudioConfigurationChanged;

            if (m_Deck == null)
            {
                return;
            }

            m_Accents.SetMusic(null);
            m_Deck.Stop();
            m_OtherDeck.Stop();
        }

        private void OnAudioConfigurationChanged(bool deviceWasChanged)
        {
            m_IsClockRestarted = true;
        }

        private void UpdateSet()
        {
            var location = m_Locations.CurrentLocation.CurrentValue;
            var pending = m_Locations.PendingLocation;

            if (location == m_Location && pending == m_Pending)
            {
                return;
            }

            m_Location = location;
            m_Pending = pending;
            var set = m_Catalog.Find(location, pending);

            if (set != m_Deck.Set || !m_Deck.IsActive)
            {
                ChangeSet(set);
            }
        }

        private void ChangeSet(MusicSetSO set)
        {
            m_Accents.SetMusic(set);

            if (set != null && set.HasSameMusic(m_Deck.Set))
            {
                m_Deck.Continue(set);
                return;
            }

            m_Deck.FadeOut();

            if (set == null)
            {
                return;
            }

            (m_Deck, m_OtherDeck) = (m_OtherDeck, m_Deck);

            // Игрок вернулся, пока прежняя музыка ещё не стихла, - она возвращается, а не начинается заново.
            if (set.HasSameMusic(m_Deck.Set))
            {
                m_Deck.Continue(set);
            }
            else
            {
                m_Deck.Play(set, m_OtherDeck.IsStarted ? m_OtherDeck.Planner.Grid : null);
            }
        }

        private void UpdateSound(double time, float deltaTime)
        {
            var level = m_Level.Level.CurrentValue;
            bool isCassettePlaying = m_CassettePlayer != null && m_CassettePlayer.IsPlaying.CurrentValue;
            m_CassetteGain = Mathf.MoveTowards(m_CassetteGain, isCassettePlaying ? m_CassetteVolume : 1f,
                deltaTime / Mathf.Max(0.01f, m_CassetteFadeSeconds));
            float volume = m_Volume * m_CassetteGain;
            m_Deck.Tick(time, deltaTime, level, volume, m_SetFadeSeconds);
            m_OtherDeck.Tick(time, deltaTime, level, volume, m_SetFadeSeconds);
            m_Accents.Tick(time, m_Deck.Planner.OpenLevel, m_Deck.IsActive && m_Deck.IsStarted, volume);
        }

#if UNITY_EDITOR
        /// <summary>Что звучит сейчас - для инспектора и проверок.</summary>
        public string GetDebugText()
        {
            if (m_Deck == null)
            {
                return "ещё не запущена";
            }

            if (m_Deck.Set == null || !m_Deck.IsStarted)
            {
                return m_Deck.Set == null ? "набора нет - тишина" : $"{m_Deck.Set.name}: звуки загружаются";
            }

            var planner = m_Deck.Planner;
            double bar = (m_Time - planner.Grid.StartTime) / planner.Grid.BarSeconds;
            var text = new System.Text.StringBuilder();
            text.Append($"{m_Deck.Set.name}: громкость {m_Deck.Gain:F2}, такт {bar:F2}, слышны слои до {(int)planner.OpenLevel}, " +
                        $"мелодия от тактов {m_Deck.GetDrift() * 1000d:F0} мс");

            if (planner.IsRising)
            {
                text.Append($"\nаплифтер: слой {(int)planner.RisingTo} войдёт через {planner.ChangeTime - m_Time:F2} с");
            }

            text.Append(m_Accents.Playing != null ? $"\nпризвук: {m_Accents.Playing.name}" : "\nпризвуки, секунд до следующего:");

            for (int i = 0; i < MusicSetSO.LevelCount && m_Accents.Playing == null; i++)
            {
                double next = m_Accents.Schedule.GetNextTime((MusicLevel)i);
                text.Append(double.IsInfinity(next) ? " -" : $" {next - m_Time:F0}");
            }

            if (m_OtherDeck.Set != null)
            {
                text.Append($"\nуходит {m_OtherDeck.Set.name}: громкость {m_OtherDeck.Gain:F2}");
            }

            return text.ToString();
        }
#endif
    }
}
