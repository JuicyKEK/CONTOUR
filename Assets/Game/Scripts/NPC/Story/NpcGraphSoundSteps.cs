using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using GBS;
using GBS.Steps;
using UnityEngine;

namespace Game.Scripts.NPC.Story
{
    /// <summary>
    /// Слышно ли бота с других этажей (NpcController.SetHeardFromOtherFloors): например он остался за запертой дверью, а
    /// игрок ушёл этажом выше. В сейв не пишется: ставить в ноде, с которой граф начинается после загрузки.
    /// </summary>
    [Serializable, GBSMenu("NPC/Set Heard From Other Floors")]
    public class NpcSetHeardFromOtherFloors : GBSAction
    {
        [Tooltip("Выключено - бота слышно только на его этаже. Включено - как в его профиле звуков (Floor Hearing).")]
        [SerializeField] private bool m_IsHeard;

        public NpcSetHeardFromOtherFloors()
        {
        }

        public NpcSetHeardFromOtherFloors(bool isHeard)
        {
            m_IsHeard = isHeard;
        }

        public override UniTask ExecuteAsync(StoryContext context, CancellationToken token)
        {
            NpcGraphStep.GetOwner(context, "NPC/Set Heard From Other Floors")?.Npc.SetHeardFromOtherFloors(m_IsHeard);
            return UniTask.CompletedTask;
        }
    }
}
