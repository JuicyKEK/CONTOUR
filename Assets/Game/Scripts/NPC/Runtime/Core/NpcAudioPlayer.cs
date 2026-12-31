using System.Collections.Generic;
using Game.Scripts.Audio;
using Game.Scripts.NPC.Runtime.Data;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Core
{
    /// <summary>
    /// Звуки бота на трёх источниках:
    ///  - действия по ключу ("Chase", "Attack"...): у действия одна дорожка или несколько, каждая со своей задержкой;
    ///    разовые звучат на источнике действий поверх друг друга, зацикленные - каждая на своём источнике (их бот
    ///    создаёт по мере надобности с настройками источника действий) и звучат, пока не начнётся другое действие
    ///    с зацикленной дорожкой;
    ///  - шаги: по пройденному пути (спокойный шаг и бег звучат разными звуками и с разной частотой)
    ///    или из событий анимации (Footstep);
    ///  - голос: свой для каждого состояния поведения (сопение в покое, рык в погоне...).
    /// Источники шагов и голоса бот создаёт сам (3D-звук, <see cref="CreateSource"/>), если они не заданы в NpcController.
    /// </summary>
    public class NpcAudioPlayer
    {
        private struct PendingSound
        {
            public NpcActionSound Sound;
            public float TimeLeft;
        }

        private readonly AudioSource m_ActionSource;
        private readonly AudioSource m_FootstepSource;
        private readonly AudioSource m_VoiceSource;
        private readonly List<AudioSource> m_LoopSources = new();
        private readonly List<PendingSound> m_PendingSounds = new();
        private readonly FloorHearing m_FloorHearing = new();

        private NpcSoundProfileSO m_Profile;
        private float m_DistanceSinceStep;
        private Vector3 m_LastPosition;
        private bool m_HasLastPosition;

        private NpcVoiceEntry m_Voice;
        private bool m_HasVoice;
        private float m_VoiceTimer;

        public NpcAudioPlayer(AudioSource actionSource, AudioSource footstepSource, AudioSource voiceSource)
        {
            m_ActionSource = actionSource;
            m_FootstepSource = footstepSource;
            m_VoiceSource = voiceSource;
            m_FloorHearing.Add(actionSource);
            m_FloorHearing.Add(footstepSource);
            m_FloorHearing.Add(voiceSource);
        }

        /// <summary>
        /// Источник 3D-звука на боте: расстояния - из профиля звуков, группа микшера - как у источника действий.
        /// </summary>
        public static AudioSource CreateSource(Transform self, string objectName, AudioSource actionSource, NpcSoundProfileSO profile)
        {
            var holder = new GameObject(objectName);
            holder.transform.SetParent(self, false);
            holder.transform.localPosition = Vector3.up * 1f;
            var source = holder.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = profile != null ? profile.MinDistance : 1f;
            source.maxDistance = profile != null ? profile.MaxDistance : 20f;
            source.outputAudioMixerGroup = actionSource != null ? actionSource.outputAudioMixerGroup : null;
            return source;
        }

        public NpcSoundProfileSO Profile => m_Profile;

        /// <summary>Нет - бота слышно только на его этаже (NpcSoundProfileSO.FloorHearing).</summary>
        public bool IsHeardFromOtherFloors { get; set; } = true;

        /// <summary>Сколько шагов прозвучало (для отладки и проверок).</summary>
        public int FootstepCount { get; private set; }

        /// <summary>Последний прозвучавший шаг был беговым.</summary>
        public bool IsLastFootstepRunning { get; private set; }

        public void SetProfile(NpcSoundProfileSO profile)
        {
            m_Profile = profile;
        }

        /// <summary>
        /// Звуки действия (или анимации убийства): все дорожки начинаются сейчас, каждая через свою задержку. Не начавшиеся дорожки
        /// прошлого действия отменяются; его зацикленные дорожки (дыхание, бег) замолкают, только если у нового действия
        /// есть своя зацикленная, - разовые звуки их не обрывают, а играют поверх.
        /// </summary>
        /// <param name="startTime">С какой секунды анимация началась (проход проёма не с начала клипа): дорожки сдвигаются на столько же.</param>
        public void PlayAction(NpcActionSound[] sounds, float startTime = 0f)
        {
            // Выключенный бот звук не играет - при включении состояние перезапустится и включит его заново.
            if (m_ActionSource == null || !NpcActionSound.HasAny(sounds) || !m_ActionSource.isActiveAndEnabled)
            {
                return;
            }

            m_PendingSounds.Clear();

            if (NpcActionSound.HasLoop(sounds))
            {
                StopLoops();
            }

            foreach (var sound in sounds)
            {
                if (sound.Clip == null)
                {
                    continue;
                }

                float delay = sound.Delay - startTime;

                if (delay > 0f)
                {
                    m_PendingSounds.Add(new PendingSound { Sound = sound, TimeLeft = delay });
                }
                else if (startTime > 0f && delay < -0.05f && !sound.Loop)
                {
                    PlayActionSoundFrom(sound, -delay);
                }
                else
                {
                    PlayActionSound(sound);
                }
            }
        }

        /// <summary>Дорожка не с начала (анимация уже идёт): PlayOneShot так не умеет - отдельный источник с нужного места.</summary>
        private void PlayActionSoundFrom(NpcActionSound sound, float offset)
        {
            if (offset >= sound.Clip.length)
            {
                return;
            }

            var source = GetFreeLoopSource();
            source.loop = false;
            source.clip = sound.Clip;
            source.volume = m_ActionSource.volume * sound.EffectiveVolume;
            source.Play();
            source.time = offset;
        }

        private void PlayActionSound(NpcActionSound sound)
        {
            if (!sound.Loop)
            {
                m_ActionSource.PlayOneShot(sound.Clip, sound.EffectiveVolume);
                return;
            }

            var source = GetFreeLoopSource();
            source.loop = true;
            source.clip = sound.Clip;
            source.volume = m_ActionSource.volume * sound.EffectiveVolume;
            source.Play();
        }

        private void TickActionSounds(float deltaTime)
        {
            for (int i = m_PendingSounds.Count - 1; i >= 0; i--)
            {
                var pending = m_PendingSounds[i];
                pending.TimeLeft -= deltaTime;

                if (pending.TimeLeft > 0f)
                {
                    m_PendingSounds[i] = pending;
                    continue;
                }

                m_PendingSounds.RemoveAt(i);

                if (m_ActionSource != null && m_ActionSource.isActiveAndEnabled)
                {
                    PlayActionSound(pending.Sound);
                }
            }
        }

        /// <summary>Зацикленные дорожки действия стихают (и те, что ещё не начались), разовые доигрывают.</summary>
        public void StopLoops()
        {
            m_PendingSounds.RemoveAll(pending => pending.Sound.Loop);

            foreach (var source in m_LoopSources)
            {
                StopSource(source);
            }
        }

        /// <summary>
        /// Свободный источник для зацикленной дорожки; нет свободного - создаётся новый рядом с источником действий,
        /// с его настройками (3D-звук, расстояния, группа микшера).
        /// </summary>
        private AudioSource GetFreeLoopSource()
        {
            foreach (var source in m_LoopSources)
            {
                if (source != null && !source.isPlaying)
                {
                    return source;
                }
            }

            var holder = new GameObject("ActionLoop");
            holder.transform.SetParent(m_ActionSource.transform, false);
            var loopSource = holder.AddComponent<AudioSource>();
            loopSource.playOnAwake = false;
            loopSource.outputAudioMixerGroup = m_ActionSource.outputAudioMixerGroup;
            loopSource.priority = m_ActionSource.priority;
            loopSource.pitch = m_ActionSource.pitch;
            loopSource.panStereo = m_ActionSource.panStereo;
            loopSource.spatialBlend = m_ActionSource.spatialBlend;
            loopSource.reverbZoneMix = m_ActionSource.reverbZoneMix;
            loopSource.dopplerLevel = m_ActionSource.dopplerLevel;
            loopSource.spread = m_ActionSource.spread;
            loopSource.rolloffMode = m_ActionSource.rolloffMode;
            loopSource.minDistance = m_ActionSource.minDistance;
            loopSource.maxDistance = m_ActionSource.maxDistance;
            loopSource.bypassEffects = m_ActionSource.bypassEffects;
            loopSource.bypassListenerEffects = m_ActionSource.bypassListenerEffects;
            loopSource.bypassReverbZones = m_ActionSource.bypassReverbZones;
            loopSource.spatialize = m_ActionSource.spatialize;

            if (m_ActionSource.rolloffMode == AudioRolloffMode.Custom)
            {
                loopSource.SetCustomCurve(AudioSourceCurveType.CustomRolloff, m_ActionSource.GetCustomCurve(AudioSourceCurveType.CustomRolloff));
            }

            m_LoopSources.Add(loopSource);
            m_FloorHearing.AddCopy(loopSource, m_ActionSource);
            return loopSource;
        }

        /// <summary>
        /// Состояние поведения сменилось - сменить голос.
        /// </summary>
        public void OnStateChanged(NpcStateId state)
        {
            bool hadLoop = m_HasVoice && m_Voice.Loop;
            m_HasVoice = m_Profile != null && m_Profile.TryGetVoice(state, out m_Voice);

            if (m_VoiceSource == null)
            {
                return;
            }

            if (!m_HasVoice)
            {
                if (hadLoop)
                {
                    m_VoiceSource.Stop();
                }

                return;
            }

            if (m_Voice.Loop)
            {
                var clip = RandomClip(m_Voice.Clips);

                if (m_VoiceSource.clip != clip || !m_VoiceSource.isPlaying || !m_VoiceSource.loop)
                {
                    m_VoiceSource.loop = true;
                    m_VoiceSource.clip = clip;
                    m_VoiceSource.volume = m_Voice.EffectiveVolume;
                    m_VoiceSource.Play();
                }

                return;
            }

            if (hadLoop)
            {
                m_VoiceSource.Stop();
            }

            m_VoiceSource.loop = false;
            // Первый звук нового состояния - сразу (например рык в начале погони), дальше - с паузами.
            m_VoiceTimer = 0f;
        }

        /// <summary>Голос текущего состояния стихает и молчит, пока состояние не сменится (или не начнётся заново).</summary>
        public void StopVoice()
        {
            m_HasVoice = false;
            StopSource(m_VoiceSource);
        }

        public void StopAll()
        {
            m_PendingSounds.Clear();
            StopLoops();
            StopSource(m_VoiceSource);
            StopSource(m_FootstepSource);
            m_HasLastPosition = false;
        }

        private static void StopSource(AudioSource source)
        {
            if (source != null)
            {
                source.Stop();
            }
        }

        /// <summary>
        /// Дальность всех источников бота по тому, на сколько слушатель выше или ниже (NpcSoundProfileSO.FloorHearing). Не
        /// вызывать - дальность прежняя (сцена просмотра противников).
        /// </summary>
        public void UpdateFloor(Vector3 position, Transform listener)
        {
            if (m_Profile != null && listener != null)
            {
                m_FloorHearing.Update(m_Profile.FloorHearing, position.y - listener.position.y, !IsHeardFromOtherFloors);
            }
        }

        public void Tick(Vector3 position, float speed, float deltaTime)
        {
            TickActionSounds(deltaTime);
            TickFootsteps(position, speed);
            TickVoice(deltaTime);
        }

        /// <summary>
        /// Шаг из события анимации (NpcAnimationEventRelay.Footstep).
        /// </summary>
        public void PlayFootstep(float speed)
        {
            if (m_Profile == null || m_FootstepSource == null)
            {
                return;
            }

            bool isRunning = speed >= m_Profile.RunSpeedThreshold;
            var clip = RandomClip(isRunning ? m_Profile.RunSteps : m_Profile.WalkSteps);

            if (clip == null)
            {
                return;
            }

            m_FootstepSource.pitch = Random.Range(0.92f, 1.08f);
            m_FootstepSource.PlayOneShot(clip, isRunning ? m_Profile.RunStepVolume : m_Profile.StepVolume);
            FootstepCount++;
            IsLastFootstepRunning = isRunning;
        }

        private void TickFootsteps(Vector3 position, float speed)
        {
            if (!m_HasLastPosition)
            {
                m_LastPosition = position;
                m_HasLastPosition = true;
                return;
            }

            var moved = position - m_LastPosition;
            moved.y = 0f;
            m_LastPosition = position;

            if (m_Profile == null || m_Profile.FootstepsFromAnimation)
            {
                return;
            }

            m_DistanceSinceStep += moved.magnitude;

            if (m_DistanceSinceStep >= m_Profile.GetStepDistance(speed))
            {
                m_DistanceSinceStep = 0f;
                PlayFootstep(speed);
            }
        }

        private void TickVoice(float deltaTime)
        {
            if (!m_HasVoice || m_Voice.Loop || m_VoiceSource == null)
            {
                return;
            }

            // Пауза считается после окончания предыдущего звука.
            if (m_VoiceSource.isPlaying)
            {
                return;
            }

            m_VoiceTimer -= deltaTime;

            if (m_VoiceTimer > 0f)
            {
                return;
            }

            var clip = RandomClip(m_Voice.Clips);

            if (clip != null)
            {
                m_VoiceSource.clip = clip;
                m_VoiceSource.volume = m_Voice.EffectiveVolume;
                m_VoiceSource.pitch = Random.Range(0.95f, 1.05f);
                m_VoiceSource.Play();
            }

            m_VoiceTimer = Random.Range(Mathf.Min(m_Voice.MinInterval, m_Voice.MaxInterval), Mathf.Max(m_Voice.MinInterval, m_Voice.MaxInterval));
        }

        private static AudioClip RandomClip(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0)
            {
                return null;
            }

            return clips[Random.Range(0, clips.Length)];
        }
    }
}
