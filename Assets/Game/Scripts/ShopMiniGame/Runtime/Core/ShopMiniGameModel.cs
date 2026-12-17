using System;
using System.Collections.Generic;
using R3;

namespace Game.Scripts.ShopMiniGame.Core
{
    /// <summary>
    /// Модель мини-игры в магазине (M в MVVM), чистый C#: стадия, оставшееся время, положенные букеты и исход.
    /// Время двигает <see cref="Tick"/>, букеты кладёт <see cref="Deliver"/>; правильный ли букет, решает контроллер
    /// по каталогу. Положены все букеты - время стоит Suspense Seconds (нагнетание), потом исход и темнота Blackout
    /// Seconds, потом Won или Lost. Время вышло раньше - TimeUp, исход Lost и сразу темнота.
    /// </summary>
    public class ShopMiniGameModel : IDisposable
    {
        private readonly int m_BouquetsToDeliver;
        private readonly float m_SuspenseSeconds;
        private readonly float m_BlackoutSeconds;

        private readonly ReactiveProperty<ShopMiniGamePhase> m_Phase = new(ShopMiniGamePhase.Waiting);
        private readonly ReactiveProperty<ShopMiniGameOutcome> m_Outcome = new(ShopMiniGameOutcome.None);
        private readonly ReactiveProperty<float> m_RemainingSeconds = new(0f);
        private readonly ReactiveProperty<int> m_DeliveredCount = new(0);
        private readonly Subject<ShopBouquetDelivery> m_Delivered = new();
        private readonly Subject<Unit> m_TimeUp = new();
        private readonly List<bool> m_DeliveredCorrect = new();

        private float m_PhaseTime;

        public ShopMiniGameModel(int bouquetsToDeliver, float suspenseSeconds, float blackoutSeconds)
        {
            m_BouquetsToDeliver = Math.Max(1, bouquetsToDeliver);
            m_SuspenseSeconds = Math.Max(0f, suspenseSeconds);
            m_BlackoutSeconds = Math.Max(0f, blackoutSeconds);
        }

        public ReadOnlyReactiveProperty<ShopMiniGamePhase> Phase => m_Phase;
        public ReadOnlyReactiveProperty<ShopMiniGameOutcome> Outcome => m_Outcome;
        public ReadOnlyReactiveProperty<float> RemainingSeconds => m_RemainingSeconds;
        public ReadOnlyReactiveProperty<int> DeliveredCount => m_DeliveredCount;
        public Observable<ShopBouquetDelivery> Delivered => m_Delivered;
        public Observable<Unit> TimeUp => m_TimeUp;
        public float DurationSeconds { get; private set; }

        public bool Start(float durationSeconds)
        {
            if (m_Phase.Value != ShopMiniGamePhase.Waiting)
            {
                return false;
            }

            DurationSeconds = Math.Max(0f, durationSeconds);
            m_RemainingSeconds.Value = DurationSeconds;
            SetPhase(ShopMiniGamePhase.Running);
            return true;
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            switch (m_Phase.Value)
            {
                case ShopMiniGamePhase.Running:
                    m_RemainingSeconds.Value = Math.Max(0f, m_RemainingSeconds.Value - deltaTime);

                    if (m_RemainingSeconds.Value <= 0f)
                    {
                        m_TimeUp.OnNext(Unit.Default);
                        Finish(ShopMiniGameOutcome.Lost);
                    }

                    break;

                case ShopMiniGamePhase.Suspense:
                    m_PhaseTime += deltaTime;

                    if (m_PhaseTime >= m_SuspenseSeconds)
                    {
                        Finish(IsAllCorrect() ? ShopMiniGameOutcome.Won : ShopMiniGameOutcome.Lost);
                    }

                    break;

                case ShopMiniGamePhase.Blackout:
                    m_PhaseTime += deltaTime;

                    if (m_PhaseTime >= m_BlackoutSeconds)
                    {
                        SetFinalPhase();
                    }

                    break;
            }
        }

        public bool Deliver(string objectKey, bool isCorrect)
        {
            if (m_Phase.Value != ShopMiniGamePhase.Running || m_DeliveredCorrect.Count >= m_BouquetsToDeliver)
            {
                return false;
            }

            int index = m_DeliveredCorrect.Count;
            m_DeliveredCorrect.Add(isCorrect);
            m_DeliveredCount.Value = m_DeliveredCorrect.Count;
            m_Delivered.OnNext(new ShopBouquetDelivery(index, objectKey));

            if (m_DeliveredCorrect.Count >= m_BouquetsToDeliver)
            {
                SetPhase(ShopMiniGamePhase.Suspense);
            }

            return true;
        }

        /// <summary>
        /// Игра уже выиграна (из сохранения): сразу Won, без событий хода игры.
        /// </summary>
        public void RestoreWon()
        {
            if (m_Phase.Value != ShopMiniGamePhase.Waiting)
            {
                return;
            }

            m_Outcome.Value = ShopMiniGameOutcome.Won;
            SetPhase(ShopMiniGamePhase.Won);
        }

        public void Dispose()
        {
            m_Phase.Dispose();
            m_Outcome.Dispose();
            m_RemainingSeconds.Dispose();
            m_DeliveredCount.Dispose();
            m_Delivered.Dispose();
            m_TimeUp.Dispose();
        }

        private void Finish(ShopMiniGameOutcome outcome)
        {
            m_Outcome.Value = outcome;
            SetPhase(ShopMiniGamePhase.Blackout);

            if (m_BlackoutSeconds <= 0f)
            {
                SetFinalPhase();
            }
        }

        private void SetFinalPhase()
        {
            SetPhase(m_Outcome.Value == ShopMiniGameOutcome.Won ? ShopMiniGamePhase.Won : ShopMiniGamePhase.Lost);
        }

        private void SetPhase(ShopMiniGamePhase phase)
        {
            m_PhaseTime = 0f;
            m_Phase.Value = phase;
        }

        private bool IsAllCorrect()
        {
            foreach (bool isCorrect in m_DeliveredCorrect)
            {
                if (!isCorrect)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
