using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using GBS.Steps;
using GBS;
using UnityEngine;

namespace Game.Scripts.NPC.Story
{
    /// <summary>
    /// Охрана (NpcController.StandGuard): бот стоит на месте и раз в случайную паузу делает действие по ключу (звенит ключами,
    /// отдаёт честь), пока граф не даст ему другую команду. Шаг не ждёт: что дальше, решают переходы ноды (сигнал, игрок
    /// рядом). Бот уже в охране (такой же шаг в прошлой ноде) - начатое действие доигрывает. Условие "NPC/Action Finished"
    /// действий охраны не ждёт.
    /// </summary>
    [Serializable, GBSMenu("NPC/Guard")]
    public class NpcGuard : GBSAction
    {
        [Tooltip("Ключ анимации/звука из профиля бота (например 'Salute', 'Keys_Jingle'). Пусто - бот просто стоит.")]
        [SerializeField] private string m_ActionKey;
        [Tooltip("Сколько секунд длится действие.")]
        [SerializeField, Min(0.1f)] private float m_Duration = 4f;
        [Tooltip("Пауза от конца действия до начала следующего (сек) - случайная: не меньше этой.")]
        [SerializeField, Min(0f)] private float m_PauseMin = 5f;
        [Tooltip("Пауза от конца действия до начала следующего (сек) - случайная: не больше этой.")]
        [SerializeField, Min(0f)] private float m_PauseMax = 8f;
        [Tooltip("Через сколько секунд после входа в ноду первое действие. 0 - сразу.")]
        [SerializeField, Min(0f)] private float m_FirstPause;

        public NpcGuard()
        {
        }

        public NpcGuard(string actionKey, float duration, float pauseMin, float pauseMax, float firstPause = 0f)
        {
            m_ActionKey = actionKey;
            m_Duration = duration;
            m_PauseMin = pauseMin;
            m_PauseMax = pauseMax;
            m_FirstPause = firstPause;
        }

        public override UniTask ExecuteAsync(StoryContext context, CancellationToken token)
        {
            NpcGraphStep.GetOwner(context, "NPC/Guard")?.Npc.StandGuard(m_ActionKey, m_Duration, m_PauseMin, m_PauseMax, m_FirstPause);
            return UniTask.CompletedTask;
        }
    }
}
