using System;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Pool.Controllers
{
    /// <summary>
    /// Объекты, которые есть на сцене, только пока стоит флаг сюжета (предохранитель на дне чаши, лампы под током).
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(120)]
    public class StoryFlagObjects : MonoBehaviour, ISequence
    {
        [Tooltip("Флаг сюжета: объекты есть. Пусто - есть с самого начала, пока не поднят флаг ниже.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_ShownFlag;
        [Tooltip("Флаг сюжета: объектов уже нет (предмет взяли). Необязательно.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_GoneFlag;
        [SerializeField] private GameObject[] m_Objects = Array.Empty<GameObject>();

        // В сцене без ядра игры сюжета нет: объекты остаются, как в сцене.
        [Inject(IsOptional = true)] private IStoryState m_State;

        private bool m_IsShown;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_State == null)
            {
                return;
            }

            m_IsShown = IsShown();
            Apply();
            m_State.Changed += OnStoryChanged;
        }

        private void OnStoryChanged(string key)
        {
            // Взятый предмет прячет он сам, поэтому трогаем объекты, только когда ответ изменился.
            if (IsShown() == m_IsShown)
            {
                return;
            }

            m_IsShown = !m_IsShown;
            Apply();
        }

        private bool IsShown()
        {
            return (string.IsNullOrEmpty(m_ShownFlag) || m_State.GetFlag(m_ShownFlag)) && (string.IsNullOrEmpty(m_GoneFlag) || !m_State.GetFlag(m_GoneFlag));
        }

        private void Apply()
        {
            foreach (var item in m_Objects)
            {
                if (item != null)
                {
                    item.SetActive(m_IsShown);
                }
            }
        }

        private void OnDestroy()
        {
            if (m_State != null)
            {
                m_State.Changed -= OnStoryChanged;
            }
        }
    }
}
