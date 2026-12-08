using System.Collections.Generic;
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
    /// Задана скорость клипа бега (профиль бота, RunClipSpeed) - каждый кадр выставляется и RunSpeedMultiplier =
    /// скорость / (скорость клипа × масштаб модели): в контроллере он - множитель скорости состояния бега, ноги не скользят.
    /// </summary>
    public class NpcAnimatorDriver
    {
        public const string SpeedParameter = "Speed";
        public const string StateParameter = "State";
        public const string AggressiveParameter = "IsAggressive";
        public const string AngerParameter = "Anger";
        public const string RunSpeedMultiplierParameter = "RunSpeedMultiplier";

        private static readonly int s_SpeedHash = Animator.StringToHash(SpeedParameter);
        private static readonly int s_StateHash = Animator.StringToHash(StateParameter);
        private static readonly int s_AggressiveHash = Animator.StringToHash(AggressiveParameter);
        private static readonly int s_AngerHash = Animator.StringToHash(AngerParameter);
        private static readonly int s_RunSpeedMultiplierHash = Animator.StringToHash(RunSpeedMultiplierParameter);

        private const float StateFadeSeconds = 0.25f;
        private const float MovingSpeed = 0.1f;

        private readonly Dictionary<int, AnimatorControllerParameterType> m_Parameters = new();
        private Animator m_Animator;
        private RuntimeAnimatorController m_BoundController;
        private int m_ReturnStateHash; // куда вернуться, когда бот пойдёт после действия-состояния (0 - некуда)
        private float m_RunClipSpeed; // м/с при масштабе 1; 0 - множитель бега не выставляется

        // Бот успел остановиться после начала действия. Пока нет - скорость не значит "пошёл": в кадре остановки
        // агент ещё отдаёт прежнюю скорость (удар сразу после погони), и действие сорвалось бы возвратом.
        private bool m_HasStoppedSinceAction;

        public Animator Animator => m_Animator;

        public void Bind(Animator animator)
        {
            m_Animator = animator;
            m_BoundController = null;
            m_Parameters.Clear();
            m_ReturnStateHash = 0;
            m_HasStoppedSinceAction = false;
        }

        /// <summary>
        /// Скорость клипа бега из профиля бота (м/с при масштабе модели 1). 0 - RunSpeedMultiplier не выставляется.
        /// </summary>
        public void SetRunClipSpeed(float clipSpeed)
        {
            m_RunClipSpeed = Mathf.Max(0f, clipSpeed);
        }

        public void Update(float speed, NpcStateId state, bool isAggressive, float anger)
        {
            if (!EnsureParameters())
            {
                return;
            }

            if (m_ReturnStateHash != 0)
            {
                if (speed <= MovingSpeed)
                {
                    m_HasStoppedSinceAction = true;
                }
                else if (m_HasStoppedSinceAction)
                {
                    m_Animator.CrossFadeInFixedTime(m_ReturnStateHash, StateFadeSeconds, 0);
                    m_ReturnStateHash = 0;
                }
            }

            SetFloat(s_SpeedHash, speed);
            SetInt(s_StateHash, (int)state);
            SetBool(s_AggressiveHash, isAggressive);
            SetFloat(s_AngerHash, anger);
            UpdateRunSpeedMultiplier(speed);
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

            float scale = Mathf.Abs(m_Animator.transform.lossyScale.z);
            SetFloat(s_RunSpeedMultiplierHash, speed / (m_RunClipSpeed * Mathf.Max(scale, 0.01f)));
        }

        /// <summary>
        /// Срабатывает триггер, если он есть в контроллере. Возвращает false, если такого триггера нет.
        /// fixedTimeOffset (секунды от начала клипа) и fadeSeconds (длительность перехода) - только для перехода в состояние: триггеру их не передать.
        /// </summary>
        public bool TrySetTrigger(string triggerName, float fixedTimeOffset = 0f, float fadeSeconds = StateFadeSeconds)
        {
            if (string.IsNullOrEmpty(triggerName) || !EnsureParameters())
            {
                return false;
            }

            int hash = Animator.StringToHash(triggerName);

            if (!m_Parameters.TryGetValue(hash, out var type) || type != AnimatorControllerParameterType.Trigger)
            {
                return TryPlayState(hash, fixedTimeOffset, fadeSeconds);
            }

            m_ReturnStateHash = 0;
            m_Animator.SetTrigger(hash);
            return true;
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
            m_Animator.Play(hash, 0, 0f);
            m_Animator.Update(0f);
            return true;
        }

        /// <summary>
        /// Плавно перейти в состояние аниматора (слой 0) с этим именем, если оно есть. Возвращает false, если такого нет.
        /// </summary>
        private bool TryPlayState(int stateHash, float fixedTimeOffset, float fadeSeconds)
        {
            if (!m_Animator.HasState(0, stateHash))
            {
                return false;
            }

            if (m_ReturnStateHash == 0)
            {
                // В переходе - то состояние, куда аниматор идёт: иначе при возврате из того же действия вернулись бы в него.
                var info = m_Animator.IsInTransition(0)
                    ? m_Animator.GetNextAnimatorStateInfo(0)
                    : m_Animator.GetCurrentAnimatorStateInfo(0);
                int current = info.shortNameHash;
                m_ReturnStateHash = current != stateHash ? current : 0;
                m_HasStoppedSinceAction = false;
            }
            else if (m_ReturnStateHash == stateHash)
            {
                m_ReturnStateHash = 0;
            }

            m_Animator.CrossFadeInFixedTime(stateHash, fadeSeconds, 0, fixedTimeOffset);
            return true;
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
