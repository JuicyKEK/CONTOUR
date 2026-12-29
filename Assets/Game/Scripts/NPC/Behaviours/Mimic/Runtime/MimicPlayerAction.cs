namespace Game.Scripts.NPC.Behaviours.Mimic
{
    /// <summary>
    /// Что сейчас делает игрок - то, что мимик сравнивает со своим действием.
    /// </summary>
    public struct MimicPlayerAction
    {
        public bool IsRunning;
        public bool IsMoving;
        public bool IsCrouched;

        /// <summary>Держит E: занят делом, но управление у него.</summary>
        public bool IsBusy;

        /// <summary>Управление отнято (осмотр предмета, анимация подбора, рывок рычага): повторять он сейчас не может.</summary>
        public bool IsHelpless;

        /// <summary>Насколько взгляд выше горизонта, градусы.</summary>
        public float LookUpAngle;

        public readonly override string ToString()
        {
            if (IsHelpless)
            {
                return "без управления";
            }

            string move = IsRunning ? "бежит" : IsMoving ? "идёт" : "стоит";
            return $"{move}{(IsCrouched ? ", вприсядку" : string.Empty)}{(IsBusy ? ", занят делом" : string.Empty)}, взгляд {LookUpAngle:F0}°";
        }
    }
}
