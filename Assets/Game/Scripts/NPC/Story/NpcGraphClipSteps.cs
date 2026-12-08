using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using GBS.Steps;
using GBS;
using UnityEngine;

namespace Game.Scripts.NPC.Story
{
    /// <summary>
    /// Выбить дверь с разбега (анимация "Выбить дверь с разбега" в профиле бота): бот сразу встаёт на расстоянии разбега
    /// перед дверью лицом к ней, в момент удара дверь вылетает. Конец - условие "NPC/Action Finished".
    /// </summary>
    [Serializable, GBSMenu("NPC/Break Door")]
    public class NpcBreakDoor : GBSAction
    {
        [Tooltip("Ключ точки из списка точек NpcGraphRunner бота: дверь или её проём (выбиваемая дверь - в нём или рядом в иерархии).")]
        [SerializeField] private string m_DoorPointKey;

        public NpcBreakDoor()
        {
        }

        public NpcBreakDoor(string doorPointKey)
        {
            m_DoorPointKey = doorPointKey;
        }

        public override UniTask ExecuteAsync(StoryContext context, CancellationToken token)
        {
            var owner = NpcGraphStep.GetOwner(context, "NPC/Break Door");

            if (owner == null)
            {
                return UniTask.CompletedTask;
            }

            if (!owner.TryGetPoint(m_DoorPointKey, out var door))
            {
                Debug.LogWarning($"[NPC] {owner.Npc.name}: в NpcGraphRunner нет точки '{m_DoorPointKey}'.", owner);
                return UniTask.CompletedTask;
            }

            owner.Npc.BreakDoor(door);
            return UniTask.CompletedTask;
        }
    }

    /// <summary>
    /// Схватить игрока и бросить (анимация "Схватить и бросить игрока" в профиле бота): до броска камера игрока - в глазах
    /// игрока в анимации, потом игрок летит, падает и встаёт сам. Это не смерть. Конец - условие "NPC/Action Finished".
    /// Точка броска не задана - бот сразу встаёт к игроку лицом к нему, камера игрока сразу в глазах игрока в анимации.
    /// Задана - бот хватает игрока с места, в точку не переносится: точка задаёт только направление броска и полосу, на
    /// которую бот, если бросок с места упрётся в стену или мебель, делает свой единственный шаг; игрока плавно
    /// подтягивает к боту (NpcController.GrabAndThrowPlayer).
    /// </summary>
    [Serializable, GBSMenu("NPC/Grab And Throw Player")]
    public class NpcGrabAndThrowPlayer : GBSAction
    {
        [Tooltip("Ключ точки из списка точек NpcGraphRunner бота. Задаёт только направление броска (синяя ось точки) и " +
                 "полосу (линия через точку по этому направлению), на которую бот делает свой единственный шаг, если бросок " +
                 "с места упрётся в стену или мебель. Бот в точку не переносится: хватает игрока с места, игрока подтягивает " +
                 "к себе. Пусто - бот сразу встаёт к игроку лицом к нему (как убийство).")]
        [SerializeField] private string m_ThrowPointKey;

        public NpcGrabAndThrowPlayer()
        {
        }

        public NpcGrabAndThrowPlayer(string throwPointKey)
        {
            m_ThrowPointKey = throwPointKey;
        }

        public override UniTask ExecuteAsync(StoryContext context, CancellationToken token)
        {
            var owner = NpcGraphStep.GetOwner(context, "NPC/Grab And Throw Player");

            if (owner == null)
            {
                return UniTask.CompletedTask;
            }

            if (string.IsNullOrEmpty(m_ThrowPointKey))
            {
                owner.Npc.GrabAndThrowPlayer();
                return UniTask.CompletedTask;
            }

            if (!owner.TryGetPoint(m_ThrowPointKey, out var throwPoint))
            {
                Debug.LogWarning($"[NPC] {owner.Npc.name}: в NpcGraphRunner нет точки '{m_ThrowPointKey}'.", owner);
                return UniTask.CompletedTask;
            }

            owner.Npc.GrabAndThrowPlayer(throwPoint);
            return UniTask.CompletedTask;
        }
    }
}
