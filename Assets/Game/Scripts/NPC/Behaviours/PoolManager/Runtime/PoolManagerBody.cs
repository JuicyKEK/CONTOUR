using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Behaviours.PoolManager
{
    /// <summary>
    /// Тело PoolManager: свои состояния аниматора (плавание, знак, удар из воды, подъём, удары в дверь, высыхание, шарит рукой),
    /// скорость клипов ходьбы, бега и плавания, агент (в воде выключен), тишина и смерть.
    ///  - Состояния играются по имени (CrossFade); пока он в своём состоянии, ходьбу и бег NpcAnimatorDriver не включает
    ///    (переходы по скорости - только из Idle, Prowl, Rush). Вернуться к ним - Locomotion().
    ///  - Скорость клипа = скорость / родная скорость клипа (настройки), не быстрее Max Clip Speed Up (плавание - Max Swim Clip
    ///    Speed Up): параметры GaitSpeed (Prowl, Rush, Bottom_Prowl, Bottom_Rush) и SwimSpeed (Swim_Loop).
    ///  - Звук действия - по ключу = имени состояния из профиля звуков (нет ключа - тишина); смена состояния гасит петлю
    ///    (Door_Bang).
    /// </summary>
    public sealed class PoolManagerBody
    {
        public const string IdleState = "Idle";
        public const string SwimLoopState = "Swim_Loop";
        public const string SwimIdleState = "Swim_Idle";
        public const string ListenState = "Listen";
        public const string SwimReachState = "Swim_Reach";
        public const string ClimbOutState = "Climb_Out";
        public const string ClimbOutLowState = "Climb_Out_Low";
        // Ход по дну слитой чаши: клипы Prowl и Rush без переходов по скорости (агент выключен).
        public const string BottomProwlState = "Bottom_Prowl";
        public const string BottomRushState = "Bottom_Rush";
        public const string DoorBangState = "Door_Bang";
        public const string DryCollapseState = "Dry_Collapse";
        public const string GropeState = "Grope";

        private const float Fade = 0.25f;
        private const float MinClipSpeed = 0.3f;
        // Скорость, с которой ходьба считается бегом (как порог Speed в аниматоре).
        public const float RushFrom = 2.4f;

        private static readonly int s_GaitSpeedHash = Animator.StringToHash("GaitSpeed");
        private static readonly int s_SwimSpeedHash = Animator.StringToHash("SwimSpeed");

        private readonly PoolManagerSettingsSO m_Settings;
        private readonly Animator m_Animator;
        private readonly NavMeshAgent m_Agent;
        private readonly Transform m_Self;
        private readonly List<Collider> m_Colliders = new();
        private readonly List<AudioSource> m_Sources = new();
        private readonly CapsuleCollider m_Capsule;
        private readonly Vector3 m_LandCapsuleCenter;
        private bool m_IsCapsuleInWater;
        private string m_Current;
        private Action<string> m_PlaySound;
        private Action m_StopLoops;
        private bool m_IsMuted;
        private float m_MuteRefresh;

        public PoolManagerBody(PoolManagerSettingsSO settings, Animator animator, NavMeshAgent agent, Transform self)
        {
            m_Settings = settings;
            m_Animator = animator;
            m_Agent = agent;
            m_Self = self;
            self.GetComponentsInChildren(true, m_Colliders);
            m_Capsule = self.GetComponent<CapsuleCollider>();

            if (m_Capsule != null)
            {
                m_LandCapsuleCenter = m_Capsule.center;
            }
        }

        /// <summary>Звук действия по ключу (NpcController.PlayActionSound) и погасить петлю (NpcController.StopActionLoops).</summary>
        public void SetSound(Action<string> playSound, Action stopLoops)
        {
            m_PlaySound = playSound;
            m_StopLoops = stopLoops;
        }

        /// <summary>Своё состояние аниматора, которое играет сейчас; null - ходьба и бег (NpcAnimatorDriver).</summary>
        public string Current => m_Current;

        public bool IsAgentOn => m_Agent != null && m_Agent.enabled;

        /// <summary>Сыграть своё состояние (с начала, если restart или это другое состояние).</summary>
        public void Play(string state, bool restart = false, float fade = Fade)
        {
            if (m_Animator == null || string.IsNullOrEmpty(state))
            {
                return;
            }

            if (!restart && m_Current == state)
            {
                return;
            }

            int hash = Animator.StringToHash(state);

            if (!m_Animator.HasState(0, hash))
            {
                Debug.LogWarning($"[NPC] '{m_Self.name}': в аниматоре нет состояния '{state}'.", m_Self);
                return;
            }

            m_Animator.CrossFadeInFixedTime(hash, fade, 0, 0f);
            m_Current = state;
            m_StopLoops?.Invoke();
            m_PlaySound?.Invoke(state);
        }

        /// <summary>Сразу последний кадр состояния (тело после загрузки).</summary>
        public void PlayEnd(string state)
        {
            if (m_Animator == null || !m_Animator.HasState(0, Animator.StringToHash(state)))
            {
                return;
            }

            m_Animator.Play(state, 0, 1f);
            m_Current = state;
        }

        /// <summary>Вернуть ходьбу и бег (NpcAnimatorDriver): плавно в Idle, дальше по скорости.</summary>
        public void Locomotion()
        {
            if (m_Current == null || m_Animator == null)
            {
                return;
            }

            m_Animator.CrossFadeInFixedTime(IdleState, Fade, 0, 0f);
            m_Current = null;
            m_StopLoops?.Invoke();
        }

        /// <summary>Длина клипа действия, с; нет клипа - fallback.</summary>
        public static float Length(AnimationClip clip, float fallback)
        {
            return clip != null && clip.length > 0.01f ? clip.length : fallback;
        }

        /// <summary>Скорость клипов ходьбы и бега по скорости агента (раз в кадр, на суше).</summary>
        public void UpdateGait()
        {
            if (m_Animator == null || !IsAgentOn)
            {
                return;
            }

            var velocity = m_Agent.velocity;
            velocity.y = 0f;
            float speed = velocity.magnitude;

            if (speed < 0.05f)
            {
                return;
            }

            float native = speed >= RushFrom ? m_Settings.RushClipSpeed : m_Settings.ProwlClipSpeed;
            m_Animator.SetFloat(s_GaitSpeedHash, ClipSpeed(speed, native, m_Settings.MaxClipSpeedUp));
        }

        /// <summary>Идёт по дну слитой чаши без агента со скоростью speed: Bottom_Prowl или Bottom_Rush; 0 - стоит (Idle).</summary>
        public void WalkFree(float speed)
        {
            if (speed < 0.05f)
            {
                Play(IdleState);
                return;
            }

            bool isRush = speed >= RushFrom;

            if (m_Animator != null)
            {
                float native = isRush ? m_Settings.RushClipSpeed : m_Settings.ProwlClipSpeed;
                m_Animator.SetFloat(s_GaitSpeedHash, ClipSpeed(speed, native, m_Settings.MaxClipSpeedUp));
            }

            Play(isRush ? BottomRushState : BottomProwlState);
        }

        /// <summary>Плывёт со скоростью speed: Swim_Loop (скорость клипа по скорости) или Swim_Idle.</summary>
        public void Swim(float speed)
        {
            if (speed > 0.3f)
            {
                if (m_Animator != null)
                {
                    m_Animator.SetFloat(s_SwimSpeedHash, ClipSpeed(speed, m_Settings.SwimClipSpeed, m_Settings.MaxSwimClipSpeedUp));
                }

                Play(SwimLoopState);
            }
            else
            {
                Play(SwimIdleState);
            }
        }

        /// <summary>Агент: в воде и мёртвым - выключен, на суше - включён и стоит на сетке у position.</summary>
        public void SetAgent(bool isOn, Vector3 position)
        {
            if (m_Agent == null)
            {
                return;
            }

            if (!isOn)
            {
                if (m_Agent.enabled)
                {
                    if (m_Agent.isOnNavMesh)
                    {
                        m_Agent.ResetPath();
                    }

                    m_Agent.enabled = false;
                }

                return;
            }

            m_Self.position = position;

            if (!m_Agent.enabled)
            {
                m_Agent.enabled = true;
            }

            if (NavMesh.SamplePosition(position, out var hit, 2f, m_Agent.areaMask))
            {
                m_Agent.Warp(hit.position);
            }
        }

        /// <summary>
        /// Капсула бота: плывёт (корень на высоте борта, тело в воде) - капсула под водой, чтобы над водой не стоял невидимый
        /// столб (на него не встать, прыгнув с борта); на суше и на дне - как на префабе.
        /// </summary>
        public void SetCapsuleInWater(bool isInWater)
        {
            if (m_Capsule == null || m_IsCapsuleInWater == isInWater)
            {
                return;
            }

            m_IsCapsuleInWater = isInWater;
            // В воде верх капсулы - на поверхности воды (Root Above Water под корнем), тело - под ней.
            float waterCenter = -m_Capsule.height * 0.5f - m_Settings.RootAboveWater;
            m_Capsule.center = isInWater ? new Vector3(m_LandCapsuleCenter.x, waterCenter, m_LandCapsuleCenter.z) : m_LandCapsuleCenter;
        }

        /// <summary>Тишина: пока у игрока отнято управление, голос и звуки бота молчат.</summary>
        public void SetMuted(bool isMuted, float deltaTime)
        {
            m_MuteRefresh -= deltaTime;

            // Источники звука бот создаёт по ходу (петли) - список обновляется раз в полсекунды, пока тихо.
            if (isMuted == m_IsMuted && (!isMuted || m_MuteRefresh > 0f))
            {
                return;
            }

            m_IsMuted = isMuted;
            m_MuteRefresh = 0.5f;
            m_Self.GetComponentsInChildren(true, m_Sources);

            foreach (var source in m_Sources)
            {
                if (source != null)
                {
                    source.mute = isMuted;
                }
            }
        }

        /// <summary>Мёртвое тело: без агента и без коллайдеров - игроку не мешает ни пройти, ни взять предмет рядом.</summary>
        public void BecomeBody()
        {
            SetAgent(false, m_Self.position);

            foreach (var collider in m_Colliders)
            {
                if (collider != null)
                {
                    collider.enabled = false;
                }
            }
        }

        private static float ClipSpeed(float speed, float native, float maxSpeedUp)
        {
            return Mathf.Clamp(speed / Mathf.Max(native, 0.05f), MinClipSpeed, maxSpeedUp);
        }
    }
}
