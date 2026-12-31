using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Data
{
    /// <summary>
    /// Что играет аниматор по логическому ключу действия, если состояние или триггер зовётся не так, как ключ.
    /// </summary>
    [Serializable]
    public struct NpcAnimationEntry
    {
        [Tooltip("Ключ действия: его называет код бота ('Roar', 'Knock', 'Threaten'...), граф или точка маршрута.")]
        public string Key;

        [Tooltip("Триггер или состояние аниматора, которое играет по этому ключу (например 'Door_Bash').")]
        public string AnimatorState;
    }

    /// <summary>
    /// Анимации одного типа бота (или одного его облика - см. NpcAppearance): какое состояние аниматора играет по ключу
    /// действия, проходы в дверной проём, убийства от первого лица. Это общее для всех ботов; анимации, которые есть только
    /// у одного монстра, - в наследниках (ConciergeAnimationProfileSO, KitchenCrawlerAnimationProfileSO...). Код узнаёт о них
    /// по интерфейсам (INpcThrowAnimation, INpcClimbAnimations...), а не по классу профиля.
    /// Звуки - в профиле звуков (NpcSoundProfileSO).
    ///
    /// Параметры аниматора, которые бот выставляет сам каждый кадр, если они есть в контроллере:
    /// Speed (float, м/с), State (int, NpcStateId), IsAggressive (bool), Anger (float 0..1),
    /// RunSpeedMultiplier (float, множитель скорости бега - только если задана скорость клипа бега, INpcRunAnimationSpeed),
    /// WalkSpeedMultiplier (float, множитель скорости шага - только если заданы скорости клипов шага, INpcWalkAnimationSpeed).
    /// </summary>
    [CreateAssetMenu(menuName = "NPC/Animation Profile", fileName = "NpcAnimationProfile")]
    public class NpcAnimationProfileSO : ScriptableObject
    {
        [Tooltip("Аниматор монстра. Игра его отсюда не берёт: по нему инспектор проверяет, что состояния с именами ниже есть.")]
        [SerializeField] private RuntimeAnimatorController m_Controller;

        [Header("Действия")]
        [Tooltip("Только ключи, которые зовутся не так, как состояние или триггер аниматора. Ключа здесь нет - играет " +
                 "триггер или состояние с именем самого ключа.")]
        [SerializeField] private NpcAnimationEntry[] m_Actions = Array.Empty<NpcAnimationEntry>();

        [Header("Проход в дверной проём (NpcDoorway)")]
        [Tooltip("Анимации прохода в проём: шагом и бегом. Пусто - бот идёт через проём обычной походкой.")]
        [SerializeField] private NpcDoorwayClip[] m_DoorwayClips = Array.Empty<NpcDoorwayClip>();

        [Header("Убийство от первого лица")]
        [Tooltip("Анимации убийства: при поимке берётся случайная, камера игрока идёт за костью глаз игрока в скелете бота. " +
                 "Пусто - бот играет действие 'Kill'.")]
        [SerializeField] private NpcKillClip[] m_KillClips = Array.Empty<NpcKillClip>();
        [Tooltip("Кость в скелете бота, где в анимациях убийства глаза игрока (ось Y - вверх, Z - куда он смотрит).")]
        [SerializeField] private string m_KillEyeBone = "PlayerEye";

        private Dictionary<string, string> m_Lookup;

        public bool HasDoorwayClips => m_DoorwayClips != null && m_DoorwayClips.Length > 0;
        public bool HasKillClips => m_KillClips != null && m_KillClips.Length > 0;

        /// <summary>Все анимации убийства, в том числе выключенные (NpcKillClip.Use).</summary>
        public IReadOnlyList<NpcKillClip> KillClips => m_KillClips ?? Array.Empty<NpcKillClip>();
        public string KillEyeBone => m_KillEyeBone;

        private void OnEnable()
        {
            // Ассет мог поменяться в инспекторе - таблицу ключей собираем заново.
            m_Lookup = null;
        }

        private void OnValidate()
        {
            m_Lookup = null;
        }

        /// <summary>
        /// Триггер или состояние аниматора по ключу действия; ключа в профиле нет - сам ключ.
        /// </summary>
        public string GetAnimatorState(string key)
        {
            EnsureLookup();
            return !string.IsNullOrEmpty(key) && m_Lookup.TryGetValue(key, out string state) ? state : key;
        }

        /// <summary>
        /// Случайная анимация убийства из включённых, для которых fits вернул true (fits null - из всех). False - таких нет.
        /// </summary>
        public bool TryGetRandomKillClip(Predicate<NpcKillClip> fits, out NpcKillClip clip)
        {
            clip = default;

            if (!HasKillClips)
            {
                return false;
            }

            var candidates = new List<NpcKillClip>();

            foreach (var c in m_KillClips)
            {
                if (c.IsUsed && (fits == null || fits(c)))
                {
                    candidates.Add(c);
                }
            }

            if (candidates.Count == 0)
            {
                return false;
            }

            clip = candidates[UnityEngine.Random.Range(0, candidates.Count)];
            return true;
        }

        /// <summary>
        /// Анимация прохода в проём для бега (run) или шага; нет такой - любая из заданных.
        /// </summary>
        public bool TryGetDoorwayClip(bool run, out NpcDoorwayClip clip)
        {
            clip = default;

            if (!HasDoorwayClips)
            {
                return false;
            }

            foreach (var c in m_DoorwayClips)
            {
                if (c.Run == run && c.Clip != null)
                {
                    clip = c;
                    return true;
                }
            }

            clip = m_DoorwayClips[0];
            return clip.Clip != null;
        }

        private void EnsureLookup()
        {
            if (m_Lookup != null)
            {
                return;
            }

            m_Lookup = new Dictionary<string, string>(m_Actions?.Length ?? 0);

            if (m_Actions == null)
            {
                return;
            }

            foreach (var entry in m_Actions)
            {
                if (!string.IsNullOrEmpty(entry.Key) && !string.IsNullOrEmpty(entry.AnimatorState))
                {
                    m_Lookup[entry.Key] = entry.AnimatorState;
                }
            }
        }
    }
}
