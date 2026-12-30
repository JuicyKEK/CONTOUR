using Game.Scripts.NPC.Runtime.Controllers;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Behaviours.ChainedSuit
{
    /// <summary>
    /// Тело ChainedSuit: клипы оков по ключам (состояния аниматора, звук - из профиля, если есть), повтор незацикленного клипа
    /// (заглушки Bound_Thrash), поза на коленях - капсула ниже, агент выключен: стоящий размер проход к пультовой не загораживает.
    /// </summary>
    public sealed class ChainedSuitBody
    {
        private readonly NpcController m_Npc;
        private readonly Animator m_Animator;
        private readonly CapsuleCollider m_Capsule;
        private readonly NavMeshAgent m_Agent;
        private readonly ChainedSuitSettingsSO m_Settings;
        private readonly AudioSource m_Audio;
        private AudioSource m_FarAudio;

        public ChainedSuitBody(NpcController npc, Animator animator, CapsuleCollider capsule, NavMeshAgent agent, ChainedSuitSettingsSO settings,
            AudioSource audio)
        {
            m_Audio = audio;
            m_Npc = npc;
            m_Animator = animator;
            m_Capsule = capsule;
            m_Agent = agent;
            m_Settings = settings;
        }

        /// <summary>На коленях: капсула и агент уже в этой позе.</summary>
        public bool IsKneeling { get; private set; }

        /// <summary>Клип и звук по ключу (пустой - ничего).</summary>
        public void Play(string key)
        {
            if (!string.IsNullOrEmpty(key))
            {
                m_Npc.PlayAnimationSound(key);
            }
        }

        /// <summary>Параметр аниматора (float), если он есть в контроллере.</summary>
        public void SetFloat(string parameter, float value)
        {
            if (m_Animator == null || string.IsNullOrEmpty(parameter))
            {
                return;
            }

            foreach (var p in m_Animator.parameters)
            {
                if (p.type == AnimatorControllerParameterType.Float && p.name == parameter)
                {
                    m_Animator.SetFloat(parameter, value);
                    return;
                }
            }
        }

        /// <summary>
        /// Клип с переходом заданной длины и звук по ключу (свой переход, а не общий 0,25 с: Dragged - Bound_Thrash). 0 или нет
        /// такого состояния - как Play.
        /// </summary>
        public void CrossFade(string key, float seconds)
        {
            if (string.IsNullOrEmpty(key))
            {
                return;
            }

            int hash = Animator.StringToHash(key);

            if (seconds <= 0f || m_Animator == null || !m_Animator.isActiveAndEnabled || !m_Animator.HasState(0, hash))
            {
                Play(key);
                return;
            }

            m_Animator.CrossFadeInFixedTime(hash, seconds, 0);
            m_Npc.PlayActionSound(key);
        }

        /// <summary>Замолкают циклы звуков действий (волочение, метание в цепях).</summary>
        public void StopLoops()
        {
            m_Npc.StopActionLoops();
        }

        /// <summary>Только звук по ключу профиля.</summary>
        public void Sound(string key)
        {
            if (!string.IsNullOrEmpty(key))
            {
                m_Npc.PlayActionSound(key);
            }
        }

        /// <summary>
        /// Разовый звук, слышный дальше обычных (до maxDistance м): свой источник на теле, создаётся при первом звуке как копия
        /// источника NPC (та же группа микшера, тот же спад), только дальность другая.
        /// </summary>
        public void PlayFar(AudioClip clip, float volume, float maxDistance)
        {
            if (clip == null || m_Audio == null)
            {
                return;
            }

            if (m_FarAudio == null)
            {
                var holder = new GameObject("FarAudio");
                holder.transform.SetParent(m_Audio.transform, false);
                m_FarAudio = holder.AddComponent<AudioSource>();
                m_FarAudio.playOnAwake = false;
                m_FarAudio.outputAudioMixerGroup = m_Audio.outputAudioMixerGroup;
                m_FarAudio.spatialBlend = m_Audio.spatialBlend;
                m_FarAudio.rolloffMode = m_Audio.rolloffMode;
                m_FarAudio.minDistance = m_Audio.minDistance;
                m_FarAudio.dopplerLevel = m_Audio.dopplerLevel;
            }

            m_FarAudio.maxDistance = Mathf.Max(maxDistance, m_FarAudio.minDistance + 0.1f);
            m_FarAudio.PlayOneShot(clip, volume);
        }

        /// <summary>Сдвинуть корень (его тянут цепи): по навмешу, если агент на нём, иначе как есть.</summary>
        public void MoveTo(Vector3 position)
        {
            if (m_Agent != null && m_Agent.isActiveAndEnabled && m_Agent.isOnNavMesh)
            {
                m_Agent.Move(position - m_Agent.transform.position);
                return;
            }

            if (m_Agent != null)
            {
                m_Agent.transform.position = position;
            }
        }

        /// <summary>Играет клип key, и он незациклен и доигран - сыграть заново (метаться, пока скован).</summary>
        public void KeepPlaying(string key)
        {
            if (m_Animator == null || string.IsNullOrEmpty(key) || m_Animator.IsInTransition(0))
            {
                return;
            }

            var state = m_Animator.GetCurrentAnimatorStateInfo(0);

            if (!state.IsName(key))
            {
                Play(key);
            }
            else if (!state.loop && state.normalizedTime >= 1f)
            {
                m_Animator.Play(key, 0, 0f);
            }
        }

        /// <summary>Встал на колени навсегда: капсула ниже, агент выключен.</summary>
        public void Kneel()
        {
            if (IsKneeling)
            {
                return;
            }

            IsKneeling = true;

            if (m_Agent != null && m_Agent.enabled)
            {
                if (m_Agent.isOnNavMesh)
                {
                    m_Agent.ResetPath();
                }

                m_Agent.enabled = false;
            }

            if (m_Capsule != null)
            {
                m_Capsule.direction = 1;
                m_Capsule.height = m_Settings.KneelCapsuleHeight;
                m_Capsule.radius = Mathf.Min(m_Settings.KneelCapsuleRadius, m_Settings.KneelCapsuleHeight * 0.5f);
                m_Capsule.center = new Vector3(0f, m_Settings.KneelCapsuleHeight * 0.5f, 0f);
            }
        }
    }
}
