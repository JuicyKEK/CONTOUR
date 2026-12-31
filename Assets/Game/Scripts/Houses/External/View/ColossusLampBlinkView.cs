using Game.Scripts.Houses.Runtime.Data;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Houses.View
{
    /// <summary>
    /// От удара мигают лампы: все LightBlinkController под этим объектом, что недалеко от игрока. Мигание кончается горящей
    /// лампой, поэтому под этим объектом - только те, что горят.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(153)]
    public class ColossusLampBlinkView : ColossusHitView
    {
        [SerializeField] private ColossusHandSettingsSO m_Settings;

        private LightBlinkController[] m_Lamps;

        public override void MethodInit()
        {
            m_Lamps = GetComponentsInChildren<LightBlinkController>(true);
        }

        protected override void Show(ColossusTarget target)
        {
            foreach (var lamp in m_Lamps)
            {
                if (IsNear(lamp, m_Settings.LampRadius) && lamp.isActiveAndEnabled)
                {
                    lamp.TurnOn();
                }
            }
        }
    }
}
