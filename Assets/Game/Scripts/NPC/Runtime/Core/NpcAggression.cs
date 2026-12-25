using Game.Scripts.InfectionZone.Runtime.Interfaces;
using Game.Scripts.NPC.Runtime.AggressionSources;
using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Data;
using Game.Scripts.NPC.Runtime.Interfaces;
using GBS;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Core
{
    /// <summary>
    /// Агрессия бота: источник агрессии по режиму его типа (NpcTypeDefinitionSO.AggressionMode) и команды тем источникам,
    /// которыми можно управлять снаружи, - ручному переключению и шкале злости.
    /// </summary>
    public sealed class NpcAggression
    {
        private readonly NpcTypeDefinitionSO m_Definition;
        private readonly ManualAggressionSource m_Manual;

        public NpcAggression(NpcTypeDefinitionSO definition, IInfectionZone zone, Object logContext)
        {
            m_Definition = definition;

            switch (definition.AggressionMode)
            {
                case NpcAggressionMode.Manual:
                    m_Manual = new ManualAggressionSource(definition.StartsAggressive);
                    Source = m_Manual;
                    break;

                case NpcAggressionMode.InfectionZoneLinked when zone != null:
                    Source = new InfectionZoneAggressionSource(zone, definition.InfectionAggressionThreshold);
                    break;

                case NpcAggressionMode.InfectionZoneLinked:
                    Debug.LogWarning($"{nameof(NpcController)} on '{logContext.name}': AggressionMode = InfectionZoneLinked, но зона бота не найдена " +
                                     "(не задан m_InfectionZoneSource и бот не стоит в триггере зоны). Использую Fixed.", logContext);
                    Source = new FixedAggressionSource(definition.StartsAggressive);
                    break;

                case NpcAggressionMode.AngerMeter:
                    Meter = new AngerMeterAggressionSource(definition, StorySignals.Current);
                    Source = Meter;
                    break;

                default:
                    Source = new FixedAggressionSource(definition.StartsAggressive);
                    break;
            }
        }

        public INpcAggressionSource Source { get; }

        /// <summary>Шкала злости (только в режиме "Шкала злости"), иначе null.</summary>
        public AngerMeterAggressionSource Meter { get; }

        /// <summary>
        /// Разозлить или успокоить: ручное переключение, а у шкалы злости - сразу полная шкала или спокойствие. False - в этом
        /// режиме агрессию так не меняют.
        /// </summary>
        public bool TrySetAggressive(bool value)
        {
            if (m_Manual != null)
            {
                m_Manual.SetAggressive(value);
                return true;
            }

            if (Meter == null)
            {
                return false;
            }

            if (value)
            {
                Meter.Enrage();
            }
            else
            {
                Meter.CalmDown(false);
            }

            return true;
        }

        /// <summary>
        /// Изменить шкалу злости. False - шкалы у бота нет.
        /// </summary>
        public bool TryAddAnger(float delta)
        {
            Meter?.AddAnger(delta);
            return Meter != null;
        }

        /// <summary>
        /// Бот возвращается к спокойному поведению: шкала сбрасывается, кроме злости, которая у его типа остаётся после погони.
        /// </summary>
        public void CalmDownAfterChase()
        {
            Meter?.CalmDown(m_Definition.KeepAngerAfterChase);
        }
    }
}
