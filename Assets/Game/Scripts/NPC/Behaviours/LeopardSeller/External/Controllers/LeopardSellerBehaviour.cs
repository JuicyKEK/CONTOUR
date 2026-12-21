using System;
using Game.Scripts.NPC.Behaviours.Common.Controllers;
using Game.Scripts.NPC.Behaviours.Fearful;
using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Data;
using Game.Scripts.NPC.Runtime.States;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.LeopardSeller.Controllers
{
    /// <summary>
    /// Продавщица (LeopardSeller). Слова владельца: «Если игрок Выиграл, то ... LeopardSeller кладет ключ на стол и так же
    /// мигает свет, но она просто пропадает, а не охотится за игроком»; проиграл - «потолок поднимается, а монстра уже в
    /// дальним углу под потоком, и хватаясь щупальцами за полки двигается в сторону игрока»; «секунд 10 весит в углу как
    /// паук или до тех по, пока игрок на нее не посмотрит, а после беит в сторону игрока».
    /// У прилавка - обычный обход из одной точки (маршрут бота: точка у прилавка, позы ожидания - случайные действия точки).
    /// Команды режиссёра магазина: PutKey (кладёт ключ на стол), GoToCorner (погас свет - она в дальнем углу под потолком),
    /// StartHunt (висит в углу, потом бежит к игроку по верху стеллажей - NpcShelfHuntState), Vanish.
    /// </summary>
    [JDIMonoController]
    public class LeopardSellerBehaviour : NpcBehaviourModule, IUpdateSequence
    {
        [Header("Ключ на стол")]
        [Tooltip("Ключ в руке (только модель, без подбора) - в кости ключа профиля; в сцене выключен. Виден, пока его несут к столу.")]
        [SerializeField] private GameObject m_HandKey;

        [Header("Охота поверху")]
        [Tooltip("Модель: на охоте её масштаб - Hunt Scale профиля.")]
        [SerializeField] private Transform m_Model;

        [Tooltip("Animator модели.")]
        [SerializeField] private Animator m_Animator;

        [Tooltip("Точка в дальнем углу под потолком: там корень бота, когда она висит пауком (повёрнута, как в анимации угла).")]
        [SerializeField] private Transform m_Corner;

        [Tooltip("Линии верха стеллажей (NpcShelfLane среди детей этого объекта).")]
        [SerializeField] private Transform m_Lanes;

        [Tooltip("Сколько секунд висит в углу, если игрок на неё не посмотрел.")]
        [SerializeField, Min(0f)] private float m_CornerSeconds = 10f;

        [Tooltip("Раньше этого (с) из угла не выходит, даже если игрок посмотрел.")]
        [SerializeField, Min(0f)] private float m_CornerMinSeconds = 1f;

        [Tooltip("Кости, которые игрок должен увидеть (в кадре и не загорожены), чтобы она вышла из угла: голова, грудь.")]
        [SerializeField] private Transform[] m_LookPoints = Array.Empty<Transform>();

        [Tooltip("Игрок внизу ближе этого (м по полу) к верху стеллажа, по которому она бежит, - убивает.")]
        [SerializeField, Min(0f)] private float m_KillReach = 2.2f;

        [Tooltip("Дальше этого (м) с верха на верх не перелетает.")]
        [SerializeField, Min(0f)] private float m_MaxLeap = 4.5f;

        [Tooltip("Короче этого (м) - шаг на соседний верх подтягиванием, а не перелёт.")]
        [SerializeField, Min(0f)] private float m_StepMax = 1.2f;

        [Header("Манекен игрока при убийстве")]
        [Tooltip("Тело игрока в анимации убийства: Animator манекена. В сцене выключен; стоит там же, где модель.")]
        [SerializeField] private Animator m_PlayerDummy;

        private NpcShelfHuntState m_Hunt;
        private bool m_IsPuttingKey;
        private bool m_IsKeyReleased;
        private float m_KeyTime;
        private Action m_KeyReleased;
        private Action m_KeyPutFinished;

        /// <summary>Охота поверху (для проверок): в углу, бежит, ждёт.</summary>
        public NpcShelfHuntState Hunt => m_Hunt;

        public bool IsHunting => Npc.IsInitialized && Npc.CurrentState == NpcStateId.ShelfHunt;
        public bool IsPuttingKey => m_IsPuttingKey;

        private LeopardSellerAnimationProfileSO Profile =>
            Npc.Definition != null ? Npc.Definition.AnimationProfile as LeopardSellerAnimationProfileSO : null;

        protected override void RegisterOwnStates(NpcStateMachine stateMachine, NpcBlackboard blackboard)
        {
            var lanes = m_Lanes != null ? m_Lanes.GetComponentsInChildren<NpcShelfLane>(true) : Array.Empty<NpcShelfLane>();

            if (lanes.Length == 0)
            {
                Debug.LogWarning($"[NPC] '{name}': у продавщицы нет линий верха стеллажей (NpcShelfLane) - охотиться ей негде.", this);
            }

            if (m_Corner == null)
            {
                Debug.LogWarning($"[NPC] '{name}': у продавщицы не задан угол под потолком - охота начнётся с того места, где она стоит.", this);
            }

            var settings = new NpcShelfHuntState.Settings
            {
                Animator = m_Animator,
                Model = m_Model,
                Lanes = lanes,
                Corner = m_Corner,
                PlayerLooks = new PlayerSeesPointsCheck(transform, m_LookPoints, 2f, () => Blackboard?.PlayerTransform),
                CornerSeconds = m_CornerSeconds,
                CornerMinSeconds = m_CornerMinSeconds,
                KillReach = m_KillReach,
                MaxLeap = m_MaxLeap,
                StepMax = m_StepMax,
                KillStarting = ShowPlayerDummy
            };

            m_Hunt = new NpcShelfHuntState(settings);
            stateMachine.Register(m_Hunt);
        }

        /// <summary>
        /// Выиграл: кладёт ключ на стол. released - ключ отпущен (он на столе), finished - анимация кончилась.
        /// Не может (бот не запущен, анимации нет) - оба сразу.
        /// </summary>
        public void PutKey(Action released, Action finished)
        {
            var profile = Profile;

            if (!IsReady(nameof(PutKey)) || profile == null || string.IsNullOrEmpty(profile.KeyPutState))
            {
                released?.Invoke();
                finished?.Invoke();
                return;
            }

            m_KeyReleased = released;
            m_KeyPutFinished = finished;
            m_IsPuttingKey = true;
            m_IsKeyReleased = false;
            m_KeyTime = 0f;

            if (m_HandKey != null)
            {
                m_HandKey.SetActive(true);
            }

            Npc.PlayAction(profile.KeyPutState, profile.KeyPutDuration, NpcStateId.Patrol);
        }

        /// <summary>Погас свет (проиграл): она уже в дальнем углу под потолком, висит пауком.</summary>
        public void GoToCorner()
        {
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            if (!IsReady(nameof(GoToCorner)))
            {
                return;
            }

            StopKeyPut();

            if (Npc.CurrentState != NpcStateId.ShelfHunt)
            {
                Npc.ForceState(NpcStateId.ShelfHunt);
            }
        }

        /// <summary>Свет аварийный (проиграл): висит в углу 10 с или пока игрок на неё не посмотрит, потом бежит к нему.</summary>
        public void StartHunt()
        {
            GoToCorner();

            if (IsHunting)
            {
                m_Hunt.Watch();
            }
        }

        /// <summary>Исчезает.</summary>
        public void Vanish()
        {
            StopKeyPut();
            Npc.Despawn();
        }

        public void CustomUpdate()
        {
            if (!m_IsPuttingKey)
            {
                return;
            }

            var profile = Profile;
            m_KeyTime += Time.deltaTime;

            if (!m_IsKeyReleased && m_KeyTime >= profile.KeyReleaseSeconds)
            {
                m_IsKeyReleased = true;

                if (m_HandKey != null)
                {
                    m_HandKey.SetActive(false);
                }

                Npc.LogDebug("положила ключ на стол");
                var released = m_KeyReleased;
                m_KeyReleased = null;
                released?.Invoke();
            }

            if (m_KeyTime >= profile.KeyPutDuration)
            {
                m_IsPuttingKey = false;
                var finished = m_KeyPutFinished;
                m_KeyPutFinished = null;
                finished?.Invoke();
            }
        }

        private void StopKeyPut()
        {
            m_IsPuttingKey = false;
            m_KeyReleased = null;
            m_KeyPutFinished = null;

            if (m_HandKey != null)
            {
                m_HandKey.SetActive(false);
            }
        }

        // Убийство с верха стеллажа: тело игрока - манекен в той же анимации, там же и в том же масштабе, что модель.
        private void ShowPlayerDummy(string killState)
        {
            if (m_PlayerDummy == null)
            {
                return;
            }

            if (m_Model != null)
            {
                m_PlayerDummy.transform.localScale = m_Model.localScale;
            }

            m_PlayerDummy.gameObject.SetActive(true);
            int hash = Animator.StringToHash(killState);

            if (m_PlayerDummy.HasState(0, hash))
            {
                m_PlayerDummy.Play(hash, 0, 0f);
            }
        }

        private bool IsReady(string command)
        {
            if (Npc.IsInitialized)
            {
                return true;
            }

            Debug.LogWarning($"[NPC] '{name}': продавщица ещё не запущена - команда '{command}' не выполнена.", this);
            return false;
        }
    }
}
