using System;
using System.Collections.Generic;
using System.Threading;
using AZE.AdvancedFirstPerson;
using Cysharp.Threading.Tasks;
using Game.Scripts.InputController;
using Game.Scripts.Inventory;
using Game.Scripts.Player.External.Controllers;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.InteractionObjects.Controllers
{
    /// <summary>
    /// Действие с предметом по E, которое показывается анимацией (выпить из чашки, полить цветок): пока оно идёт
    /// (Duration секунд), игрок не ходит, не крутит камеру и не нажимает E, потом управление возвращается. Делать можно
    /// сколько угодно раз. Только состояние (IsUsing): как двигаются предмет и камера и что звучит, решают виды, подписанные
    /// на него (InteractionUseDrinkView, InteractionUseCameraView, InteractionUsePourView). Сюжету о каждом действии
    /// сообщает StorySignalInteract на этом же объекте.
    /// </summary>
    [JDIMonoController]
    public class InteractionUse : MonoBehaviour, IInteraction
    {
        public ReadOnlyReactiveProperty<bool> IsUsing => m_IsUsing;

        /// <summary>
        /// Сколько секунд идёт действие - по нему виды рассчитывают свои анимации.
        /// </summary>
        public float Duration => m_Duration;

        [Tooltip("Сколько секунд идёт действие (вся анимация): на это время у игрока отобрано управление.")]
        [SerializeField, Min(0.1f)] private float m_Duration = 2.8f;

        [Inject] private IPlayerMoveController m_PlayerMoveController;
        [Inject] private List<IPlayerControlHandle> m_ControlHandles;
        [Inject] private IPlayerCapture m_PlayerCapture;

        private readonly ReactiveProperty<bool> m_IsUsing = new(false);
        private CancellationTokenSource m_Cts;

        public void Interact()
        {
            if (m_IsUsing.Value)
            {
                return;
            }

            SetPlayerControl(false);
            m_IsUsing.Value = true;

            m_Cts?.Cancel();
            m_Cts = new CancellationTokenSource();
            FinishAfterDuration(m_Cts.Token).Forget();
        }

        private async UniTaskVoid FinishAfterDuration(CancellationToken token)
        {
            try
            {
                await UniTask.Delay(TimeSpan.FromSeconds(m_Duration), cancellationToken: token);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            Finish();
        }

        private void Finish()
        {
            if (!m_IsUsing.Value)
            {
                return;
            }

            m_IsUsing.Value = false;
            SetPlayerControl(true);
        }

        private void SetPlayerControl(bool isEnabled)
        {
            // Пока шло действие, игрока схватили: управление теперь у того, кто схватил, - не возвращаем.
            if (isEnabled && m_PlayerCapture != null && m_PlayerCapture.IsCaptured)
            {
                return;
            }

            if (IsAlive(m_PlayerMoveController))
            {
                m_PlayerMoveController.SetCanMovement(isEnabled);
            }

            if (m_ControlHandles == null)
            {
                return;
            }

            foreach (var handle in m_ControlHandles)
            {
                if (IsAlive(handle))
                {
                    handle.SetControlEnabled(isEnabled);
                }
            }
        }

        // Игрок живёт в другой сцене: его могли уже выгрузить.
        private static bool IsAlive(object player)
        {
            return player != null && !(player is UnityEngine.Object playerObject && playerObject == null);
        }

        private void OnDestroy()
        {
            m_Cts?.Cancel();
            m_Cts?.Dispose();

            // Сцену выгрузили посреди действия - управление игроку вернуть.
            if (m_IsUsing.Value)
            {
                SetPlayerControl(true);
            }

            m_IsUsing.Dispose();
        }
    }
}
