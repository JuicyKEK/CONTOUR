namespace Game.Scripts.NPC.Behaviours.PoolManager
{
    /// <summary>Что спокойный PoolManager на суше делает сейчас (решение PoolManagerLandBrain).</summary>
    public enum PoolManagerLandIntent
    {
        /// <summary>Видит игрока вплотную - погоня.</summary>
        Chase,
        /// <summary>Услышал игрока - идёт на звук и шарит рукой.</summary>
        GoToSound,
        /// <summary>Идёт к приманке (радио) и стоит у неё.</summary>
        Lure,
        /// <summary>Ходит между точками суши.</summary>
        Roam,
        /// <summary>Заперт в сауне и слышит игрока - бьёт в дверь.</summary>
        Bang,
        /// <summary>Заперт, печь включена - бьёт в дверь, высыхает, падает.</summary>
        Dry,
        /// <summary>Заперт, тихо - стоит у приманки внутри (или на месте).</summary>
        Wait
    }

    /// <summary>Что спокойный PoolManager на суше знает в этот кадр.</summary>
    public struct PoolManagerLandSituation
    {
        public bool SeesPlayer;
        public bool HeardPlayer;
        /// <summary>Слышал игрока недавно (Bang After Sound Seconds).</summary>
        public bool HeardRecently;
        public bool LureSounding;
        public bool LureInSauna;
        public bool InSauna;
        public bool Bolted;
        public bool StoveOn;
    }

    /// <summary>
    /// Решение спокойного PoolManager на суше - отдельно от движения, чтобы его можно было проверить без Play:
    ///  - заперт в сауне (он внутри и засов закрыт): печь включена - высыхает; слышит игрока - бьёт в дверь; иначе ждёт;
    ///    наружу не идёт ни за игроком, ни куда-то ещё;
    ///  - видит игрока - погоня, слышит - на звук: погоня важнее радио;
    ///  - радио звучит и до него можно дойти - к радио (потеряв игрока, он возвращается к нему же); радио в сауне, засов закрыт,
    ///    а он снаружи - радио не в счёт, иначе встал бы у запертой двери;
    ///  - иначе ходит по точкам.
    /// </summary>
    public static class PoolManagerLandBrain
    {
        public static bool IsTrapped(in PoolManagerLandSituation s) => s.InSauna && s.Bolted;

        public static PoolManagerLandIntent Decide(in PoolManagerLandSituation s)
        {
            if (IsTrapped(s))
            {
                if (s.StoveOn)
                {
                    return PoolManagerLandIntent.Dry;
                }

                return s.HeardPlayer || s.HeardRecently ? PoolManagerLandIntent.Bang : PoolManagerLandIntent.Wait;
            }

            if (s.SeesPlayer)
            {
                return PoolManagerLandIntent.Chase;
            }

            if (s.HeardPlayer)
            {
                return PoolManagerLandIntent.GoToSound;
            }

            if (s.LureSounding && !(s.LureInSauna && s.Bolted && !s.InSauna))
            {
                return PoolManagerLandIntent.Lure;
            }

            return PoolManagerLandIntent.Roam;
        }
    }
}
