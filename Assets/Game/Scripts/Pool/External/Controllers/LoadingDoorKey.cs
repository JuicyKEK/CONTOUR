using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Scripts.InputController;
using Game.Scripts.Inventory;
using Game.Scripts.Inventory.External.Controllers.Interfaces;
using Game.Scripts.Pool.Runtime.Core;
using Game.Scripts.Workshop.Controllers;
using Game.Scripts.Workshop.Runtime.Data;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Pool.Controllers
{
    /// <summary>
    /// Ключ к двери на границе загрузки (<see cref="LoadingDoor"/>). Дверь заперта сюжетом, а ключ у игрока - ключ уходит из
    /// инвентаря, и ставится флаг, которого дверь ждёт: она отпирается сама, как только за ней всё загружено. Ключа нет -
    /// обычная запертая дверь. Держать ключ в руках не нужно. Вешается на тот же объект, что и InteractionDoor.
    /// </summary>
    [JDIMonoController]
    public class LoadingDoorKey : MonoBehaviour, IInteractionInterceptor
    {
        // Дольше, чем ключ поворачивается в скважине.
        private const float KeyViewSeconds = 4f;

        [SerializeField] private LoadingDoor m_Door;
        [Tooltip("Ключ (ObjectKey) предмета, который отпирает дверь.")]
        [SerializeField] private string m_ItemKey;
        [Tooltip("Флаг сюжета: дверь отперли ключом. Тот же, что Required Flag у LoadingDoor.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_OpenedFlag;
        [Tooltip("Выключенный объект с DoorKeyUnlockView: ключ в скважине. Включается один раз, когда дверь отперли ключом, - " +
                 "иначе ключ появлялся бы и тогда, когда дверь отпирает загрузка. Необязательно.")]
        [SerializeField] private GameObject m_KeyView;

        // В сцене без ядра игры нет ни инвентаря, ни сюжета.
        [Inject(IsOptional = true)] private IInventoryContent m_Content;
        [Inject(IsOptional = true)] private IInventoryGetObject m_Hands;
        [Inject(IsOptional = true)] private IStoryState m_State;

        private bool m_IsOpening;

        public bool TryIntercept(Action proceed)
        {
            if (m_IsOpening)
            {
                return true;
            }

            if (m_State == null || m_Door.Status.CurrentValue != LoadingDoorStatus.Locked ||
                !InventorySearch.TrySelect(m_Content, m_Hands, m_ItemKey))
            {
                return false;
            }

            OpenAsync(destroyCancellationToken).Forget();
            return true;
        }

        private async UniTaskVoid OpenAsync(CancellationToken token)
        {
            m_IsOpening = true;
            m_Hands.DeleteSelectedInventoryObject();

            if (m_KeyView != null)
            {
                // Кадр, чтобы вид успел подписаться на дверь. Сцена исчезла за этот кадр - ключ всё равно засчитан.
                m_KeyView.SetActive(true);
                await UniTask.NextFrame(token).SuppressCancellationThrow();
            }

            m_State.SetFlag(m_OpenedFlag, true);

            if (token.IsCancellationRequested)
            {
                return;
            }

            m_Door.Refresh();
            m_IsOpening = false;

            if (m_KeyView == null)
            {
                return;
            }

            bool isCanceled = await UniTask.WaitUntil(() => m_Door.Status.CurrentValue == LoadingDoorStatus.Ready, cancellationToken: token)
                .SuppressCancellationThrow();

            if (!isCanceled)
            {
                Destroy(m_KeyView, KeyViewSeconds);
            }
        }

        private void Reset()
        {
            m_Door = GetComponent<LoadingDoor>();
        }
    }
}
