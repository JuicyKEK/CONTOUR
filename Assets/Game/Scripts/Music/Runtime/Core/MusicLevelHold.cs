using Game.Scripts.Music.Data;

namespace Game.Scripts.Music.Core
{
    /// <summary>
    /// Чтобы музыка не дёргалась: вверх уровень идёт сразу, а вниз - когда причины для него не было дольше выдержки. Выдержка у
    /// каждого уровня своя, поэтому после погони музыка обычно сходит по ступеням, а не падает в тишину.
    /// </summary>
    public sealed class MusicLevelHold
    {
        // Когда последний раз был нужен этот уровень или выше.
        private readonly double[] m_LastNeeded = new double[(int)MusicLevel.Chase + 1];

        public MusicLevelHold()
        {
            Reset();
        }

        public void Reset()
        {
            for (int i = 0; i < m_LastNeeded.Length; i++)
            {
                m_LastNeeded[i] = double.NegativeInfinity;
            }
        }

        public MusicLevel Tick(double time, MusicLevel needed, in MusicHoldSettings hold)
        {
            for (int i = 1; i <= (int)needed; i++)
            {
                m_LastNeeded[i] = time;
            }

            for (int i = m_LastNeeded.Length - 1; i > (int)needed; i--)
            {
                if (time - m_LastNeeded[i] < hold.GetSeconds((MusicLevel)i))
                {
                    return (MusicLevel)i;
                }
            }

            return needed;
        }
    }
}
