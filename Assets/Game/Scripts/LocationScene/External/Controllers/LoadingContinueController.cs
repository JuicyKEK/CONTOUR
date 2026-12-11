using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Scripts.LocationScene.External.View;
using Game.Scripts.LocationScene.Runtime.Interfaces;
using JuicyDI.Attributes;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Scripts.LocationScene.External.Controllers
{
    /// <summary>
    /// Загрузка после смерти игрока и после "Загрузить игру" из главного меню (<see cref="ILoadingContinue"/>): мир
    /// загрузился - значок загрузки останавливается и появляется надпись "Нажмите для продолжения". Ждёт нажатия любой
    /// клавиши или кнопки мыши, потом - пока игрок всё отпустит; только после этого LocationGameStarter снимает игру с
    /// паузы, поэтому нажатие в игру не попадает.
    ///
    /// Нажатие проверяется и по старому вводу (Input), и по Input System (Keyboard.current, Mouse.current). Пока ждём,
    /// включённые действия Input System выключены (их читает движение игрока: прыжок и присед сработали бы и на паузе),
    /// а старый ввод не доходит до механик, потому что ядро в это время не обновляется (LocationGameStarter).
    /// </summary>
    [JDIMonoController]
    public class LoadingContinueController : MonoBehaviour, ILoadingContinue
    {
        [Inject] private LoadingSpinnerView m_SpinnerView;
        [Inject] private LoadingContinueView m_View;

        private readonly List<InputAction> m_DisabledActions = new();

        public async UniTask WaitForContinueAsync(CancellationToken token)
        {
            m_SpinnerView?.Stop();
            m_View?.SetVisible(true);
            DisableInputActions();

            try
            {
                await UniTask.WaitUntil(IsAnyPressedThisFrame, PlayerLoopTiming.Update, token);
                await UniTask.WaitUntil(() => !IsAnyHeld(), PlayerLoopTiming.Update, token);
            }
            finally
            {
                m_View?.SetVisible(false);
                RestoreInputActions();
            }
        }

        private void DisableInputActions()
        {
            m_DisabledActions.Clear();
            InputSystem.ListEnabledActions(m_DisabledActions);

            for (int i = 0; i < m_DisabledActions.Count; i++)
            {
                m_DisabledActions[i].Disable();
            }
        }

        private void RestoreInputActions()
        {
            for (int i = 0; i < m_DisabledActions.Count; i++)
            {
                m_DisabledActions[i]?.Enable();
            }

            m_DisabledActions.Clear();
        }

        private static bool IsAnyPressedThisFrame()
        {
            if (Input.anyKeyDown)
            {
                return true;
            }

            var keyboard = Keyboard.current;

            if (keyboard != null && keyboard.anyKey.wasPressedThisFrame)
            {
                return true;
            }

            var mouse = Mouse.current;

            return mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame ||
                                     mouse.middleButton.wasPressedThisFrame || mouse.forwardButton.wasPressedThisFrame ||
                                     mouse.backButton.wasPressedThisFrame);
        }

        private static bool IsAnyHeld()
        {
            if (Input.anyKey)
            {
                return true;
            }

            var keyboard = Keyboard.current;

            if (keyboard != null && keyboard.anyKey.isPressed)
            {
                return true;
            }

            var mouse = Mouse.current;

            return mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed ||
                                     mouse.forwardButton.isPressed || mouse.backButton.isPressed);
        }
    }
}
