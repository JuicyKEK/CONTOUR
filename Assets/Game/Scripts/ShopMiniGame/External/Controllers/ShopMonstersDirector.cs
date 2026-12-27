using Game.Scripts.NPC.Behaviours.HoleFace.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.ShopMiniGame.Controllers
{
    /// <summary>
    /// Режиссёр монстров магазина по ходу мини-игры (слова владельца). HoleFace: игра началась - оживает и ходит по залу;
    /// нагнетание - замирает; проиграл - пропадает, когда гаснет свет; выиграл - уходит за угол и пропадает. Мини-игра
    /// уже выиграна (из сохранения) - HoleFace в магазине нет. С каждым букетом на столе HoleFace опаснее.
    /// </summary>
    [JDIMonoController]
    public class ShopMonstersDirector : MonoBehaviour, ISequence
    {
        [Tooltip("HoleFace в зале магазина.")]
        [SerializeField] private HoleFaceBehaviour m_HoleFace;

        [Inject] private IShopMiniGame m_MiniGame;

        private readonly CompositeDisposable m_Disposables = new();
        private ShopMiniGamePhase m_LastPhase = ShopMiniGamePhase.Waiting;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_MiniGame == null)
            {
                Debug.LogError($"[ShopMiniGame] '{name}': нет мини-игры (IShopMiniGame) - монстры магазина ею не управляются.", this);
                return;
            }

            m_MiniGame.Phase
                .Subscribe(OnPhaseChanged)
                .AddTo(m_Disposables);

            m_MiniGame.DeliveredCount
                .Subscribe(OnDeliveredCountChanged)
                .AddTo(m_Disposables);
        }

        private void OnDeliveredCountChanged(int count)
        {
            if (m_HoleFace != null)
            {
                m_HoleFace.SetDeliveredBouquets(count);
            }
        }

        private void OnPhaseChanged(ShopMiniGamePhase phase)
        {
            var previous = m_LastPhase;
            m_LastPhase = phase;

            if (m_HoleFace == null || phase == previous)
            {
                return;
            }

            switch (phase)
            {
                case ShopMiniGamePhase.Running:
                    m_HoleFace.Activate();
                    break;

                case ShopMiniGamePhase.Suspense:
                    m_HoleFace.Freeze();
                    break;

                // Исход решён до темноты: проиграл - пропадает, как только гаснет свет.
                case ShopMiniGamePhase.Blackout:
                    if (m_MiniGame.Outcome.CurrentValue == ShopMiniGameOutcome.Lost)
                    {
                        m_HoleFace.Vanish();
                    }

                    break;

                case ShopMiniGamePhase.Won:
                    // Выиграна в этой игре (после темноты) - уходит за угол; выиграна раньше (сохранение) - его здесь нет.
                    if (previous == ShopMiniGamePhase.Blackout)
                    {
                        m_HoleFace.LeaveOutOfSight();
                    }
                    else
                    {
                        m_HoleFace.Vanish();
                    }

                    break;
            }
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
