using System;
using AZE.AdvancedFirstPerson;
using Game.Scripts.NPC.Behaviours.Common.Controllers;
using Game.Scripts.NPC.Behaviours.Fearful;
using Game.Scripts.NPC.Behaviours.LeopardSeller.View;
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

        [Tooltip("Дальше этого (м) с верха на верх не перелетает.")]
        [SerializeField, Min(0f)] private float m_MaxLeap = 4.5f;

        [Tooltip("Короче этого (м) - шаг на соседний верх подтягиванием, а не перелёт.")]
        [SerializeField, Min(0f)] private float m_StepMax = 1.2f;

        [Header("Прыжок на игрока")]
        [Tooltip("Прыгает, только если игрок по горизонтали не дальше этого (м).")]
        [SerializeField, Min(0f)] private float m_PounceMaxDistance = 3.5f;

        [Tooltip("Глубже этого (м: верх стеллажа минус пол у игрока) не прыгает.")]
        [SerializeField, Min(0f)] private float m_PounceMaxDrop = 4.5f;

        [Tooltip("Сколько секунд длится полёт (после замаха). " + "Прыжок возможен, только если полёт не дольше, чем бег игрока успевает уйти от магнита: скорость бега × полёт − " +
                 "min(Homing Speed × полёт; Homing Max Offset) ≤ 0,9 × Hit Radius. Иначе не прыгает никогда (предупреждение в консоли).")]
        [SerializeField, Min(0.05f)] private float m_PounceFlightSeconds = 0.3f;

        [Tooltip("Подскок дуги полёта (м).")]
        [SerializeField, Min(0f)] private float m_PounceArcHeight = 0.3f;

        [Tooltip("«Немного магнитится»: с какой скоростью (м/с) место удара на лету сдвигается к игроку. " + "Прыжок возможен, только если полёт не дольше, чем бег игрока успевает уйти от магнита: скорость бега × полёт − " +
                 "min(Homing Speed × полёт; Homing Max Offset) ≤ 0,9 × Hit Radius. Иначе не прыгает никогда (предупреждение в консоли).")]
        [SerializeField, Min(0f)] private float m_PounceHomingSpeed = 5f;

        [Tooltip("«Немного магнитится»: не дальше этого (м) от места, куда прыгнула. " + "Прыжок возможен, только если полёт не дольше, чем бег игрока успевает уйти от магнита: скорость бега × полёт − " +
                 "min(Homing Speed × полёт; Homing Max Offset) ≤ 0,9 × Hit Radius. Иначе не прыгает никогда (предупреждение в консоли).")]
        [SerializeField, Min(0f)] private float m_PounceHomingMaxOffset = 1f;

        [Tooltip("Игрок в конце полёта не дальше этого (м) от точки удара - попала (убийство), дальше - промах. " + "Прыжок возможен, только если полёт не дольше, чем бег игрока успевает уйти от магнита: скорость бега × полёт − " +
                 "min(Homing Speed × полёт; Homing Max Offset) ≤ 0,9 × Hit Radius. Иначе не прыгает никогда (предупреждение в консоли).")]
        [SerializeField, Min(0f)] private float m_PounceHitRadius = 0.6f;

        [Tooltip("Тело в полёте - шар такого радиуса (м): дуга проверяется, что ни во что не входит.")]
        [SerializeField, Min(0.05f)] private float m_PounceBodyRadius = 0.35f;

        [Tooltip("После промаха столько секунд не прыгает.")]
        [SerializeField, Min(0f)] private float m_PounceCooldown = 1f;

        [Header("Место под убийство")]
        [Tooltip("Коробки от её корня в убийстве, по его повороту (Z - вперёд, минус - назад; Y - над полом). Ни одна ни во что не " +
                 "входит - прыгает (подбираемые предметы не мешают). По данным ANIM-B (seller_v4/data.txt): полуширина 0,77, Z от -1,65 до 2,55, " +
                 "Y до 2,72; Y от 0,1 - коробка от самого пола входила бы в пол.")]
        [SerializeField] private NpcKillRoomBox[] m_KillRoom = { NpcKillRoomBox.Make(1.54f, -1.65f, 2.53f, 0.1f, 2.72f) };

        [Tooltip("Место головы и пути камеры лежащего игрока (коробка от её корня): должно быть свободно всегда, даже при прыжке " +
                 "через силу - голова игрока не бывает в стене или полке. Замер по клипу (c10_seller_check): голова и глаз игрока " +
                 "за всё убийство + 10 см.")]
        [SerializeField] private NpcKillRoomBox m_KillPlayerRoom = NpcKillRoomBox.Make(0.5f, 0.96f, 2.18f, 0.1f, 1.74f);

        [Tooltip("Игрока при ударе сносит вдоль прохода не дальше этого (м); путь его головы проверяется. Из мест, где убийство " +
                 "помещается, берётся с наименьшим сносом. 0 - не сносит.")]
        [SerializeField, Min(0f)] private float m_KillSlideMax = 1f;

        [Tooltip("Снос по ходу падения: с какой (X) по какую (Y) секунду убийства её и игрока сносит от места приземления до места " +
                 "убийства. По данным ANIM-B: с 0,03 по 0,60.")]
        [SerializeField] private Vector2 m_KillSlideSeconds = new Vector2(0.03f, 0.6f);

        [Tooltip("Ход сноса: пройдено D * (1 - (1 - u)^степень), u - доля времени сноса. 2 - быстрее всего в момент удара, к концу " +
                 "плавно до нуля (по клипу; при сносе 1 м пик около 2 м/с, 0,034 м за кадр при 60 к/с). 1 - ровно.")]
        [SerializeField, Min(1f)] private float m_KillSlideEase = 2f;

        [Tooltip("Поворот убийства от прохода (и поперёк него) до стольких градусов в стороны.")]
        [SerializeField, Range(0f, 45f)] private float m_KillTurnMax = 15f;

        [Tooltip("Свесилась над игроком столько секунд, а чистого места нет - прыгает всё равно, туда, где её коробки меньше всего " +
                 "заходят в преграды (место головы игрока - свободно всегда). 0 - не прыгает, висит.")]
        [SerializeField, Min(0f)] private float m_KillForceSeconds = 3f;

        [Header("Манекен игрока при убийстве")]
        [Tooltip("Тело игрока в анимации убийства: Animator манекена. В сцене выключен; стоит там же, где модель.")]
        [SerializeField] private Animator m_PlayerDummy;

        private NpcShelfHuntState m_Hunt;
        private NpcShelfLane[] m_HuntLanes = Array.Empty<NpcShelfLane>();
        // Щупальца по полкам «как осьминог»: вид на модели (SellerTentacleView), берётся с модели один раз.
        // Вида нет или он в режиме «Клипы» - всё как было.
        private SellerTentacleView m_TentacleView;
        private bool m_TentacleViewLooked;
        private PlayerMovementStateMachine m_PlayerMovement;
        private bool m_IsPuttingKey;
        private bool m_IsKeyReleased;
        private bool m_IsKeyShown;
        private float m_KeyTime;
        private Action m_KeyReleased;
        private Action m_KeyPutFinished;

        // Снос при убийстве после прыжка: модель и манекен - от места приземления до места убийства.
        private bool m_IsSliding;
        private float m_SlideTime;
        private Vector3 m_SlideOffset;
        private Vector3 m_SlideModelLocal;
        private Vector3 m_SlideDummyLocal;
        // Сдвиг корня полёта (KillRootCarry): модель держит его долю m_SlideCarryLeft, пока аниматор переходит в убийство m_SlideKillHash.
        private Vector3 m_SlideCarry;
        private float m_SlideCarryLeft;
        private int m_SlideKillHash;
        private const float SlideCarryMaxSeconds = 1f;

        /// <summary>Охота поверху (для проверок): в углу, бежит, ждёт.</summary>
        public NpcShelfHuntState Hunt => m_Hunt;

        /// <summary>Манекен игрока в анимации убийства (его кости - у ран крови и окон мешей SellerKillBloodView).</summary>
        public Animator PlayerDummy => m_PlayerDummy;

        /// <summary>
        /// Манекен показан и поставлен в анимацию убийства (её имя) - в том же кадре, до картинки: SellerKillBloodView сразу
        /// ставит меши манекена по своему списку, иначе один кадр было бы видно меши, как вне убийства.
        /// </summary>
        public event System.Action<string> PlayerDummyShown;

        public bool IsHunting => Npc.IsInitialized && Npc.CurrentState == NpcStateId.ShelfHunt;
        public bool IsPuttingKey => m_IsPuttingKey;

        private LeopardSellerAnimationProfileSO Profile =>
            Npc.Definition != null ? Npc.Definition.AnimationProfile as LeopardSellerAnimationProfileSO : null;

        protected override void RegisterOwnStates(NpcStateMachine stateMachine, NpcBlackboard blackboard)
        {
            var lanes = m_Lanes != null ? m_Lanes.GetComponentsInChildren<NpcShelfLane>(true) : Array.Empty<NpcShelfLane>();
            m_HuntLanes = lanes;
            m_TentacleView = null;
            m_TentacleViewLooked = false;

            if (lanes.Length == 0)
            {
                Debug.LogWarning($"[NPC] '{name}': у продавщицы нет линий верха стеллажей (NpcShelfLane) - охотиться ей негде.", this);
            }

            if (m_Corner == null)
            {
                Debug.LogWarning($"[NPC] '{name}': у продавщицы не задан угол под потолком - охота начнётся с того места, где она стоит.", this);
            }

            // Быстрая охота (заказ владельца 26.12): галочка и числа - в настройках щупалец на модели (SellerTentacleSettings), только при режиме
            // вида «Щупальца». Выключена - всё из сцены, как было.
            var view = m_Model != null ? m_Model.GetComponent<SellerTentacleView>() : null;
            var fast = view != null && view.Mode == SellerTentacleView.TentacleMode.Tentacles && view.Settings != null && view.Settings.FastHunt
                ? view.Settings
                : null;

            var settings = new NpcShelfHuntState.Settings
            {
                Animator = m_Animator,
                Model = m_Model,
                Lanes = lanes,
                Corner = m_Corner,
                PlayerLooks = new PlayerSeesPointsCheck(transform, m_LookPoints, 2f, () => Blackboard?.PlayerTransform),
                CornerSeconds = m_CornerSeconds,
                CornerMinSeconds = m_CornerMinSeconds,
                MaxLeap = m_MaxLeap,
                StepMax = m_StepMax,
                PounceMaxDistance = m_PounceMaxDistance,
                PounceMaxDrop = m_PounceMaxDrop,
                PounceFlightSeconds = fast != null ? fast.PounceFlightSeconds : m_PounceFlightSeconds,
                PounceArcHeight = m_PounceArcHeight,
                PounceHomingSpeed = m_PounceHomingSpeed,
                PounceHomingMaxOffset = m_PounceHomingMaxOffset,
                PounceHitRadius = m_PounceHitRadius,
                PounceBodyRadius = m_PounceBodyRadius,
                PounceCooldown = m_PounceCooldown,
                KillRoom = m_KillRoom,
                KillPlayerRoom = m_KillPlayerRoom,
                KillSlideMax = m_KillSlideMax,
                KillSlideSeconds = m_KillSlideSeconds,
                KillTurnMax = m_KillTurnMax,
                KillForceSeconds = fast != null ? fast.WaitForceSeconds : m_KillForceSeconds,
                PlayerSpeed = PlayerRunSpeed,
                KillStarting = ShowPlayerDummy
            };

            if (fast != null)
            {
                settings.FastHunt = true;
                settings.Tempo = fast.HuntTempo;
                settings.PounceStartSeconds = fast.PounceStartSeconds;
                settings.PounceFlightTempo = m_PounceFlightSeconds / Mathf.Max(0.05f, fast.PounceFlightSeconds);
                settings.LandSlideSeconds = fast.LandSlideSeconds;
                settings.LandSlideMax = fast.LandSlideMax;
                settings.LandRestMax = fast.LandRestMax;
            }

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
            // Ключ в руке - с Key Show Seconds (пока рука за прилавком), 0 - сразу.
            m_IsKeyShown = profile.KeyShowSeconds <= 0f;

            if (m_HandKey != null)
            {
                m_HandKey.SetActive(m_IsKeyShown);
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

        // Поправка корня скелета на время смешивания после клипа со сдвигом корня (NpcShelfHuntState.TryGetRootSettle): поза конца клипа
        // несёт его сдвиг и поворот второй раз, бот уже там - модель на время перехода сдвигается и поворачивается так, чтобы этого
        // второго раза не было (доля - 1 - ход перехода аниматора). Только картинка: охота считает от своего места.
        private Transform m_RootBone;
        private bool m_RootBoneLooked;
        private int m_SettleSeenFrame = -1;
        private bool m_IsSettling;
        private int m_SettleFromHash;
        private Vector3 m_SettleMove;
        private float m_SettleTurn;
        private Vector3 m_SettleWanted;
        private Vector3 m_SettleModelLocalPosition;
        private Quaternion m_SettleModelLocalRotation;

        private void LateUpdate()
        {
            TickRootSettle();
            // Щупальца - после поправки корня: таз вид пишет в мировых координатах поверх уже выправленной модели.
            TickTentacles();
        }

        private void TickTentacles()
        {
            if (!m_TentacleViewLooked && m_Hunt != null)
            {
                m_TentacleViewLooked = true;
                m_TentacleView = m_Model != null ? m_Model.GetComponent<SellerTentacleView>() : null;

                if (m_TentacleView != null)
                {
                    m_TentacleView.Init(m_Hunt, m_HuntLanes, m_Animator);
                }
            }

            if (m_TentacleView != null)
            {
                m_TentacleView.LateTick(Time.deltaTime);
            }
        }

        private void TickRootSettle()
        {
            if (m_Hunt == null || m_Model == null || m_Animator == null || !m_Animator.isActiveAndEnabled)
            {
                EndRootSettle();
                return;
            }

            bool inTransition = m_Animator.IsInTransition(0);
            int current = m_Animator.GetCurrentAnimatorStateInfo(0).shortNameHash;

            // Новый конец клипа со сдвигом (в этом кадре) - поправка, если аниматор как раз переходит от этого клипа к следующему.
            if (m_Hunt.TryGetRootSettle(out int frame, out int from, out var move, out float turn, out var wanted) && frame != m_SettleSeenFrame &&
                Time.frameCount - frame <= 1)
            {
                m_SettleSeenFrame = frame;

                if (inTransition && current == from)
                {
                    EndRootSettle();
                    m_IsSettling = true;
                    m_SettleFromHash = from;
                    m_SettleMove = move;
                    m_SettleTurn = turn;
                    m_SettleWanted = wanted;
                    m_SettleModelLocalPosition = m_Model.localPosition;
                    m_SettleModelLocalRotation = m_Model.localRotation;
                }
            }

            if (!m_IsSettling)
            {
                return;
            }

            if (!inTransition || current != m_SettleFromHash)
            {
                EndRootSettle();
                return;
            }

            // Доля позы конца клипа в смешивании: от неё - лишний сдвиг (move вместо wanted) и лишний поворот (turn).
            float left = 1f - Mathf.Clamp01(m_Animator.GetAnimatorTransitionInfo(0).normalizedTime);
            m_Model.localPosition = m_SettleModelLocalPosition;
            m_Model.localRotation = m_SettleModelLocalRotation;
            var bot = m_Model.parent != null ? m_Model.parent : transform;
            var botYaw = Quaternion.Euler(0f, bot.eulerAngles.y, 0f);
            var root = RootBone();
            var pivot = root != null ? root.position : bot.position + botYaw * (m_SettleMove * left);
            var turnBack = Quaternion.AngleAxis(-m_SettleTurn * left, Vector3.up);
            var shift = botYaw * ((m_SettleWanted - m_SettleMove) * left);
            m_Model.SetPositionAndRotation(pivot + shift + turnBack * (m_Model.position - pivot), turnBack * m_Model.rotation);
        }

        private void EndRootSettle()
        {
            if (!m_IsSettling)
            {
                return;
            }

            m_IsSettling = false;

            if (m_Model != null)
            {
                m_Model.localPosition = m_SettleModelLocalPosition;
                m_Model.localRotation = m_SettleModelLocalRotation;
            }
        }

        // Корневая кость скелета (её двигают клипы со сдвигом корня): "Root" внутри модели.
        private Transform RootBone()
        {
            if (!m_RootBoneLooked && m_Model != null)
            {
                m_RootBoneLooked = true;

                foreach (var t in m_Model.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Root")
                    {
                        m_RootBone = t;
                        break;
                    }
                }
            }

            return m_RootBone;
        }

        public void CustomUpdate()
        {
            if (m_IsSliding)
            {
                TickKillSlide();
            }

            if (!m_IsPuttingKey)
            {
                return;
            }

            var profile = Profile;
            m_KeyTime += Time.deltaTime;

            if (!m_IsKeyShown && !m_IsKeyReleased && m_KeyTime >= profile.KeyShowSeconds)
            {
                m_IsKeyShown = true;

                if (m_HandKey != null)
                {
                    m_HandKey.SetActive(true);
                }
            }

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

        // Наибольшая скорость игрока - скорость бега из его настроек (PlayerMovementStateMachine.RunSpeed).
#if UNITY_EDITOR
        private void OnValidate()
        {
            // Скорость бега - у игрока в открытых сценах; его нет - проверит охота при старте (то же предупреждение).
            var movement = FindFirstObjectByType<PlayerMovementStateMachine>(FindObjectsInactive.Include);

            if (movement == null)
            {
                return;
            }

            float longest = NpcShelfHuntState.LongestPounceFlight(movement.RunSpeed, m_PounceHomingSpeed, m_PounceHomingMaxOffset, m_PounceHitRadius);

            if (m_PounceFlightSeconds > longest)
            {
                Debug.LogWarning($"{name}: прыжок на игрока невозможен - Pounce Flight Seconds {m_PounceFlightSeconds:F2} с, а при беге игрока " +
                                 $"{movement.RunSpeed:F1} м/с и нынешних магните и попадании полёт должен быть не дольше {longest:F2} с.", this);
            }
        }
#endif

        private float PlayerRunSpeed()
        {
            var player = Blackboard?.PlayerTransform;

            if (m_PlayerMovement == null && player != null)
            {
                m_PlayerMovement = player.GetComponentInParent<PlayerMovementStateMachine>();

                if (m_PlayerMovement == null)
                {
                    m_PlayerMovement = player.root.GetComponentInChildren<PlayerMovementStateMachine>();
                }
            }

            return m_PlayerMovement != null ? m_PlayerMovement.RunSpeed : 0f;
        }

        // Убийство после прыжка: тело игрока - манекен в той же анимации, там же и в том же масштабе, что модель.
        private void ShowPlayerDummy(string killState)
        {
            BeginKillSlide(killState);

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

            PlayerDummyShown?.Invoke(killState);
        }

        // Бот уже на месте убийства; модель и манекен - там, где она приземлилась (игрок стоял), дальше их сносит (TickKillSlide).
        private void BeginKillSlide(string killState)
        {
            // Снос убийства считается от чистой позы модели, без поправки корня после клипа со сдвигом.
            EndRootSettle();

            if (m_IsSliding)
            {
                SetSlide(Vector3.zero, Vector3.zero);
                m_IsSliding = false;
            }

            var offset = m_Hunt != null ? m_Hunt.KillSlideOffset : Vector3.zero;
            var carry = m_Hunt != null ? m_Hunt.KillRootCarry : Vector3.zero;

            if (m_Model == null || (offset.sqrMagnitude < 0.0001f && carry.sqrMagnitude < 0.0001f))
            {
                return;
            }

            m_IsSliding = true;
            m_SlideTime = 0f;
            m_SlideOffset = offset;
            m_SlideCarry = carry;
            m_SlideCarryLeft = 1f;
            m_SlideKillHash = Animator.StringToHash(killState);
            m_SlideModelLocal = m_Model.localPosition;
            m_SlideDummyLocal = m_PlayerDummy != null ? m_PlayerDummy.transform.localPosition : Vector3.zero;
            SetSlide(offset, carry);
            Npc.LogDebug($"убийство: снос {offset.magnitude:F2} м за {m_KillSlideSeconds.x:F1}-{m_KillSlideSeconds.y:F1} с");
        }

        private void TickKillSlide()
        {
            m_SlideTime += Time.deltaTime;
            var seconds = m_Hunt != null ? m_Hunt.KillSlideSeconds : m_KillSlideSeconds;
            float k = seconds.y > seconds.x ? Mathf.Clamp01((m_SlideTime - seconds.x) / (seconds.y - seconds.x)) : 1f;
            // Осталось пройти (1 - u)^степень от сноса: быстрее всего в момент удара, к концу - до нуля вместе с падением игрока.
            m_SlideCarryLeft = Mathf.Min(m_SlideCarryLeft, CarryLeft());
            SetSlide(m_SlideOffset * Mathf.Pow(1f - k, m_KillSlideEase), m_SlideCarry * m_SlideCarryLeft);

            if (k >= 1f && m_SlideCarryLeft <= 0f)
            {
                m_IsSliding = false;
            }
        }

        // Какую долю сдвига корня полёта модель ещё держит: аниматор переходит в убийство - по ходу перехода; уже в нём - 0.
        private float CarryLeft()
        {
            if (m_Animator == null || !m_Animator.isActiveAndEnabled || m_SlideTime >= SlideCarryMaxSeconds)
            {
                return 0f;
            }

            if (m_Animator.IsInTransition(0))
            {
                return m_Animator.GetNextAnimatorStateInfo(0).shortNameHash == m_SlideKillHash
                    ? 1f - Mathf.Clamp01(m_Animator.GetAnimatorTransitionInfo(0).normalizedTime)
                    : 1f;
            }

            return m_Animator.GetCurrentAnimatorStateInfo(0).shortNameHash == m_SlideKillHash ? 0f : 1f;
        }

        // Сдвиг offset - в мире; модель и манекен двигаются от своих мест у бота (бот может сдвинуться - они с ним). Модель ещё
        // и держит carry (корень полёта), манекен - нет.
        private void SetSlide(Vector3 offset, Vector3 carry)
        {
            m_Model.localPosition = m_SlideModelLocal + LocalOffset(m_Model, offset - carry);

            if (m_PlayerDummy == null)
            {
                return;
            }

            // Манекен внутри модели едет с ней - сдвиг корня ему возвращается.
            m_PlayerDummy.transform.localPosition = m_SlideDummyLocal + LocalOffset(m_PlayerDummy.transform,
                m_PlayerDummy.transform.IsChildOf(m_Model) ? carry : offset);
        }

        private static Vector3 LocalOffset(Transform transform, Vector3 offset)
        {
            return transform.parent != null ? transform.parent.InverseTransformVector(offset) : offset;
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
