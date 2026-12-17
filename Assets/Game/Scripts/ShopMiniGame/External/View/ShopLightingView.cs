using System.Collections.Generic;
using DG.Tweening;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.ShopMiniGame.View
{
    /// <summary>
    /// Свет магазина в мини-игре: на нагнетании (Suspense) лампы мигают через случайные промежутки, в темноте (Blackout)
    /// гаснут, после победы или поражения мигают и загораются снова. Само мигание и выключение - LightBlinkController на
    /// группах ламп (TurnOn - мигнуть и загореться, TurnOff - погаснуть); здесь только когда.
    /// </summary>
    [JDIMonoController]
    public class ShopLightingView : MonoBehaviour, ISequence
    {
        [Tooltip("Группы ламп магазина.")]
        [SerializeField] private List<LightBlinkController> m_LightGroups = new();

        [Tooltip("Через сколько секунд лампы мигают на нагнетании: случайно от X до Y.")]
        [SerializeField] private Vector2 m_SuspenseBlinkInterval = new(0.4f, 1.2f);

        [Inject] private IShopMiniGame m_MiniGame;

        private readonly CompositeDisposable m_Disposables = new();
        private Tween m_BlinkTween;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            // Текущую стадию пропускаем: выигранная из сохранения игра не мигает светом при загрузке.
            m_MiniGame.Phase
                .Skip(1)
                .Subscribe(OnPhaseChanged)
                .AddTo(m_Disposables);
        }

        private void OnPhaseChanged(ShopMiniGamePhase phase)
        {
            m_BlinkTween?.Kill();

            switch (phase)
            {
                case ShopMiniGamePhase.Suspense:
                    ScheduleBlink();
                    break;

                case ShopMiniGamePhase.Blackout:
                    TurnOffAll();
                    break;

                case ShopMiniGamePhase.Won:
                case ShopMiniGamePhase.Lost:
                    ForEachGroup(group => group.TurnOn());
                    break;
            }
        }

        private void ScheduleBlink()
        {
            float delay = Random.Range(m_SuspenseBlinkInterval.x, m_SuspenseBlinkInterval.y);

            m_BlinkTween = DOVirtual.DelayedCall(delay, () =>
            {
                ForEachGroup(group => group.TurnOn());
                ScheduleBlink();
            }, false);
        }

        private void ForEachGroup(System.Action<LightBlinkController> action)
        {
            foreach (var group in m_LightGroups)
            {
                // Мигание - корутина: на выключенном объекте её не запустить.
                if (group != null && group.isActiveAndEnabled)
                {
                    action(group);
                }
            }
        }

        private void TurnOffAll()
        {
            // Гасит и выключенные группы: TurnOff корутину не запускает (идущее мигание он останавливает сам).
            foreach (var group in m_LightGroups)
            {
                if (group != null)
                {
                    group.TurnOff();
                }
            }
        }

        private void OnDestroy()
        {
            m_BlinkTween?.Kill();
            m_Disposables.Dispose();
        }
    }
}
