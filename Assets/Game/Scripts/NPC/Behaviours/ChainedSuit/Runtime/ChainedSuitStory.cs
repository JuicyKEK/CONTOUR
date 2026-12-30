using GBS;

namespace Game.Scripts.NPC.Behaviours.ChainedSuit
{
    /// <summary>
    /// Сюжет для ChainedSuit (GBS, ключи - на ChainedSuitBehaviour). Пишет: поймана рука, рука вырвалась (сигналы), скован
    /// полностью (сигнал и флаг - флаг переживает загрузку: после неё он сразу на коленях). Читает: флаг «скован» и необязательный
    /// флаг «охота разрешена». Сюжета на сцене нет - читается «нет», запись ничего не делает; для проверки флаги можно задать из
    /// кода (Override...).
    /// </summary>
    public sealed class ChainedSuitStory
    {
        private readonly string m_HandCaughtSignal;
        private readonly string m_HandFreedSignal;
        private readonly string m_FullyBoundSignal;
        private readonly string m_BoundFlag;
        private readonly string m_HuntFlag;

        public ChainedSuitStory(string handCaughtSignal, string handFreedSignal, string fullyBoundSignal, string boundFlag, string huntFlag)
        {
            m_HandCaughtSignal = handCaughtSignal;
            m_HandFreedSignal = handFreedSignal;
            m_FullyBoundSignal = fullyBoundSignal;
            m_BoundFlag = boundFlag;
            m_HuntFlag = huntFlag;
        }

        public bool? OverrideBound { get; set; }
        public bool? OverrideHunt { get; set; }

        /// <summary>Скован полностью (в том числе до загрузки).</summary>
        public bool IsBound => OverrideBound ?? Flag(m_BoundFlag);

        /// <summary>Охота разрешена: ключ не задан - всегда.</summary>
        public bool IsHuntAllowed => OverrideHunt ?? (string.IsNullOrEmpty(m_HuntFlag) || Flag(m_HuntFlag));

        public void HandCaught()
        {
            StorySignals.Raise(m_HandCaughtSignal);
        }

        public void HandFreed()
        {
            StorySignals.Raise(m_HandFreedSignal);
        }

        public void FullyBound()
        {
            if (OverrideBound.HasValue)
            {
                OverrideBound = true;
            }

            StorySignals.SetFlag(m_BoundFlag, true);
            StorySignals.Raise(m_FullyBoundSignal);
        }

        private static bool Flag(string key)
        {
            var state = StorySignals.Current;
            return state != null && !string.IsNullOrEmpty(key) && state.GetFlag(key);
        }
    }
}
