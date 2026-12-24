using System.Collections.Generic;
using AZE.AdvancedFirstPerson;
using Game.Scripts.InputController;
using UnityEngine;

namespace Game.Scripts.ItemInspection.Controllers
{
    /// <summary>
    /// Игрок на время осмотра: курсор виден, движение, поворот камеры и клавиши не действуют, лишний интерфейс спрятан, игра
    /// по желанию на паузе (Time.timeScale = 0). Помнит, что было до осмотра, и возвращает ровно это.
    /// </summary>
    public sealed class ItemInspectionPlayerLock
    {
        private readonly IPlayerMoveController m_MoveController;
        private readonly global::Game.Scripts.InputController.InputController m_InputController;
        // Что из интерфейса было включено до осмотра - только это и включается обратно.
        private readonly List<GameObject> m_HiddenObjects = new();

        private bool m_IsPaused;
        private float m_TimeScaleBefore = 1f;

        public ItemInspectionPlayerLock(IPlayerMoveController moveController,
            global::Game.Scripts.InputController.InputController inputController)
        {
            m_MoveController = moveController;
            m_InputController = inputController;
        }

        /// <summary>
        /// Курсор уже занят открытой панелью (кассетный плеер) или игрок обездвижен.
        /// </summary>
        public bool IsPlayerBusy =>
            m_MoveController is PlayerMovementStateMachine movement && (movement.IsUseMouse || !movement.IsCanMove);

        /// <summary>
        /// controlHandles передаются при каждом вызове: JuicyDI собирает их список заново, когда загружается или
        /// выгружается сцена локации.
        /// </summary>
        public void Lock(List<IPlayerControlHandle> controlHandles, GameObject[] hideObjects, bool isPauseGame)
        {
            m_MoveController?.SetMouseState(true);
            m_InputController?.SetControlEnabled(false);
            controlHandles.SetControlEnabled(false);

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            HideObjects(hideObjects);

            if (isPauseGame)
            {
                m_TimeScaleBefore = Time.timeScale;
                Time.timeScale = 0f;
                m_IsPaused = true;
            }
        }

        public void Unlock(List<IPlayerControlHandle> controlHandles)
        {
            ResumeGame();

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            ShowObjects();

            controlHandles.SetControlEnabled(true);
            m_InputController?.SetControlEnabled(true);
            m_MoveController?.SetMouseState(false);
        }

        /// <summary>
        /// Снимает только паузу: при уничтожении самого игрока контроллеры движения и ввода уже могут быть удалены.
        /// </summary>
        public void ResumeGame()
        {
            if (!m_IsPaused)
            {
                return;
            }

            Time.timeScale = m_TimeScaleBefore;
            m_IsPaused = false;
        }

        private void HideObjects(GameObject[] hideObjects)
        {
            m_HiddenObjects.Clear();

            if (hideObjects == null)
            {
                return;
            }

            foreach (var hudObject in hideObjects)
            {
                if (hudObject != null && hudObject.activeSelf)
                {
                    hudObject.SetActive(false);
                    m_HiddenObjects.Add(hudObject);
                }
            }
        }

        private void ShowObjects()
        {
            foreach (var hudObject in m_HiddenObjects)
            {
                if (hudObject != null)
                {
                    hudObject.SetActive(true);
                }
            }

            m_HiddenObjects.Clear();
        }
    }
}
