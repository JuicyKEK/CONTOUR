using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Game.Scripts.Contracts;
using Game.Scripts.InfectionZone.Runtime.Controllers;
using Game.Scripts.InteractionHints;
using Game.Scripts.Inventory.External.Controllers.Interfaces;
using Game.Scripts.Lab.Runtime.Data;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Lab.Controllers
{
    /// <summary>
    /// Сосуд, в котором смешивают раствор. Банка в руках, E - реактив налит, банка ушла из инвентаря. Верно ли, видно, когда
    /// налито всё (<see cref="ReagentRecipeSO"/>): верно - ставится флаг сюжета, раствор готов; неверно - дым, зона немного
    /// заражается, через несколько секунд сосуд пуст, можно лить снова. Банки не кончаются (CoalPile на полке), поэтому
    /// недолитое не сохраняется.
    /// Подсказка «нужна банка в руках» - InteractionHint на этом же объекте. Жидкость, дым, звук - ReagentMixerView.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(130)]
    public class ReagentMixer : MonoBehaviour, IInteraction, IInteractionHintCondition, ISequence
    {
        [SerializeField] private ReagentRecipeSO m_Recipe;
        [Tooltip("Флаг сюжета: раствор готов. Ставит сам сосуд.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_ReadyFlag;
        [Tooltip("Коллайдер, на который смотрит игрок: раствор готов - выключается.")]
        [SerializeField] private Collider m_Area;

        [Header("Ошибка")]
        [Tooltip("Насколько и какую зону заражает ошибка. Необязательно.")]
        [SerializeField] private StoryInfectionTrigger m_Infection;
        [Tooltip("Сколько секунд идёт дым: всё это время сосуд занят.")]
        [SerializeField, Min(0.1f)] private float m_FumesDuration = 6f;

        // В сцене без ядра игры нет ни инвентаря, ни сюжета.
        [Inject(IsOptional = true)] private IInventoryGetObject m_Hands;
        [Inject(IsOptional = true)] private IStoryState m_State;

        private readonly ReactiveProperty<int> m_PouredCount = new(0);
        private readonly ReactiveProperty<bool> m_IsReady = new(false);
        private readonly Subject<Unit> m_Spoiled = new();
        private readonly List<ReagentRecipeSO.Reagent> m_Poured = new();
        private bool m_IsFuming;
        private bool m_WasRefused;

        /// <summary>Сколько реактивов налито.</summary>
        public ReadOnlyReactiveProperty<int> PouredCount => m_PouredCount;
        public ReadOnlyReactiveProperty<bool> IsReady => m_IsReady;

        /// <summary>Налито не то: пошёл дым.</summary>
        public Observable<Unit> Spoiled => m_Spoiled;

        public IReadOnlyList<ReagentRecipeSO.Reagent> Poured => m_Poured;
        public ReagentRecipeSO Recipe => m_Recipe;
        public float FumesDuration => m_FumesDuration;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_IsReady.Value = m_State != null && m_State.GetFlag(m_ReadyFlag);
            m_Area.enabled = !m_IsReady.Value;
        }

        public void Interact()
        {
            if (m_IsFuming || m_IsReady.Value)
            {
                m_WasRefused = false;
                return;
            }

            var reagent = m_Recipe.Find(m_Hands?.GetInventorySelectedObject()?.ObjectKey);
            m_WasRefused = reagent == null;

            if (m_WasRefused)
            {
                return;
            }

            m_Hands.DeleteSelectedInventoryObject();
            m_Poured.Add(reagent);
            m_PouredCount.Value = m_Poured.Count;

            if (m_Poured.Count < m_Recipe.Order.Count)
            {
                return;
            }

            if (m_Recipe.IsRight(m_Poured))
            {
                m_IsReady.Value = true;
                m_Area.enabled = false;
                m_State?.SetFlag(m_ReadyFlag, true);
                return;
            }

            SpoilAsync().Forget();
        }

        public bool CanShowHint()
        {
            return m_WasRefused;
        }

        private async UniTaskVoid SpoilAsync()
        {
            m_IsFuming = true;
            m_Spoiled.OnNext(Unit.Default);

            if (m_Infection != null)
            {
                m_Infection.TriggerInfection();
            }

            bool isCanceled = await UniTask
                .Delay(TimeSpan.FromSeconds(m_FumesDuration), cancellationToken: destroyCancellationToken)
                .SuppressCancellationThrow();

            if (isCanceled)
            {
                return;
            }

            m_IsFuming = false;
            m_Poured.Clear();
            m_PouredCount.Value = 0;
        }

        private void OnDestroy()
        {
            m_PouredCount.Dispose();
            m_IsReady.Dispose();
            m_Spoiled.Dispose();
        }
    }
}
