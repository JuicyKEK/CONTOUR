using GBS;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.PoolManager
{
    /// <summary>
    /// Сюжет для PoolManager (GBS, ключи - на PoolManagerBehaviour): что он читает - вода слита, засов сауны, печь; что пишет -
    /// он в сауне (флаг, держится, пока он там), высох (сигнал) и мёртв (флаг, для загрузки).
    /// Сюжета на сцене нет (тестовая сцена) - читается «нет», запись ничего не делает. Для проверки без сюжета флаги можно
    /// задать из кода (Override...).
    /// </summary>
    public sealed class PoolManagerStory
    {
        private readonly string m_WaterGoneFlag;
        private readonly string m_BoltedFlag;
        private readonly string m_StoveOnFlag;
        private readonly string m_InSaunaFlag;
        private readonly string m_DriedSignal;
        private readonly string m_DeadFlag;
        private bool? m_InSaunaWritten;

        public PoolManagerStory(string waterGoneFlag, string boltedFlag, string stoveOnFlag, string inSaunaFlag, string driedSignal,
            string deadFlag)
        {
            m_WaterGoneFlag = waterGoneFlag;
            m_BoltedFlag = boltedFlag;
            m_StoveOnFlag = stoveOnFlag;
            m_InSaunaFlag = inSaunaFlag;
            m_DriedSignal = driedSignal;
            m_DeadFlag = deadFlag;
        }

        /// <summary>Флаги для проверки без сюжета: не null - читается это значение.</summary>
        public bool? OverrideWaterGone { get; set; }
        public bool? OverrideBolted { get; set; }
        public bool? OverrideStoveOn { get; set; }
        public bool? OverrideDead { get; set; }

        public bool IsWaterGone => OverrideWaterGone ?? Flag(m_WaterGoneFlag);
        public bool IsBolted => OverrideBolted ?? Flag(m_BoltedFlag);
        public bool IsStoveOn => OverrideStoveOn ?? Flag(m_StoveOnFlag);
        public bool IsDead => OverrideDead ?? Flag(m_DeadFlag);

        /// <summary>Последнее записанное «он в сауне» (для отладки и проверки).</summary>
        public bool IsInSaunaWritten => m_InSaunaWritten == true;

        /// <summary>Записать, в сауне ли он (только когда меняется).</summary>
        public void SetInSauna(bool isInside)
        {
            if (m_InSaunaWritten == isInside)
            {
                return;
            }

            m_InSaunaWritten = isInside;
            StorySignals.SetFlag(m_InSaunaFlag, isInside);
        }

        /// <summary>Высох и упал: флаг смерти и сигнал.</summary>
        public void MarkDried()
        {
            if (OverrideDead.HasValue)
            {
                OverrideDead = true;
            }

            StorySignals.SetFlag(m_DeadFlag, true);
            StorySignals.Raise(m_DriedSignal);
        }

        private static bool Flag(string key)
        {
            var state = StorySignals.Current;
            return state != null && !string.IsNullOrEmpty(key) && state.GetFlag(key);
        }
    }

    /// <summary>Коробка (BoxCollider; размеры без физики): точка внутри.</summary>
    public static class PoolManagerBox
    {
        public static bool Contains(BoxCollider box, Vector3 point)
        {
            if (box == null)
            {
                return false;
            }

            var local = box.transform.InverseTransformPoint(point) - box.center;
            var half = box.size * 0.5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }
    }
}
