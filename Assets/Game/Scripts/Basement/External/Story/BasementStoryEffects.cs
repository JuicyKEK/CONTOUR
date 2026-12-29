using Game.Scripts.Basement.Runtime.Interfaces;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Basement.Story
{
    /// <summary>
    /// Последствия шагов сюжета в подвале. Граф 5_MainStory вызывает реакцию сцены (StorySceneReactions на этом же объекте) -
    /// загорается обычный свет или меняются струи - и рядом ставит флаг. По флагу всё сразу стоит как надо, когда локацию
    /// загрузили заново.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(120)]
    public class BasementStoryEffects : MonoBehaviour, ISequence, IBasementStory
    {
        [Tooltip("Флаг графа: обычный свет включён.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_LightFlag = "Basement/Light/On";

        [Tooltip("Флаг графа: струи сменились.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_JetsFlag = "Basement/Jets/Switched";

        // В сцене без ядра игры сюжета нет.
        [Inject(IsOptional = true)] private IStoryState m_State;

        private readonly ReactiveProperty<bool> m_IsLightOn = new(false);
        private readonly ReactiveProperty<bool> m_AreJetsSwitched = new(false);

        public ReadOnlyReactiveProperty<bool> IsLightOn => m_IsLightOn;
        public ReadOnlyReactiveProperty<bool> AreJetsSwitched => m_AreJetsSwitched;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            // Раньше света и струй (их номера больше): они при запуске уже видят, что было сделано.
            if (m_State == null)
            {
                return;
            }

            m_IsLightOn.Value = m_State.GetFlag(m_LightFlag);
            m_AreJetsSwitched.Value = m_State.GetFlag(m_JetsFlag);
        }

        /// <summary>Включить обычный свет (реакция сцены).</summary>
        public void TurnLightOn()
        {
            m_IsLightOn.Value = true;
        }

        /// <summary>Сменить струи (реакция сцены).</summary>
        public void SwitchJets()
        {
            m_AreJetsSwitched.Value = true;
        }

        private void OnDestroy()
        {
            m_IsLightOn.Dispose();
            m_AreJetsSwitched.Dispose();
        }
    }
}
