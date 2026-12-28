using System.Collections.Generic;
using AZE.AdvancedFirstPerson;
using Game.Scripts.Contracts;
using Game.Scripts.LocationScene.Runtime.Controllers;
using Game.Scripts.LocationScene.Runtime.Data;
using Game.Scripts.LocationScene.Runtime.Interfaces;
using Game.Scripts.PauseMenu.Core;
using Game.Scripts.PauseMenu.View;
using Game.Scripts.Player.External.Controllers;
using Game.Scripts.SettingsMenu.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.PauseMenu.Controllers
{
    /// <summary>
    /// Меню паузы по Esc: "Продолжить", "Настройки" (то же окно, что в главном меню), "Выйти в главное меню". Лежит в сцене
    /// ядра. Пока оно открыто, игра и звук стоят, а управление и интерфейс игрока выключены (<see cref="PlayerWindowLock"/>).
    /// Esc в меню - то же, что "Продолжить", в настройках - то же, что "Назад". Когда меню не открывается -
    /// <see cref="PauseMenuGate"/>.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(160)]
    public class PauseMenuController : MonoBehaviour, ISequence, IUpdateSequence
    {
        [Tooltip("Окно настроек внутри меню. Его объект выключен: меню включает его, когда настройки открывают.")]
        [SerializeField] private SettingsMenuController m_Settings;
        [Tooltip("Каталог локаций: из него берётся сцена главного меню.")]
        [SerializeField] private LocationCatalogSO m_Catalog;
        [Tooltip("Интерфейс игрока, который прячется, пока меню открыто.")]
        [SerializeField] private GameObject[] m_HideWhilePaused;

        [Inject] private PauseMenuView m_View;
        [Inject] private IInputActions m_InputActions;
        [Inject] private IPlayerMoveController m_PlayerMoveController;
        [Inject] private global::Game.Scripts.InputController.InputController m_InputController;
        [Inject] private List<IPlayerControlHandle> m_ControlHandles;
        [Inject] private IItemInspection m_ItemInspection;
        [Inject] private IPlayerCapture m_PlayerCapture;
        [Inject] private IDeathReloadMark m_DeathReloadMark;

        private PlayerWindowLock m_PlayerLock;
        private PauseMenuGate m_Gate;
        private bool m_IsOpen;
        private bool m_IsExiting;
        private bool m_IsEscPressed;

        public void MethodInit()
        {
            m_PlayerLock = new PlayerWindowLock(m_PlayerMoveController, m_InputController);
            m_Gate = new PauseMenuGate(m_ItemInspection, m_PlayerCapture, m_DeathReloadMark, m_PlayerLock);
            m_View.Hide();
        }

        public void MethodStart()
        {
            m_View.Init(Close, OpenSettings, ExitToMainMenu);
            m_InputActions.AddPressingMouseESCAction(OnEscPressed);
        }

        public void CustomUpdate()
        {
            bool canOpen = m_Gate.UpdateCanOpen();

            if (!m_IsEscPressed)
            {
                return;
            }

            m_IsEscPressed = false;

            if (m_IsOpen)
            {
                GoBack();
            }
            else if (canOpen)
            {
                Open();
            }
        }

        // Нажатие разбирается в CustomUpdate: к этому времени его уже получили все остальные.
        private void OnEscPressed()
        {
            m_IsEscPressed = true;
        }

        private void Open()
        {
            m_IsOpen = true;
            m_PlayerLock.Lock(m_ControlHandles, m_HideWhilePaused, true, true);
            m_View.Show();
        }

        private void GoBack()
        {
            if (m_Settings.IsOpen)
            {
                m_Settings.Back();
            }
            else
            {
                Close();
            }
        }

        private void Close()
        {
            if (!m_IsOpen || m_IsExiting)
            {
                return;
            }

            m_IsOpen = false;
            m_View.Hide();
            m_PlayerLock.Unlock(m_ControlHandles);
        }

        private void OpenSettings()
        {
            if (!m_IsExiting)
            {
                m_Settings.Open();
            }
        }

        /// <summary>
        /// Пока главное меню загружается, игра стоит на паузе: иначе она шла бы ещё несколько кадров. Время и звук
        /// возвращаются, когда ядро выгружают, - до того, как включится сцена меню.
        /// </summary>
        private void ExitToMainMenu()
        {
            if (!m_IsExiting)
            {
                m_IsExiting = LocationGameLauncher.LoadMainMenu(m_Catalog);
            }
        }

        private void OnDestroy()
        {
            m_PlayerLock?.ResumeGame();
        }
    }
}
