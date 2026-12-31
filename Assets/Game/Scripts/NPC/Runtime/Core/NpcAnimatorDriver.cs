using System;
using System.Collections.Generic;
using Game.Scripts.NPC.Runtime.Data;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Core
{
    /// <summary>
    /// Задел под анимации бота: каждый кадр передаёт в Animator скорость, состояние, агрессию и злость,
    /// а действия (удар, превращение...) - триггерами. Параметр выставляется, только если он есть
    /// в контроллере аниматора, поэтому бот работает и с пустым/старым контроллером, и вовсе без Animator
    /// (примитивы). Имена параметров - константы ниже; их же ждёт шаблонный контроллер NpcTemplate.
    ///
    /// Если триггера с именем действия в контроллере нет, но есть состояние с таким именем (бытовые анимации монстров:
    /// мытьё посуды, еда - к ним в контроллере нет переходов), аниматор плавно переходит в это состояние. Как только
    /// бот пойдёт (Speed больше 0.1), аниматор плавно возвращается в состояние, из которого действие началось
    /// (обычно Idle с переходами по Speed).
    ///
    /// Действие в движении (крадётся к игроку): ходьба - его часть, и движение бота его не прерывает. Закончилось
    /// (EndMovingAction), а нового действия нет - бот на ходу возвращается, как из обычного.
    ///
    /// Между состояниями может быть промежуточная анимация (профиль бота, TransitionClips: встаёт из-за стола, садится):
    /// сначала играет она, потом само состояние. Новая команда или движение бота её прерывает. Аниматор только что
    /// включился (начало сцены, загрузка) - первое действие без неё: бот сразу сидит за столом, а не садится.
    /// Тело в ней стоит (HoldsBody) - бот не идёт, пока она не доиграет: IsHoldingBody, держит его NpcBodyHold.
    ///
    /// Заданы состояния ходьбы (профиль бота, WalkStates) - стоящий бот трогается, когда переход в такое состояние прошёл
    /// наполовину (тоже IsHoldingBody), пойдя, из него не возвращается, а Speed не падает на развороте.
    ///
    /// Задана скорость клипа бега (профиль бота, RunClipSpeed) - каждый кадр выставляется и RunSpeedMultiplier =
    /// скорость / (скорость клипа × масштаб модели): в контроллере он - множитель скорости состояния бега, ноги не скользят.
    /// То же с шагом: заданы скорости клипов шага (WalkClipSpeeds) - WalkSpeedMultiplier, по клипу состояния, которое играет.
    /// </summary>
    public class NpcAnimatorDriver
    {
        public const string SpeedParameter = "Speed";
        public const string StateParameter = "State";
        public const string AggressiveParameter = "IsAggressive";
        public const string AngerParameter = "Anger";
        public const string RunSpeedMultiplierParameter = "RunSpeedMultiplier";
        public const string WalkSpeedMultiplierParameter = "WalkSpeedMultiplier";

        private static readonly int s_SpeedHash = Animator.StringToHash(SpeedParameter);
        private static readonly int s_StateHash = Animator.StringToHash(StateParameter);
        private static readonly int s_AggressiveHash = Animator.StringToHash(AggressiveParameter);
        private static readonly int s_AngerHash = Animator.StringToHash(AngerParameter);
        private static readonly int s_RunSpeedMultiplierHash = Animator.StringToHash(RunSpeedMultiplierParameter);
        private static readonly int s_WalkSpeedMultiplierHash = Animator.StringToHash(WalkSpeedMultiplierParameter);

        private const float StateFadeSeconds = 0.25f;
        private const float MovingSpeed = 0.1f;
        // Какую долю перехода в ходьбу бот ещё стоит: дальше шаг уже виден.
        private const float WalkHoldFade = 0.5f;

        private readonly Dictionary<int, AnimatorControllerParameterType> m_Parameters = new();
        private readonly HashSet<int> m_WalkStates = new();
        private readonly Dictionary<int, float> m_WalkClipSpeeds = new(); // состояние - м/с при масштабе 1
        private Animator m_Animator;
        private RuntimeAnimatorController m_BoundController;
        private int m_ReturnStateHash; // куда вернуться, когда бот пойдёт после действия-состояния (0 - некуда)
        private float m_RunClipSpeed; // м/с при масштабе 1; 0 - множитель бега не выставляется

        // Бот успел остановиться после начала действия. Пока нет - скорость не значит "пошёл": в кадре остановки
        // агент ещё отдаёт прежнюю скорость (удар сразу после погони), и действие сорвалось бы возвратом.
        private bool m_HasStoppedSinceAction;
        private bool m_IsMovingAction; // играет действие в движении: "пошёл" его не прерывает
        private bool m_IsMoving; // бот шёл в последнем обновлении

        // Промежуточные анимации профиля. Пока играет такая, аниматор ждёт, чтобы перейти в m_NextStateHash (0 - не ждёт).
        private IReadOnlyList<NpcTransitionClip> m_TransitionClips;
        private int m_NextStateHash;
        private float m_NextStateTime;
        private float m_NextStateOffset;
        private float m_NextStateFade;
        private bool m_IsJustStarted = true; // аниматор включился, бот ещё не ходил и ничего не играл
        private float m_BodyHoldTime; // столько секунд тело ещё стоит

        /// <summary>Началась промежуточная анимация (имя её состояния) - у неё может быть свой звук.</summary>
        public event Action<string> TransitionStarted;

        public Animator Animator => m_Animator;

        /// <summary>Сколько секунд ещё идёт промежуточная анимация до состояния, в которое бот переходит (0 - он уже в нём).</summary>
        public float SecondsToNextState => m_NextStateHash != 0 ? m_NextStateTime : 0f;

        private float ModelScale => Mathf.Max(Mathf.Abs(m_Animator.transform.lossyScale.z), 0.01f);

        /// <summary>Анимация сейчас стоит на месте - тело не должно ехать.</summary>
        public bool IsHoldingBody => m_BodyHoldTime > 0f;

        public void Bind(Animator animator)
        {
            m_Animator = animator;
            m_BoundController = null;
            m_Parameters.Clear();
            m_ReturnStateHash = 0;
            m_HasStoppedSinceAction = false;
            m_IsMovingAction = false;
            m_IsMoving = false;
            Restart();
        }

        /// <summary>
        /// Аниматор включился заново (бота выключали): ожидающего состояния нет, первое действие - без промежуточной анимации.
        /// </summary>
        public void Restart()
        {
            m_NextStateHash = 0;
            m_BodyHoldTime = 0f;
            m_IsJustStarted = true;
        }

        /// <summary>
        /// Промежуточные анимации из профиля бота. Нет - бот переходит из состояния в состояние сразу.
        /// </summary>
        public void SetTransitionClips(IReadOnlyList<NpcTransitionClip> clips)
        {
            m_TransitionClips = clips;
        }

        /// <summary>
        /// Скорость клипа бега из профиля бота (м/с при масштабе модели 1). 0 - RunSpeedMultiplier не выставляется.
        /// </summary>
        public void SetRunClipSpeed(float clipSpeed)
        {
            m_RunClipSpeed = Mathf.Max(0f, clipSpeed);
        }

        /// <summary>
        /// Скорости клипов шага из профиля бота. Нет - WalkSpeedMultiplier не выставляется.
        /// </summary>
        public void SetWalkClipSpeeds(IReadOnlyList<NpcWalkClipSpeed> clips)
        {
            m_WalkClipSpeeds.Clear();

            if (clips == null)
            {
                return;
            }

            foreach (var clip in clips)
            {
                if (!string.IsNullOrEmpty(clip.State) && clip.ClipSpeed > 0f)
                {
                    m_WalkClipSpeeds[Animator.StringToHash(clip.State)] = clip.ClipSpeed;
                }
            }
        }

        /// <summary>
        /// Состояния ходьбы из профиля бота. Нет - бот трогается сразу, а аниматор следует за его скоростью.
        /// </summary>
        public void SetWalkStates(IReadOnlyList<string> states)
        {
            m_WalkStates.Clear();

            if (states == null)
            {
                return;
            }

            foreach (string state in states)
            {
                m_WalkStates.Add(Animator.StringToHash(state));
            }
        }

        /// <param name="speed">С какой скоростью бот движется, м/с.</param>
        /// <param name="desiredSpeed">С какой он хочет двигаться: на развороте и на разгоне его скорость меньше.</param>
        public void Update(float speed, float desiredSpeed, NpcStateId state, bool isAggressive, float anger)
        {
            // Первым делом: что бы ни было с аниматором, тело не стоит дольше положенного.
            m_BodyHoldTime = Mathf.Max(0f, m_BodyHoldTime - Time.deltaTime);

            if (!EnsureParameters())
            {
                return;
            }

            if (m_ReturnStateHash != 0 || m_NextStateHash != 0)
            {
                if (speed <= MovingSpeed)
                {
                    m_HasStoppedSinceAction = true;
                }
                else if (m_HasStoppedSinceAction && !m_IsMovingAction && !IsHoldingBody)
                {
                    int returnHash = m_ReturnStateHash != 0 ? m_ReturnStateHash : m_NextStateHash;
                    m_Animator.CrossFadeInFixedTime(returnHash, StateFadeSeconds, 0);

                    // Стоял и пошёл - трогается, когда шаг виден.
                    if (!m_IsMoving && m_WalkStates.Contains(returnHash))
                    {
                        m_BodyHoldTime = StateFadeSeconds * WalkHoldFade;
                    }

                    m_ReturnStateHash = 0;
                    m_NextStateHash = 0;
                }
            }

            m_IsMoving = speed > MovingSpeed;

            if (m_IsMoving)
            {
                m_IsJustStarted = false;
            }

            UpdateNextState();
            SetFloat(s_SpeedHash, m_WalkStates.Count > 0 ? Mathf.Max(speed, desiredSpeed) : speed);
            SetInt(s_StateHash, (int)state);
            SetBool(s_AggressiveHash, isAggressive);
            SetFloat(s_AngerHash, anger);
            UpdateRunSpeedMultiplier(speed);
            UpdateWalkSpeedMultiplier(speed, desiredSpeed);
        }

        // Промежуточная анимация доиграла - то состояние, ради которого она шла.
        private void UpdateNextState()
        {
            if (m_NextStateHash == 0)
            {
                return;
            }

            m_NextStateTime -= Time.deltaTime;

            if (m_NextStateTime > 0f)
            {
                return;
            }

            m_Animator.CrossFadeInFixedTime(m_NextStateHash, m_NextStateFade, 0, m_NextStateOffset);
            m_NextStateHash = 0;
        }

        /// <summary>
        /// Множитель скорости бега = скорость / (скорость клипа × масштаб модели). Пока бот стоит, множитель не трогаем:
        /// бег уже не играет, а 0 заморозил бы позу на переходе из бега.
        /// </summary>
        private void UpdateRunSpeedMultiplier(float speed)
        {
            if (m_RunClipSpeed <= 0f || speed <= MovingSpeed)
            {
                return;
            }

            SetFloat(s_RunSpeedMultiplierHash, speed / (m_RunClipSpeed * ModelScale));
        }

        /// <summary>
        /// Множитель скорости шага - так же, по клипу состояния, в котором аниматор сейчас или в которое переходит. Ещё не
        /// тронулся или на миг встал на развороте - шаг в темпе скорости, с которой бот хочет идти. Уходит из шага -
        /// множитель не трогаем: бег рядом не должен раскручивать ноги.
        /// </summary>
        private void UpdateWalkSpeedMultiplier(float speed, float desiredSpeed)
        {
            float stepSpeed = speed > MovingSpeed ? speed : desiredSpeed;

            if (m_WalkClipSpeeds.Count == 0 || stepSpeed <= MovingSpeed)
            {
                return;
            }

            var info = m_Animator.IsInTransition(0)
                ? m_Animator.GetNextAnimatorStateInfo(0)
                : m_Animator.GetCurrentAnimatorStateInfo(0);

            if (m_WalkClipSpeeds.TryGetValue(info.shortNameHash, out float clipSpeed))
            {
                SetFloat(s_WalkSpeedMultiplierHash, stepSpeed / (clipSpeed * ModelScale));
            }
        }

        /// <summary>
        /// Срабатывает триггер, если он есть в контроллере. Возвращает false, если такого триггера нет.
        /// fixedTimeOffset (секунды от начала клипа) и fadeSeconds (длительность перехода) - только для перехода в состояние: триггеру их не передать.
        /// isMovingAction - действие в движении, до <see cref="EndMovingAction"/> или нового действия (тоже только состояние).
        /// </summary>
        public bool TrySetTrigger(string triggerName, float fixedTimeOffset = 0f, float fadeSeconds = StateFadeSeconds,
            bool isMovingAction = false)
        {
            if (string.IsNullOrEmpty(triggerName) || !EnsureParameters())
            {
                return false;
            }

            int hash = Animator.StringToHash(triggerName);

            if (!m_Parameters.TryGetValue(hash, out var type) || type != AnimatorControllerParameterType.Trigger)
            {
                return TryPlayState(hash, fixedTimeOffset, fadeSeconds, isMovingAction);
            }

            m_ReturnStateHash = 0;
            m_NextStateHash = 0;
            m_BodyHoldTime = 0f;
            m_IsMovingAction = false;
            m_IsJustStarted = false;
            m_Animator.SetTrigger(hash);
            return true;
        }

        /// <summary>
        /// Действие в движении закончилось. Аниматор здесь не переключается: следующее действие начнётся из того же клипа, а
        /// если его нет и бот идёт - возврат в ближайшем обновлении.
        /// </summary>
        public void EndMovingAction()
        {
            if (!m_IsMovingAction)
            {
                return;
            }

            m_IsMovingAction = false;
            m_HasStoppedSinceAction = true;
        }

        /// <summary>
        /// Сразу, без перехода, встать в кадр 0 состояния (слой 0): анимация действия доиграла, и тело уже в позе этого
        /// состояния (конец перелезания - кадр 0 бега). Возвращаться после действия больше некуда - бот уже там.
        /// Возвращает false, если такого состояния нет.
        /// </summary>
        public bool PlayStateNow(string stateName)
        {
            if (m_Animator == null || !m_Animator.isActiveAndEnabled || string.IsNullOrEmpty(stateName))
            {
                return false;
            }

            int hash = Animator.StringToHash(stateName);

            if (!m_Animator.HasState(0, hash))
            {
                return false;
            }

            m_ReturnStateHash = 0;
            m_NextStateHash = 0;
            m_BodyHoldTime = 0f;
            m_IsMovingAction = false;
            m_IsJustStarted = false;
            m_Animator.Play(hash, 0, 0f);
            m_Animator.Update(0f);
            return true;
        }

        /// <summary>
        /// Плавно перейти в состояние аниматора (слой 0) с этим именем, если оно есть. Возвращает false, если такого нет.
        /// Есть промежуточная анимация между ним и тем, что играет сейчас, - сначала она.
        /// </summary>
        private bool TryPlayState(int stateHash, float fixedTimeOffset, float fadeSeconds, bool isMovingAction)
        {
            if (!m_Animator.HasState(0, stateHash))
            {
                return false;
            }

            m_IsMovingAction = isMovingAction;

            // После действия в движении бот ещё идёт: остановки с начала нового не было.
            if (m_IsMoving)
            {
                m_HasStoppedSinceAction = false;
            }

            // Та же команда, пока идёт промежуточная анимация перед этим состоянием, - она доигрывает.
            if (m_NextStateHash == stateHash)
            {
                return true;
            }

            // В переходе - то состояние, куда аниматор идёт: иначе при возврате из того же действия вернулись бы в него.
            var info = m_Animator.IsInTransition(0)
                ? m_Animator.GetNextAnimatorStateInfo(0)
                : m_Animator.GetCurrentAnimatorStateInfo(0);
            int current = info.shortNameHash;

            if (m_ReturnStateHash == 0)
            {
                // В промежуточную анимацию не возвращаются - в то состояние, перед которым она шла.
                int returnHash = m_NextStateHash != 0 ? m_NextStateHash : current;
                m_ReturnStateHash = returnHash != stateHash ? returnHash : 0;
                m_HasStoppedSinceAction = false;
            }
            else if (m_ReturnStateHash == stateHash)
            {
                m_ReturnStateHash = 0;
            }

            bool isWalk = m_WalkStates.Contains(stateHash);

            // Пойдёт он уже в ходьбе: возвращаться из неё некуда.
            if (isWalk)
            {
                m_ReturnStateHash = 0;
            }

            // Стоит или ещё стоял бы - трогается, когда шаг виден.
            m_BodyHoldTime = isWalk && (!m_IsMoving || IsHoldingBody) ? fadeSeconds * WalkHoldFade : 0f;
            m_NextStateHash = 0;

            string transitionState = null;

            if (!m_IsJustStarted && TryGetTransitionClip(current, stateHash, out var clip))
            {
                m_NextStateHash = stateHash;
                m_NextStateTime = clip.Duration;
                m_NextStateOffset = fixedTimeOffset;
                m_NextStateFade = fadeSeconds;
                m_BodyHoldTime = clip.HoldsBody ? clip.Duration + fadeSeconds * WalkHoldFade : 0f;
                transitionState = clip.AnimatorState;
                stateHash = Animator.StringToHash(transitionState);
                fixedTimeOffset = 0f;
                fadeSeconds = StateFadeSeconds;
            }

            m_IsJustStarted = false;
            m_Animator.CrossFadeInFixedTime(stateHash, fadeSeconds, 0, fixedTimeOffset);

            if (transitionState != null)
            {
                TransitionStarted?.Invoke(transitionState);
            }

            return true;
        }

        private bool TryGetTransitionClip(int fromHash, int toHash, out NpcTransitionClip clip)
        {
            clip = default;

            if (m_TransitionClips == null)
            {
                return false;
            }

            foreach (var c in m_TransitionClips)
            {
                if (ContainsState(c.From, fromHash) && ContainsState(c.To, toHash) && !string.IsNullOrEmpty(c.AnimatorState) &&
                    m_Animator.HasState(0, Animator.StringToHash(c.AnimatorState)))
                {
                    clip = c;
                    return true;
                }
            }

            return false;
        }

        private static bool ContainsState(string[] states, int hash)
        {
            if (states == null)
            {
                return false;
            }

            foreach (string state in states)
            {
                if (Animator.StringToHash(state) == hash)
                {
                    return true;
                }
            }

            return false;
        }

        private bool EnsureParameters()
        {
            if (m_Animator == null || !m_Animator.isActiveAndEnabled || m_Animator.runtimeAnimatorController == null)
            {
                return false;
            }

            if (m_BoundController != m_Animator.runtimeAnimatorController)
            {
                m_BoundController = m_Animator.runtimeAnimatorController;
                m_Parameters.Clear();

                foreach (var parameter in m_Animator.parameters)
                {
                    m_Parameters[parameter.nameHash] = parameter.type;
                }
            }

            return true;
        }

        private void SetFloat(int hash, float value)
        {
            if (m_Parameters.TryGetValue(hash, out var type) && type == AnimatorControllerParameterType.Float)
            {
                m_Animator.SetFloat(hash, value);
            }
        }

        private void SetInt(int hash, int value)
        {
            if (m_Parameters.TryGetValue(hash, out var type) && type == AnimatorControllerParameterType.Int)
            {
                m_Animator.SetInteger(hash, value);
            }
        }

        private void SetBool(int hash, bool value)
        {
            if (m_Parameters.TryGetValue(hash, out var type) && type == AnimatorControllerParameterType.Bool)
            {
                m_Animator.SetBool(hash, value);
            }
        }
    }
}
