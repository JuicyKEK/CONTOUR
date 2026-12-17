using R3;

namespace Game.Scripts.NPC.Behaviours.Fearful
{
    /// <summary>
    /// Монстр, которого игрок может разорвать (NpcTearApartBehaviour): когда можно, начало и конец разрыва.
    /// </summary>
    public interface INpcTearTarget
    {
        /// <summary>Сейчас можно разорвать (Medpunkt_10 - сидит, забившись в угол, и жив).</summary>
        ReadOnlyReactiveProperty<bool> CanBeTorn { get; }

        /// <summary>Разрыв начался: монстр больше ничего не делает сам.</summary>
        void BeginTear();

        /// <summary>Разрыв доигран: монстр мёртв, тело остаётся (и сохраняется).</summary>
        void FinishTear();
    }

    /// <summary>
    /// Ход разрыва (NpcTearApartBehaviour) - для вьюх: руки игрока, ключ.
    /// </summary>
    public enum NpcTearPhase
    {
        /// <summary>Не рвут.</summary>
        None = 0,

        /// <summary>Рвут: руки игрока играют анимацию.</summary>
        Tearing = 1,

        /// <summary>Доиграли: руки убраны, у игрока окно подбора.</summary>
        Done = 2
    }
}
