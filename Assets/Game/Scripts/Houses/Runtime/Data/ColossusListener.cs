namespace Game.Scripts.Houses.Runtime.Data
{
    /// <summary>
    /// Где должен быть игрок, чтобы звук прозвучал: снаружи и внутри дома руку слышно по-разному.
    /// </summary>
    public enum ColossusListener
    {
        Anywhere = 0,

        /// <summary>На уступе или во впадине.</summary>
        Outside = 1,

        /// <summary>На этаже, внутри дома.</summary>
        Inside = 2
    }

    public static class ColossusListenerExtensions
    {
        public static bool IsHeard(this ColossusListener listener, bool isIndoors)
        {
            return listener == ColossusListener.Anywhere || isIndoors == (listener == ColossusListener.Inside);
        }
    }
}
