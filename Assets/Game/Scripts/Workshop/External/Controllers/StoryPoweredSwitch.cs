using Game.Scripts.Basement.Controllers;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Workshop.Controllers
{
    /// <summary>
    /// Рубильник или рычаг (<see cref="PoweredSwitch"/>), питание которого - флаг сюжета. Пустой флаг - питание есть всегда
    /// (сам рубильник крана). Что переключили, сообщает SwitchStoryFlagBridge.
    /// </summary>
    [JDIMonoController]
    public class StoryPoweredSwitch : PoweredSwitch
    {
        [Tooltip("Флаг сюжета: питание есть. Пусто - есть всегда.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_PowerFlag;

        // В сцене без ядра игры сюжета нет.
        [Inject(IsOptional = true)] private IStoryState m_State;

        protected override bool HasPower => string.IsNullOrEmpty(m_PowerFlag) || m_State == null || m_State.GetFlag(m_PowerFlag);
    }
}
