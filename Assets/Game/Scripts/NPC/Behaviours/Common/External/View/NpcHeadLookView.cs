using System;
using Game.Scripts.Enemies;
using Game.Scripts.NPC.Behaviours.Common.Controllers;
using Game.Scripts.NPC.Runtime.Core;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Common.View
{
    /// <summary>
    /// Голова монстра (MonsterHeadLook на модели) следит за игроком, пока бот в одном из состояний Look States (HoleFace:
    /// заметил игрока, идёт к нему, осматривает его); в остальных - чистая анимация. Состояние - от модуля поведения.
    /// </summary>
    [JDIMonoController]
    public class NpcHeadLookView : MonoBehaviour, ISequence
    {
        [Tooltip("Модуль поведения монстра (на объекте бота).")]
        [SerializeField] private NpcBehaviourModule m_Behaviour;

        [Tooltip("Поворот головы на модели. Пусто - ищется в детях модуля.")]
        [SerializeField] private MonsterHeadLook m_HeadLook;

        [Tooltip("В каких состояниях голова следит за игроком.")]
        [SerializeField] private NpcStateId[] m_LookStates = { NpcStateId.Notice, NpcStateId.Approach, NpcStateId.Inspect };

        private readonly CompositeDisposable m_Disposables = new();

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_Behaviour == null)
            {
                Debug.LogWarning($"[NPC] '{name}': у NpcHeadLookView не задан модуль поведения - голова за игроком не следит.", this);
                return;
            }

            if (m_HeadLook == null)
            {
                m_HeadLook = m_Behaviour.GetComponentInChildren<MonsterHeadLook>(true);
            }

            m_Behaviour.State
                .Subscribe(OnStateChanged)
                .AddTo(m_Disposables);
        }

        private void OnStateChanged(NpcStateId state)
        {
            if (m_HeadLook != null)
            {
                m_HeadLook.Weight = Array.IndexOf(m_LookStates, state) >= 0 ? 1f : 0f;
            }
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
