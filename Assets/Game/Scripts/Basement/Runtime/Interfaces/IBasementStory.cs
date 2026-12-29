using R3;

namespace Game.Scripts.Basement.Runtime.Interfaces
{
    /// <summary>
    /// Что в подвале уже изменил сюжет (граф 5_MainStory). Механизмы только сообщают, что с ними сделали, а последствия
    /// включает граф. Даёт BasementStoryEffects.
    /// </summary>
    public interface IBasementStory
    {
        /// <summary>Обычный свет включён (PowerLightsController).</summary>
        ReadOnlyReactiveProperty<bool> IsLightOn { get; }

        /// <summary>Струи сменились: прежние гаснут, новые бьют (SteamJetController).</summary>
        ReadOnlyReactiveProperty<bool> AreJetsSwitched { get; }
    }
}
