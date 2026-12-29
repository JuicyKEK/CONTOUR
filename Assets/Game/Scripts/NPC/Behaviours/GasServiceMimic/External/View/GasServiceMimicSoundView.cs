using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.GasServiceMimic.View
{
    /// <summary>
    /// Зацикленные звуки мимика-газовщика. Обычно такой звук стихает, когда начинается другой зацикленный, а у мимика после
    /// превращения их нет: дыхание газовщика в маске и удары в дверь звучали бы без конца. Поэтому при смене облика стихает
    /// звук прежнего облика, а у мимика звук действия - вместе с действием.
    /// </summary>
    public class GasServiceMimicSoundView : MonoBehaviour
    {
        [SerializeField] private NpcController m_Npc;
        [SerializeField] private NpcAppearance m_Appearance;

        [Tooltip("Ключ облика мимика (в NpcAppearance).")]
        [SerializeField] private string m_MonsterForm = "Monster";

        private void Awake()
        {
            if (m_Npc == null || m_Appearance == null)
            {
                Debug.LogWarning($"[NPC] '{name}': у {nameof(GasServiceMimicSoundView)} заданы не все ссылки - зацикленные звуки не стихнут.", this);
                return;
            }

            m_Npc.StateChanged += OnStateChanged;
            m_Appearance.FormChanged += OnFormChanged;
        }

        private void OnDestroy()
        {
            if (m_Npc != null)
            {
                m_Npc.StateChanged -= OnStateChanged;
            }

            if (m_Appearance != null)
            {
                m_Appearance.FormChanged -= OnFormChanged;
            }
        }

        private void OnFormChanged(NpcAppearance.Form form)
        {
            m_Npc.StopActionLoops();
        }

        private void OnStateChanged(NpcStateId from, NpcStateId to)
        {
            if (from == NpcStateId.Perform && to != NpcStateId.Perform && m_Appearance.CurrentKey == m_MonsterForm)
            {
                m_Npc.StopActionLoops();
            }
        }
    }
}
