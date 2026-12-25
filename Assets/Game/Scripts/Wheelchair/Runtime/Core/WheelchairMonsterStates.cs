using R3;

namespace Game.Scripts.Wheelchair.Core
{
    public static class WheelchairMonsterStates
    {
        /// <summary>
        /// Что сейчас с монстром - одно на анимацию и голос.
        /// </summary>
        public static Observable<WheelchairMonsterState> ObserveMonster(this IWheelchair wheelchair)
        {
            return wheelchair.Phase
                .CombineLatest(wheelchair.Mood, GetState)
                .DistinctUntilChanged();
        }

        private static WheelchairMonsterState GetState(WheelchairPhase phase, WheelchairMood mood)
        {
            switch (phase)
            {
                case WheelchairPhase.Pulling:
                    return WheelchairMonsterState.Approached;
                case WheelchairPhase.Grabbing:
                    return WheelchairMonsterState.Grabbed;
                case WheelchairPhase.Pushing:
                    return WheelchairMonsterState.Pushed;
                case WheelchairPhase.Releasing:
                    return WheelchairMonsterState.Released;
            }

            switch (mood)
            {
                case WheelchairMood.Irritated:
                    return WheelchairMonsterState.Irritated;
                case WheelchairMood.Screaming:
                    return WheelchairMonsterState.Screaming;
                default:
                    return WheelchairMonsterState.Calm;
            }
        }
    }
}
