using System.Collections.Generic;
using Game.Scripts.Basement.Runtime.Interfaces;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Basement.Story
{
    /// <summary>
    /// Сообщает сюжету, что сделано в подвале: флаги двигателей, питания и насоса держит равными их состоянию. Вентиль и
    /// лифт сообщают о себе сами (HoldStoryFlagBridge, LiftStory). Что из этого следует - свет, струи, вода в столовой,
    /// разрешение лифту, - решает граф 5_MainStory.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(150)]
    public class BasementStoryFlags : MonoBehaviour, ISequence
    {
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_Engine1Flag = "Basement/Engine1/Running";
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_Engine2Flag = "Basement/Engine2/Running";
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_PowerFlag = "Basement/Power/On";
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_PumpFlag = "Basement/Pump/Switched";

        // В сцене без ядра игры сюжета нет.
        [Inject(IsOptional = true)] private IStoryState m_State;
        [Inject(IsOptional = true)] private List<ISteamEngine> m_Engines;
        [Inject(IsOptional = true)] private IPowerGrid m_Grid;
        [Inject(IsOptional = true)] private IPumpSwitch m_Pump;

        private readonly CompositeDisposable m_Disposables = new();

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_State == null)
            {
                return;
            }

            if (m_Engines != null)
            {
                foreach (var engine in m_Engines)
                {
                    Bind(engine.IsRunning, engine.Number == 1 ? m_Engine1Flag : m_Engine2Flag);
                }
            }

            Bind(m_Grid?.IsOn, m_PowerFlag);
            Bind(m_Pump?.IsSwitched, m_PumpFlag);
        }

        private void Bind(ReadOnlyReactiveProperty<bool> state, string flag)
        {
            state?.Subscribe(value => m_State.SetFlag(flag, value)).AddTo(m_Disposables);
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
