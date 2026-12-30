using System;
using Cysharp.Threading.Tasks;
using Game.Scripts.Inventory.External.Controllers.Interfaces;
using Game.Scripts.Localization.Core;
using Game.Scripts.Pool.Runtime.Core;
using Game.Scripts.Workshop.Controllers;
using Game.Scripts.Workshop.Runtime.Data;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Pool.Controllers
{
    /// <summary>
    /// Напоминание кода у замка: игрок начал набирать, а номерок у него - внизу появляется, что на номерке выбито. Перечитать
    /// номерок из инвентаря нельзя, а бассейн далеко. Набирает код игрок сам. Вешается на тот же объект, что и CodeLock.
    /// Код узнали не из предмета, а из записки (снимок, лента ЭВМ) - вместо предмета смотрит на флаг.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(135)]
    public class LockerCodeHint : MonoBehaviour, ISequence
    {
        [SerializeField] private CodeLock m_Lock;
        [Tooltip("Код замка: тот же файл, что у CodeLock.")]
        [SerializeField] private DoorCodeSO m_Code;
        [Tooltip("Ключ (ObjectKey) номерка в инвентаре.")]
        [SerializeField] private string m_ItemKey = "Locker Token";
        [Tooltip("Флаг сюжета: игрок узнал код. Задан - смотрим на него, а не на предмет.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_KnownFlag;
        [Tooltip("Текст подсказки. {0} - код.")]
        [SerializeField, TextArea] private string m_Text = "На номерке выбито: {0}";
        [Tooltip("Сколько секунд видна подсказка.")]
        [SerializeField, Min(0.5f)] private float m_Duration = 6f;

        // В сцене без ядра игры нет ни инвентаря, ни подсказок.
        [Inject(IsOptional = true)] private IInventoryContent m_Content;
        [Inject(IsOptional = true)] private IStoryHintView m_HintView;
        [Inject(IsOptional = true)] private IStoryState m_State;

        private IDisposable m_Subscription;
        private float m_VisibleUntil;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_Subscription = m_Lock.Input
                .Where(input => input.Length == 1 && !m_Lock.IsAccepted.CurrentValue)
                .Subscribe(_ => Show());
        }

        private void Show()
        {
            if (m_HintView == null || Time.time < m_VisibleUntil || string.IsNullOrEmpty(m_Code.Code) || !IsCodeKnown())
            {
                return;
            }

            m_VisibleUntil = Time.time + m_Duration;
            m_HintView.ShowAsync(Localizer.Format(m_Text, m_Code.Code), m_Duration, destroyCancellationToken).Forget();
        }

        private bool IsCodeKnown()
        {
            return string.IsNullOrEmpty(m_KnownFlag) ? InventorySearch.Has(m_Content, m_ItemKey) : m_State != null && m_State.GetFlag(m_KnownFlag);
        }

        private void Reset()
        {
            m_Lock = GetComponent<CodeLock>();
        }

        private void OnDestroy()
        {
            m_Subscription?.Dispose();
        }
    }
}
