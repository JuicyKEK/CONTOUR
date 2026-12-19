using System;
using DG.Tweening;
using Game.Scripts.NPC.Behaviours.LeopardSeller.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.ShopMiniGame.Controllers
{
    /// <summary>
    /// Режиссёр продавщицы по ходу мини-игры (слова владельца): «Если игрок Выиграл, то ... LeopardSeller кладет ключ на
    /// стол и так же мигает свет, но она просто пропадает, а не охотится за игроком»; проиграл - «LeopardSeller начнет охоту
    /// на игрока».
    ///  - До конца игры она у прилавка.
    ///  - Проиграл: погас свет - она уже в дальнем углу под потолком; включился аварийный свет - охота.
    ///  - Выиграл (после темноты): кладёт ключ на стол (ключ на столе - IShopRewardKey.Show), потом свет гаснет на Vanish Dark
    ///    Seconds - она пропадает - и мигая включается снова.
    ///  - Игра уже выиграна (из сохранения) - её в магазине нет.
    /// </summary>
    [JDIMonoController]
    public class ShopSellerDirector : MonoBehaviour, ISequence
    {
        [Tooltip("Продавщица.")]
        [SerializeField] private LeopardSellerBehaviour m_Seller;

        [Tooltip("Свет зала, который мигает, когда она пропадает (группы ламп мини-игры).")]
        [SerializeField] private LightBlinkController[] m_Lights = Array.Empty<LightBlinkController>();

        [Tooltip("Через сколько секунд после того, как она положила ключ, гаснет свет и она пропадает.")]
        [SerializeField, Min(0f)] private float m_VanishDelay;

        [Tooltip("Сколько секунд свет не горит, прежде чем мигая включиться снова.")]
        [SerializeField, Min(0f)] private float m_VanishDarkSeconds = 0.3f;

        [Inject] private IShopMiniGame m_MiniGame;
        [Inject] private IShopRewardKey m_RewardKey;

        private readonly CompositeDisposable m_Disposables = new();
        private ShopMiniGamePhase m_LastPhase = ShopMiniGamePhase.Waiting;
        private Sequence m_Vanish;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_MiniGame == null)
            {
                Debug.LogError($"[ShopMiniGame] '{name}': нет мини-игры (IShopMiniGame) - продавщица ею не управляется.", this);
                return;
            }

            if (m_RewardKey == null)
            {
                Debug.LogWarning($"[ShopMiniGame] '{name}': нет ключа на столе (IShopRewardKey) - продавщица кладёт ключ без него.", this);
            }

            m_MiniGame.Phase
                .Subscribe(OnPhaseChanged)
                .AddTo(m_Disposables);
        }

        private void OnPhaseChanged(ShopMiniGamePhase phase)
        {
            var previous = m_LastPhase;
            m_LastPhase = phase;

            if (m_Seller == null || phase == previous)
            {
                return;
            }

            switch (phase)
            {
                // Исход решён до темноты: проиграл - она в углу, пока темно.
                case ShopMiniGamePhase.Blackout:
                    if (m_MiniGame.Outcome.CurrentValue == ShopMiniGameOutcome.Lost)
                    {
                        m_Seller.GoToCorner();
                    }

                    break;
                case ShopMiniGamePhase.Lost:
                    m_Seller.StartHunt();
                    break;
                case ShopMiniGamePhase.Won:
                    // Выиграна в этой игре (после темноты) - кладёт ключ; выиграна раньше (сохранение) - её уже нет.
                    if (previous == ShopMiniGamePhase.Blackout)
                    {
                        m_Seller.PutKey(OnKeyReleased, OnKeyPutFinished);
                    }
                    else
                    {
                        m_Seller.Vanish();
                    }

                    break;
            }
        }

        private void OnKeyReleased()
        {
            m_RewardKey?.Show();
        }

        private void OnKeyPutFinished()
        {
            m_Vanish?.Kill();
            m_Vanish = DOTween.Sequence()
                .AppendInterval(m_VanishDelay)
                .AppendCallback(SwitchOffAndVanish)
                .AppendInterval(m_VanishDarkSeconds)
                .AppendCallback(SwitchOn);
        }

        private void SwitchOffAndVanish()
        {
            foreach (var light in m_Lights)
            {
                if (light != null)
                {
                    light.TurnOff();
                }
            }

            m_Seller.Vanish();
        }

        private void SwitchOn()
        {
            foreach (var light in m_Lights)
            {
                if (light != null)
                {
                    light.TurnOn();
                }
            }
        }

        private void OnDestroy()
        {
            m_Vanish?.Kill();
            m_Disposables.Dispose();
        }
    }
}
